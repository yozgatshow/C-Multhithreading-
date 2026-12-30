using UnityEngine;

namespace LazZiya
{
    /// <summary>Same order as the quality levels in ProjectSettings.</summary>
    public enum QualityTier
    {
        Fast = 0,
        Balanced = 1,
        Best = 2
    }

    /// <summary>What a quality tier switches on. The numbers follow the original's three presets.</summary>
    public sealed class QualityProfile
    {
        public bool Reflections;
        public bool Bloom;
        public int StreetLights;
        public int RainDrops;
        public float Crowd;
        public bool SmallPropShadows;

        public static QualityProfile For(QualityTier tier)
        {
            switch (tier)
            {
                case QualityTier.Best:
                    return new QualityProfile { Reflections = true, Bloom = true, StreetLights = 6, RainDrops = 2600, Crowd = 1f, SmallPropShadows = true };
                case QualityTier.Balanced:
                    return new QualityProfile { Reflections = false, Bloom = true, StreetLights = 4, RainDrops = 1300, Crowd = .75f, SmallPropShadows = false };
                default:
                    return new QualityProfile { Reflections = false, Bloom = false, StreetLights = 3, RainDrops = 1300, Crowd = .5f, SmallPropShadows = false };
            }
        }
    }

    /// <summary>Player preferences that survive between sessions.</summary>
    public sealed class GameSettings
    {
        const string TierKey = "lazziya-q";
        const string SensitivityKey = "lazziya-sens";
        const string MutedKey = "lazziya-mute";

        public const float MinSensitivity = .4f;
        public const float MaxSensitivity = 2.2f;

        public QualityTier Tier { get; private set; }
        public QualityProfile Profile { get; private set; }
        public float Sensitivity { get; private set; }
        public bool Muted { get; private set; }

        public GameSettings()
        {
            int stored = PlayerPrefs.GetInt(TierKey, (int)QualityTier.Best);
            Tier = (QualityTier)Mathf.Clamp(stored, 0, 2);
            Profile = QualityProfile.For(Tier);
            Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 1f), MinSensitivity, MaxSensitivity);
            Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
        }

        public void SetTier(QualityTier tier)
        {
            Tier = tier;
            Profile = QualityProfile.For(tier);
            PlayerPrefs.SetInt(TierKey, (int)tier);
            PlayerPrefs.Save();
        }

        public void SetSensitivity(float value)
        {
            Sensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            PlayerPrefs.SetInt(MutedKey, muted ? 1 : 0);
        }
    }
}
