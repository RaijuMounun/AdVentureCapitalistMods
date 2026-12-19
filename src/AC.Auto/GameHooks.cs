using AdScaff.LemonadeStand;
using AdScaff.Minigames;
using AC.Core;
using IdleEngine.TaskBasedEvents;
using Scaffold.Goals;
using Scaffold.Consumables;
using HyperDrive.GrantRewards;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HyperDrive.BigMath;
using IdleEngine.Upgrades;
using Scaffold;
using Scaffold.Generators;
using Scaffold.Inventory;
using Scaffold.Managers;
using Scaffold.Modifiers;
using Scaffold.Prestige;
using Scaffold.UI;
using Scaffold.Unlocks;
using Scaffold.Upgrades;
using UniRx;

namespace AC.Auto
{
    /// <summary>
    /// The game's own purchase paths (spec 003, docs/game-internals.md "AC.Auto hooks"). The generator UI activity
    /// owns the business buy and run actions and the services AC.Auto needs; it is captured when it builds its view
    /// models, again on every planet switch.
    /// </summary>
    internal static class GameHooks
    {
        internal static InitGeneratorUIActivity? Activity;
        internal static UpgradeService? Upgrades;

        private static readonly MethodInfo PurchaseAction = AccessTools.Method(typeof(InitGeneratorUIActivity), "PurchaseAction");
        private static readonly MethodInfo ProduceAction = AccessTools.Method(typeof(InitGeneratorUIActivity), "ProduceAction");

        private static T Field<T>(string name) => Traverse.Create(Activity).Field<T>(name).Value;

        internal static bool Ready => Activity != null;

        private static readonly AccessTools.FieldRef<BasePrestigeService, double> AccumulationRateField =
            AccessTools.FieldRefAccess<BasePrestigeService, double>("accumulationRate");

        private static readonly AccessTools.FieldRef<UpgradeService, InventoryItemModel> AngelInventoryField =
            AccessTools.FieldRefAccess<UpgradeService, InventoryItemModel>("prestigeCurrencyModel");

        private static readonly AccessTools.FieldRef<BasePrestigeService, ReactiveProperty<BigDouble>> PendingField =
            AccessTools.FieldRefAccess<BasePrestigeService, ReactiveProperty<BigDouble>>("pendingPrestigeCurrency");

        /// <summary>Angels a reset would pay now.</summary>
        internal static BigDouble PendingAngels(BasePrestigeService prestige) => PendingField(prestige).Value;

        /// <summary>The planet's angel rate (the multiplier in the lifetime angel formula).</summary>
        internal static double AngelRate(BasePrestigeService prestige) => AccumulationRateField(prestige);

        /// <summary>
        /// Buys an angel upgrade the way the game's own quick buy does (QuickBuyUpgradeService
        /// .PurchaseAllAvailableUpgradesOfCurrency): take the angels, then OnPurchaseSuccess. This skips the
        /// "spend angels?" popup that AttemptUpgradePurchase shows above 1%.
        /// </summary>
        internal static bool BuyWithAngels(UpgradeService service, UpgradeModel model)
        {
            var angels = AngelInventoryField(service);
            if (service.OwnedUpgrades.Contains(model.ID) || angels.Current.Value < model.UpgradeCost.Amount)
                return false;
            // The game's order: grant first, then take the angels, so a throw in the grant costs nothing (PR 16 review).
            service.OnPurchaseSuccess(model, playSound: false, sendAnalyticEvent: false);
            angels.Remove(model.UpgradeCost.Amount);
            return true;
        }

        private static readonly AccessTools.FieldRef<BasePrestigeService, ReactiveProperty<int>> TimesPrestigedField =
            AccessTools.FieldRefAccess<BasePrestigeService, ReactiveProperty<int>>("timesPrestiged");

        /// <summary>The planet's reset count, read from the field: GetTimesPrestiged() makes a new subscription per call.</summary>
        internal static int TimesPrestiged(BasePrestigeService prestige) => TimesPrestigedField(prestige).Value;
        internal static GeneratorService Generators => Field<GeneratorService>("generatorService");
        internal static ManagerService Managers => Field<ManagerService>("managerService");

