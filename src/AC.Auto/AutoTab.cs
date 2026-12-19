using AC.Core;
using AC.Logic;
using BepInEx.Configuration;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>The Auto tab (spec 009): a summary card, then one section per area. Same config keys as before.</summary>
    internal sealed class AutoTab
    {
        private readonly AutoPlayer player;
        private readonly RefreshGate summaryGate = new RefreshGate(0.5);
        private string angelsText = "?";

        public AutoTab(AutoPlayer player)
        {
            this.player = player;
        }

        public void Draw()
        {
            Summary();

            if (MenuStyle.Section("auto.cash", "Cash"))
            {
                Row(AutoPlayer.Category.Run, AutoPlugin.RunBusinesses, "Run businesses without a manager");
                Row(AutoPlayer.Category.Managers, AutoPlugin.BuyManagers, "Buy cash managers");
                Row(AutoPlayer.Category.Upgrades, AutoPlugin.BuyUpgrades, "Buy cash upgrades");
                Row(AutoPlayer.Category.Businesses, AutoPlugin.BuyBusinesses, "Buy businesses (cheapest next milestone)");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Spend at most {AutoPlugin.SpendPercent.Value:0}% of cash per purchase", GUILayout.Width(280));
                AutoPlugin.SpendPercent.Value = Mathf.Round(GUILayout.HorizontalSlider(AutoPlugin.SpendPercent.Value, 1, 100, GUILayout.ExpandWidth(true)));
                GUILayout.EndHorizontal();
            }

            if (MenuStyle.Section("auto.angels", "Angels"))
            {
                Row(AutoPlayer.Category.AngelUpgrades, AutoPlugin.BuySafeAngelUpgrades, "Buy safe angel upgrades and managers (once per run)");
                Row(AutoPlayer.Category.AngelSpend, AutoPlugin.SpendAngelsSmart, "Spend angels when the run ends with more (once per run)");
            }

            if (MenuStyle.Section("auto.reset", "Reset"))
            {
                Row(AutoPlayer.Category.Reset, AutoPlugin.AutoReset, "Auto reset at the R(t) peak (plain claim, no ads)");
                AutoPlugin.AutoResetOnEvents.Value = MenuStyle.Toggle(AutoPlugin.AutoResetOnEvents.Value, "Also on events");
            }

            if (MenuStyle.Section("auto.goals", "Goals and events"))
            {
                Row(AutoPlayer.Category.Goals, AutoPlugin.ClaimGoals, "Claim finished goals and event tasks (never chests)");
                Row(AutoPlayer.Category.ItemGoals, AutoPlugin.UseItemsForGoals, "Use an owned time warp / juicer for item goals (least valuable)");
                AutoPlugin.RunOnEvents.Value = MenuStyle.Toggle(AutoPlugin.RunOnEvents.Value, "Run on events");
            }

            if (MenuStyle.Section("auto.minigames", "Mini games"))
            {
                string lemonade = player.Lemonade.Status;
                AutoPlugin.PlayLemonade.Value = MenuStyle.Toggle(AutoPlugin.PlayLemonade.Value,
                    "Play the lemonade stand (never bombs) and claim free tokens", lemonade, StatusTone.Of(true, false, lemonade));
                string blocks = player.Blocks.Status;
                AutoPlugin.PlayBlocks.Value = MenuStyle.Toggle(AutoPlugin.PlayBlocks.Value,
                    "Play Business Blocks (only against the game's bot)", blocks, StatusTone.Of(true, false, blocks));
                AutoPlugin.BlocksDryRun.Value = MenuStyle.Toggle(AutoPlugin.BlocksDryRun.Value, "Business Blocks dry run (log the move only)");
            }

            if (MenuStyle.Section("auto.advanced", "Advanced", openByDefault: false))
            {
                AutoPlugin.ResetDryRun.Value = MenuStyle.Toggle(AutoPlugin.ResetDryRun.Value, "Reset dry run (log \"would reset\" only)");
                AutoPlugin.LemonadeDryRun.Value = MenuStyle.Toggle(AutoPlugin.LemonadeDryRun.Value, "Lemonade dry run (log \"would slice\" only)");
                string probe = player.Probe.Status;
                AutoPlugin.ProbeEnabled.Value = MenuStyle.Toggle(AutoPlugin.ProbeEnabled.Value, "Probe (spec 005 measurement, writes a CSV)",
                    probe, StatusTone.Of(true, false, probe));
                if (!double.IsNaN(player.Probe.LastGrowthRate))
                    MenuStyle.Hint($"Reset growth rate R(t): {player.Probe.LastGrowthRate * 3600:0.###} ln/h");
            }

            if (MenuStyle.Section("auto.log", "Last actions"))
            {
                if (player.Log.Entries.Count == 0)
                    MenuStyle.Hint("Nothing yet.");
                foreach (string entry in player.Log.Entries)
                    MenuStyle.Hint(entry);
            }
        }

        private void Summary()
        {
            MenuStyle.BeginCard();
            GUILayout.BeginHorizontal();
            AutoPlugin.Enabled.Value = GUILayout.Toggle(AutoPlugin.Enabled.Value, " AC.Auto on (F11)", GUILayout.Width(170));
            AutoPlugin.DryRun.Value = GUILayout.Toggle(AutoPlugin.DryRun.Value, " Dry run (decide and show, buy nothing)");
            GUILayout.EndHorizontal();

            Tone state = !AutoPlugin.Enabled.Value ? Tone.Off : AutoPlugin.DryRun.Value ? Tone.Waiting : Tone.Active;
            MenuStyle.Line("Status", player.Status, state);
            MenuStyle.Line("Last action", player.Log.Entries.Count > 0 ? player.Log.Entries[0] : "none yet");
            player.Next.TryGetValue(AutoPlayer.Category.Reset, out string? reset);
            MenuStyle.Line("Next reset", AutoPlugin.AutoReset.Value ? reset ?? "?" : "auto reset is off",
                StatusTone.Of(AutoPlugin.AutoReset.Value, player.IsBroken(AutoPlayer.Category.Reset), reset));
            if (summaryGate.ShouldRun(Time.realtimeSinceStartup))
                angelsText = AngelsText();
            MenuStyle.Line("Angels", angelsText);
            MenuStyle.EndCard();
        }

        private static string AngelsText()
        {
            var prestige = GameServices.Prestige;
            if (prestige == null)
                return "?";
            var angels = prestige.GetCurrentPrestigeCurrency();
            var pending = GameHooks.PendingAngels(prestige);
            double a = angels.ToDouble();
            string percent = a > 0 ? $" (+{pending.ToDouble() / a * 100:0.#}%)" : "";
            return $"{Num.Of(angels)} on hand, {Num.Of(pending)} pending{percent}";
        }

        private void Row(AutoPlayer.Category category, ConfigEntry<bool> entry, string text)
        {
            player.Next.TryGetValue(category, out string? next);
            bool broken = player.IsBroken(category);
            entry.Value = MenuStyle.Toggle(entry.Value, text, next, StatusTone.Of(entry.Value, broken, next));
        }
    }
}
