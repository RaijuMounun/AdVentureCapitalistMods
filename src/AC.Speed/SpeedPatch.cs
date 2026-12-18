using System;
using AC.Logic;
using HarmonyLib;
using Scaffold.Generators;
using Scaffold.Times;

namespace AC.Speed
{
    /// <summary>
    /// TimerService.OnUpdate(delta) sends delta + pendingDeltaTime[i] to each timer channel. Adding extra ticks to
    /// the GENERATOR channel just before it runs speeds up business cycles only; RealTicks and UtcNow (save
    /// timestamps, offline time) and the other channels stay real time. See spec 002.
    /// </summary>
    [HarmonyPatch(typeof(TimerService), "OnUpdate")]
    internal static class SpeedPatch
    {
        private static bool failed;

        private static void Prefix(TimerService __instance, long deltaTime)
        {
            if (failed || !SpeedPlugin.Enabled.Value)
                return;
            try
            {
                long extra = SpeedMath.ExtraTicks(deltaTime, SpeedPlugin.Multiplier.Value);
                if (extra > 0)
                    __instance.AddTime(__instance.GENERATOR_TIMER, new TimeSpan(extra));
            }
            catch (Exception e)
            {
                failed = true;
                SpeedPlugin.Log.LogError($"Speed patch failed, speed is off until restart: {e}");
            }
        }
    }

    /// <summary>
    /// Managed businesses with a cycle under 0.1 s leave the timer: GeneratorService pays them
    /// GetGeneratorProduction(model, 0.1 / Duration) every 0.1 s of real time, so SpeedPatch cannot reach them.
    /// Scaling cyclesCompleted for exactly those businesses speeds them up through the game's own payout. Spec 002 v0.2.
    /// </summary>
    [HarmonyPatch(typeof(GeneratorService), "GetGeneratorProduction")]
    internal static class ShortCyclePatch
    {
        private static bool failed;

        private static void Prefix(GeneratorModel generatorModel, ref double cyclesCompleted)
        {
            if (failed || !SpeedPlugin.Enabled.Value || generatorModel?.Timer == null)
                return;
            try
            {
                cyclesCompleted *= SpeedMath.ProductionScale(
                    SpeedPlugin.Multiplier.Value, generatorModel.Timer.Duration, generatorModel.IsAutomated(), cyclesCompleted);
            }
            catch (Exception e)
            {
                failed = true;
                SpeedPlugin.Log.LogError($"Short cycle patch failed, short cycles run at normal speed until restart: {e}");
            }
        }
    }
}
