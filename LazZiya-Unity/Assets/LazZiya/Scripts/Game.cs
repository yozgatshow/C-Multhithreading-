using System.Collections;
using UnityEngine;

namespace LazZiya
{
    public enum GameMode
    {
        Loading,
        Title,
        Story,
        Play,
        Paused,
        Map,
        Dead     // Ziya lies in the street, the world goes on
    }

    /// <summary>
    /// The only component in the scene. It owns all parts of the game, decides which mode it is in
    /// and calls everything once per frame in a fixed order.
    /// </summary>
    public sealed partial class Game : MonoBehaviour
    {
        const int PlayFrameRate = 60, MenuFrameRate = 30;
        const float LongestFrame = .05f, LongestStep = .026f;
        const float CarViewDistance = 150f;

        // services
        public GameSettings Settings { get; private set; }
        public GameInput Input { get; private set; }
        public RenderSetup Render { get; private set; }
        public AudioDirector Audio { get; private set; }
        public Timers Timers { get; } = new Timers();

        // the town and everybody in it
        public City City { get; private set; }
        public Atmosphere Atmosphere { get; private set; }
        public StreetLights Lights { get; private set; }
        public Effects Fx { get; private set; }
        public CarFleet Fleet { get; private set; }
        public People People { get; private set; }
        public Police Police { get; private set; }
        public Population Population { get; private set; }
        public CombatSystem Combat { get; private set; }

        // the player and his affairs
        public PlayerController Player { get; private set; }
        public CameraRig Camera { get; private set; }
        public MissionRunner Missions { get; private set; }
        public Blips Blips { get; private set; }
        public Shops Shops { get; private set; }

        // the interface
        public Hud Hud { get; private set; }
        public Screens Screens { get; private set; }
        TouchControls controls;
        KeyCommands keys;
        UiMetrics metrics;

        public GameMode Mode { get; private set; } = GameMode.Loading;
        /// <summary>Seconds of play; stands still in menus.</summary>
        public float Clock { get; private set; }
        /// <summary>Real time since the last frame, without the long gaps.</summary>
        public float FrameTime { get; private set; }
        public int Money { get; private set; }

        LaneDriver laneDriver;
        readonly Routine loading = new Routine(), recovery = new Routine();
        bool firstFrame;

        bool InGame => Mode == GameMode.Play || Mode == GameMode.Dead;

        /* ---------- every frame ---------- */

        void Update()
        {
            float real = Time.unscaledDeltaTime;
            FrameTime = Mathf.Min(real, .1f);
            UpdateLayout();
            if (Mode == GameMode.Loading)
            {
                Load();
                return;
            }

            keys.Update();
            Input.Poll(Mode == GameMode.Play, metrics.Scale);
            controls.SetVisible(Mode != GameMode.Dead);
            if (Mode == GameMode.Play) controls.Update();
            if (InGame) PlayFrame(real);

            // what does not stand still in menus
            Missions.Advance(false);
            recovery.Advance(false);
            Timers.Tick(FrameTime);
            Audio.Tick(FrameTime);
            Hud.UpdateOverlays(FrameTime);
        }

        void PlayFrame(float real)
        {
            float dt = firstFrame ? 1f / 60f : Mathf.Min(LongestFrame, real);
            int steps = dt > LongestStep ? 2 : 1;
            for (int i = 0; i < steps && InGame; i++) Step(dt / steps);

            var player = Player.Human;
            Camera.Update(dt);
            Atmosphere.Tick(dt);
            Lights.Update(dt, player.Pos, Atmosphere.Night);
            Fx.Update(dt, Camera.Position);
            Render.UpdateReflection(Atmosphere.Wet);
            Hud.Update();

            Fleet.SyncWheels();
            Fx.UpdateShadows(People.Humans, Fleet.Cars);
            City.Props.Render(Camera.Position, RenderSettings.fogDensity);
            Fleet.Render();
            Fx.Shadows.Render();

            if (!firstFrame && real < .4f) Render.Adapt(real);
            firstFrame = false;
        }

        /// <summary>One step of the game's rules.</summary>
        void Step(float dt)
        {
            Clock += dt;
            var player = Player.Human;
            if (!player.Dead) Player.Update(dt);

            var cars = Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i];
                if (car.Driver != null && !car.DrivenByPlayer)
                {
                    if (car.Driver.Cop) Police.Drive(car, dt);
                    else if (car.Driver.HasLane) laneDriver.Drive(car, dt);
                }
                car.Update(dt);
            }
            Fleet.ResolvePairs();
            for (int i = 0; i < cars.Count; i++)
            {
                cars[i].Sync();
                cars[i].SetVisible(Vector3.Distance(cars[i].Position, Camera.Position) < CarViewDistance);
            }

