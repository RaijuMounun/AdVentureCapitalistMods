using System.Collections.Generic;
using AC.Logic;
using UnityEngine;

namespace AC.Core
{
    /// <summary>
    /// Shared look for every tab of the F8 window (spec 009): section headers with a divider that open and close,
    /// toggles with their status on a line of its own, colours by <see cref="Tone"/>, a summary card.
    /// </summary>
    public static class MenuStyle
    {
        private static GUIStyle? header;
        private static GUIStyle? status;
        private static GUIStyle? hint;
        private static GUIStyle? card;
        private static GUIStyle? title;
        private static GUIStyle? wrap;
        private static Texture2D? line;

        /// <summary>Open or closed state per section id, saved by CorePlugin (missing ids use their default).</summary>
        internal static readonly Dictionary<string, bool> Open = new Dictionary<string, bool>();

        /// <summary>Set when a section was opened or closed, so CorePlugin saves the states.</summary>
        internal static bool OpenChanged;

        public static Color ColorOf(Tone tone)
        {
            switch (tone)
            {
                case Tone.Active: return new Color(0.45f, 0.90f, 0.45f);
                case Tone.Waiting: return new Color(0.95f, 0.80f, 0.30f);
                case Tone.Error: return new Color(1.00f, 0.40f, 0.40f);
                case Tone.Off: return new Color(0.50f, 0.50f, 0.50f);
                default: return new Color(0.72f, 0.72f, 0.72f);
            }
        }

        private static void Init()
        {
            // The textures are checked too: a scene unload can destroy them while the styles live on (PR 27 review).
            if (header != null && line != null && card != null && card.normal.background != null)
                return;
            header = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 14 };
            header.normal.textColor = new Color(0.55f, 0.80f, 1f);
            header.hover.textColor = Color.white;
            title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            wrap = new GUIStyle(GUI.skin.label) { wordWrap = true };
            status = new GUIStyle(GUI.skin.label) { wordWrap = true, padding = new RectOffset(22, 4, 0, 2) };
            hint = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11 };
            hint.normal.textColor = new Color(0.60f, 0.60f, 0.60f);
            line = Solid(new Color(1f, 1f, 1f, 0.18f));
            card = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            card.normal.background = Solid(new Color(1f, 1f, 1f, 0.06f));
        }

        private static Texture2D Solid(Color color)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, color);
            t.Apply();
            return t;
        }

        /// <summary>A section header with a divider under it. Click to open or close; returns true when open.</summary>
        public static bool Section(string id, string text, bool openByDefault = true)
        {
            Init();
            bool open = Open.TryGetValue(id, out bool saved) ? saved : openByDefault;
            GUILayout.Space(8);
            if (GUILayout.Button((open ? "▼ " : "► ") + text, header))
            {
                open = !open;
                Open[id] = open;
                OpenChanged = true;
            }
            Divider();
            return open;
        }

        public static void Divider()
        {
            Init();
            Rect r = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(r, line);
            GUILayout.Space(3);
        }

        /// <summary>A toggle with its status on its own line under it, coloured by its tone.</summary>
        public static bool Toggle(bool value, string text, string? statusText = null, Tone tone = Tone.Idle)
        {
            Init();
            bool result = GUILayout.Toggle(value, " " + text);
            if (!string.IsNullOrEmpty(statusText))
                Status(statusText!, value ? tone : Tone.Off);
            return result;
        }

        /// <summary>An indented, wrapping status line.</summary>
        public static void Status(string text, Tone tone)
        {
            Init();
            var old = GUI.contentColor;
            GUI.contentColor = ColorOf(tone);
            GUILayout.Label(text, status);
            GUI.contentColor = old;
        }

        /// <summary>A muted, wrapping note.</summary>
        public static void Hint(string text)
        {
            Init();
            GUILayout.Label(text, hint);
        }

        public static void Title(string text)
        {
            Init();
            GUILayout.Label(text, title);
        }

        public static void BeginCard()
        {
            Init();
            GUILayout.BeginVertical(card);
        }

        public static void EndCard() => GUILayout.EndVertical();

        /// <summary>A label and value on one line, the value coloured.</summary>
        public static void Line(string label, string value, Tone tone = Tone.Idle)
        {
            Init();
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(110));
            var old = GUI.contentColor;
            GUI.contentColor = ColorOf(tone);
            GUILayout.Label(value, wrap);
            GUI.contentColor = old;
            GUILayout.EndHorizontal();
        }
    }
}
