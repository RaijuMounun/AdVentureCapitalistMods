using Scaffold.Consumables;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using AC.Core;
using AC.Logic;
using HyperDrive.BigMath;
using HyperDrive.Common.Tasks;
using HyperDrive.StorePurchasing;
using IdleEngine.TaskBasedEvents;
using IdleEngine.Upgrades;
using Scaffold.Generators;
using Scaffold.Goals;
using Scaffold.Managers;
using Scaffold.Prestige;
using Scaffold.Upgrades;
using Scaffold.Utilities;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>
    /// Runs the spec 003 rules. Live, every frame: each category keeps buying until nothing is affordable, within a
    /// shared frame budget (spec 005 phase 3). Dry run: one decision per category every 0.25 s. A category that
    /// throws is held for 0.25 s; 20 errors in a row (about 5 s) turn it off until restart, so a broken hook after a
    /// game update cannot loop, while a short glitch during a planet switch is ignored. A purchase that fails is
    /// skipped for 10 s so it cannot block the rest.
    /// </summary>
    internal sealed class AutoPlayer
    {
        internal enum Category { Run, Managers, Upgrades, AngelUpgrades, AngelSpend, Businesses, Reset, Goals, ItemGoals }

        private readonly RefreshGate gate = new RefreshGate(0.25);
        private string? goalLoggedFor;
        private readonly UnownedCache<UpgradeModel> cashUnowned = new UnownedCache<UpgradeModel>(u => u.ID);
        private readonly UnownedCache<UpgradeModel> angelUnowned = new UnownedCache<UpgradeModel>(u => u.ID);
        // The caches key on the counts; a swap that keeps both counts (a subscription upgrade removed while another
        // is bought) would stay stale, so they are rebuilt once a second anyway (PR 23 review). One scan a second is cheap.
        private readonly RefreshGate unownedRebuild = new RefreshGate(1);
        private readonly RefreshGate decisionGate = new RefreshGate(0.25);
        private readonly RefreshGate itemGoalGate = new RefreshGate(1);
        private string? itemGoalLogged;
        private readonly HashSet<Category> broken = new HashSet<Category>();
        private readonly Dictionary<Category, ErrorStreak> streaks = new Dictionary<Category, ErrorStreak>();
        private readonly FailureCooldown failures = new FailureCooldown(10);
        private readonly Dictionary<Category, string> lastLogged = new Dictionary<Category, string>();
        private readonly Dictionary<Category, Pending> pending = new Dictionary<Category, Pending>();
        private readonly Dictionary<Category, float> heldUntil = new Dictionary<Category, float>();
        private readonly FrameBudget budget = new FrameBudget(50, 3);
        private readonly OncePerRun safeAngelPress = new OncePerRun();
        private readonly OncePerRun smartAngelSpend = new OncePerRun();
        private string? safeDecidedRun;
        private ResetTimer? resetTimer;
        private string? resetLoggedFor;
        private string resetTimerSettings = "";
        private string? lastRunKey;
        private bool startKnown;
        private double segmentStart;
        private double earnedAtSegmentStart;
        private bool startEstimated;
        private double lastSeen = double.NegativeInfinity;
        private string? smartDoneRun;
        private string smartDoneStatus = "";
        private readonly SafeAngelQueue safeAngelQueue = new SafeAngelQueue();

        /// <summary>An async manager or upgrade purchase; each category has its own, so they never block each other.</summary>
        private sealed class Pending
        {
            internal readonly string Id;
            internal readonly Task Task;
            internal readonly Func<bool> Succeeded;

            internal Pending(string id, Task task, Func<bool> succeeded)
            {
                Id = id;
                Task = task;
                Succeeded = succeeded;
            }
        }

        internal readonly ActionLog Log = new ActionLog(20);
        internal readonly Probe Probe;
        internal readonly LemonadeBot Lemonade;
        internal readonly BlocksBot Blocks;

        internal AutoPlayer()
        {
            Probe = new Probe(Log);
            Lemonade = new LemonadeBot(Log);
            Blocks = new BlocksBot(Log);
        }
        internal readonly Dictionary<Category, string> Next = new Dictionary<Category, string>();
        internal string Status = "off";

        public void Tick()
        {
            bool dryRun = AutoPlugin.DryRun.Value;
            if (dryRun && !gate.ShouldRun(Time.realtimeSinceStartup))
                return;
            if (!AutoPlugin.Enabled.Value)
            {
                lastRunKey = null;
                Status = "off (F11)";
                return;
            }
            if (!GameHooks.Ready || !GameServices.IsReady)
            {
                lastRunKey = null;
                Status = "waiting for the game";
                return;
            }
            bool isEvent = GameServices.Balance?.IsActiveBalanceAnEvent() ?? false;
            if (!AutoRules.AllowedHere(isEvent, AutoPlugin.RunOnEvents.Value))
            {
                lastRunKey = null;
                Status = "paused: event planet (turn on Run on events)";
                Next.Clear();
                return;
            }
            Status = dryRun ? "dry run: buys nothing" : "on";

            if (unownedRebuild.ShouldRun(Time.realtimeSinceStartup))
            {
                cashUnowned.Invalidate();
                angelUnowned.Invalidate();
            }
            var frame = budget.StartFrame();
            var clock = Stopwatch.StartNew();
            // Once-per-run decisions: 4 times a second, called once each, outside the purchase budget. Every frame
            // inside it, their scans used up the 3 ms and starved the categories after them (in-game check of 0.7.0).
            if (dryRun || decisionGate.ShouldRun(Time.realtimeSinceStartup))
            {
                Step(Category.AngelUpgrades, AutoPlugin.BuySafeAngelUpgrades.Value, BuySafeAngelUpgrades, frame, clock, once: true);
                Step(Category.AngelSpend, AutoPlugin.SpendAngelsSmart.Value, SpendAngels, frame, clock, once: true);
                bool resetOn = AutoPlugin.AutoReset.Value && AutoRules.AllowedHere(isEvent, AutoPlugin.AutoResetOnEvents.Value);
                if (!resetOn)
                    lastRunKey = null; // not watched: the run's start is unknown when the row comes back
                Step(Category.Reset, resetOn, ResetAtPeak, frame, clock, once: true);
                Step(Category.Goals, AutoPlugin.ClaimGoals.Value, ClaimGoal, frame, clock, once: true);
                Step(Category.ItemGoals, AutoPlugin.UseItemsForGoals.Value, UseItemForGoal, frame, clock, once: true);
            }
            clock.Restart();
            Step(Category.Run, AutoPlugin.RunBusinesses.Value, RunBusinesses, frame, clock, dryRun);
            Step(Category.Managers, AutoPlugin.BuyManagers.Value, BuyManager, frame, clock, dryRun);
            Step(Category.Upgrades, AutoPlugin.BuyUpgrades.Value, BuyUpgrade, frame, clock, dryRun);
            Step(Category.Businesses, AutoPlugin.BuyBusinesses.Value, BuyBusiness, frame, clock, dryRun);
        }

        /// <summary>
        /// Spec 010 part B: for an active "use a time warp / profit juicer" goal, use the least valuable owned item
        /// that counts and that the game allows now, through the inventory button's own call. One item a second.
        /// The game counts the goal even for a missing item, so only owned items are ever used.
        /// </summary>
        private bool UseItemForGoal(Category category)
        {
            if (!itemGoalGate.ShouldRun(Time.realtimeSinceStartup))
                return false;
            var balance = GameServices.Balance;
            bool isEvent = balance?.IsActiveBalanceAnEvent() ?? false;
            var service = GameHooks.Goals(isEvent);
            var consumables = GameHooks.Consumables(isEvent);
            var inventory = GameServices.Inventory;
            var generators = GameServices.Generators;
            if (balance == null || service == null || consumables == null || inventory == null || generators == null)
            {
                Next[category] = "waiting for the game";
                return false;
            }
            var goals = service.ActiveGoals
                .Where(g => g.Status == GoalStatus.Active
                            && (g.Definition.GoalType == GoalType.UseTimeWarp || g.Definition.GoalType == GoalType.UseProfitJuicer))
                .ToList();
            if (goals.Count == 0)
            {
                Next[category] = "no item goal";
                return false;
            }
            string waits = "";
            foreach (var goal in goals)
            {
                var kind = goal.Definition.GoalType == GoalType.UseTimeWarp ? ItemGoalKind.TimeWarp : ItemGoalKind.ProfitJuicer;
                var condition = goal.CompletionCondition ?? goal.Definition.CompletionCondition;
                // The game counts the goal only on its planet (InventoryItemConsumedConditionHandler).
                if (condition == null || !AdCapScaffold.Conditions.Condition.CheckCurrentPlanetLocation(condition.PlanetID, balance))
                {
                    waits = $"goal {goal.ID} waits: another planet";
                    continue;
                }
                string target = condition.TargetID ?? "";
                var defs = new Dictionary<ItemOption, ConsumableDefinition>();
                foreach (var model in inventory.GetAllModelsContainingFlagInID(kind == ItemGoalKind.TimeWarp ? ItemGoals.TimeWarp : ItemGoals.ProfitJuicer))
                {
                    var def = consumables.GetConsumableByInventoryID(model.Definition.ID);
                    if (def == null)
                        continue;
                    double seconds = kind == ItemGoalKind.TimeWarp ? ItemGoals.Seconds(def.Power, def.TimeUnit.ToString()) : def.Lifetime;
                    defs[new ItemOption(model.Definition.ID, def.ID, def.Power, seconds, model.Current.Value.ToDouble())] = def;
                }
                // The inventory button's checks (StoreService.CheckForValidConsumption).
                Func<ItemOption, bool> allowed = kind == ItemGoalKind.TimeWarp
                    ? _ => generators.HasAutomatedGenerators()
                    : o => consumables.IsProfitJuicerOfSameType(defs[o]) && consumables.IsProfitJuicerTimeBelowMax(defs[o]);
                var pick = ItemGoals.Pick(kind, target, defs.Keys, allowed);
                if (pick == null)
                {
                    bool owned = ItemGoals.Pick(kind, target, defs.Keys, _ => true) != null;
                    waits = $"goal {goal.ID} waits: " + (!owned ? "no item"
                        : kind == ItemGoalKind.TimeWarp ? "no automated business" : "another juicer is running");
                    continue;
                }
                string what = $"use {Name(pick.InventoryId)} for goal {goal.ID}";
                if (AutoPlugin.DryRun.Value)
                {
                    if (itemGoalLogged != what)
                        Record(category, "would " + what);
                    itemGoalLogged = what;
                    Next[category] = "dry run: would " + what;
                    return false;
                }
                consumables.UseConsumableByInventoryID(pick.InventoryId);
                Record(category, what);
                Next[category] = what;
                return true;
            }
            Next[category] = waits;
            return false;
        }

        /// <summary>Spec 006: claim one finished goal per decision tick (claiming draws the next goal).</summary>
        private bool ClaimGoal(Category category)
        {
            var service = GameHooks.Goals(GameServices.Balance?.IsActiveBalanceAnEvent() ?? false);
            if (service == null || GameHooks.Managers == null)
            {
                // Event tasks do not need the goal service (PR 21 review).
                Next[category] = "waiting for the goals";
                return ClaimEventTask(category);
            }
            var models = service.ActiveGoals.ToList();
            var goals = models.Select(g => new GoalClaims.Goal(g.ID, g.Status == GoalStatus.Completed,
                GoalClaims.IsChest(g.Definition.RewardInventoryID, g.Definition.RewardGachaID))).ToList();
            Next[category] = GoalClaims.Status(goals);
            string? id = GoalClaims.Pick(goals);
            if (id == null)
                return ClaimEventTask(category);
            var goal = models.First(g => g.ID == id);
            string what = $"claim goal {id} (+{goal.RewardPoints} points"
                + (string.IsNullOrEmpty(goal.Definition.RewardInventoryID) ? ")" : $", {goal.Definition.RewardAmount} {Name(goal.Definition.RewardInventoryID)})");
            if (AutoPlugin.DryRun.Value)
            {
                if (goalLoggedFor != id)
                    Record(category, what);
                goalLoggedFor = id;
                return false;
            }
            if (!GameHooks.ClaimGoal(service, goal))
                return false;
            Record(category, what);
            AutoPlugin.Log.LogInfo($"AC.Auto {what}");
            return true;
        }

        /// <summary>
        /// Spec 007 part A: the event's own tasks (the event "Hedefler" screen), through the claim button's
        /// TaskBasedEventService.ClaimTask. Only on an event planet, after the goals, one per tick.
        /// </summary>
        private bool ClaimEventTask(Category category)
        {
            var service = GameHooks.EventTasks;
            if (!(GameServices.Balance?.IsActiveBalanceAnEvent() ?? false) || service == null)
                return false;
            if (!TaskClaims.ServiceIsCurrent(GameHooks.EventTasksPlanet, GameServices.Balance?.ActivePlanetName))
            {
                Next[category] += "; event tasks: waiting for this event's task list";
                return false;
            }
            var models = service.GetAllActiveTasks().ToList();
            // The game's own test in ClaimTask: Progress + 0.001 >= Goal.
            var tasks = models.Select(t => new TaskClaims.Task(t.ID, !(t.Progress.Value + new BigDouble(0.001) < t.Goal), t.IsFailed.Value)).ToList();
            Next[category] += "; " + TaskClaims.Status(tasks);
            string? id = TaskClaims.Pick(tasks);
            if (id == null)
                return false;
            var task = models.First(t => t.ID == id);
            string what = $"claim event task {id} (+{task.RewardPoints} points)";
            if (AutoPlugin.DryRun.Value)
            {
                if (goalLoggedFor != id)
                    Record(category, what);
                goalLoggedFor = id;
                return false;
            }
            service.ClaimTask(task);
            Record(category, what);
            AutoPlugin.Log.LogInfo($"AC.Auto {what}");
            return true;
        }

        /// <summary>
        /// Spec 005 phase 5: reset when R(t), the growth rate of ln(multiplier), has passed its peak (ResetTimer). The
        /// run start is known only when AC.Auto saw the reset itself (this planet's count went up by one while it
        /// was the active run). After a launch or a planet switch it is not, and the doubling rule decides (PR 17
        /// review). The reset is the prestige service's own PrestigeAndReset(pending, adBoosted: false), the call
        /// the game's "Sıfırla ve Al" button makes.
        /// </summary>
        private bool ResetAtPeak(Category category)
        {
            var prestige = GameServices.Prestige;
            if (prestige == null)
            {
                Next[category] = "waiting for the game";
                return false;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            string planet = GameServices.Balance?.ActivePlanetName ?? "?";
            int resets = GameHooks.TimesPrestiged(prestige);
            string runKey = planet + ":" + resets;
            // A long gap means AC.Auto did not watch the run throughout. Not 2 s: a big reset can freeze the game
            // that long, which made the next run's start "unknown" (Eren, 2026-12-19). Turning the row off or a
            // paused event planet clears lastRunKey directly (Tick).
            if (now - lastSeen > 30)
                lastRunKey = null;
            lastSeen = now;
            double earned = prestige.GetTotalPrimaryCurrencyEarnedThisPrestige().ToDouble();
            if (runKey != lastRunKey)
            {
                startKnown = lastRunKey == planet + ":" + (resets - 1);
                startEstimated = false;
                segmentStart = now;
                earnedAtSegmentStart = earned;
                lastRunKey = runKey;
            }
            if (!startKnown)
            {
                // Back-date the run start from the game's own earnings (RunEstimate), so R(t) decides after a launch too.
                double before = RunEstimate.SecondsBefore(earnedAtSegmentStart, earned, now - segmentStart);
                if (!double.IsNaN(before))
                {
                    segmentStart -= before;
                    startKnown = true;
                    startEstimated = true;
                    AutoPlugin.Log.LogInfo($"AC.Auto run start estimated: the run on {runKey} had been going {before:0}s when AC.Auto started watching");
                }
            }
            double runSeconds = now - segmentStart;
            double angels = prestige.GetCurrentPrestigeCurrency().ToDouble();
            BigDouble pendingBig = GameHooks.PendingAngels(prestige);
            double pending = pendingBig.ToDouble();
            double rate = AngelMath.ResetGrowthRate(angels, pending, prestige.CurrentPerPrestigePointBonus.ToDouble(), runSeconds);

            string settings = $"{AutoPlugin.ResetMinRunSeconds.Value}|{AutoPlugin.ResetMinPendingRatio.Value}|{AutoPlugin.ResetDropPercent.Value}|{AutoPlugin.ResetWindowSeconds.Value}";
            if (resetTimer == null || settings != resetTimerSettings)
            {
                resetTimer = new ResetTimer(AutoPlugin.ResetMinRunSeconds.Value, AutoPlugin.ResetMinPendingRatio.Value,
                    AutoPlugin.ResetDropPercent.Value / 100, AutoPlugin.ResetWindowSeconds.Value);
                resetTimerSettings = settings;
            }
            bool due = resetTimer.Observe(runKey, runSeconds, rate, pending, angels, startKnown);
            string state = !startKnown
                ? $"run start unknown (launch or planet switch): measuring income for {RunEstimate.MinWatchSeconds:0}s"
                : double.IsNaN(resetTimer.PeakRate)
                    ? $"run {runSeconds:0}s{(startEstimated ? " (estimated)" : "")}, no R yet"
                    : $"run {runSeconds:0}s{(startEstimated ? " (estimated)" : "")}, R {rate * 3600:0.#} ln/h, peak {resetTimer.PeakRate * 3600:0.#} at {resetTimer.PeakSecond:0}s";
            Next[category] = state;
            if (!due)
                return false;
            string what = startKnown
                ? $"reset now: +{Num.Of(pendingBig)} angels, R peaked {runSeconds - resetTimer.PeakSecond:0}s ago"
                : $"reset now: +{Num.Of(pendingBig)} angels, pending >= angels (run start unknown)";
            if (AutoPlugin.DryRun.Value || AutoPlugin.ResetDryRun.Value)
            {
                // Once per run: the condition stays true and the text changes every second (PR 17 review).
                if (resetLoggedFor != runKey)
                    Record(category, (AutoPlugin.DryRun.Value ? "" : "would ") + what);
                resetLoggedFor = runKey;
                return false;
            }
            if (prestige.PrestigeInProgress)
                return false;
            Record(category, what);
            AutoPlugin.Log.LogInfo($"AC.Auto {what} (run {runSeconds:0}s on {runKey})");
            prestige.PrestigeInProgress = true;
            try
            {
                prestige.PrestigeAndReset(pendingBig, adBoosted: false);
            }
            catch (Exception e)
            {
                // A throw may leave a half reset: never retry it (PR 17 review).
                broken.Add(category);
                Next[category] = "error, off until restart: " + e.Message;
                AutoPlugin.Log.LogError("AC.Auto reset failed, auto reset off until restart: " + e);
            }
            finally
            {
                prestige.PrestigeInProgress = false;
            }
            return false;
        }

        internal bool IsBroken(Category c) => broken.Contains(c);

        /// <summary>
        /// Runs one category. <paramref name="action"/> returns true when it bought something and may buy again in
        /// this frame; it is repeated within the frame budget, or called once when <paramref name="once"/> (dry run,
        /// and the once-per-run decisions).
        /// </summary>
        private void Step(Category category, bool enabled, Func<Category, bool> action, FrameBudget.Frame frame, Stopwatch clock, bool once)
        {
            if (!enabled || broken.Contains(category))
            {
                Next.Remove(category);
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (heldUntil.TryGetValue(category, out float until) && now < until)
                return;
            if (!streaks.TryGetValue(category, out var streak))
                streaks[category] = streak = new ErrorStreak(20);
            try
            {
                if (once)
                    action(category);
                else
                    // At most 20 per category, so the later categories always get part of the frame (PR 14 review).
                    frame.Drain(() => action(category), () => clock.Elapsed.TotalMilliseconds, maxThisCall: 20);
                streak.Record(true);
            }
            catch (Exception e)
            {
                heldUntil[category] = now + 0.25f;
                if (!streak.Record(false))
                    return;
                broken.Add(category);
                Next[category] = "error, off until restart: " + e.Message;
                AutoPlugin.Log.LogError($"AC.Auto {category} failed 20 ticks in a row, turned off until restart: {e}");
            }
        }

        private static List<GeneratorModel> Businesses() =>
            GameHooks.Generators.GetGeneratorModelList()
                .Where(m => m.Definition != null && !m.Definition.IsHidden && m.InventoryItemModel != null && m.Timer != null)
                .ToList();

        private static double Cash => GameHooks.Cash.Current.Value.ToDouble();

        private static string Name(string id) => GameIds.ShortName(id);

        private static string Money(BigDouble value) => "$" + Num.Of(value);

        private void Record(Category category, string what)
        {
            string line = (AutoPlugin.DryRun.Value ? "would " : "") + what;
            // In dry run the same decision repeats every tick; log it once until it changes.
            if (AutoPlugin.DryRun.Value && lastLogged.TryGetValue(category, out var last) && last == line)
                return;
            lastLogged[category] = line;
            Log.Add($"{DateTime.Now:HH:mm:ss} {line}");
        }

        private bool RunBusinesses(Category category)
        {
            var idle = Businesses().Where(m => m.IsOwned && !m.IsAutomated() && !m.IsRunning).ToList();
            Next[category] = idle.Count > 0 ? "start " + string.Join(", ", idle.Select(m => Name(m.Definition.ID))) : "nothing idle";
            foreach (GeneratorModel m in idle)
            {
                // Live, starts repeat every cycle (every frame for fast businesses): they would push the real
                // purchases out of the log and the probe's action count, so only dry run logs them (PR 14 review).
                if (AutoPlugin.DryRun.Value)
                    Record(category, "start " + Name(m.Definition.ID));
                else
                    GameHooks.Run(m);
            }
            return false; // every idle business is started at once
        }

        private bool BuyManager(Category category)
        {
            var managers = GameHooks.Managers.AvailableExchangeModels.ToList();
            var candidates = managers.Select(m => new Candidate(m.ID, m.Cost.Amount.ToDouble(), m.Cost.ID, 1)).ToList();
            return Buy(category, candidates, id =>
            {
                ManagerExchangeModel model = managers.First(m => m.ID == id);
                var task = GameHooks.Managers.AttemptManagerPurchase(model, new List<IPurchaseContext>());
                return Track(category, id, task, () => task.Result.Status == TaskResultStatus.Success);
            });
        }

        private bool BuyUpgrade(Category category)
        {
            var service = GameHooks.Upgrades;
            if (service == null)
            {
                Next[category] = "waiting for the upgrade service";
                return false;
            }
            // Cached: the owned ids are a list, and a Contains per upgrade every frame held the game at 50 FPS.
            var upgrades = cashUnowned.Get(service, service.AllPrimaryCurrencyUpgrades, service.OwnedUpgrades);
            // Filtered by currency in AutoRules: after a planet switch this service and Cash may belong to
            // different planets, and an event planet's upgrades must never be paid from here.
            var candidates = upgrades.Select(u => new Candidate(u.ID, u.UpgradeCost.Amount.ToDouble(), u.UpgradeCost.ID, 1)).ToList();
            string cashId = GameHooks.Cash.Definition.ID;
            // The game's own "buy all" (when unlocked) buys every affordable cash upgrade in one synchronous call.
            // Only at 100%: it ignores the spend limit. Only when an affordable upgrade is in this planet's cash, so
            // the service and Cash are known to belong to the same planet.
            if (!AutoPlugin.DryRun.Value && service.QuickBuyUnlocked.Value && AutoPlugin.SpendPercent.Value >= 100
                && AutoRules.PickCheapest(cashId, failures.Blocked(Time.realtimeSinceStartup), candidates, Cash, 100) != null)
            {
                int before = service.OwnedUpgrades.Count;
                service.QuickBuyUpgradeService.PurchaseAllAvailableUpgradesOfCurrency(cashId);
                int bought = service.OwnedUpgrades.Count - before;
                if (bought > 0)
                {
                    Record(category, $"buy {bought} upgrades (game's buy all)");
                    return true;
                }
            }
            return Buy(category, candidates, id =>
            {
                UpgradeModel model = upgrades.First(u => u.ID == id);
                var task = service.AttemptUpgradePurchase(model, new List<IPurchaseContext>());
                return Track(category, id, task, () => task.Result.Status == TaskResultStatus.Success);
            });
        }

        /// <summary>
        /// Spec 005 phase 4a: once per run (planet and reset count), the game's "buy safe angel upgrades": the unowned
        /// angel upgrades in list order, up to 1% of the angels on hand. When the game's "buy all" is unlocked (on a
        /// planet that takes the quickbuy manager) it calls the button's own function. Otherwise it buys the same list
        /// one at a time through AttemptUpgradePurchase; each stays within 1% of the angels at that moment, so the game
        /// never asks to confirm an angel spend.
        /// </summary>
        private bool BuySafeAngelUpgrades(Category category)
        {
            var service = GameHooks.Upgrades;
            var prestige = GameServices.Prestige;
            if (service == null || prestige == null || GameHooks.Managers == null)
            {
                Next[category] = "waiting for the game";
                return false;
            }
            string angelId = prestige.GetPrestigeCurrencyString();
            double angels = prestige.GetCurrentPrestigeCurrency().ToDouble();
            string runKey = (GameServices.Balance?.ActivePlanetName ?? "?") + ":" + GameHooks.TimesPrestiged(prestige);
            // Only upgrades paid in this planet's angels: after a planet switch the service may still be the old one.
            var unowned = angelUnowned.Get(service, service.AllPrestigeCurrencyUpgrades, service.OwnedUpgrades)
                .Where(u => u.UpgradeCost.ID == angelId)
                .ToList();

            CheckPending(category);
            var managers = GameHooks.Managers.AvailableExchangeModels
                .Where(m => m.Cost.ID == angelId)
                .OrderBy(m => m.Cost.Amount.ToDouble())
                .ToList();

            var (count, cost) = SafeAngel.Plan(unowned.Select(u => u.UpgradeCost.Amount.ToDouble()).ToList(), angels);
            var (managerCount, managerCost) = SafeAngel.Plan(managers.Select(m => m.Cost.Amount.ToDouble()).ToList(), angels);
            string plan = $"{count} upgrades for {Num.Of(cost)} angels, {managerCount} angel managers for {Num.Of(managerCost)}";
            if (count == 0 && managerCount == 0)
            {
                Next[category] = "nothing within 1% of angels";
                safeDecidedRun = runKey;
                return false;
            }
            Next[category] = plan + " (once per run)";
            if (AutoPlugin.DryRun.Value)
            {
                Record(category, $"press safe angel buy: {plan}");
                return false;
            }
            if (!safeAngelPress.Take(runKey))
                return false;
            safeDecidedRun = runKey;
            if (count > 0 && service.QuickBuyUnlocked.Value)
            {
                int before = service.OwnedUpgrades.Count;
                service.QuickBuyUpgradeService.PurchaseAllAvailableUpgradesOfCurrency(angelId);
                Record(category, $"buy {service.OwnedUpgrades.Count - before} angel upgrades (game's safe buy) for {Num.Of(cost)} angels");
            }
            else if (count > 0)
            {
                // The game's buy-all is locked: the same list, all in this call, the way the game's quick buy does it
                // (Remove + OnPurchaseSuccess). Each item stays within 1% of the angels at that moment. One at a time
                // through the async purchase was far too slow with many items (Eren, 2026-12-19).
                safeAngelQueue.Start(unowned.Take(count).Select(u => u.ID));
                int bought = 0;
                string? id;
                while ((id = safeAngelQueue.Next(false,
                           x => service.OwnedUpgrades.Contains(x) ? null : unowned.FirstOrDefault(u => u.ID == x)?.UpgradeCost.Amount.ToDouble(),
                           prestige.GetCurrentPrestigeCurrency().ToDouble())) != null)
                {
                    if (!GameHooks.BuyWithAngels(service, unowned.First(u => u.ID == id)))
                        break;
                    bought++;
                }
                safeAngelQueue.Start(Array.Empty<string>());
                Record(category, $"buy {bought} angel upgrades (safe, 1%) for {Num.Of(cost)} angels");
                AutoPlugin.Log.LogInfo($"AC.Auto bought {bought} safe angel upgrades");
            }
            if (managerCount > 0)
                BuySafeAngelManagers(category, managers.Take(managerCount).ToList(), prestige);
            Next[category] = "done for this run";
            return false;
        }

        /// <summary>
        /// The angel managers within 1% of the angels, cheapest first (Eren, 2026-12-19). AttemptManagerPurchase asks
        /// to confirm above 1% of the angels at that moment, so each is checked against the live count first.
        /// </summary>
        private void BuySafeAngelManagers(Category category, List<ManagerExchangeModel> plan, BasePrestigeService prestige)
        {
            int bought = 0;
            foreach (var model in plan)
            {
                if (model.Cost.Amount.ToDouble() > prestige.GetCurrentPrestigeCurrency().ToDouble() * SafeAngel.Fraction)
                    break;
                var task = GameHooks.Managers.AttemptManagerPurchase(model, new List<IPurchaseContext>());
                if (!task.IsCompleted)
                {
                    Track(category, model.ID, task, () => task.Result.Status == TaskResultStatus.Success);
                    break;
                }
                if (task.Result.Status != TaskResultStatus.Success)
                    break;
                bought++;
                Record(category, $"buy {Name(model.ID)} for {Num.Of(model.Cost.Amount)} angels");
            }
            if (bought > 0)
            {
                Record(category, $"bought {bought} angel managers (safe, 1%)");
                AutoPlugin.Log.LogInfo($"AC.Auto bought {bought} angel managers (safe, 1%)");
            }
        }

        /// <summary>
        /// Spec 005 phase 4b: once per run, buy the angel upgrades (output for all businesses, angel effectiveness)
        /// that end the run with more angels on hand (AngelSpend.Plan), within MaxAngelSpendPercent of the angels.
        /// </summary>
        private bool SpendAngels(Category category)
        {
            var service = GameHooks.Upgrades;
            var prestige = GameServices.Prestige;
            if (service == null || prestige == null)
            {
                Next[category] = "waiting for the game";
                return false;
            }
            string runKey = (GameServices.Balance?.ActivePlanetName ?? "?") + ":" + GameHooks.TimesPrestiged(prestige);
            if (smartDoneRun == runKey)
            {
                Next[category] = smartDoneStatus;
                return false;
            }
            // After the safe buy has decided for this run, and while none of its purchases is queued or in flight
            // (PR 16 review: a skipped frame could let this one go first).
            if (pending.ContainsKey(Category.AngelUpgrades) || safeAngelQueue.Count > 0
                || (AutoPlugin.BuySafeAngelUpgrades.Value && safeDecidedRun != runKey))
            {
                Next[category] = "waiting for the safe angel buy";
                return false;
            }
            string angelId = prestige.GetPrestigeCurrencyString();
            double angels = prestige.GetCurrentPrestigeCurrency().ToDouble();
            double lifetimeBefore = (prestige.GetCashSoFar() - prestige.GetTotalPrimaryCurrencyEarnedThisPrestige()).ToDouble();
            double bonus = prestige.CurrentPerPrestigePointBonus.ToDouble();
            double rate = GameHooks.AngelRate(prestige);
            if (!AngelInputsUsable(angels, lifetimeBefore, bonus, rate))
            {
                Next[category] = "skipped: numbers out of double range";
                return false;
            }
            var models = angelUnowned.Get(service, service.AllPrestigeCurrencyUpgrades, service.OwnedUpgrades)
                .Where(u => u.UpgradeCost.ID == angelId
                    && u.Definition.RewardData == null && u.Definition.ModifierTarget == "generators")
                .ToList();
            var candidates = models
                .Select(u => u.Definition.ModifierEffect == "output"
                    ? new AngelSpend.Candidate(u.ID, u.UpgradeCost.Amount.ToDouble(), u.Definition.ModifierIntensity, 0)
                    : u.Definition.ModifierEffect == "baseAngelEffectiveness"
                        ? new AngelSpend.Candidate(u.ID, u.UpgradeCost.Amount.ToDouble(), 1, u.Definition.ModifierIntensity)
                        : null)
                .Where(c => c != null && !double.IsInfinity(c.Cost))
                .Select(c => c!)
                .ToList();
            double maxFraction = Math.Max(0, Math.Min(AutoPlugin.MaxAngelSpendPercent.Value, 100)) / 100;
            double earned = prestige.GetTotalPrimaryCurrencyEarnedThisPrestige().ToDouble();
            var run = new AngelSpend.Run(angels, lifetimeBefore, AutoPlugin.ExpectedRunGain.Value, bonus, rate, maxFraction,
                double.IsInfinity(earned) ? 0 : earned);
            var plan = AngelSpend.Plan(candidates, run);
            if (plan.Count == 0)
            {
                Next[category] = "nothing pays this run";
                return false;
            }
            double cost = plan.Sum(s => s.Cost);
            double gain = plan.Sum(s => s.Gain);
            string summary = $"{plan.Count} for {Num.Of(cost)} angels, +{Num.Of(gain)} at run end";
            Next[category] = summary + " (once per run)";
            if (AutoPlugin.DryRun.Value)
            {
                Record(category, "spend angels: " + summary + ": " + string.Join(", ", plan.Select(s => Name(s.Id))));
                return false;
            }
            if (!smartAngelSpend.Take(runKey))
                return false;
            smartDoneRun = runKey;
            int bought = 0;
            foreach (var step in plan)
            {
                var model = models.First(u => u.ID == step.Id);
                if (!GameHooks.BuyWithAngels(service, model))
                    break;
                bought++;
                Record(category, $"buy {Name(step.Id)} for {Num.Of(step.Cost)} angels (+{Num.Of(step.Gain)} at run end)");
            }
            smartDoneStatus = $"done for this run: bought {bought} of {plan.Count}";
            AutoPlugin.Log.LogInfo($"AC.Auto smart angel spend: bought {bought} of {plan.Count} for {Num.Of(cost)} angels");
            Next[category] = smartDoneStatus;
            return false;
        }

        private static bool AngelInputsUsable(double angels, double lifetimeBefore, double bonus, double rate)
            => !double.IsInfinity(angels) && !double.IsNaN(angels) && angels > 0
               && !double.IsInfinity(lifetimeBefore) && !double.IsNaN(lifetimeBefore)
               && !double.IsInfinity(bonus) && !double.IsNaN(bonus) && rate > 0 && !double.IsInfinity(rate);

        private bool BuyBusiness(Category category)
        {
            var plans = new Dictionary<string, (GeneratorModel model, BigDouble cost, BigDouble amount)>();
            foreach (GeneratorModel m in Businesses())
            {
                var plan = GameHooks.MilestoneCost(m);
                if (plan != null)
                    plans[m.Definition.ID] = (m, plan.Value.cost, plan.Value.amount);
            }
            string cashId = GameHooks.Cash.Definition.ID;
            var candidates = plans.Select(p => new Candidate(p.Key, p.Value.cost.ToDouble(), cashId, p.Value.amount.ToDouble())).ToList();
            return Buy(category, candidates, id =>
            {
                var (model, cost, amount) = plans[id];
                BigDouble before = model.InventoryItemModel.Current.Value;
                GameHooks.Buy(model, amount, cost);
                if (model.InventoryItemModel.Current.Value > before)
                    return true;
                failures.Fail(id, Time.realtimeSinceStartup);
                return false;
            }, id => $"{Name(id)} x{plans[id].amount}");
        }

        /// <summary>
        /// Shared spend-guard rule for managers, upgrades and businesses. True when a purchase went through now, so
        /// the caller may try the next one in this frame.
        /// </summary>
        private bool Buy(Category category, List<Candidate> candidates, Func<string, bool> purchase, Func<string, string>? label = null)
        {
            label ??= Name;
            CheckPending(category);
            string cashId = GameHooks.Cash.Definition.ID;
            var skip = failures.Blocked(Time.realtimeSinceStartup);
            Candidate? cheapest = AutoRules.Cheapest(cashId, skip, candidates);
            Next[category] = cheapest == null
                ? "nothing left"
                : $"{label(cheapest.Value.Id)} for {Money(cheapest.Value.Cost)}";
            Candidate? pick = AutoRules.PickCheapest(cashId, skip, candidates, Cash, AutoPlugin.SpendPercent.Value);
            if (pick == null)
                return false;
            // Manager and upgrade purchases are async; wait for this category's last one before the next.
            if (pending.ContainsKey(category))
                return false;
            Record(category, $"buy {label(pick.Value.Id)} for {Money(pick.Value.Cost)}");
            return !AutoPlugin.DryRun.Value && purchase(pick.Value.Id);
        }

        /// <summary>
        /// Starts tracking an async purchase. True when it already finished successfully (the usual case for a cash
        /// cost), so the frame can go on buying; false when it is still running or failed.
        /// </summary>
        private bool Track(Category category, string id, Task task, Func<bool> succeeded)
        {
            pending[category] = new Pending(id, task, succeeded);
            return CheckPending(category) == true;
        }

        /// <summary>
        /// Settles a finished manager or upgrade purchase: a failure puts its id on cooldown. null while none is
        /// pending or it is still running.
        /// </summary>
        private bool? CheckPending(Category category)
        {
            if (!pending.TryGetValue(category, out var p) || !p.Task.IsCompleted)
                return null;
            pending.Remove(category);
            bool ok = !p.Task.IsFaulted && !p.Task.IsCanceled && p.Succeeded();
            if (!ok)
            {
                failures.Fail(p.Id, Time.realtimeSinceStartup);
                AutoPlugin.Log.LogWarning($"Purchase of {p.Id} failed; skipped for 10 s");
            }
            return ok;
        }
    }
}
