using System;
using System.Collections.Generic;
using AC.Logic;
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
        internal static Rect WindowRect = new Rect(40, 40, 620, 560);

        /// <summary>UI scale (spec 009), applied with GUI.matrix. WindowRect is in unscaled GUI units.</summary>
        internal static float Scale = MenuScale.Default;

        private const float GripSize = 18f;
        private static bool resizing;
        private static readonly int ResizeHint = "ac-menu-resize".GetHashCode();
        private static Vector2? pendingSize;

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
                // A resize cut short by F8 or alt-tab must not keep blocking the game's clicks (PR 27 review).
                resizing = false;
                PointerOverMenu = false;
                return;
            }

            // Read the pointer before the matrix changes: unscaled screen coordinates.
            Vector2 mouse = Event.current.mousePosition;
            Scale = MenuScale.Clamp(Scale);
            var (w, h) = MenuScale.ClampSize(WindowRect.width, WindowRect.height, Screen.width, Screen.height, Scale);
            WindowRect.width = w;
            WindowRect.height = h;
            var (x, y) = MenuScale.ClampPosition(WindowRect.x, WindowRect.y, w, h, Screen.width, Screen.height, Scale);
            WindowRect.x = x;
            WindowRect.y = y;

            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            try
            {
                WindowRect = GUI.Window(WindowId, WindowRect, DrawWindow, "AdCap Mods (F8)", WindowStyle());
            }
            finally
            {
                GUI.matrix = old;
            }
            if (pendingSize is Vector2 size)
            {
                WindowRect.width = size.x;
                WindowRect.height = size.y;
                pendingSize = null;
            }
            var screenRect = new Rect(WindowRect.x * Scale, WindowRect.y * Scale, WindowRect.width * Scale, WindowRect.height * Scale);
            PointerOverMenu = screenRect.Contains(mouse) || resizing;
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

            // UI scale buttons in the title bar.
            if (GUI.Button(new Rect(WindowRect.width - 92, 2, 22, 16), "-"))
                Scale = MenuScale.Step(Scale, -1);
            GUI.Label(new Rect(WindowRect.width - 68, 1, 44, 18), $"{Scale * 100:0}%");
            if (GUI.Button(new Rect(WindowRect.width - 26, 2, 22, 16), "+"))
                Scale = MenuScale.Step(Scale, +1);

            HandleResize();
            GUI.DragWindow(new Rect(0, 0, WindowRect.width - 96, TitleBarHeight));
        }

        /// <summary>Drag the bottom-right corner to resize. Mouse coordinates here are window-local and unscaled.</summary>
        private static void HandleResize()
        {
            var grip = new Rect(WindowRect.width - GripSize, WindowRect.height - GripSize, GripSize, GripSize);
            GUI.Label(grip, "//");
            Event e = Event.current;
            // A hinted id stays the same when the tab above draws a different number of controls between frames.
            int control = GUIUtility.GetControlID(ResizeHint, FocusType.Passive);
            switch (e.GetTypeForControl(control))
            {
                case EventType.MouseDown when grip.Contains(e.mousePosition):
                    resizing = true;
                    GUIUtility.hotControl = control;
                    e.Use();
                    break;
                case EventType.MouseDrag when resizing && GUIUtility.hotControl != control:
                    // Focus lost mid-resize (the grip no longer owns the mouse): stop, so clicks reach the game again.
                    resizing = false;
                    break;
                case EventType.MouseDrag when resizing:
                    pendingSize = new Vector2(e.mousePosition.x + GripSize / 2, e.mousePosition.y + GripSize / 2);
                    e.Use();
                    break;
                case EventType.MouseUp when resizing:
                    resizing = false;
                    if (GUIUtility.hotControl == control)
                        GUIUtility.hotControl = 0;
                    e.Use();
                    break;
            }
        }

        /// <summary>True while the menu is open and the mouse is over it. Read by <see cref="BlockClicksUnderMenu"/>.</summary>
        public static bool PointerOverMenu { get; private set; }

    }
}
