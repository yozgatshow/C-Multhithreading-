using UnityEngine;

namespace LazZiya
{
    public enum MusicTrack
    {
        None,
        Club,     // the swing quartet on story pages
        Radio,    // the same band, quietly, in the car
        Tension   // fights and chases
    }

    /// <summary>
    /// All sound output. Places in the street are heard through panning and distance only, exactly like the original,
    /// so every source is 2D and this class does the arithmetic.
    /// </summary>
    public sealed class AudioDirector
    {
        const int VoiceCount = 18;

        /// <summary>Recordings of one kind of event with their loudness and reach.</summary>
        sealed class Sound
        {
            public AudioClip[] Clips;
            public float Volume;
            public float Reach;   // metres at which the level has halved
        }

        /// <summary>A continuous sound whose level glides towards a target.</summary>
        sealed class Loop
        {
            public AudioSource Source;
            public float Volume, Target, Rate;
            public float Pitch = 1f, TargetPitch = 1f;
            public float Delay;
            public bool RestartWhenHeard;

            public void Tick(float dt)
            {
                if (Source.clip == null) return;
                if (Delay > 0f)
                {
                    Delay -= dt;
                    return;
                }
                Volume = MathX.Damp(Volume, Target, Rate, dt);
                if (Target <= 0f && Volume < .0005f)
                {
                    Volume = 0f;
                    if (Source.isPlaying) Source.Stop();
                    return;
                }
                Pitch = MathX.Damp(Pitch, TargetPitch, 14f, dt);
                Source.volume = Mathf.Clamp01(Volume);
                Source.pitch = Pitch;
                if (!Source.isPlaying && !AudioListener.pause) Source.Play();
            }
        }

        readonly Transform root;
        readonly AudioSource[] voices = new AudioSource[VoiceCount];
        readonly AudioSource interfaceVoice;
        readonly Sound tommy, revolver, boom, crash, hit, ricochet, step, click, reload, door, horn, cash, star, win, fail;
        readonly Loop engine, skid, siren, rain, wind;
        readonly Loop[] music;
        readonly float[] musicLevels = { 0f, AudioLevels.MusicClub, AudioLevels.MusicRadio, AudioLevels.MusicTension };
        int nextVoice;
        float lastCrash = -1f, clock;
        MusicTrack track;
        Vector3 ear;
        float earSin, earCos = 1f;
        bool started;

        public bool Muted { get; private set; }

        public AudioDirector(Transform parent)
        {
            root = new GameObject("Sesler").transform;
            root.SetParent(parent, false);
            for (int i = 0; i < VoiceCount; i++) voices[i] = NewSource("Ses", false);
            interfaceVoice = NewSource("Arayüz sesi", false);
            interfaceVoice.ignoreListenerPause = true;

            tommy = Load(AudioLevels.ShotTommy, 16f, "shot_tommy_1", "shot_tommy_2", "shot_tommy_3");
            revolver = Load(AudioLevels.ShotRevolver, 16f, "shot_revolver_1", "shot_revolver_2", "shot_revolver_3");
            boom = Load(AudioLevels.Boom, 26f, "boom");
            crash = Load(AudioLevels.Crash, 12f, "crash_1", "crash_2");
            hit = Load(AudioLevels.Hit, 9f, "hit_1", "hit_2");
            ricochet = Load(AudioLevels.Ricochet, 9f, "ric_1", "ric_2", "ric_3");
            step = Load(AudioLevels.Step, 9f, "step_1", "step_2", "step_3", "step_4");
            click = Load(AudioLevels.Click, 9f, "click");
            reload = Load(AudioLevels.Reload, 9f, "reload");
            door = Load(AudioLevels.Door, 9f, "door");
            horn = Load(AudioLevels.Horn, 14f, "horn");
            cash = Load(AudioLevels.Cash, 9f, "cash");
            star = Load(AudioLevels.Star, 9f, "star");
            win = Load(AudioLevels.Win, 9f, "win");
            fail = Load(AudioLevels.Fail, 9f, "fail");

            engine = NewLoop("engine_loop", 1f / .08f);
            skid = NewLoop("skid_loop", 1f / .05f);
            siren = NewLoop("siren_loop", 1f / .25f);
            rain = NewLoop("rain_loop", 1f / .6f);
            wind = NewLoop("wind_loop", 1f / .6f);
            music = new[] { null, NewLoop("music_kulup", 1f / .35f), NewLoop("music_radyo", 1f / .35f), NewLoop("music_gerilim", 1f / .35f) };
            if (music[(int)MusicTrack.Radio].Source.clip == null) music[(int)MusicTrack.Radio].Source.clip = music[(int)MusicTrack.Club].Source.clip;
            AudioListener.volume = 1f;
        }

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            return source;
        }

        static Sound Load(float volume, float reach, params string[] names)
        {
            var clips = new AudioClip[names.Length];
            for (int i = 0; i < names.Length; i++) clips[i] = ResourceBank.Load<AudioClip>("Audio/" + names[i]);
            return new Sound { Clips = clips, Volume = volume, Reach = reach };
        }

        Loop NewLoop(string name, float rate)
        {
            var source = NewSource(name, true);
            source.clip = name == "music_radyo" ? ResourceBank.LoadOptional<AudioClip>("Audio/" + name) : ResourceBank.Load<AudioClip>("Audio/" + name);
            source.volume = 0f;
            source.priority = 0;
            return new Loop { Source = source, Rate = rate };
        }

