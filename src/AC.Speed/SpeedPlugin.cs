using System;
using AC.Core;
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
        public const string Version = "0.1.0";

        internal static ManualLogSource Log = null!;
        internal static ConfigEntry<bool> Enabled = null!;
        internal static ConfigEntry<float> Multiplier = null!;
        internal static ConfigEntry<bool> UnlockFps = null!;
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
            UnlockFps = Config.Bind("Speed", "UnlockFps", false,
                "Turn vsync off and remove the frame limit. Businesses pay out at most once per frame.");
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
            FpsUnlock.Apply(UnlockFps.Value);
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
    /// (InitToastsService), so the unlock is re-applied every frame while it is on.
    /// </summary>
    internal static class FpsUnlock
    {
        private static bool applied;
        private static int savedVSync = 1;
        private static int savedTarget = -1;

        public static void Apply(bool unlock)
        {
            if (unlock)
            {
                if (!applied)
                {
                    savedVSync = QualitySettings.vSyncCount;
                    savedTarget = Application.targetFrameRate;
                    applied = true;
                }
                if (QualitySettings.vSyncCount != 0)
                    QualitySettings.vSyncCount = 0;
                if (Application.targetFrameRate != -1)
                    Application.targetFrameRate = -1;
            }
            else if (applied)
            {
                QualitySettings.vSyncCount = savedVSync;
                Application.targetFrameRate = savedTarget;
                applied = false;
            }
        }
    }
}
