using UnityEngine;

namespace AC.Auto
{
    internal sealed class AutoTab
    {
        private readonly AutoPlayer player;

        public AutoTab(AutoPlayer player)
        {
            this.player = player;
        }

        public void Draw()
        {
            AutoPlugin.Enabled.Value = GUILayout.Toggle(AutoPlugin.Enabled.Value, " AC.Auto on (F11)");
            AutoPlugin.DryRun.Value = GUILayout.Toggle(AutoPlugin.DryRun.Value, " Dry run (decide and show, buy nothing)");
            AutoPlugin.RunOnEvents.Value = GUILayout.Toggle(AutoPlugin.RunOnEvents.Value, " Run on events");
            GUILayout.Label("Status: " + player.Status);
            AutoPlugin.ProbeEnabled.Value = GUILayout.Toggle(AutoPlugin.ProbeEnabled.Value, " Probe (spec 005 measurement): " + player.Probe.Status);
            if (!double.IsNaN(player.Probe.LastGrowthRate))
                GUILayout.Label($"Reset growth rate R(t): {player.Probe.LastGrowthRate * 3600:0.###} ln/h");
            GUILayout.Space(4);

            Row(AutoPlayer.Category.Run, AutoPlugin.RunBusinesses, "Run businesses without a manager");
            Row(AutoPlayer.Category.Managers, AutoPlugin.BuyManagers, "Buy cash managers");
            Row(AutoPlayer.Category.Upgrades, AutoPlugin.BuyUpgrades, "Buy cash upgrades");
            Row(AutoPlayer.Category.AngelUpgrades, AutoPlugin.BuySafeAngelUpgrades, "Buy safe angel upgrades once per run (game's button)");
            Row(AutoPlayer.Category.AngelSpend, AutoPlugin.SpendAngelsSmart, "Spend angels when the run ends with more (once per run)");
            Row(AutoPlayer.Category.Reset, AutoPlugin.AutoReset, "Auto reset at the R(t) peak (plain claim)");
            AutoPlugin.ResetDryRun.Value = GUILayout.Toggle(AutoPlugin.ResetDryRun.Value, "    Reset dry run (log \"would reset\" only)");
            AutoPlugin.AutoResetOnEvents.Value = GUILayout.Toggle(AutoPlugin.AutoResetOnEvents.Value, "    Auto reset on events too");
            Row(AutoPlayer.Category.Goals, AutoPlugin.ClaimGoals, "Claim finished goals (not chests)");
            GUILayout.BeginHorizontal();
            AutoPlugin.PlayLemonade.Value = GUILayout.Toggle(AutoPlugin.PlayLemonade.Value, " Play the lemonade stand (never bombs) + free tokens", GUILayout.Width(300));
            GUILayout.Label("next: " + player.Lemonade.Status);
            GUILayout.EndHorizontal();
            AutoPlugin.LemonadeDryRun.Value = GUILayout.Toggle(AutoPlugin.LemonadeDryRun.Value, "    Lemonade dry run (log \"would slice\" only)");
            Row(AutoPlayer.Category.Businesses, AutoPlugin.BuyBusinesses, "Buy businesses (cheapest next milestone)");

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Spend at most {AutoPlugin.SpendPercent.Value:0}% of cash per purchase", GUILayout.Width(280));
            AutoPlugin.SpendPercent.Value = Mathf.Round(GUILayout.HorizontalSlider(AutoPlugin.SpendPercent.Value, 1, 100, GUILayout.Width(160)));
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            GUILayout.Label("Last actions:");
            foreach (string entry in player.Log.Entries)
                GUILayout.Label(entry);
        }

        private void Row(AutoPlayer.Category category, BepInEx.Configuration.ConfigEntry<bool> entry, string text)
        {
            GUILayout.BeginHorizontal();
            entry.Value = GUILayout.Toggle(entry.Value, " " + text, GUILayout.Width(300));
            if (player.Next.TryGetValue(category, out var next))
            {
                var old = GUI.color;
                if (player.IsBroken(category))
                    GUI.color = Color.red;
                GUILayout.Label("next: " + next);
                GUI.color = old;
            }
            GUILayout.EndHorizontal();
        }
    }
}
