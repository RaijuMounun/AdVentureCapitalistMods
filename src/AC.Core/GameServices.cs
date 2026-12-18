using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Scaffold;
using Scaffold.Generators;
using Scaffold.Inventory;
using Scaffold.Prestige;

namespace AC.Core
{
    /// <summary>
    /// Live game services, captured by Harmony postfixes when the game creates or initializes them.
    /// The game builds them through its own injector; capturing at creation avoids depending on that container.
    /// GeneratorService and the prestige service are rebuilt per planet, so the latest one wins.
    /// </summary>
    public static class GameServices
    {
        public static GeneratorService? Generators { get; internal set; }
        public static InventoryService? Inventory { get; internal set; }
        public static BasePrestigeService? Prestige { get; internal set; }
        public static BalanceSwitchService? Balance { get; internal set; }
        public static GameSaveManager? SaveManager { get; internal set; }

        /// <summary>True once a planet's businesses are loaded.</summary>
        public static bool IsReady
        {
            get
            {
                var list = Generators?.GetGeneratorModelList();
                return Inventory != null && list != null && list.Count > 0;
            }
        }

        internal static void Capture(Action assign, string what)
        {
            try
            {
                assign();
                CorePlugin.Log.LogInfo($"Captured {what}");
            }
            catch (Exception e)
            {
                CorePlugin.Log.LogError($"Capturing {what} failed: {e}");
            }
        }
    }

    [HarmonyPatch(typeof(GeneratorService), nameof(GeneratorService.InitAndLoadSaveData))]
    internal static class CaptureGeneratorService
    {
        private static void Postfix(GeneratorService __instance) =>
            GameServices.Capture(() => GameServices.Generators = __instance, nameof(GeneratorService));
    }

    [HarmonyPatch(typeof(BasePrestigeService), nameof(BasePrestigeService.LoadSaveData))]
    internal static class CapturePrestigeService
    {
        private static void Postfix(BasePrestigeService __instance) =>
            GameServices.Capture(() => GameServices.Prestige = __instance, __instance.GetType().Name);
    }

    [HarmonyPatch(typeof(BalanceSwitchService), nameof(BalanceSwitchService.Init))]
    internal static class CaptureBalanceSwitchService
    {
        private static void Postfix(BalanceSwitchService __instance) =>
            GameServices.Capture(() => GameServices.Balance = __instance, nameof(BalanceSwitchService));
    }

    [HarmonyPatch]
    internal static class CaptureInventoryService
    {
        private static MethodBase TargetMethod() => AccessTools.GetDeclaredConstructors(typeof(InventoryService)).First(c => !c.IsStatic);

        private static void Postfix(InventoryService __instance) =>
            GameServices.Capture(() => GameServices.Inventory = __instance, nameof(InventoryService));
    }

    [HarmonyPatch]
    internal static class CaptureGameSaveManager
    {
        private static MethodBase TargetMethod() => AccessTools.GetDeclaredConstructors(typeof(GameSaveManager)).First(c => !c.IsStatic);

        private static void Postfix(GameSaveManager __instance) =>
            GameServices.Capture(() => GameServices.SaveManager = __instance, nameof(GameSaveManager));
    }
}
