using System;
using System.Collections.Generic;
using AC.Core;
using AC.Logic;
using Scaffold.Generators;
using UnityEngine;

namespace AC.Speed
{
    internal sealed class SpeedTab
    {
        private static readonly float[] Multipliers = { 2, 5, 10, 20, 50, 100 };

        private sealed class Row
        {
            public string Id = "";
            public double Cycle;
            public double Effective;
        }

        private readonly FrameRate frameRate;
        private readonly RefreshGate gate = new RefreshGate(0.5);
        private readonly List<Row> rows = new List<Row>();
        private string? error;

        public SpeedTab(FrameRate frameRate)
        {
            this.frameRate = frameRate;
        }

        public void Tick()
        {
            if (!ModMenu.IsOpen || !gate.ShouldRun(Time.realtimeSinceStartup))
                return;
            try
            {
                Refresh();
                error = null;
            }
            catch (Exception e)
            {
                if (error != e.Message)
                    SpeedPlugin.Log.LogError($"Speed tab refresh failed: {e}");
                error = e.Message;
            }
        }

        private void Refresh()
        {
            rows.Clear();
            if (!GameServices.IsReady)
                return;
            double multiplier = SpeedPlugin.Enabled.Value ? SpeedPlugin.Multiplier.Value : 1;
            foreach (GeneratorModel m in GameServices.Generators!.GetGeneratorModelList())
            {
                if (m.Definition == null || m.Definition.IsHidden || m.Timer == null)
                    continue;
                double cycle = m.Timer.Duration;
                rows.Add(new Row
                {
                    Id = GameIds.ShortName(m.Definition.ID),
                    Cycle = cycle,
                    Effective = SpeedMath.EffectiveMultiplier(multiplier, frameRate.Fps, cycle, m.IsAutomated()),
                });
            }
        }

        public void Draw()
        {
            if (!Mathf.Approximately(Time.timeScale, 1f))
                Red($"Time scale is {Time.timeScale:0.##}: this also moves the game clock. Set it back to 1.");
            if (error != null)
                Red("Read error: " + error);

            SpeedPlugin.Enabled.Value = GUILayout.Toggle(SpeedPlugin.Enabled.Value, " Speed on (F10)");

            GUILayout.BeginHorizontal();
            GUILayout.Label("Multiplier:", GUILayout.Width(80));
            foreach (float m in Multipliers)
            {
                bool selected = Mathf.Approximately(SpeedPlugin.Multiplier.Value, m);
                if (GUILayout.Toggle(selected, $"x{m}", "Button", GUILayout.Width(50)) && !selected)
                    SpeedPlugin.Multiplier.Value = m;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("FPS limit:", GUILayout.Width(80));
            foreach (int step in FpsMode.Steps)
            {
                bool selected = SpeedPlugin.FpsLimit.Value == step;
                string label = step == FpsMode.GameDefault ? "Game" : step == FpsMode.Unlimited ? "None" : step.ToString();
                if (GUILayout.Toggle(selected, label, "Button", GUILayout.Width(55)) && !selected)
                    SpeedPlugin.FpsLimit.Value = step;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"FPS: {frameRate.Fps:0}   Time scale: {Time.timeScale:0.##}");
            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Business", GUILayout.Width(170));
            GUILayout.Label("Cycle", GUILayout.Width(80));
            GUILayout.Label("Real speed*");
            GUILayout.EndHorizontal();
            foreach (Row r in rows)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(r.Id, GUILayout.Width(170));
                GUILayout.Label($"{r.Cycle:0.##} s", GUILayout.Width(80));
                GUILayout.Label($"x{r.Effective:0.#}");
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("* on the timer a business pays out at most once per frame: at most FPS × cycle seconds.");
        }

        private static void Red(string text)
        {
            var old = GUI.color;
            GUI.color = Color.red;
            GUILayout.Label(text);
            GUI.color = old;
        }
    }
}
