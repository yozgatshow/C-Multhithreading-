using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>The symbols on the transport buttons. They are drawn, because these characters look different in every font.</summary>
    internal static class TransportIcons
    {
        /// <summary>Draws a symbol into an element, in the text colour of that element.</summary>
        public static void Attach(VisualElement element, Action<Painter2D, float> draw)
        {
            element.generateVisualContent += context =>
            {
                context.painter2D.fillColor = element.resolvedStyle.color;
                draw(context.painter2D, element.contentRect.width);
            };
        }

        public static void DrawPlay(Painter2D painter, float size) => FillTriangle(painter, 0.12f * size, 0.95f * size, size);

        public static void DrawPause(Painter2D painter, float size)
        {
            FillBar(painter, 0.12f * size, 0.28f * size, size);
            FillBar(painter, 0.60f * size, 0.28f * size, size);
        }

        public static void DrawStep(Painter2D painter, float size)
        {
            FillBar(painter, 0f, 0.18f * size, size);
            FillTriangle(painter, 0.30f * size, size, size);
        }

        public static void DrawReset(Painter2D painter, float size)
        {
            FillBar(painter, 0f, 0.18f * size, size);
            FillTriangle(painter, size, 0.26f * size, size);
        }

        private static void FillTriangle(Painter2D painter, float baseX, float tipX, float size)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(baseX, 0f));
            painter.LineTo(new Vector2(tipX, 0.5f * size));
            painter.LineTo(new Vector2(baseX, size));
            painter.ClosePath();
            painter.Fill();
        }

        private static void FillBar(Painter2D painter, float x, float width, float size)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(x, 0f));
            painter.LineTo(new Vector2(x + width, 0f));
            painter.LineTo(new Vector2(x + width, size));
            painter.LineTo(new Vector2(x, size));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
