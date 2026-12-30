using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// Shapes and fonts of the interface. The shapes are painted at start-up from distance functions,
    /// which keeps thin borders sharp on every screen density.
    /// </summary>
    public static class UiArt
    {
        const float Density = 4f;   // texels per layout pixel

        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        /// <summary>Display face of the titles.</summary>
        public static Font Display => FontNamed("Limelight-Regular");
        public static Font Medium => FontNamed("BarlowCondensed-Medium");
        public static Font SemiBold => FontNamed("BarlowCondensed-SemiBold");
        public static Font Bold => FontNamed("BarlowCondensed-Bold");

        static Font FontNamed(string name)
        {
            if (Fonts.TryGetValue(name, out var font) && font != null) return font;
            font = ResourceBank.Load<Font>("Fonts/" + name);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return Fonts[name] = font;
        }

        /// <summary>Filled rectangle with round corners, stretchable. With half the size as radius it is a disc.</summary>
        public static Sprite Fill(float radius) => Sliced("fill" + radius, radius, (x, y) => RoundBox(x, y, radius));

        /// <summary>A disc to be scaled as a whole, for the dots on the maps.</summary>
        public static Sprite Disc => Fill(16f);

        /// <summary>Only the outline of the same shape.</summary>
        public static Sprite Frame(float radius, float border) =>
            Sliced("frame" + radius + "/" + border, radius, (x, y) => Mathf.Max(RoundBox(x, y, radius), -RoundBox(x, y, radius) - border));

        /// <summary>Distance to a round box of one unit more than its corners need.</summary>
        static float RoundBox(float x, float y, float radius)
        {
            float qx = Mathf.Abs(x) - .5f, qy = Mathf.Abs(y) - .5f;
            return MathX.Hypot(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        static Sprite Sliced(string key, float radius, Func<float, float, float> distance)
        {
            if (Sprites.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            float half = radius + .5f + 1f / Density;
            int size = Mathf.CeilToInt(half * 2f * Density), border = size / 2 - 1;
            var texture = Paint(size, size, (px, py) =>
            {
                float x = (px + .5f - size * .5f) / Density, y = (py + .5f - size * .5f) / Density;
                return Mathf.Clamp01(.5f - distance(x, y) * Density);
            });
            // the transparent rim of one texel is part of the corner, so shapes end up a quarter pixel smaller
            sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f * Density, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            return Sprites[key] = sprite;
        }

        /// <summary>The five pointed star of the wanted level.</summary>
        public static Sprite Star => Polygon("star", new[]
        {
            new Vector2(.5f, 1f), new Vector2(.62f, .64f), new Vector2(1f, .64f), new Vector2(.69f, .42f), new Vector2(.81f, .05f),
            new Vector2(.5f, .28f), new Vector2(.19f, .05f), new Vector2(.31f, .42f), new Vector2(0f, .64f), new Vector2(.38f, .64f)
        });

        /// <summary>The player on the map, pointing up.</summary>
        public static Sprite Arrow => Polygon("arrow", new[] { new Vector2(.5f, 1f), new Vector2(.9f, 0f), new Vector2(.5f, .2f), new Vector2(.1f, 0f) });

        static Sprite Polygon(string key, Vector2[] corners)
        {
            if (Sprites.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            const int size = 96, samples = 4;
            var texture = Paint(size, size, (px, py) =>
            {
                int inside = 0;
                for (int i = 0; i < samples; i++)
                for (int j = 0; j < samples; j++)
                    if (Contains(corners, (px + (i + .5f) / samples - 2f) / (size - 4f), (py + (j + .5f) / samples - 2f) / (size - 4f))) inside++;
                return inside / (float)(samples * samples);
            });
            return Sprites[key] = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        static bool Contains(Vector2[] corners, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
                if (corners[i].y > y != corners[j].y > y && x < (corners[j].x - corners[i].x) * (y - corners[i].y) / (corners[j].y - corners[i].y) + corners[i].x)
                    inside = !inside;
            return inside;
        }

        /// <summary>A strip whose opacity follows a function of 0..1, left to right or bottom to top.</summary>
        public static Sprite Gradient(string key, bool vertical, Func<float, float> alpha)
        {
            if (Sprites.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            const int length = 128;
            int w = vertical ? 4 : length, h = vertical ? length : 4;
            var texture = Paint(w, h, (x, y) => alpha((vertical ? y : x) / (length - 1f)));
            return Sprites[key] = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
        }

        /// <summary>Red rim after a hit: weak in the middle, strong at the edges.</summary>
        public static Sprite HurtRim
        {
            get
            {
                if (Sprites.TryGetValue("hurt", out var sprite) && sprite != null) return sprite;
                const int size = 64;
                var texture = Paint(size, size, (px, py) =>
                {
                    float x = (px + .5f) / size - .5f, y = (py + .5f) / size - .5f;
                    return 1f - .75f * MathX.SStep(.95f, .28f, MathX.Hypot(x * 1.05f, y));
                });
                return Sprites["hurt"] = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero);
            }
        }

        static Texture2D Paint(int width, int height, Func<int, int, float> alpha)
        {
            var texels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                texels[y * width + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255f + .5f));
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Arayüz şekli" };
            texture.SetPixels32(texels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Forgets everything; needed when the editor reuses the domain between runs.</summary>
        public static void Reset()
        {
            Sprites.Clear();
            Fonts.Clear();
        }
    }
}
