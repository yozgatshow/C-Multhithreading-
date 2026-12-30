using System;
using UnityEngine;
using Screen = UnityEngine.Device.Screen;

namespace LazZiya
{
    /// <summary>
    /// Size of the screen in layout pixels. A layout pixel is about a CSS pixel or an iOS point,
    /// so the numbers of the original page can be used as they are.
    /// </summary>
    public struct UiMetrics : IEquatable<UiMetrics>
    {
        public float Width, Height;
        /// <summary>Screen pixels per layout pixel.</summary>
        public float Scale;
        /// <summary>Insets of the safe area: notch, rounded corners and the home bar.</summary>
        public float Left, Right, Top, Bottom;
        public bool Touch;

        /// <summary>A phone in landscape: little height, tighter rules.</summary>
        public bool Compact => Height <= 430f;

        public static UiMetrics Read(bool touch)
        {
            float width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
            float layoutHeight = touch ? (width / height >= 1.6f ? 390f : 600f) : 720f;
            float scale = height / layoutHeight;
            var safe = Screen.safeArea;
            if (safe.width < 1f || safe.height < 1f) safe = new Rect(0f, 0f, width, height);
            return new UiMetrics
            {
                Width = width / scale,
                Height = layoutHeight,
                Scale = scale,
                Left = safe.xMin / scale,
                Right = (width - safe.xMax) / scale,
                Bottom = safe.yMin / scale,
                Top = (height - safe.yMax) / scale,
                Touch = touch
            };
        }

        public bool Equals(UiMetrics o) =>
            Width == o.Width && Height == o.Height && Scale == o.Scale && Left == o.Left && Right == o.Right && Top == o.Top && Bottom == o.Bottom && Touch == o.Touch;

        public override bool Equals(object obj) => obj is UiMetrics other && Equals(other);
        public override int GetHashCode() => Width.GetHashCode() ^ Scale.GetHashCode();
    }
}
