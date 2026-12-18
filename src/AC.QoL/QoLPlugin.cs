using System;
using AC.Core;
using AC.Logic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Scaffold;
using Scaffold.UI.UIComponents;
using UnityEngine;

namespace AC.QoL
{
    /// <summary>Spec 004: small quality-of-life tweaks. Right-click the buy-amount button to step back.</summary>
    [BepInPlugin(Guid, "AC.QoL", Version)]
    [BepInDependency(CorePlugin.Guid)]
    [BepInProcess("adventure-capitalist.exe")]
    public sealed class QoLPlugin : BaseUnityPlugin
    {
        public const string Guid = "eren.adcap.qol";
        public const string Version = "0.1.0";

        internal static ManualLogSource Log = null!;
        private bool failedOnce;

        private void Awake()
        {
            Log = Logger;
            new Harmony(Guid).PatchAll(typeof(QoLPlugin).Assembly);
            Log.LogInfo($"AC.QoL {Version} loaded");
        }

        private void OnGUI()
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 1 || ModMenu.PointerOverMenu)
                return;
            try
            {
                var screen = new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y);
                if (OverBuyButton(screen) && BuyAmountBack.StepBack())
                    e.Use();
            }
            catch (Exception ex)
            {
                if (!failedOnce)
                    Log.LogError("Right-click on buy amount failed: " + ex);
                failedOnce = true;
            }
        }

        private static bool OverBuyButton(Vector2 screen)
        {
            foreach (var view in FindObjectsByType<BuyMultiplierButtonStateView>(FindObjectsSortMode.None))
            {
                if (!view.isActiveAndEnabled || !(view.transform is RectTransform rect))
                    continue;
                Canvas? canvas = view.GetComponentInParent<Canvas>();
                Camera? cam = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null
                    : canvas.rootCanvas.worldCamera;
                if (RectTransformUtility.RectangleContainsScreenPoint(rect, screen, cam))
                    return true;
            }
            return false;
        }
    }

    /// <summary>The reverse of BuyMultiplierService.AdvanceSelected, on the service the game initialised last.</summary>
    internal static class BuyAmountBack
    {
        internal static BuyMultiplierService? Service;

        internal static bool StepBack()
        {
            if (Service == null)
                return false;
            var t = Traverse.Create(Service);
            var states = t.Field("multiplierStates").GetValue<System.Collections.Generic.List<BuyMultiplierState>>();
            bool[] unlocked = t.Field("unlockedMultipliers").GetValue<bool[]>();
            int active = t.Field("activeIndex").GetValue<int>();
            int fallback = t.Field("multiplierOneStateIndex").GetValue<int>();
            if (states == null || unlocked == null || states.Count != unlocked.Length)
                return false;
            int previous = BuyCycle.Previous(active, unlocked, fallback);
            t.Field("activeIndex").SetValue(previous);
            Service.ActiveState.Value = states[previous];
            return true;
        }
    }

    [HarmonyPatch(typeof(BuyMultiplierService), nameof(BuyMultiplierService.Init))]
    internal static class CaptureBuyMultiplierService
    {
        private static void Postfix(BuyMultiplierService __instance)
        {
            BuyAmountBack.Service = __instance;
            QoLPlugin.Log.LogInfo("Captured BuyMultiplierService");
        }
    }
}
