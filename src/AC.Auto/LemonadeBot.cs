using System;
using System.Collections.Generic;
using System.Reflection;
using AC.Logic;
using AdScaff.LemonadeStand;
using AdScaff.Minigames;
using HarmonyLib;
using UnityEngine;

namespace AC.Auto
{
    /// <summary>
    /// Spec 007 part B: plays a lemonade stand round that Eren started. Every frame it calls each live fruit's own
    /// SliceFruit, the method the swipe's trigger calls, so the order, score and rewards count it like a swipe.
    /// Bombs are never sliced. It never starts a round, spends tokens or gold, watches an ad or continues a lost order.
    /// It also presses the free (not the ad) token claim.
    /// </summary>
    internal sealed class LemonadeBot
    {
        /// <summary>
        /// Reflection on the game's private members, built on first use inside Tick: if an update renames one,
        /// the error lands in Update's catch and turns only the bot off (PR 22 review).
        /// </summary>
        private static class Refs
        {
            internal static readonly AccessTools.FieldRef<LemonadeStandFruitView, bool> SlicedField =
                AccessTools.FieldRefAccess<LemonadeStandFruitView, bool>("isSliced");

            internal static readonly AccessTools.FieldRef<LemonadeStandFruitView, Collider> ColliderField =
                AccessTools.FieldRefAccess<LemonadeStandFruitView, Collider>("fruitCollider");

            internal static readonly AccessTools.FieldRef<LemonadeStandSliceView, Camera> CameraField =
                AccessTools.FieldRefAccess<LemonadeStandSliceView, Camera>("cameraFor3D");

            internal static readonly AccessTools.FieldRef<MinigameListAndActivationService, MinigameHomeScreenConfig> ConfigField =
                AccessTools.FieldRefAccess<MinigameListAndActivationService, MinigameHomeScreenConfig>("config");

            internal static readonly MethodInfo SliceMethod = AccessTools.Method(typeof(LemonadeStandFruitView), "SliceFruit");

            internal static readonly AccessTools.FieldRef<MinigameListAndActivationService, bool> SetUpField =
                AccessTools.FieldRefAccess<MinigameListAndActivationService, bool>("isSetUp");
        }

        private readonly ActionLog log;
        private readonly RefreshGate tokenGate = new RefreshGate(1);
        private readonly HashSet<int> loggedFruit = new HashSet<int>();
        private readonly System.Random random = new System.Random();
        private int sliced;
        private int bombsSkipped;
        private bool wasActive;
        private LemonadeStandSliceView? sliceView;

        internal string Status { get; private set; } = "off";

        internal LemonadeBot(ActionLog log) => this.log = log;

        public void Tick()
        {
            if (!AutoPlugin.Enabled.Value || !AutoPlugin.PlayLemonade.Value)
            {
                Status = "off";
                return;
            }
            if (tokenGate.ShouldRun(Time.realtimeSinceStartup))
                ClaimFreeTokens();

            var service = GameHooks.Lemonade;
            bool active = service != null && service.IsOrderActive.Value;
            if (!active)
            {
                if (wasActive)
                    log.Add($"{DateTime.Now:HH:mm:ss} lemonade round over: sliced {sliced}, skipped {bombsSkipped} bombs");
                wasActive = false;
                Status = "waiting for a round (start it yourself)";
                return;
            }
            if (!wasActive)
            {
                sliced = 0;
                bombsSkipped = 0;
                sliceView = null;
                loggedFruit.Clear();
            }
            wasActive = true;

            if (sliceView == null)
                sliceView = UnityEngine.Object.FindObjectOfType<LemonadeStandSliceView>();
            Camera? camera = sliceView != null ? Refs.CameraField(sliceView) : null;
            foreach (var fruit in UnityEngine.Object.FindObjectsOfType<LemonadeStandFruitView>())
            {
                bool isSliced = Refs.SlicedField(fruit);
                var collider = Refs.ColliderField(fruit);
                bool colliderOn = collider != null && collider.enabled;
                bool onScreen = true;
                if (camera != null)
                {
                    Vector3 p = camera.WorldToViewportPoint(fruit.transform.position);
                    onScreen = FruitRules.OnScreen(p.x, p.y, p.z);
                }
                if (!FruitRules.ShouldSlice(fruit.fruitID, isSliced, colliderOn, onScreen))
                {
                    if (fruit.fruitID == FruitRules.Bomb && !isSliced && colliderOn && loggedFruit.Add(fruit.GetInstanceID()))
                        bombsSkipped++;
                    continue;
                }
                if (AutoPlugin.LemonadeDryRun.Value)
                {
                    if (loggedFruit.Add(fruit.GetInstanceID()))
                        log.Add($"{DateTime.Now:HH:mm:ss} would slice {fruit.fruitID}");
                    continue;
                }
                Slice(fruit, sliceView);
                sliced++;
            }
            Status = (AutoPlugin.LemonadeDryRun.Value ? "dry run: " : "") + $"playing: sliced {sliced}, skipped {bombsSkipped} bombs";
        }

        /// <summary>The swipe's own values (LemonadeStandSliceView defaults), a random sideways direction.</summary>
        private void Slice(LemonadeStandFruitView fruit, LemonadeStandSliceView? view)
        {
            float angle = (float)(random.NextDouble() * Math.PI * 2);
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            Refs.SliceMethod.Invoke(fruit, new object[]
            {
                direction, 1f, fruit.transform.position,
                view != null ? view.SliceForceMultiplier : 5f,
                view != null ? view.SliceOffsetAngle : 10f,
                view != null ? view.SliceTorque : 2f,
                view != null ? view.SliceGravityForce : 0f,
            });
        }

        /// <summary>
        /// The free claim only (not the ad one), within the token maximum (else the game opens a popup). Live even
        /// with the lemonade dry run on: that one covers slicing; the global dry run stops this too.
        /// </summary>
        private void ClaimFreeTokens()
        {
            var minigames = GameHooks.Minigames;
            if (minigames == null || AutoPlugin.DryRun.Value)
                return;
            var config = Refs.ConfigField(minigames);
            if (config == null || minigames.MinigameCurrencyModel == null)
                return;
            double tokens = minigames.MinigameCurrencyModel.Current.Value.ToDouble();
            double amount = config.FreeReward.Amount.ToDouble();
            if (!FruitRules.ShouldClaimFreeTokens(Refs.SetUpField(minigames), minigames.IsFreeClaimReady.Value, tokens, amount, minigames.MaxMinigameTokens))
                return;
            minigames.ClaimFreeToken();
            log.Add($"{DateTime.Now:HH:mm:ss} claim {amount:0} free mini game tokens");
            AutoPlugin.Log.LogInfo($"AC.Auto claim {amount:0} free mini game tokens");
        }
    }
}
