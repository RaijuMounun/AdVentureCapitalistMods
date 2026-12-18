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
        public const string Version = "0.6.0";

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
