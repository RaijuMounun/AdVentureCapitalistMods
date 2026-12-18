using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AC.Core;
using AC.Logic;
using HyperDrive.BigMath;
using HyperDrive.Common.Tasks;
using HyperDrive.StorePurchasing;
using IdleEngine.Upgrades;
using Scaffold.Generators;
using Scaffold.Managers;
using Scaffold.Utilities;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>
    /// Runs the spec 003 rules every 0.25 s of real time: at most one purchase per category per tick (Run starts
    /// every idle business). A category that throws on 20 ticks in a row (5 s) is turned off until restart, so a
    /// broken hook after a game update cannot loop, while a one-tick glitch during a planet switch is ignored. A
    /// purchase that fails is skipped for 10 s so it cannot block the rest.
    /// </summary>
    internal sealed class AutoPlayer
    {
        internal enum Category { Run, Managers, Upgrades, Businesses }

        private readonly RefreshGate gate = new RefreshGate(0.25);
        private readonly HashSet<Category> broken = new HashSet<Category>();
        private readonly Dictionary<Category, ErrorStreak> streaks = new Dictionary<Category, ErrorStreak>();
        private readonly FailureCooldown failures = new FailureCooldown(10);
        private string? pendingId;
        private Func<bool>? pendingSucceeded;
        private readonly Dictionary<Category, string> lastLogged = new Dictionary<Category, string>();
        private Task? pendingPurchase;

        internal readonly ActionLog Log = new ActionLog(20);
        internal readonly Probe Probe;

        internal AutoPlayer()
        {
            Probe = new Probe(Log);
        }
        internal readonly Dictionary<Category, string> Next = new Dictionary<Category, string>();
        internal string Status = "off";

        public void Tick()
        {
            if (!gate.ShouldRun(Time.realtimeSinceStartup))
                return;
            if (!AutoPlugin.Enabled.Value)
            {
                Status = "off (F11)";
                return;
            }
            if (!GameHooks.Ready || !GameServices.IsReady)
            {
                Status = "waiting for the game";
                return;
            }
            bool isEvent = GameServices.Balance?.IsActiveBalanceAnEvent() ?? false;
            if (!AutoRules.AllowedHere(isEvent, AutoPlugin.RunOnEvents.Value))
            {
                Status = "paused: event planet (turn on Run on events)";
                Next.Clear();
                return;
            }
            Status = AutoPlugin.DryRun.Value ? "dry run: buys nothing" : "on";

            Step(Category.Run, AutoPlugin.RunBusinesses.Value, RunBusinesses);
            Step(Category.Managers, AutoPlugin.BuyManagers.Value, BuyManager);
            Step(Category.Upgrades, AutoPlugin.BuyUpgrades.Value, BuyUpgrade);
            Step(Category.Businesses, AutoPlugin.BuyBusinesses.Value, BuyBusiness);
        }

        internal bool IsBroken(Category c) => broken.Contains(c);

        private void Step(Category category, bool enabled, Action<Category> action)
        {
            if (!enabled || broken.Contains(category))
            {
                Next.Remove(category);
                return;
            }
            if (!streaks.TryGetValue(category, out var streak))
                streaks[category] = streak = new ErrorStreak(20);
            try
            {
                action(category);
                streak.Record(true);
            }
            catch (Exception e)
            {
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

        private static string Money(BigDouble value) => "$" + NumberFormat.Convert(value);

        private void Record(Category category, string what)
        {
            string line = (AutoPlugin.DryRun.Value ? "would " : "") + what;
            // In dry run the same decision repeats every tick; log it once until it changes.
            if (AutoPlugin.DryRun.Value && lastLogged.TryGetValue(category, out var last) && last == line)
                return;
            lastLogged[category] = line;
            Log.Add($"{DateTime.Now:HH:mm:ss} {line}");
        }

        private void RunBusinesses(Category category)
        {
            var idle = Businesses().Where(m => m.IsOwned && !m.IsAutomated() && !m.IsRunning).ToList();
            Next[category] = idle.Count > 0 ? "start " + string.Join(", ", idle.Select(m => Name(m.Definition.ID))) : "nothing idle";
            foreach (GeneratorModel m in idle)
            {
                Record(category, "start " + Name(m.Definition.ID));
                if (!AutoPlugin.DryRun.Value)
                    GameHooks.Run(m);
            }
        }

        private void BuyManager(Category category)
        {
            var managers = GameHooks.Managers.AvailableExchangeModels.ToList();
            var candidates = managers.Select(m => new Candidate(m.ID, m.Cost.Amount.ToDouble(), m.Cost.ID, 1)).ToList();
            Buy(category, candidates, id =>
            {
                ManagerExchangeModel model = managers.First(m => m.ID == id);
                var task = GameHooks.Managers.AttemptManagerPurchase(model, new List<IPurchaseContext>());
                Track(id, task, () => task.Result.Status == TaskResultStatus.Success);
            });
        }

        private void BuyUpgrade(Category category)
        {
            var service = GameHooks.Upgrades;
            if (service == null)
            {
                Next[category] = "waiting for the upgrade service";
                return;
            }
            var upgrades = service.AllPrimaryCurrencyUpgrades.Where(u => !service.OwnedUpgrades.Contains(u.ID)).ToList();
            // Filtered by currency in AutoRules: after a planet switch this service and Cash may belong to
            // different planets, and an event planet's upgrades must never be paid from here.
            var candidates = upgrades.Select(u => new Candidate(u.ID, u.UpgradeCost.Amount.ToDouble(), u.UpgradeCost.ID, 1)).ToList();
            Buy(category, candidates, id =>
            {
                UpgradeModel model = upgrades.First(u => u.ID == id);
                var task = service.AttemptUpgradePurchase(model, new List<IPurchaseContext>());
                Track(id, task, () => task.Result.Status == TaskResultStatus.Success);
            });
        }

        private void BuyBusiness(Category category)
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
            Buy(category, candidates, id =>
            {
                var (model, cost, amount) = plans[id];
                BigDouble before = model.InventoryItemModel.Current.Value;
                GameHooks.Buy(model, amount, cost);
                if (!(model.InventoryItemModel.Current.Value > before))
                    failures.Fail(id, Time.realtimeSinceStartup);
            }, id => $"{Name(id)} x{plans[id].amount}");
        }

        /// <summary>Shared spend-guard rule for managers, upgrades and businesses.</summary>
        private void Buy(Category category, List<Candidate> candidates, Action<string> purchase, Func<string, string>? label = null)
        {
            label ??= Name;
            CheckPending();
            string cashId = GameHooks.Cash.Definition.ID;
            var skip = failures.Blocked(Time.realtimeSinceStartup);
            Candidate? cheapest = AutoRules.Cheapest(cashId, skip, candidates);
            Next[category] = cheapest == null
                ? "nothing left"
                : $"{label(cheapest.Value.Id)} for {Money(cheapest.Value.Cost)}";
            Candidate? pick = AutoRules.PickCheapest(cashId, skip, candidates, Cash, AutoPlugin.SpendPercent.Value);
            if (pick == null)
                return;
            // Manager and upgrade purchases are async; wait for the last one before the next.
            if (pendingPurchase != null && !pendingPurchase.IsCompleted)
                return;
            Record(category, $"buy {label(pick.Value.Id)} for {Money(pick.Value.Cost)}");
            if (!AutoPlugin.DryRun.Value)
                purchase(pick.Value.Id);
        }
    
        private void Track(string id, Task task, Func<bool> succeeded)
        {
            pendingPurchase = task;
            pendingId = id;
            pendingSucceeded = succeeded;
        }

        /// <summary>A finished manager or upgrade purchase that did not succeed puts its id on cooldown.</summary>
        private void CheckPending()
        {
            if (pendingPurchase == null || !pendingPurchase.IsCompleted || pendingId == null)
                return;
            bool ok = !pendingPurchase.IsFaulted && !pendingPurchase.IsCanceled && pendingSucceeded!();
            if (!ok)
            {
                failures.Fail(pendingId, Time.realtimeSinceStartup);
                AutoPlugin.Log.LogWarning($"Purchase of {pendingId} failed; skipped for 10 s");
            }
            pendingPurchase = null;
            pendingId = null;
        }
    }
}
