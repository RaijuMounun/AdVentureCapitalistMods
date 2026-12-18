using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AC.Core;
using AC.Logic;
using HyperDrive.BigMath;
using HyperDrive.StorePurchasing;
using IdleEngine.Upgrades;
using Scaffold.Generators;
using Scaffold.Managers;
using Scaffold.Utilities;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>
    /// Runs the spec 003 rules every 0.25 s of real time: at most one action per category per tick. A category that
    /// throws is turned off until restart, so a broken hook after a game update cannot loop.
    /// </summary>
    internal sealed class AutoPlayer
    {
        internal enum Category { Run, Managers, Upgrades, Businesses }

        private readonly RefreshGate gate = new RefreshGate(0.25);
        private readonly HashSet<Category> broken = new HashSet<Category>();
        private readonly Dictionary<Category, string> lastLogged = new Dictionary<Category, string>();
        private Task? pendingPurchase;

        internal readonly ActionLog Log = new ActionLog(20);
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
            try
            {
                action(category);
            }
            catch (Exception e)
            {
                broken.Add(category);
                Next[category] = "error, off until restart: " + e.Message;
                AutoPlugin.Log.LogError($"AC.Auto {category} failed, turned off until restart: {e}");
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
            GeneratorModel? idle = Businesses().FirstOrDefault(m => m.IsOwned && !m.IsAutomated() && !m.IsRunning);
            Next[category] = idle != null ? "start " + Name(idle.Definition.ID) : "nothing idle";
            if (idle == null)
                return;
            Record(category, "start " + Name(idle.Definition.ID));
            if (!AutoPlugin.DryRun.Value)
                GameHooks.Run(idle);
        }

        private void BuyManager(Category category)
        {
            string cashId = GameHooks.Cash.Definition.ID;
            var managers = GameHooks.Managers.AvailableExchangeModels.Where(m => m.Cost.ID == cashId).ToList();
            var candidates = managers.Select(m => new Candidate(m.ID, m.Cost.Amount.ToDouble())).ToList();
            Buy(category, candidates, id =>
            {
                ManagerExchangeModel model = managers.First(m => m.ID == id);
                pendingPurchase = GameHooks.Managers.AttemptManagerPurchase(model, new List<IPurchaseContext>());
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
            var candidates = upgrades.Select(u => new Candidate(u.ID, u.UpgradeCost.Amount.ToDouble())).ToList();
            Buy(category, candidates, id =>
            {
                UpgradeModel model = upgrades.First(u => u.ID == id);
                pendingPurchase = service.AttemptUpgradePurchase(model, new List<IPurchaseContext>());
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
            var candidates = plans.Select(p => new Candidate(p.Key, p.Value.cost.ToDouble())).ToList();
            Buy(category, candidates, id =>
            {
                var (model, cost, amount) = plans[id];
                GameHooks.Buy(model, amount, cost);
            }, id => $"{Name(id)} x{plans[id].amount}");
        }

        /// <summary>Shared spend-guard rule for managers, upgrades and businesses.</summary>
        private void Buy(Category category, List<Candidate> candidates, Action<string> purchase, Func<string, string>? label = null)
        {
            label ??= Name;
            Candidate? cheapest = AutoRules.Cheapest(candidates);
            Next[category] = cheapest == null
                ? "nothing left"
                : $"{label(cheapest.Value.Id)} for {Money(cheapest.Value.Cost)}";
            Candidate? pick = AutoRules.PickCheapest(candidates, Cash, AutoPlugin.SpendPercent.Value);
            if (pick == null)
                return;
            // Manager and upgrade purchases are async; wait for the last one before the next.
            if (pendingPurchase != null && !pendingPurchase.IsCompleted)
                return;
            Record(category, $"buy {label(pick.Value.Id)} for {Money(pick.Value.Cost)}");
            if (!AutoPlugin.DryRun.Value)
                purchase(pick.Value.Id);
        }
    }
}
