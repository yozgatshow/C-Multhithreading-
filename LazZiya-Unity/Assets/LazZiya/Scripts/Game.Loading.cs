using System;
using System.Collections;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Start-up: finds the camera and the sun, loads the files and puts the parts together.</summary>
    public sealed partial class Game
    {
        const string NoReflectLayer = "NoReflect";
        const int NoReflectFallback = 8;
        const float LoadingSlice = .012f;   // work per frame while the bar moves

        static readonly string[] CityMaterials =
        {
            "Facade_A", "Facade_B", "Facade_C", "Facade_D", "Cobble", "Slab", "Quay", "Park", "Path", "Water", "Stone", "ParkStone", "Bronze", "Rail",
            "SignAtlas", "SignBoard", "Prop", "Awning", "Lamp"
        };
        static readonly string[] Models =
        {
            "Vehicles/Sedan", "Vehicles/SedanL", "Vehicles/Police", "Vehicles/Truck", "Vehicles/Wheel", "Vehicles/WheelL",
            "Props/Lampost", "Props/Tree", "Props/Crane", "Props/Ship", "Props/Tommy", "Props/Revolver", "Props/MoneyBag"
        };

        int noReflectLayer;

        void Awake()
        {
            // the editor may keep static fields between two runs
            ResourceBank.Reset();
            UiArt.Reset();
            Application.targetFrameRate = PlayFrameRate;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            AudioListener.pause = false;

            noReflectLayer = LayerMask.NameToLayer(NoReflectLayer);
            if (noReflectLayer < 0) noReflectLayer = NoReflectFallback;
            Settings = new GameSettings();
            Input = new GameInput();
            Render = new RenderSetup(FindCamera(), transform, noReflectLayer);
            Render.SetWorldVisible(false);
            Screens = new Screens(this, transform);
            UpdateLayout();
            Screens.Show(GameMode.Loading);
            loading.Start(LoadEverything());
        }

        static Camera FindCamera()
        {
            var camera = UnityEngine.Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
            }
            if (camera.GetComponent<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
            return camera;
        }

        static Light FindSun()
        {
            var named = GameObject.Find("Gunes");
            var sun = named != null ? named.GetComponent<Light>() : null;
            if (sun != null) return sun;
            sun = new GameObject("Gunes").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .85f;
            return sun;
        }

        void Load()
        {
            float start = Time.realtimeSinceStartup;
            try
            {
                do loading.Advance(true);
                while (loading.Active && !waitForPicture && Time.realtimeSinceStartup - start < LoadingSlice);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                loading.Stop();
                Screens.Title.ShowError("Oyun açılamadı. Uygulamayı kapatıp yeniden aç.");
            }
        }

        /// <summary>Set while every step of the loading needs a drawn frame of its own.</summary>
        bool waitForPicture;

        IEnumerator LoadEverything()
        {
            waitForPicture = true;
            yield return null; // the title picture comes first
            yield return null;
            waitForPicture = false;

            var title = Screens.Title;
            float done = 0f, all = CityMaterials.Length + Models.Length;
            foreach (string name in CityMaterials)
            {
                ResourceBank.Material(name);
                title.SetProgress(.35f * ++done / all, "Yükleniyor");
                yield return null;
            }
            foreach (string path in Models)
            {
                ResourceBank.Parts(path);
                title.SetProgress(.35f * ++done / all, null);
                yield return null;
            }
            Audio = new AudioDirector(transform);
            Audio.SetMuted(Settings.Muted);
            title.SetProgress(.45f, "Şehir kuruluyor");
            yield return null;

            City = new City(transform);
            yield return new CityBuilder(City, noReflectLayer).Build(p => title.SetProgress(.45f + .4f * p, null), Settings.Profile.SmallPropShadows);
            var map = CityMap.Draw(City);
            yield return null;

            PutTogether(map);
            Player.Spawn();
            SetMood(MoodKind.Dusk);
            title.SetProgress(.88f, null);
            yield return null;
            yield return Rehearse(p => title.SetProgress(.88f + .12f * p, null));

            Step(1f / 60f);
            Camera.Update(.5f);
            Lights.Update(.3f, Player.Human.Pos, Atmosphere.Night);
            var save = SaveGame.Load();
            title.SetReady(true, save == null ? null : save.missions >= MissionRunner.Count ? "Şehre dön" : "Devam et: " + Missions.TitleOf(save.missions));
            SetMode(GameMode.Title);
        }

        void PutTogether(Texture2D map)
        {
            Atmosphere = new Atmosphere(FindSun());
            Fx = new Effects(transform, noReflectLayer);
            Lights = new StreetLights(City, transform, noReflectLayer);
            Fleet = new CarFleet(City.Collision, Fx, Audio, Atmosphere, transform);
            People = new People(this, transform);
            Police = new Police(this);
            Population = new Population(this);
            Combat = new CombatSystem(this);
            laneDriver = new LaneDriver(this);
            Camera = new CameraRig(this, Render.Camera);
            Blips = new Blips(Fx.Beacons);
            Shops = new Shops(this);
            Missions = new MissionRunner(this);
            Player = new PlayerController(this);
            Hud = new Hud(this, transform, map);
            Hud.SetVisible(false);
            controls = new TouchControls(this, Hud);
            keys = new KeyCommands(this);
            Screens.AddGamePages(map);
            Hud.Layout(metrics);
            controls.Layout(metrics);
            Fleet.OnExploded = Combat.OnCarExploded;
            Fleet.OnCollision = Combat.OnCarsCollided;
            ApplyQuality();
        }

        /// <summary>
        /// Shows one of everything behind the title picture. The graphics driver prepares a material when it is
        /// drawn for the first time, and this way that does not happen in the middle of the first gunfight.
        /// </summary>
        IEnumerator Rehearse(Action<float> progress)
        {
            waitForPicture = true;
            Render.SetWorldVisible(true);
            SetMood(MoodKind.Night);
            var player = Player.Human;
            Camera.Update(1f);
            string[] types = { HumanTypes.Goon, HumanTypes.Enemy, HumanTypes.Boss, HumanTypes.Cop, HumanTypes.Man, HumanTypes.Gent, HumanTypes.Woman };
            CarKind[] cars = { CarKind.TownCar, CarKind.Police, CarKind.Truck };
            Vector3 stage = player.Pos + Vector3.back * 6f;
            float done = 0f, all = types.Length + cars.Length + 2;
            for (int i = 0; i < types.Length; i++)
            {
                People.Spawn(HumanKind.Npc, types[i], stage.x + (i - 3) * .9f, stage.z, 0f, i % 2 == 0 ? GunKind.Tommy : GunKind.Revolver);
                Draw();
                progress(++done / all);
                yield return null;
            }
            for (int i = 0; i < cars.Length; i++)
            {
                Fleet.Create(cars[i], stage.x + (i - 1) * 7f, stage.z - 5f, MathX.HalfPi).Lights = true;
                Draw();
                progress(++done / all);
                yield return null;
            }
            var beacon = Fx.Beacons.Take(Vector3.one);
            beacon.transform.position = stage + Vector3.up * 1.45f;
            Fx.Guns.Flash(stage + Vector3.up);
            Fx.Guns.Trace(stage, stage + Vector3.right * 5f);
            Fx.Particles.Sparks(stage + Vector3.up);
            Draw();
            progress(++done / all);
            yield return null;
            Draw();
            yield return null;

            Fx.Beacons.Return(beacon);
            Fx.Particles.Clear();
            for (int i = People.Humans.Count - 1; i >= 0; i--)
                if (People.Humans[i] != player) People.Remove(People.Humans[i]);
            for (int i = Fleet.Cars.Count - 1; i >= 0; i--)
                if (Fleet.Cars[i] != Player.OwnCar) Fleet.Remove(Fleet.Cars[i]);
            SetMood(MoodKind.Dusk);
            progress(1f);
            waitForPicture = false;
        }

        /// <summary>A frame of the standing world.</summary>
        void Draw()
        {
            const float dt = 1f / 60f;
            People.Update(0f);
            foreach (var car in Fleet.Cars) car.Sync();
            Fx.Update(dt, Camera.Position);
            Lights.Update(1f, Player.Human.Pos, Atmosphere.Night);
            Render.UpdateReflection(Atmosphere.Wet);
            Fleet.SyncWheels();
            Fx.UpdateShadows(People.Humans, Fleet.Cars);
            City.Props.Render(Camera.Position, 0f);
            Fleet.Render();
            Fx.Shadows.Render();
        }

        void OnDestroy()
        {
            loading.Stop();
            recovery.Stop();
            Missions?.Dispose();
            Render?.Dispose();
        }
    }
}
