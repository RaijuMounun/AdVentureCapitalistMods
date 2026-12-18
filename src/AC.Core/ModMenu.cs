using System;
using System.Collections.Generic;
using UnityEngine;

namespace AC.Core
{
    /// <summary>The F8 window. Plugins add tabs with <see cref="Register"/>; each tab draws with GUILayout.</summary>
    public static class ModMenu
    {
        private const int WindowId = 0x4AC0;
        private const float TitleBarHeight = 20f;

        private static readonly List<(string Name, Action Draw)> Tabs = new List<(string, Action)>();
        private static readonly HashSet<string> LoggedErrors = new HashSet<string>();
        private static int selected;
        private static Vector2 scroll;

        internal static bool Visible { get; set; }

        /// <summary>True while the menu is shown. Lets other mods skip work nobody can see.</summary>
        public static bool IsOpen => Visible;
        internal static Rect WindowRect = new Rect(40, 40, 560, 480);

        /// <summary>Adds a tab. Tabs appear in registration order.</summary>
        public static void Register(string tab, Action draw)
        {
            Tabs.Add((tab, draw));
        }

        /// <summary>Called from the plugin's OnGUI.</summary>
        internal static void Draw()
        {
            if (!Visible)
            {
                PointerOverMenu = false;
                return;
            }

            WindowRect = GUI.Window(WindowId, WindowRect, DrawWindow, "AdCap Mods (F8)", WindowStyle());
            UpdatePointerState();
        }

        private static GUIStyle? windowStyle;

        /// <summary>The default skin's window is see-through over the game; use an opaque dark background.</summary>
        private static GUIStyle WindowStyle()
        {
            if (windowStyle == null)
            {
                var background = new Texture2D(1, 1);
                background.SetPixel(0, 0, new Color(0.10f, 0.10f, 0.12f, 0.97f));
                background.Apply();
                windowStyle = new GUIStyle(GUI.skin.window);
                windowStyle.normal.background = background;
                windowStyle.onNormal.background = background;
                windowStyle.normal.textColor = Color.white;
                windowStyle.onNormal.textColor = Color.white;
            }
            return windowStyle;
        }

        private static void DrawWindow(int id)
        {
            if (Tabs.Count == 0)
            {
                GUILayout.Label("No tabs registered.");
            }
            else
            {
                var names = new string[Tabs.Count];
                for (int i = 0; i < Tabs.Count; i++)
                    names[i] = Tabs[i].Name;
                selected = Mathf.Clamp(GUILayout.Toolbar(selected, names), 0, Tabs.Count - 1);

                scroll = GUILayout.BeginScrollView(scroll);
                var tab = Tabs[selected];
                try
                {
                    tab.Draw();
                }
                catch (Exception e)
                {
                    var old = GUI.color;
                    GUI.color = Color.red;
                    GUILayout.Label($"Tab '{tab.Name}' failed: {e.GetType().Name}: {e.Message}");
                    GUI.color = old;
                    if (LoggedErrors.Add(tab.Name))
                        CorePlugin.Log.LogError($"Tab '{tab.Name}' failed: {e}");
                }
                GUILayout.EndScrollView();
            }

            GUI.DragWindow(new Rect(0, 0, WindowRect.width, TitleBarHeight));
        }

        /// <summary>True while the menu is open and the mouse is over it. Read by <see cref="BlockClicksUnderMenu"/>.</summary>
        internal static bool PointerOverMenu { get; private set; }

        private static void UpdatePointerState()
        {
            PointerOverMenu = Visible && WindowRect.Contains(Event.current.mousePosition);
        }
    }
}
