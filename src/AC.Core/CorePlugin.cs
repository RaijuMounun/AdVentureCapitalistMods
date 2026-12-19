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
        public const string Version = "0.3.0";

        internal static ManualLogSource Log = null!;

        private ConfigEntry<KeyCode> menuKey = null!;
        private ConfigEntry<KeyCode> dumpKey = null!;
        private ConfigEntry<float> windowX = null!;
        private ConfigEntry<float> windowY = null!;
        private ConfigEntry<string> outputDir = null!;
        private ConfigEntry<float> windowW = null!;
        private ConfigEntry<float> windowH = null!;
        private ConfigEntry<float> uiScale = null!;
        private ConfigEntry<string> sections = null!;
        internal static ConfigEntry<bool> ScientificInGame = null!;
        private readonly StateTab stateTab = new StateTab();

        private void Awake()
        {
            Log = Logger;
            menuKey = Config.Bind("Keys", "MenuKey", KeyCode.F8, "Opens and closes the mod menu.");
            dumpKey = Config.Bind("Keys", "DumpKey", KeyCode.F9, "Writes a JSON dump of the save.");
            windowX = Config.Bind("Window", "WindowX", 40f, "Remembered window position.");
            windowY = Config.Bind("Window", "WindowY", 40f, "Remembered window position.");
            outputDir = Config.Bind("Dump", "OutputDir", "", "Empty means BepInEx/AC.Core.");
            windowW = Config.Bind("Window", "WindowWidth", 620f, "Remembered window size (drag the bottom-right corner).");
            windowH = Config.Bind("Window", "WindowHeight", 560f, "Remembered window size (drag the bottom-right corner).");
            uiScale = Config.Bind("Window", "UiScale", AC.Logic.MenuScale.Default, "Menu scale, 0.75 to 2 (the - and + buttons in the title bar).");
            sections = Config.Bind("Window", "Sections", "", "Which menu sections are open (id:1) or closed (id:0).");
            ScientificInGame = Config.Bind("Numbers", "ScientificInGame", true, "Show the game's own big numbers in scientific notation (3.60e113) instead of named numbers (spec 010).");
            GameNumbers.Enabled = ScientificInGame.Value;
            ScientificInGame.SettingChanged += (_, __) => GameNumbers.Enabled = ScientificInGame.Value;
            ModMenu.WindowRect.width = windowW.Value;
            ModMenu.WindowRect.height = windowH.Value;
            ModMenu.Scale = uiScale.Value;
            foreach (string pair in sections.Value.Split(','))
            {
                string[] kv = pair.Split(':');
                if (kv.Length == 2 && kv[0].Length > 0)
                    MenuStyle.Open[kv[0]] = kv[1] == "1";
            }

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

            // Window callbacks run after OnGUI, so a change made by a click shows up on a later event. Save on a repaint
            // with no drag or resize in progress (hotControl 0), so dragging does not write the config every frame.
            if (e.type == EventType.Repaint && GUIUtility.hotControl == 0)
            {
                var r = ModMenu.WindowRect;
                if (r.x != windowX.Value) windowX.Value = r.x;
                if (r.y != windowY.Value) windowY.Value = r.y;
                if (r.width != windowW.Value) windowW.Value = r.width;
                if (r.height != windowH.Value) windowH.Value = r.height;
                if (ModMenu.Scale != uiScale.Value) uiScale.Value = ModMenu.Scale;
                if (MenuStyle.OpenChanged)
                {
                    MenuStyle.OpenChanged = false;
                    sections.Value = string.Join(",", System.Linq.Enumerable.Select(MenuStyle.Open, kv => kv.Key + ":" + (kv.Value ? "1" : "0")));
                }
            }
        }

        private string DumpDir() =>
            string.IsNullOrEmpty(outputDir.Value) ? Path.Combine(Paths.BepInExRootPath, "AC.Core") : outputDir.Value;
    }
}