        internal static BaseGoalService? PlanetGoals { get; set; }
        internal static ConsumableService? PlanetConsumables { get; set; }
        internal static ConsumableService? EventConsumables { get; set; }

        /// <summary>The consumable service of the active balance, the same rule as <see cref="Goals"/> (PR 30 review).</summary>
        internal static ConsumableService? Consumables(bool isEvent) => isEvent ? EventConsumables : PlanetConsumables;
        internal static BaseGoalService? EventGoals { get; set; }

        /// <summary>The event's task service (spec 007 part A); rebuilt per event planet, the latest wins.</summary>
        internal static TaskBasedEventService? EventTasks { get; set; }

        internal static LemonadeStandService? Lemonade { get; set; }
        internal static MinigameListAndActivationService? Minigames { get; set; }

        /// <summary>The planet that was active when EventTasks was created.</summary>
        internal static string? EventTasksPlanet { get; set; }

        /// <summary>The goal service the game shows: the event one on an event planet (InitUIActivity's rule).</summary>
        internal static BaseGoalService? Goals(bool isEvent) => isEvent ? EventGoals : PlanetGoals;

        private static readonly MethodInfo OnGoalClaimedMethod = AccessTools.Method(typeof(BaseGoalService), "OnGoalClaimed");

        private static readonly AccessTools.FieldRef<ManagerService, IGrantRewardService> GrantRewardField =
            AccessTools.FieldRefAccess<ManagerService, IGrantRewardService>("grantRewardService");

        /// <summary>
        /// Spec 006: what the goal popup's claim button does. OnGoalClaimed (virtual: the event service's override
        /// scales the points), then, only if the goal became Claimed, its item reward the way
        /// InitUIActivity.GrantGoalPopupReward grants it, without the animation. True if claimed.
        /// </summary>
        internal static bool ClaimGoal(BaseGoalService service, GoalModel goal)
        {
            if (goal.Status != GoalStatus.Completed)
                return false;
            OnGoalClaimedMethod.Invoke(service, new object[] { goal });
            if (goal.Status != GoalStatus.Claimed)
                return false;
            if (!string.IsNullOrEmpty(goal.Definition.RewardInventoryID))
                GrantRewardField(Managers).GrantRewards(new List<RewardData> { new RewardData(goal.Definition.RewardInventoryID, (double)goal.Definition.RewardAmount) });
            return true;
        }
        internal static InventoryItemModel Cash => Field<InventoryItemModel>("primaryCurrencyModel");
        private static ModifierService Modifiers => Field<ModifierService>("modifierService");
        private static UnlockService Unlocks => Field<UnlockService>("unlockService");
        private static BuyMultiplierService BuyMultiplier => Field<BuyMultiplierService>("buyMultiplierService");

        /// <summary>The next unlock milestone of a business, 0 when it has none left.</summary>
        internal static BigDouble NextMilestone(GeneratorModel model) =>
            Unlocks.NextUnlock.TryGetValue(model.Definition.ID, out var next) ? next.Value?.Definition.UnlockAmount ?? 0 : 0;

        /// <summary>
        /// Cost and amount to reach the next milestone, from the game's own GetPredictedCost with its "Next" buy
        /// state, or one unit when no milestone is left. null when the game has no such buy state.
        /// </summary>
        internal static (BigDouble cost, BigDouble amount)? MilestoneCost(GeneratorModel model)
        {
            BigDouble next = NextMilestone(model);
            var states = Traverse.Create(BuyMultiplier).Field<List<BuyMultiplierState>>("multiplierStates").Value;
            BuyMultiplierState? state = next > 0
                ? states.FirstOrDefault(s => s.MultiplierBehavior == Behavior.Next)
                : states.FirstOrDefault(s => s.MultiplierBehavior == Behavior.Numeric && s.Multiplier == 1);
            if (state == null)
                return null;
            var amount = new ReactiveProperty<BigDouble>(1);
            // A completed observable, not the UnlockService property: GetPredictedCost calls ToReactiveProperty on it,
            // which would leave a live subscription behind on every call.
            BigDouble cost = Generators.GetPredictedCost(
                Modifiers.ModifierGroups[ModifierGroupType.Generator].Value,
                new[] { "generators", model.Definition.ID },
                model,
                model.InventoryItemModel.Current.Value,
                model.BonusQuantityOwned.Value,
                state,
                amount,
                Cash.Current.Value,
                Observable.Return(next),
                new ReactiveProperty<string>(),
                new ReactiveProperty<bool>());
            return (cost, amount.Value);
        }