            People.Update(dt);
            Fx.Headlight.Beam(player.Car, player.Car != null && !player.Car.Dead && Atmosphere.Night > .4f);
            Police.Update(dt);
            Population.Update(dt);
            Shops.Update();
            Hud.Step(dt);
            Player.FadeHurt(dt);
            Blips.Update(player.Pos, Camera.Position);
            Missions.Advance(true);
        }

        void UpdateLayout()
        {
            var now = UiMetrics.Read(Input.Touch);
            if (now.Equals(metrics)) return;
            metrics = now;
            Screens.Layout(now);
            Hud?.Layout(now);
            controls?.Layout(now);
        }

        /* ---------- modes ---------- */

        public void SetMode(GameMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            firstFrame = true;
            if (mode != GameMode.Play)
            {
                Input.ReleaseAll();
                controls.ReleaseAll();
            }
            Input.SetCursor(InGame);
            Screens.Show(mode);
            Hud.SetVisible(InGame);
            if (!InGame)
            {
                Audio.EngineOff();
                Audio.Siren(-1f);
            }
            Audio.Suspend(mode == GameMode.Paused);
            Render.SetWorldVisible(InGame);
            Application.targetFrameRate = InGame ? PlayFrameRate : MenuFrameRate;
        }

        public void Pause()
        {
            if (Mode == GameMode.Play) SetMode(GameMode.Paused);
        }

        public void Resume()
        {
            if (Mode == GameMode.Paused) SetMode(GameMode.Play);
        }

        public void OpenMap()
        {
            if (Mode == GameMode.Play) SetMode(GameMode.Map);
        }

        public void CloseMap()
        {
            if (Mode == GameMode.Map) SetMode(GameMode.Play);
        }

        /// <summary>The app went to the background: a call, the notification centre, another app.</summary>
        void OnApplicationFocus(bool focused)
        {
            if (!focused) Pause();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Pause();
        }

        /* ---------- rules that concern everybody ---------- */

        /// <summary>From the title page: a new story or the saved one.</summary>
        public void StartGame(bool resume)
        {
            if (Mode != GameMode.Title) return;
            Audio.Begin();
            Audio.Click();
            var save = resume ? SaveGame.Load() : null;
            if (save != null) Restore(save);
            Shops.RefreshBlips();
            SetMode(GameMode.Play);
            if (save == null) Missions.Begin(0);
            else Hud.Note(Missions.Completed < MissionRunner.Count ? "Yeni görev kulübün kapısında" : "Karaliman senin", 4f);
        }

        void Restore(SaveGame save)
        {
            Missions.Completed = Mathf.Clamp(save.missions, 0, MissionRunner.Count);
            Money = Mathf.Max(0, save.money);
            var arsenal = Player.Arsenal;
            arsenal.Tommy.Loaded = Mathf.Clamp(save.tommyMagazine, 0, GunSpec.Of(GunKind.Tommy).Magazine);
            arsenal.Tommy.Spare = Mathf.Max(0, save.tommyReserve);
            arsenal.Revolver.Loaded = Mathf.Clamp(save.revolverMagazine, 0, GunSpec.Of(GunKind.Revolver).Magazine);
            arsenal.Revolver.Spare = Mathf.Max(0, save.revolverReserve);
        }

        public void Save()
        {
            var arsenal = Player.Arsenal;
            new SaveGame
            {
                missions = Missions.Completed, money = Money,
                tommyMagazine = arsenal.Tommy.Loaded, tommyReserve = arsenal.Tommy.Spare,
                revolverMagazine = arsenal.Revolver.Loaded, revolverReserve = arsenal.Revolver.Spare
            }.Store();
        }

        /// <summary>Money in, or out with a negative amount.</summary>
        public void Pay(int amount)
        {
            Money += amount;
            if (amount > 0) Audio.Cash();
        }

        public void LoseMoney(int amount) => Money = Mathf.Max(0, Money - amount);

        public void SetMood(MoodKind mood)
        {
            Atmosphere.Set(mood);
            Audio.SetRain(Atmosphere.Rain);
            Fx.Rain.SetStrength(Atmosphere.Rain);
            Render.SetExposure(Atmosphere.Exposure);
        }

        public void OnPlayerDown()
        {
            SetMode(GameMode.Dead);
            Missions.Abort("Vuruldun");
            Audio.EngineOff();
            Audio.Fail();
            Hud.Banner("Vuruldun", "Doktor iyi bir adam, sadece biraz pahalı");
            recovery.Start(Player.Recover());
        }

        /* ---------- settings ---------- */

        public void SetQuality(QualityTier tier)
        {
            if (tier == Settings.Tier) return;
            Settings.SetTier(tier);
            ApplyQuality();
            City.Props.Freeze(Settings.Profile.SmallPropShadows, noReflectLayer);
        }

        void ApplyQuality()
        {
            var profile = Settings.Profile;
            Render.ApplyTier(Settings.Tier, profile);
            Render.SetExposure(Atmosphere.Exposure);
            Lights.SetLightCount(profile.StreetLights);
            Fx.Rain.SetDropCount(profile.RainDrops);
        }

        public void SetMuted(bool muted)
        {
            Settings.SetMuted(muted);
            Audio.SetMuted(muted);
        }
    }
}
