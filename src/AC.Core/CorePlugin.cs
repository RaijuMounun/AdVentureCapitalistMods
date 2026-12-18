using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AC.Core
{
    [BepInPlugin(Guid, "AC.Core", Version)]
    [BepInProcess("adventure-capitalist.exe")]
    public sealed class CorePlugin : BaseUnityPlugin
    {
        public const string Guid = "eren.adcap.core";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log = null!;

        private ConfigEntry<KeyCode> menuKey = null!;
        private ConfigEntry<KeyCode> dumpKey = null!;
        private ConfigEntry<float> windowX = null!;
        private ConfigEntry<float> windowY = null!;
        private ConfigEntry<string> outputDir = null!;
        private readonly StateTab stateTab = new StateTab();

        private void Awake()
        {
            Log = Logger;
            menuKey = Config.Bind("Keys", "MenuKey", KeyCode.F8, "Opens and closes the mod menu.");
            dumpKey = Config.Bind("Keys", "DumpKey", KeyCode.F9, "Writes a JSON dump of the save.");
            windowX = Config.Bind("Window", "WindowX", 40f, "Remembered window position.");
            windowY = Config.Bind("Window", "WindowY", 40f, "Remembered window position.");
            outputDir = Config.Bind("Dump", "OutputDir", "", "Empty means BepInEx/AC.Core.");

            ModMenu.WindowRect.x = windowX.Value;
            ModMenu.WindowRect.y = windowY.Value;
            ModMenu.Register("State", stateTab.Draw);

            try
            {
                new Harmony(Guid).PatchAll(typeof(CorePlugin).Assembly);
            }
            catch (Exception e)
            {
                Log.LogError($"Harmony patching failed: {e}");
            }
            Log.LogInfo($"AC.Core {Version} loaded");
        }

        private void Update()
        {
            stateTab.Tick();
        }

        // Keys come from IMGUI events: they work whichever Unity input backend the game uses.
        private void OnGUI()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == menuKey.Value)
                {
                    ModMenu.Visible = !ModMenu.Visible;
                    e.Use();
                }
                else if (e.keyCode == dumpKey.Value)
                {
                    StateDumper.Dump(DumpDir());
                    e.Use();
                }
            }

            ModMenu.Draw();

            if (e.rawType == EventType.MouseUp && (ModMenu.WindowRect.x != windowX.Value || ModMenu.WindowRect.y != windowY.Value))
            {
                windowX.Value = ModMenu.WindowRect.x;
                windowY.Value = ModMenu.WindowRect.y;
            }
        }

        private string DumpDir() =>
            string.IsNullOrEmpty(outputDir.Value) ? Path.Combine(Paths.BepInExRootPath, "AC.Core") : outputDir.Value;
    }
}
