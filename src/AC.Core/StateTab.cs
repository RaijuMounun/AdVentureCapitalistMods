using System;
using System.Collections.Generic;
using AC.Logic;
using HarmonyLib;
using Scaffold.Prestige;
using UniRx;
using HyperDrive.BigMath;
using Scaffold.Generators;
using Scaffold.Utilities;
using UnityEngine;

namespace AC.Core
{
    /// <summary>Read-only view of the current planet, refreshed at most 4 times a second.</summary>
    internal sealed class StateTab
    {
        private sealed class Row
        {
            public string Id = "";
            public string Owned = "";
            public bool Manager;
            public float Progress;
            public string NextIn = "";
            public double Income;
            public string IncomeText = "-";
            public string Share = "-";
        }

        private readonly RefreshGate gate = new RefreshGate(0.25);
        private readonly List<Row> rows = new List<Row>();
        private string planet = "";
        private string cash = "";
        private string cashPerSecond = "";
        private string angels = "";
        private string angelsOnReset = "";
        private string? error;

        /// <summary>Called every frame from the plugin's Update.</summary>
        public void Tick()
        {
            if (!gate.ShouldRun(Time.realtimeSinceStartup))
                return;
            try
            {
                Refresh();
                error = null;
            }
            catch (Exception e)
            {
                string message = $"{e.GetType().Name} at step '{step}': {e.Message}";
                if (error != message)
                    CorePlugin.Log.LogError($"State refresh failed at step '{step}': {e}");
                error = message;
            }
        }

        private string step = "";

        private void Refresh()
        {
            rows.Clear();
            step = "ready check";
            if (!GameServices.IsReady)
                return;

            var generators = GameServices.Generators!;
            var inventory = GameServices.Inventory!;
            List<GeneratorModel> models = generators.GetGeneratorModelList();

            step = "planet";
            planet = GameServices.Balance?.ActivePlanetName ?? "?";

            step = "cash";
            string? cashId = GameServices.Balance?.ActivePlanetName is string p && p.Length > 0 ? GameIds.PrimaryCurrency(p) : null;
            BigDouble cashValue = Amount(inventory, cashId);
            step = "cash per second";
            BigDouble perSecond = generators.GetCashPerSecond();
            cash = cashId == null ? "?" : Format(cashValue);
            cashPerSecond = Format(perSecond);

            step = "angels";
            var prestige = GameServices.Prestige;
            if (prestige != null)
            {
                angels = Format(Amount(inventory, prestige.GetPrestigeCurrencyString()));
                // Not GetPrestigePendingEarnings(): it wraps the property in a new subscription on every call.
                var pending = PendingPrestige(prestige);
                angelsOnReset = pending != null ? Format(pending.Value) : "?";
            }
            else
            {
                angels = "?";
                angelsOnReset = "?";
            }

            step = "businesses";
            double cashD = cashValue.ToDouble();
            double perSecondD = perSecond.ToDouble();
            foreach (GeneratorModel m in models)
            {
                if (m.Definition == null || m.Definition.IsHidden || m.InventoryItemModel == null)
                    continue;
                BigDouble ownedValue = m.InventoryItemModel.Current.Value;
                double cost = Costs.NextUnitCost(m.Definition.InitialCost, m.Definition.ExpenseRate, ownedValue.ToDouble());
                rows.Add(new Row
                {
                    Id = GameIds.ShortName(m.Definition.ID),
                    Owned = Format(ownedValue),
                    Manager = m.IsAutomated(),
                    Progress = m.Timer != null ? m.Timer.RatioComplete.Value : 0f,
                    NextIn = TimeFormat.Short(Affordability.SecondsToAfford(cost, cashD, perSecondD)),
                });
                if (ModMenu.IsOpen && m.IsAutomated())
                {
                    // Unknown (the game changed) stays "-", not a misleading "0/s" (PR 27 review).
                    if (Income(generators, m) is BigDouble income)
                    {
                        rows[rows.Count - 1].Income = income.ToDouble();
                        rows[rows.Count - 1].IncomeText = Format(income) + "/s";
                    }
                }
            }

            step = "income share";
            double total = 0;
            foreach (Row r in rows)
                total += r.Income;
            foreach (Row r in rows)
                if (r.IncomeText != "-")
                    r.Share = SciFormat.Share(r.Income, total);
        }

