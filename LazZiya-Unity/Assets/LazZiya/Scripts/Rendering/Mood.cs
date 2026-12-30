using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    public enum MoodKind
    {
        Day,    // gündüz
        Dusk,   // akşam
        Night   // gece, rain
    }

    /// <summary>A time of day: sky, sun, fog and how wet the streets are. Values are the original's presets.</summary>
    public sealed class Mood
    {
        public Color Top, Horizon, Glow, Sun, HemiSky, HemiGround, Fog;
        public Vector3 SunDirection;   // towards the sun, Unity axes
        public float Cloud, SunIntensity, HemiIntensity, FogDensity, Wet, Rain, Night, Environment, Exposure;

        static readonly Mood DayMood = new Mood
        {
            Top = Palette.Rgb(0x7f8f9e), Horizon = Palette.Rgb(0xc3c6c4), Glow = Palette.Rgb(0x4a4438), Cloud = .8f,
            SunDirection = new Vector3(.5f, .62f, -.4f).normalized, Sun = Palette.Rgb(0xfff0d8), SunIntensity = 2.6f,
            HemiSky = Palette.Rgb(0xc2d0dc), HemiGround = Palette.Rgb(0x7e7569), HemiIntensity = 2.5f,
            Fog = Palette.Rgb(0xb4b7b5), FogDensity = .0062f, Wet = .25f, Rain = 0f, Night = .12f, Environment = .9f, Exposure = .92f
        };

        static readonly Mood DuskMood = new Mood
        {
            Top = Palette.Rgb(0x3a4a62), Horizon = Palette.Rgb(0xb08a72), Glow = Palette.Rgb(0xb4683a), Cloud = .9f,
            SunDirection = new Vector3(-.72f, .24f, -.5f).normalized, Sun = Palette.Rgb(0xffb27a), SunIntensity = 2.6f,
            HemiSky = Palette.Rgb(0x93a3bd), HemiGround = Palette.Rgb(0x6a5a50), HemiIntensity = 2.3f,
            Fog = Palette.Rgb(0x84716a), FogDensity = .0074f, Wet = .62f, Rain = 0f, Night = .62f, Environment = .8f, Exposure = 1f
        };

        static readonly Mood NightMood = new Mood
        {
            Top = Palette.Rgb(0x070b13), Horizon = Palette.Rgb(0x1b2430), Glow = Palette.Rgb(0x10151d), Cloud = .7f,
            SunDirection = new Vector3(-.4f, .72f, .45f).normalized, Sun = Palette.Rgb(0x8fa9d8), SunIntensity = 1.7f,
            HemiSky = Palette.Rgb(0x5f7699), HemiGround = Palette.Rgb(0x3d3631), HemiIntensity = 2.7f,
            Fog = Palette.Rgb(0x141b25), FogDensity = .0105f, Wet = 1f, Rain = 1f, Night = 1f, Environment = .6f, Exposure = 1.2f
        };

        public static Mood Of(MoodKind kind) => kind == MoodKind.Day ? DayMood : kind == MoodKind.Dusk ? DuskMood : NightMood;
    }

    /// <summary>Applies a mood to the scene and feeds the shared shader globals.</summary>
    public sealed class Atmosphere
    {
        // every scrolling effect (rain, clouds, water) repeats without a seam after this many seconds
        const float ClockPeriod = 27500f;

        readonly Light sun;
        readonly Material lamp;
        Mood mood = Mood.Of(MoodKind.Dusk);

        public MoodKind Kind { get; private set; } = MoodKind.Dusk;
        public float Wet => mood.Wet;
        public float Night => mood.Night;
        public float Rain => mood.Rain;
        public float Exposure => mood.Exposure;
        public float Clock { get; private set; }

        public Atmosphere(Light sun)
        {
            this.sun = sun;
            lamp = ResourceBank.Material("Lamp");
            var sky = ResourceBank.Material("Sky");
            if (sky != null) RenderSettings.skybox = sky;
            var noise = ResourceBank.Load<Texture>("City/noise");
            if (noise != null) Shader.SetGlobalTexture(ShaderIds.Noise, noise);
            Shader.SetGlobalFloat(ShaderIds.ReflOn, 0f);
            Shader.SetGlobalFloat(ShaderIds.Clock, 0f);
        }

        static void SetLinear(int id, Color color, float scale = 1f)
        {
            var c = color.linear;
            Shader.SetGlobalVector(id, new Vector4(c.r * scale, c.g * scale, c.b * scale, 1f));
        }

        public void Set(MoodKind kind)
        {
            Kind = kind;
            mood = Mood.Of(kind);
            var m = mood;

            Shader.SetGlobalFloat(ShaderIds.Wet, m.Wet);
            Shader.SetGlobalFloat(ShaderIds.Night, m.Night);
            Shader.SetGlobalFloat(ShaderIds.Emis, StreetLights.Glow(m.Night));
            Shader.SetGlobalFloat(ShaderIds.EnvIntensity, m.Environment);
            SetLinear(ShaderIds.SkyTop, m.Top);
            SetLinear(ShaderIds.SkyHorizon, m.Horizon);
            SetLinear(ShaderIds.SkyGlow, m.Glow);
            Shader.SetGlobalVector(ShaderIds.SkyDir, new Vector4(m.SunDirection.x, m.SunDirection.y, m.SunDirection.z, m.Cloud));
            float hemi = m.HemiIntensity / Mathf.PI;
            SetLinear(ShaderIds.HemiSky, m.HemiSky, hemi);
            SetLinear(ShaderIds.HemiGround, m.HemiGround, hemi);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = m.HemiSky * hemi;
            RenderSettings.ambientEquatorColor = Color.Lerp(m.HemiSky, m.HemiGround, .5f) * hemi;
            RenderSettings.ambientGroundColor = m.HemiGround * hemi;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = m.Fog;
            RenderSettings.fogDensity = m.FogDensity;

            if (sun != null)
            {
                sun.color = m.Sun;
                sun.intensity = m.SunIntensity / Mathf.PI;
                sun.transform.rotation = Quaternion.LookRotation(-m.SunDirection, Vector3.up);
                RenderSettings.sun = sun;
            }
            if (lamp != null) lamp.SetFloat(ShaderIds.EmissionStrength, 3f * MathX.SStep(.3f, .8f, m.Night));
        }

        public void Tick(float dt)
        {
            Clock = Mathf.Repeat(Clock + dt, ClockPeriod);
            Shader.SetGlobalFloat(ShaderIds.Clock, Clock);
        }
    }
}
