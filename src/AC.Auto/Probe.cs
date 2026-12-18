using System;
using System.IO;
using System.Linq;
using AC.Core;
using AC.Logic;
using BepInEx;
using HarmonyLib;
using HyperDrive.BigMath;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Scaffold.Prestige;
using IdleEngine.Upgrades;
using Scaffold.Upgrades;
using UniRx;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>
    /// Spec 005 phase 1: read-only measurement. Writes one CSV row a second (BepInEx/AC.Auto/probe-*.csv) and, once
    /// per planet load, the upgrade and business tables (tables-*.json). Never changes game state.
    /// </summary>
    internal sealed class Probe
    {
        private static readonly AccessTools.FieldRef<BasePrestigeService, ReactiveProperty<BigDouble>> Pending =
            AccessTools.FieldRefAccess<BasePrestigeService, ReactiveProperty<BigDouble>>("pendingPrestigeCurrency");
        private static readonly AccessTools.FieldRef<BasePrestigeService, ReactiveProperty<int>> TimesPrestiged =
            AccessTools.FieldRefAccess<BasePrestigeService, ReactiveProperty<int>>("timesPrestiged");

        private readonly RefreshGate gate = new RefreshGate(1.0);
        private readonly RunClock clock = new RunClock();
        private readonly ActionLog actions;
        private readonly string dir = Path.Combine(Paths.BepInExRootPath, "AC.Auto");
        private string? csvPath;
        private UpgradeService? dumpedFor;
        private readonly RateTracker earnRate = new RateTracker();
        private bool failedOnce;

        internal Probe(ActionLog actions)
        {
            this.actions = actions;
        }

        internal string Status { get; private set; } = "waiting for the game";
        internal double LastGrowthRate { get; private set; } = double.NaN;

        internal void Tick()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (!AutoPlugin.ProbeEnabled.Value || !gate.ShouldRun(now))
                return;
            var prestige = GameServices.Prestige;
            if (prestige == null || !GameHooks.Ready)
                return;
            try
            {
                Directory.CreateDirectory(dir);
                DumpTablesOnce();
                WriteRow(prestige, now);
            }
            catch (Exception e)
            {
                Status = "error: " + e.Message;
                if (!failedOnce)
                    AutoPlugin.Log.LogError("Probe failed (logged once): " + e);
                failedOnce = true;
            }
        }

        private void WriteRow(BasePrestigeService prestige, double now)
        {
            string planet = Planet();
            int resets = TimesPrestiged(prestige).Value;
            if (clock.Update(planet, resets, now))
                AutoPlugin.Log.LogInfo($"Probe: reset seen on {planet}, run clock started");
            double earned = prestige.GetTotalPrimaryCurrencyEarnedThisPrestige().ToDouble();
            double rate = earnRate.Sample(planet + ":" + resets, earned, now);

            double angels = prestige.GetCurrentPrestigeCurrency().ToDouble();
            double pending = Pending(prestige).Value.ToDouble();
            double bonus = prestige.CurrentPerPrestigePointBonus.ToDouble();
            double runSeconds = clock.RunSeconds(planet, now) ?? double.NaN;
            LastGrowthRate = AngelMath.ResetGrowthRate(angels, pending, bonus, runSeconds);

            var generators = GameHooks.Generators.GetGeneratorModelList().Where(m => m.InventoryItemModel != null);
            double[] values =
            {
                now, runSeconds, GameHooks.Cash.Current.Value.ToDouble(), earned, rate,
                prestige.GetCashSoFar().ToDouble(), angels, pending, bonus, AngelMath.Multiplier(angels, bonus),
                LastGrowthRate, resets,
                generators.Sum(m => m.InventoryItemModel.Current.Value.ToDouble()),
                GameHooks.Upgrades?.OwnedUpgrades.Count ?? double.NaN,
                generators.Count(m => m.IsAutomated()), // businesses with a manager (ManagerModel.IsUnlocked is the upgrade level)
                actions.Total,
            };

            if (csvPath == null)
            {
                csvPath = Path.Combine(dir, $"probe-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
                File.WriteAllText(csvPath, ProbeRow.Header + Environment.NewLine);
                AutoPlugin.Log.LogInfo("Probe writing " + csvPath);
            }
            File.AppendAllText(csvPath, ProbeRow.Format(values, planet) + Environment.NewLine);
            Status = $"writing {Path.GetFileName(csvPath)}";
        }

        private void DumpTablesOnce()
        {
            var upgrades = GameHooks.Upgrades;
            if (upgrades == null || ReferenceEquals(upgrades, dumpedFor))
                return;
            var root = new JObject
            {
                ["planet"] = Planet(),
                ["gameVersion"] = Application.version,
                ["dumpedAtUtc"] = DateTime.UtcNow.ToString("o"),
                ["angelUpgrades"] = Upgrades(upgrades, upgrades.AllPrestigeCurrencyUpgrades),
                ["cashUpgrades"] = Upgrades(upgrades, upgrades.AllPrimaryCurrencyUpgrades),
                ["businesses"] = Businesses(),
            };
            string path = Path.Combine(dir, $"tables-{Planet()}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(path, root.ToString(Formatting.Indented));
            dumpedFor = upgrades; // only after a successful write, so a failed dump is retried (PR 13 review)
            AutoPlugin.Log.LogInfo("Probe wrote " + path);
        }

        private static JArray Upgrades(UpgradeService service, System.Collections.Generic.IEnumerable<UpgradeModel> list) =>
            new JArray(list.Select(u => new JObject
            {
                ["id"] = u.ID,
                ["costCurrency"] = u.UpgradeCost?.ID,
                ["cost"] = u.UpgradeCost?.Amount.ToString(),
                ["target"] = u.Definition.ModifierTarget,
                ["effect"] = u.Definition.ModifierEffect,
                ["intensity"] = u.Definition.ModifierIntensity,
                ["owned"] = service.OwnedUpgrades.Contains(u.ID),
            }));

        private static JArray Businesses()
        {
            var list = new JArray();
            foreach (var m in GameHooks.Generators.GetGeneratorModelList().Where(m => m.Definition != null))
            {
                JToken definition;
                try
                {
                    definition = JToken.FromObject(m.Definition, JsonSerializer.Create(new JsonSerializerSettings
                    {
                        ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                        MaxDepth = 6,
                    }));
                }
                catch (Exception e)
                {
                    definition = "not serializable: " + e.Message;
                }
                list.Add(new JObject
                {
                    ["id"] = m.Definition.ID,
                    ["owned"] = m.InventoryItemModel?.Current.Value.ToString(),
                    ["completionTime"] = m.CompletionTime,
                    ["definition"] = definition,
                });
            }
            return list;
        }

        private static string Planet() => GameServices.Balance?.ActivePlanetName is string p && p.Length > 0 ? p : "unknown";
    }
}