        // The game's own per-business figure, the one GetCashPerSecond sums (spec 009, Eren: show what each one earns).
        private static readonly System.Reflection.MethodInfo? Predict =
            AccessTools.Method(typeof(GeneratorService), "PredictGeneratorProduction", new[] { typeof(GeneratorModel), typeof(double) });

        private static BigDouble? Income(GeneratorService generators, GeneratorModel m)
        {
            if (Predict == null || !(m.CurrentDuration > 0))
                return null;
            object? result = Predict.Invoke(generators, new object[] { m, 1.0 });
            if (result == null)
                return null;
            BigDouble perCycle = Traverse.Create(result).Property("AppliedRewardTotal").GetValue<BigDouble>();
            return perCycle / m.CurrentDuration;
        }

        private static readonly AccessTools.FieldRef<BasePrestigeService, ReactiveProperty<BigDouble>> PendingPrestige =
            AccessTools.FieldRefAccess<BasePrestigeService, ReactiveProperty<BigDouble>>("pendingPrestigeCurrency");

        private static BigDouble Amount(Scaffold.Inventory.InventoryService inventory, string? id)
        {
            if (string.IsNullOrEmpty(id))
                return 0;
            var model = inventory.GetModelByDefinitionID(id);
            return model != null ? model.Current.Value : (BigDouble)0;
        }

        private static string Format(BigDouble value) => Num.Of(value);

        public void Draw()
        {
            if (error != null)
            {
                var old = GUI.color;
                GUI.color = Color.red;
                GUILayout.Label("Read error: " + error);
                GUI.color = old;
            }
            if (!GameServices.IsReady)
            {
                GUILayout.Label("Waiting for save...");
                return;
            }

            MenuStyle.BeginCard();
            MenuStyle.Line("Planet", planet);
            MenuStyle.Line("Cash", $"{cash}   ({cashPerSecond}/s from managed businesses)");
            MenuStyle.Line("Angels", $"{angels}   (+{angelsOnReset} on reset)");
            MenuStyle.EndCard();
            CorePlugin.ScientificInGame.Value = MenuStyle.Toggle(CorePlugin.ScientificInGame.Value,
                "Scientific numbers in the game (3.60e113 instead of names)");
            if (GameNumbers.Failed)
                MenuStyle.Status("off after an error until the next launch (see the log)", AC.Logic.Tone.Error);

            if (!MenuStyle.Section("state.businesses", "Businesses"))
                return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Business", GUILayout.Width(110));
            GUILayout.Label("Owned", GUILayout.Width(80));
            GUILayout.Label("Mgr", GUILayout.Width(36));
            GUILayout.Label("Income", GUILayout.Width(110));
            GUILayout.Label("Share", GUILayout.Width(50));
            GUILayout.Label("Cycle", GUILayout.Width(50));
            GUILayout.Label("Next unit in*");
            GUILayout.EndHorizontal();

            foreach (Row r in rows)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(r.Id, GUILayout.Width(110));
                GUILayout.Label(r.Owned, GUILayout.Width(80));
                GUILayout.Label(r.Manager ? "yes" : "-", GUILayout.Width(36));
                GUILayout.Label(r.IncomeText, GUILayout.Width(110));
                GUILayout.Label(r.Share, GUILayout.Width(50));
                GUILayout.Label($"{r.Progress * 100f:0}%", GUILayout.Width(50));
                GUILayout.Label(r.NextIn);
                GUILayout.EndHorizontal();
            }
            MenuStyle.Hint("Income: the game's own rate per managed business, before AC.Speed. * base cost at the managed income rate; ignores discounts.");
        }
    }
}
