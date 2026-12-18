using System;
using AC.Logic;
using HarmonyLib;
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
}