        /* ---------- control ---------- */

        /// <summary>The wind starts with the first tap, like the original's audio context.</summary>
        public void Begin()
        {
            started = true;
            wind.Target = AudioLevels.Wind;
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            AudioListener.volume = muted ? 0f : 1f;
        }

        public void Suspend(bool suspended) => AudioListener.pause = suspended;

        /// <summary>Where the camera stands and looks.</summary>
        public void Listen(Vector3 position, float yaw)
        {
            ear = position;
            earSin = Mathf.Sin(yaw);
            earCos = Mathf.Cos(yaw);
        }

        public void Tick(float dt)
        {
            if (!started) return;
            clock += dt;
            engine.Tick(dt);
            skid.Tick(dt);
            siren.Tick(dt);
            rain.Tick(dt);
            wind.Tick(dt);
            for (int i = 1; i < music.Length; i++) music[i].Tick(dt);
        }

        public void SetRain(float amount) => rain.Target = amount * AudioLevels.Rain;

        public void Music(MusicTrack next)
        {
            if (next == track) return;
            if (track != MusicTrack.None) music[(int)track].Target = 0f;
            track = next;
            if (next == MusicTrack.None) return;
            var loop = music[(int)next];
            loop.Source.Stop();
            loop.Volume = 0f;
            loop.Target = musicLevels[(int)next];
            loop.Delay = .8f; // the old tune fades out first
        }

        /// <summary>Engine note from speed and throttle, through four imaginary gears.</summary>
        public void Engine(float speed, float throttle, float slip)
        {
            float v = Mathf.Abs(speed);
            float low, high;
            if (v < 5f) { low = 0f; high = 6f; }
            else if (v < 10f) { low = 4f; high = 11f; }
            else if (v < 16f) { low = 9f; high = 17f; }
            else { low = 15f; high = 25f; }
            float revs = .28f + .72f * Mathf.Min(1f, (v - low) / (high - low));
            bool gas = throttle > 0f;
            engine.TargetPitch = (34f + revs * 58f + (gas ? 5f : 0f)) / AudioLevels.EngineRecordedAt;
            engine.Target = (.10f + .10f * revs + (gas ? .05f : 0f)) * AudioLevels.Engine;
            skid.Target = Mathf.Min(.10f, Mathf.Max(0f, slip - 2.2f) * .035f) * AudioLevels.Skid;
        }

        public void EngineOff() => engine.Target = skid.Target = 0f;

        /// <summary>Distance to the nearest patrol car, or a negative number for silence.</summary>
        public void Siren(float distance) => siren.Target = distance < 0f ? 0f : .075f / (1f + Mathf.Pow(distance / 28f, 1.5f)) * AudioLevels.Siren;

        /* ---------- one-shots ---------- */

        void Play(Sound sound, float gain, float pan)
        {
            var clip = sound.Clips[sound.Clips.Length == 1 ? 0 : Mathf.Min((int)(MathX.Rand() * sound.Clips.Length), sound.Clips.Length - 1)];
            float volume = sound.Volume * gain;
            if (clip == null || !started || volume < .002f) return;
            var voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % VoiceCount;
            voice.Stop();
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume);
            voice.panStereo = pan;
            voice.Play();
        }

        void PlayAt(Sound sound, Vector3 position, float gain = 1f)
        {
            float dx = position.x - ear.x, dz = position.z - ear.z, d = MathX.Hypot(dx, dz);
            float pan = Mathf.Clamp((dx * earCos - dz * earSin) / (d + 4f), -.85f, .85f);
            Play(sound, gain / (1f + Mathf.Pow(d / sound.Reach, 1.4f)), pan);
        }

        public void Shot(GunKind gun) => Play(gun == GunKind.Tommy ? tommy : revolver, 1f, 0f);
        public void Shot(GunKind gun, Vector3 position) => PlayAt(gun == GunKind.Tommy ? tommy : revolver, position);
        public void Boom(Vector3 position) => PlayAt(boom, position);
        public void Hit(Vector3 position) => PlayAt(hit, position);

        public void Crash(Vector3 position, float impact)
        {
            if (clock - lastCrash < .09f) return;
            lastCrash = clock;
            PlayAt(crash, position, Mathf.Min(1f, impact / 14f));
        }

        public void Ricochet(Vector3 position)
        {
            if (MathX.Chance(.5f)) PlayAt(ricochet, position);
        }

        public void Step(bool running) => Play(step, running ? 1f : AudioLevels.SoftStep, 0f);
        public void Reload() => Play(reload, 1f, 0f);
        public void Door() => Play(door, 1f, 0f);
        public void Horn() => Play(horn, 1f, 0f);
        public void Horn(Vector3 position) => PlayAt(horn, position);
        public void Cash() => Play(cash, 1f, 0f);
        public void Star() => Play(star, 1f, 0f);
        public void Win() => Play(win, 1f, 0f);
        public void Fail() => Play(fail, 1f, 0f);

        /// <summary>Button sound; also audible while everything else is paused.</summary>
        public void Click()
        {
            var clip = click.Clips[0];
            if (clip == null) return;
            interfaceVoice.clip = clip;
            interfaceVoice.volume = Mathf.Clamp01(click.Volume);
            interfaceVoice.Play();
        }
    }
}
