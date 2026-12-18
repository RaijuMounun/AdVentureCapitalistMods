using System;
using AC.Core;
using AC.Logic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AC.Speed
{
    /// <summary>Spec 002: speeds up business cycles only, through the game's GENERATOR timer channel.</summary>
    [BepInPlugin(Guid, "AC.Speed", Version)]
    [BepInDependency(CorePlugin.Guid)]
    [BepInProcess("adventure-capitalist.exe")]
    public sealed class SpeedPlugin : BaseUnityPlugin
    {
        public const string Guid = "eren.adcap.speed";
        public const string Version = "0.2.0";

        internal static ManualLogSource Log = null!;
        internal static ConfigEntry<bool> Enabled = null!;
        internal static ConfigEntry<float> Multiplier = null!;
        internal static ConfigEntry<int> FpsLimit = null!;
        private ConfigEntry<KeyCode> toggleKey = null!;

        private readonly FrameRate frameRate = new FrameRate();
        private readonly SpeedTab tab;

        public SpeedPlugin()
        {
            tab = new SpeedTab(frameRate);
        }

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("Speed", "Enabled", false, "Speed up business cycles.");
            Multiplier = Config.Bind("Speed", "Multiplier", 10f, "How many times faster business cycles run.");
            FpsLimit = Config.Bind("Speed", "FpsLimit", FpsMode.GameDefault,
                "0 = the game's own vsync, -1 = no limit, otherwise a frame limit with vsync off. Businesses on the timer pay out at most once per frame.");
            toggleKey = Config.Bind("Keys", "ToggleKey", KeyCode.F10, "Turns speed on and off.");

            ModMenu.Register("Speed", tab.Draw);
            try
            {
                new Harmony(Guid).PatchAll(typeof(SpeedPlugin).Assembly);
            }
            catch (Exception e)
            {
                Log.LogError($"Harmony patching failed: {e}");
            }
            Log.LogInfo($"AC.Speed {Version} loaded");
        }

        private void Update()
        {
            frameRate.Tick(Time.unscaledDeltaTime);
            FpsUnlock.Apply(FpsLimit.Value);
            tab.Tick();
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

    /// <summary>Frames per second averaged over half-second windows.</summary>
    internal sealed class FrameRate
    {
        private float elapsed;
        private int frames;
        public float Fps { get; private set; }

        public void Tick(float deltaSeconds)
        {
            elapsed += deltaSeconds;
            frames++;
            if (elapsed < 0.5f)
                return;
            Fps = frames / elapsed;
            elapsed = 0;
            frames = 0;
        }
    }

    /// <summary>
    /// The game turns vsync on during startup (InitSteamActivity) and resets targetFrameRate later
    /// (InitToastsService), so the unlock is re-applied every frame while it is on. Turning it off restores the
    /// game's own setting once.
    /// </summary>
    internal static class FpsUnlock
    {
        private static bool applied;

        public static void Apply(int limit)
        {
            bool custom = limit != FpsMode.GameDefault;
            if (!custom && !applied)
                return;
            var (vSync, target) = FpsMode.Settings(limit);
            if (QualitySettings.vSyncCount != vSync)
                QualitySettings.vSyncCount = vSync;
            if (Application.targetFrameRate != target)
                Application.targetFrameRate = target;
            applied = custom;
        }
    }
}
