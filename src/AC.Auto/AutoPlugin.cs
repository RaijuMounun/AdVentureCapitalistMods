using System;
using AC.Core;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>Spec 003: plays the cash side of a run through the game's own purchase code. Dry run by default.</summary>
    [BepInPlugin(Guid, "AC.Auto", Version)]
    [BepInDependency(CorePlugin.Guid)]
    [BepInProcess("adventure-capitalist.exe")]
    public sealed class AutoPlugin : BaseUnityPlugin
    {
        public const string Guid = "eren.adcap.auto";
        public const string Version = "0.14.0";

        internal static ManualLogSource Log = null!;
        internal static ConfigEntry<bool> Enabled = null!;
        internal static ConfigEntry<bool> DryRun = null!;
        internal static ConfigEntry<bool> RunBusinesses = null!;
        internal static ConfigEntry<bool> BuyManagers = null!;
        internal static ConfigEntry<bool> BuyUpgrades = null!;
        internal static ConfigEntry<bool> BuyBusinesses = null!;
        internal static ConfigEntry<bool> BuySafeAngelUpgrades = null!;
        internal static ConfigEntry<bool> SpendAngelsSmart = null!;
        internal static ConfigEntry<float> ExpectedRunGain = null!;
        internal static ConfigEntry<float> MaxAngelSpendPercent = null!;
        internal static ConfigEntry<bool> AutoReset = null!;
        internal static ConfigEntry<bool> AutoResetOnEvents = null!;
        internal static ConfigEntry<bool> ClaimGoals = null!;
        internal static ConfigEntry<bool> UseItemsForGoals = null!;
        internal static ConfigEntry<bool> PlayLemonade = null!;
        internal static ConfigEntry<bool> LemonadeDryRun = null!;
        internal static ConfigEntry<bool> PlayBlocks = null!;
        internal static ConfigEntry<bool> BlocksDryRun = null!;
        internal static ConfigEntry<bool> ResetDryRun = null!;
        internal static ConfigEntry<float> ResetMinRunSeconds = null!;
        internal static ConfigEntry<float> ResetMinPendingRatio = null!;
        internal static ConfigEntry<float> ResetDropPercent = null!;
        internal static ConfigEntry<float> ResetWindowSeconds = null!;
        internal static ConfigEntry<float> SpendPercent = null!;
        internal static ConfigEntry<bool> RunOnEvents = null!;
        internal static ConfigEntry<bool> ProbeEnabled = null!;
        private ConfigEntry<KeyCode> toggleKey = null!;

        private readonly AutoPlayer player = new AutoPlayer();
        private AutoTab tab = null!;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("Auto", "Enabled", false, "Master switch for AC.Auto (F11).");
            DryRun = Config.Bind("Auto", "DryRun", true, "Decide and show, but buy nothing.");
            RunBusinesses = Config.Bind("Auto", "RunBusinesses", false, "Start businesses that have no manager.");
            BuyManagers = Config.Bind("Auto", "BuyManagers", false, "Buy the cheapest affordable cash manager.");
            BuyUpgrades = Config.Bind("Auto", "BuyUpgrades", false, "Buy the cheapest affordable cash upgrade.");
            BuyBusinesses = Config.Bind("Auto", "BuyBusinesses", false, "Buy toward the cheapest next milestone.");
            BuySafeAngelUpgrades = Config.Bind("Auto", "BuySafeAngelUpgrades", false, "Once per run, press the game's \"buy safe angel upgrades\" (up to 1% of angels).");
            SpendAngelsSmart = Config.Bind("Angels", "SpendAngelsSmart", false, "Once per run, buy the angel upgrades that end the run with more angels (spec 005 phase 4b).");
            ExpectedRunGain = Config.Bind("Angels", "ExpectedRunGain", 1f, "Expected angels from a reset, as a multiple of the angels on hand (1 = the run doubles them).");
            MaxAngelSpendPercent = Config.Bind("Angels", "MaxAngelSpendPercent", 50f, "At most this % of the angels on hand is spent in one run (1-100).");
            AutoReset = Config.Bind("Reset", "AutoReset", false, "Reset for angels when the growth rate R(t) has passed its peak (spec 005 phase 5). Plain claim only, no ads or boosts.");
            ResetDryRun = Config.Bind("Reset", "ResetDryRun", true, "Only log \"would reset now\"; purchases stay live. Turn off to let AC.Auto reset.");
            AutoResetOnEvents = Config.Bind("Reset", "AutoResetOnEvents", false, "Also auto reset on event planets.");
            ResetMinRunSeconds = Config.Bind("Reset", "MinRunSeconds", 10f, "Never reset a run younger than this (real seconds).");
            ResetMinPendingRatio = Config.Bind("Reset", "MinPendingRatio", 0.5f, "Never reset with fewer pending angels than this multiple of the angels on hand.");
            ResetDropPercent = Config.Bind("Reset", "DropPercent", 2f, "R(t) must be this % under its peak ...");
            ResetWindowSeconds = Config.Bind("Reset", "WindowSeconds", 5f, "... and the peak this many real seconds ago.");
            UseItemsForGoals = Config.Bind("Auto", "UseItemsForGoals", false, "For a 'use a time warp / profit juicer' goal, use the least valuable one you own (spec 010).");
            ClaimGoals = Config.Bind("Auto", "ClaimGoals", false, "Claim finished goals (spec 006). Goals with a chest reward are left for you.");
            PlayLemonade = Config.Bind("Minigames", "PlayLemonade", false, "Play a lemonade stand round you started (slices fruit, never bombs) and claim the free tokens (spec 007).");
            PlayBlocks = Config.Bind("Minigames", "PlayBlocks", false, "Play a Business Blocks match you started, only against the game's own bot, never online (spec 008).");
            BlocksDryRun = Config.Bind("Minigames", "BlocksDryRun", true, "Only log the move it would make each turn; turn off to let the bot place pieces and end turns.");
            LemonadeDryRun = Config.Bind("Minigames", "LemonadeDryRun", true, "Only log \"would slice\"; turn off to let the bot slice. The free token claim stays live (the global DryRun stops it).");
            SpendPercent = Config.Bind("Auto", "SpendPercent", 100f, "A purchase may cost at most this % of cash (1-100).");
            RunOnEvents = Config.Bind("Auto", "RunOnEvents", false, "Also play event planets. Off: AC.Auto pauses while an event is open.");
            ProbeEnabled = Config.Bind("Probe", "Enabled", true, "Spec 005 measurement: CSV row a second and upgrade tables in BepInEx/AC.Auto. Read-only.");
            toggleKey = Config.Bind("Keys", "ToggleKey", KeyCode.F11, "Turns AC.Auto on and off.");

            tab = new AutoTab(player);
            ModMenu.Register("Auto", tab.Draw);
            try
            {
                new Harmony(Guid).PatchAll(typeof(AutoPlugin).Assembly);
            }
            catch (Exception e)
            {
                Log.LogError($"Harmony patching failed: {e}");
            }
            Log.LogInfo($"AC.Auto {Version} loaded");
        }

        private void Update()
        {
            try
            {
                player.Lemonade.Tick();
            }
            catch (Exception e)
            {
                // Once, then off: it runs every frame (spec 007 part B).
                PlayLemonade.Value = false;
                Log.LogError($"Lemonade bot failed, turned off: {e}");
            }
            try
            {
                player.Blocks.Tick();
            }
            catch (Exception e)
            {
                // Once, then off, like the lemonade bot (spec 008).
                PlayBlocks.Value = false;
                Log.LogError($"Business Blocks bot failed, turned off: {e}");
            }
            player.Tick();
            player.Probe.Tick();
        }

        private void OnGUI()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == toggleKey.Value)
            {
                Enabled.Value = !Enabled.Value;
                e.Use();
            }
        }
    }
}