        internal static void Buy(GeneratorModel model, BigDouble amount, BigDouble cost) =>
            PurchaseAction.Invoke(Activity, new object[] { model, amount, cost, new ReactiveProperty<BigDouble>(), new ReactiveProperty<BigDouble>() });

        internal static void Run(GeneratorModel model) => ProduceAction.Invoke(Activity, new object[] { model });
    }

    [HarmonyPatch(typeof(InitGeneratorUIActivity), "BuildGeneratorViewModels")]
    internal static class CaptureGeneratorUI
    {
        private static void Postfix(InitGeneratorUIActivity __instance)
        {
            GameHooks.Activity = __instance;
            AutoPlugin.Log.LogInfo("Captured generator UI");
        }
    }

    [HarmonyPatch(typeof(BaseGoalService), nameof(BaseGoalService.Init))]
    internal static class CaptureGoalService
    {
        // Two instances: GoalService (planets) and LtdGoalService (events).
        private static void Postfix(BaseGoalService __instance)
        {
            if (__instance is LtdGoalService)
                GameHooks.EventGoals = __instance;
            else
                GameHooks.PlanetGoals = __instance;
            AutoPlugin.Log.LogInfo($"Captured {__instance.GetType().Name}");
        }
    }

    /// <summary>Spec 010: Init says whether it serves an event balance; kept apart like the goal services.</summary>
    [HarmonyPatch(typeof(ConsumableService), nameof(ConsumableService.Init))]
    internal static class CaptureConsumableService
    {
        private static void Postfix(ConsumableService __instance, bool isActiveBalanceAnEvent)
        {
            if (isActiveBalanceAnEvent)
                GameHooks.EventConsumables = __instance;
            else
                GameHooks.PlanetConsumables = __instance;
            AutoPlugin.Log.LogInfo($"Captured ConsumableService (event: {isActiveBalanceAnEvent})");
        }
    }

    [HarmonyPatch(typeof(TaskBasedEventService), nameof(TaskBasedEventService.Init))]
    internal static class CaptureTaskBasedEventService
    {
        private static void Postfix(TaskBasedEventService __instance)
        {
            GameHooks.EventTasks = __instance;
            GameHooks.EventTasksPlanet = GameServices.Balance?.ActivePlanetName;
            AutoPlugin.Log.LogInfo($"Captured TaskBasedEventService for {GameHooks.EventTasksPlanet}");
        }
    }

    [HarmonyPatch(typeof(LemonadeStandService), nameof(LemonadeStandService.Init))]
    internal static class CaptureLemonadeStandService
    {
        private static void Postfix(LemonadeStandService __instance)
        {
            GameHooks.Lemonade = __instance;
            AutoPlugin.Log.LogInfo("Captured LemonadeStandService");
        }
    }

    [HarmonyPatch(typeof(MinigameListAndActivationService), nameof(MinigameListAndActivationService.Init))]
    internal static class CaptureMinigameService
    {
        private static void Postfix(MinigameListAndActivationService __instance)
        {
            GameHooks.Minigames = __instance;
            AutoPlugin.Log.LogInfo("Captured MinigameListAndActivationService");
        }
    }

    [HarmonyPatch(typeof(UpgradeService), nameof(UpgradeService.Init))]
    internal static class CaptureUpgradeService
    {
        private static void Postfix(UpgradeService __instance)
        {
            GameHooks.Upgrades = __instance;
            AutoPlugin.Log.LogInfo("Captured UpgradeService");
        }
    }
}
