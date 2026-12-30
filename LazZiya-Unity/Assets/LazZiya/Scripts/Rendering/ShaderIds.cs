using UnityEngine;

namespace LazZiya
{
    /// <summary>Property ids shared between the game code and the shaders.</summary>
    public static class ShaderIds
    {
        public static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        public static readonly int EmissionStrength = Shader.PropertyToID("_EmissionStrength");
        public static readonly int Opacity = Shader.PropertyToID("_Opacity");

        public static readonly int Wet = Shader.PropertyToID("_LZ_Wet");
        public static readonly int Night = Shader.PropertyToID("_LZ_Night");
        public static readonly int Clock = Shader.PropertyToID("_LZ_Time");
        public static readonly int Emis = Shader.PropertyToID("_LZ_Emis");
        public static readonly int Noise = Shader.PropertyToID("_LZ_Noise");
        public static readonly int ReflOn = Shader.PropertyToID("_LZ_ReflOn");
        public static readonly int ReflTex = Shader.PropertyToID("_LZ_ReflTex");
        public static readonly int ReflMatrix = Shader.PropertyToID("_LZ_ReflMatrix");
        public static readonly int SkyTop = Shader.PropertyToID("_LZ_SkyTop");
        public static readonly int SkyHorizon = Shader.PropertyToID("_LZ_SkyHor");
        public static readonly int SkyGlow = Shader.PropertyToID("_LZ_SkyGlow");
        public static readonly int SkyDir = Shader.PropertyToID("_LZ_SkyDir");
        public static readonly int HemiSky = Shader.PropertyToID("_LZ_HemiSky");
        public static readonly int HemiGround = Shader.PropertyToID("_LZ_HemiGround");
        public static readonly int EnvIntensity = Shader.PropertyToID("_LZ_EnvInt");
    }

    /// <summary>Colours written as 0xRRGGBB, like the original's hex values.</summary>
    public static class Palette
    {
        public static readonly Color Ink = Rgb(0xefe6d2);
        public static readonly Color Dim = Rgb(0xb9ae99);
        public static readonly Color Red = Rgb(0xb3262c);
        public static readonly Color Night = Rgb(0x120d0b);
        public static readonly Color Dark = Rgb(0x1a1310);

        public static Color Rgb(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);

        /// <summary>
        /// A translucent colour of the original page. A browser mixes the stored values, Unity mixes light, so with the
        /// same opacity light colours come out too strong and dark ones too weak. This finds the opacity that gives
        /// the page's result over a background of the given brightness.
        /// </summary>
        public static Color Glass(int hex, float opacity, float background = .3f)
        {
            var color = Rgb(hex);
            var back = new Color(background, background, background);
            Vector3 from = Light(back), way = Light(color) - from, wanted = Light(Color.Lerp(back, color, opacity)) - from;
            color.a = Mathf.Clamp01(Vector3.Dot(wanted, way) / Mathf.Max(1e-6f, Vector3.Dot(way, way)));
            return color;
        }

        static Vector3 Light(Color color)
        {
            color = color.linear;
            return new Vector3(color.r, color.g, color.b);
        }
    }
}
