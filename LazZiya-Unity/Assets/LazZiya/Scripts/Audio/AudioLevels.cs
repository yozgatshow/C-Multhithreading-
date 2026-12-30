namespace LazZiya
{
    /// <summary>
    /// Mixing desk. The recordings are normalised to the same peak, so these numbers carry the loudness of the original
    /// synthesiser, measured behind its compressor. <see cref="Scale"/> leaves headroom: an audio source cannot go above 1.
    /// </summary>
    public static class AudioLevels
    {
        const float Scale = .7f;

        public const float ShotTommy = .983f * Scale, ShotRevolver = 1.385f * Scale, Boom = 1.422f * Scale, Crash = .689f * Scale;
        public const float Hit = .134f * Scale, Ricochet = .327f * Scale, Step = .067f * Scale;
        public const float Click = .079f * Scale, Reload = .122f * Scale, Door = .376f * Scale, Horn = .234f * Scale;
        public const float Cash = .151f * Scale, Star = .197f * Scale, Win = .197f * Scale, Fail = .171f * Scale;
        /// <summary>Walking compared with the recorded running step.</summary>
        public const float SoftStep = .54f;

        // continuous sounds: loudness divided by the original's gain at that moment, so its gain values can be used as they are
        public const float Engine = .118f / .15f * Scale, Skid = .042f / .07f * Scale, Siren = .081f / .075f * Scale;
        public const float Rain = .102f * Scale, Wind = .051f * Scale;
        public const float MusicClub = .434f * Scale, MusicRadio = .237f * Scale, MusicTension = .344f * Scale;

        /// <summary>Base frequency of the engine recording in Hz.</summary>
        public const float EngineRecordedAt = 63f;
    }
}
