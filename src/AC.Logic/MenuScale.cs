using System;

namespace AC.Logic
{
    /// <summary>The F8 window's UI scale and size (spec 009).</summary>
    public static class MenuScale
    {
        public const float Default = 1.25f;
        public const float Min = 0.75f;
        public const float Max = 2f;
        public const float StepSize = 0.25f;
        public const float MinWidth = 420f;
        public const float MinHeight = 300f;

        public static float Clamp(float scale) => float.IsNaN(scale) ? Default : Math.Max(Min, Math.Min(Max, scale));

        public static float Step(float scale, int direction) => Clamp(scale + direction * StepSize);

        /// <summary>
        /// Window size in GUI units (before scaling): at least the minimum, at most the screen divided by the scale.
        /// The minimum wins on a screen too small for it.
        /// </summary>
        public static (float Width, float Height) ClampSize(float width, float height, float screenWidth, float screenHeight, float scale)
        {
            float w = float.IsNaN(width) ? MinWidth : Math.Min(width, screenWidth / scale);
            float h = float.IsNaN(height) ? MinHeight : Math.Min(height, screenHeight / scale);
            return (Math.Max(MinWidth, w), Math.Max(MinHeight, h));
        }

        /// <summary>
        /// Window position in GUI units so the whole window stays on screen after a scale change or a smaller
        /// screen; the top-left corner wins when the window is bigger than the screen.
        /// </summary>
        public static (float X, float Y) ClampPosition(float x, float y, float width, float height, float screenWidth, float screenHeight, float scale)
        {
            float maxX = Math.Max(0, screenWidth / scale - width);
            float maxY = Math.Max(0, screenHeight / scale - height);
            return (float.IsNaN(x) ? 0 : Math.Max(0, Math.Min(x, maxX)), float.IsNaN(y) ? 0 : Math.Max(0, Math.Min(y, maxY)));
        }
    }

    public enum Tone
    {
        /// <summary>The row is turned off.</summary>
        Off,
        /// <summary>Nothing to do right now.</summary>
        Idle,
        /// <summary>Waiting: for the game, a measurement, or a dry run that only logs.</summary>
        Waiting,
        /// <summary>Has something to do or is doing it.</summary>
        Active,
        /// <summary>Failed and turned off until restart.</summary>
        Error,
    }

    /// <summary>The colour of a row's status line, from the texts AutoPlayer and the bots already write.</summary>
    public static class StatusTone
    {
        public static Tone Of(bool enabled, bool broken, string? status)
        {
            if (!enabled)
                return Tone.Off;
            string s = status ?? "";
            if (broken || s.StartsWith("error", StringComparison.Ordinal))
                return Tone.Error;
            if (s.Length == 0 || s.StartsWith("nothing", StringComparison.Ordinal))
                return Tone.Idle;
            if (s.StartsWith("waiting", StringComparison.Ordinal) || s.StartsWith("would", StringComparison.Ordinal)
                || s.Contains("unknown"))
                return Tone.Waiting;
            return Tone.Active;
        }
    }
}
