using System.Collections;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Ziya himself: walking, driving, shooting, getting hurt and getting patched up.</summary>
    public sealed class PlayerController
    {
        const float ReloadTime = 1.25f;
        const float DeadZone = .12f;

        readonly Game game;
        readonly GameInput input;

        public readonly Arsenal Arsenal = new Arsenal();
        public Human Human { get; private set; }
        /// <summary>Ziya's own sedan in front of the club.</summary>
        public Car OwnCar { get; private set; }
        /// <summary>Strength of the red flash after a hit, fades out.</summary>
        public float HurtFlash { get; private set; }
        public bool Reloading => reloadLeft > 0f;

        float cooldown, reloadLeft;
        bool triggerHeld;
        float aimHoldUntil;
        float sinceHurt;
        float hornTime = -9f;
        int lastStep;

        public PlayerController(Game game)
        {
            this.game = game;
            input = game.Input;
        }

        public void Spawn()
        {
            var club = game.City.Places.Club.Pos;
            Human = game.People.Spawn(HumanKind.Player, HumanTypes.Ziya, club.x, club.z, MathX.Pi);
            GiveOwnCar(false);
        }

        /// <summary>Parks a fresh sedan at the kerb when the old one is lost or a new one is asked for.</summary>
        public Car GiveOwnCar(bool force)
        {
            if (OwnCar != null && !OwnCar.Removed && !OwnCar.Dead && !force) return OwnCar;
            if (OwnCar != null && !OwnCar.Removed && OwnCar != Human.Car) game.Fleet.Remove(OwnCar);
            var club = game.City.Places.Club;
            OwnCar = game.Fleet.Create(CarKind.Sedan, club.Pos.x + 1f, club.FrontZ - 7f, -MathX.HalfPi, new CarOptions { Hp = 220f, Toughness = .5f });
            OwnCar.Keep = true;
            return OwnCar;
        }

        /* ---------- every step ---------- */

        public void Update(float dt)
        {
            var move = input.Move;
            Look(dt, move);
            sinceHurt += dt;
            if (sinceHurt > 4.5f && Human.Hp < 100f) Human.Hp = Mathf.Min(100f, Human.Hp + dt * 12f);
            if (Human.Car != null) Drive(Human.Car, dt);
            else Walk(move, dt);
        }

        public void FadeHurt(float dt) => HurtFlash = Mathf.Max(0f, HurtFlash - dt * .5f);

        void Look(float dt, Vector2 move)
        {
            var camera = game.Camera;
            float speed = (Human.Car != null ? .0022f : input.Aim ? .0014f : .0023f) * game.Settings.Sensitivity * (input.Touch ? 1.5f : 1f);
            if (input.TakeLook(out float right, out float down)) camera.Turn(right * speed, -down * speed);
            else camera.IdleTime += dt;
            if (move == Vector2.zero && !input.Fire && !input.Aim) return;
            if (Human.Car == null) camera.IdleTime = 0f;
            camera.CloseUpTime = 0f;
        }

        void Drive(Car car, float dt)
        {
            float throttle = input.Throttle;
            car.SetControls(throttle, MathX.Damp(car.Steering, input.Steering, 8f, dt), input.Handbrake ? 1f : 0f);
            Shoot(dt);
            if (Human.Car != car) return; // the shot blew it up

            Human.Pos = car.ToWorld(-.33f, -.27f, -.22f);
            Human.Yaw = car.Yaw;
            Human.Vel = Vector3.zero;
            game.Camera.FollowCar(car, dt);
            game.Audio.Engine(car.ForwardSpeed, Mathf.Abs(throttle), car.Slip);
        }

        void Walk(Vector2 move, float dt)
        {
            float length = Mathf.Min(1f, move.magnitude);
            bool walking = length > DeadZone;
            bool aiming = input.Aim || input.Fire || game.Clock < aimHoldUntil;
            if (input.Fire) aimHoldUntil = game.Clock + .9f;
            float speed = aiming ? 1.9f : input.Run ? 5.5f : 3.2f * (input.Touch ? Mathf.Max(.45f, length) : 1f);
            float heading = Mathf.Atan2(move.x, move.y) + game.Camera.Yaw;
            Human.Move(walking ? Mathf.Sin(heading) * speed : 0f, walking ? Mathf.Cos(heading) * speed : 0f, dt, 10f);

            bool armed = Human.Weapon != GunKind.None;
            Human.Aim = MathX.Damp(Human.Aim, aiming && armed && !Reloading ? 1f : 0f, 14f, dt);
            Human.Pitch = game.Camera.Pitch + .02f;
            if (aiming && armed)
            {
                float yaw = game.Camera.Yaw;
                if (input.Touch)
                {
                    var target = game.Combat.FindTarget(.62f);
                    if (target.Found) yaw = Mathf.Atan2(target.Pos.x - Human.Pos.x, target.Pos.z - Human.Pos.z);
                }
                Human.Turn(yaw, 16f, dt);
            }
            else if (walking) Human.Turn(heading, 11f, dt);

            Shoot(dt);
            Footsteps();
        }

        void Footsteps()
        {
            int step = Mathf.FloorToInt(Human.Phase / MathX.Pi);
            if (step == lastStep || Human.Speed <= 1f) return;
            lastStep = step;
            game.Audio.Step(Human.Speed > 4.2f);
            if (game.Atmosphere.Wet > .5f)
                game.Fx.Puff(Human.Pos.x, Human.Pos.y + .05f, Human.Pos.z, new Puff
                {
                    Velocity = new Vector3(0f, .4f, 0f), Life = .3f, Color = new Vector3(.6f, .65f, .7f), Alpha = .16f, Size = .12f, Growth = .9f
                });
        }

        /* ---------- shooting ---------- */

        /// <summary>In the car there is always the revolver from the glove box.</summary>
        GunKind GunInHand => Human.Weapon == GunKind.None && Human.Car != null ? GunKind.Revolver : Human.Weapon;

        void Shoot(float dt)
        {
            var car = Human.Car;
            var kind = Human.Weapon != GunKind.None ? Human.Weapon : GunKind.Revolver;
            var gun = GunSpec.Of(kind);
            var ammo = Arsenal.Of(kind);
            cooldown = Mathf.Max(0f, cooldown - dt);
            if (Reloading)
            {
                reloadLeft -= dt;
                if (reloadLeft <= 0f) Arsenal.Refill(kind);
                return;
            }
            if (!input.Fire)
            {
                triggerHeld = false;
                return;
            }
            if (Human.Weapon == GunKind.None && car == null)
            {
                SelectGun(GunKind.Tommy);
                return;
            }
            // the revolver wants a click per shot, but not on a touch screen
            if (cooldown > 0f || kind == GunKind.Revolver && triggerHeld && !input.Touch && car == null) return;
            if (car == null && Human.Aim < .75f) return;
            if (ammo.Loaded <= 0)
            {
                if (ammo.Spare > 0) Reload();
                else
                {
                    if (!triggerHeld)
                    {
                        game.Audio.Click();
                        game.Hud.Note("Mermi bitti");
                    }
                    triggerHeld = true;
                }
                return;
            }

            triggerHeld = true;
            cooldown = gun.Interval;
            ammo.Loaded--;
            float spread = gun.Spread * (car != null ? 1.8f : input.Aim ? .6f : 1f) * (1f + Human.Speed * .12f);
            Vector3 dir = car != null ? AimFromCar(car, out Vector3 muzzle) : AimOnFoot(out muzzle);
            dir.Normalize();
            dir += new Vector3(MathX.Rand(-spread, spread), MathX.Rand(-spread, spread) * .8f, MathX.Rand(-spread, spread));
            dir.Normalize();

            bool tommy = kind == GunKind.Tommy;
            game.Fx.Guns.Flash(muzzle, tommy ? 1f : 1.3f);
            game.Audio.Shot(kind);
            Human.Recoil = 1f;
            game.Camera.Kick(tommy ? .0035f : .012f);
            game.Camera.AddShake(tommy ? .07f : .12f);
            game.Combat.Fire(Human, muzzle, dir, gun.Damage);
            Frighten();
        }

        /// <summary>Out of the window on the side of the target.</summary>
        Vector3 AimFromCar(Car car, out Vector3 muzzle)
        {
            var target = game.Combat.FindTarget(3.2f, 34f);
            bool right = target.Found && car.ToLocal(target.Pos.x, target.Pos.z).x > 0f;
            muzzle = car.ToWorld(right ? .95f : -.95f, 1.25f, 0f);
            if (target.Found) return new Vector3(target.Pos.x, target.Pos.y + 1.25f, target.Pos.z) - muzzle;
            var ahead = game.Camera.Forward;
            ahead.y = 0f;
            return ahead;
        }

        Vector3 AimOnFoot(out Vector3 muzzle)
        {
            muzzle = Human.Visual.Muzzle;
            var camera = game.Camera;
            var target = game.Combat.FindTarget(input.Touch ? .62f : .05f, 46f);
            Vector3 goal;
            if (target.Found)
            {
                goal = new Vector3(target.Pos.x + target.Vel.x * .04f, target.Pos.y + 1.22f, target.Pos.z);
                if (input.Touch) camera.PullTowards(target.Pos, .10f);
            }
            else
            {
                // from the eye through the crosshair, starting behind Ziya's back
                float skip = Vector3.Distance(camera.Position, Human.Center) + .3f;
                Vector3 from = camera.Position + camera.Forward * skip;
                goal = from + camera.Forward * Mathf.Max(game.Combat.Cast(from, camera.Forward, 90f, Human).Distance, 2f);
            }
            Vector3 dir = goal - muzzle;
            // a wall right in front of the gun
            var chest = new Vector3(Human.Pos.x, Human.Pos.y + 1.35f, Human.Pos.z);
            if (!game.City.Collision.LineOfSight(chest, muzzle)) muzzle = chest;
            return dir;
        }

        void Frighten()
        {
            bool heard = false;
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
            {
                var h = humans[i];
                if (h.Dead) continue;
                float d = MathX.DistXZ(h.Pos, Human.Pos);
                if (h.Kind == HumanKind.Civilian && d < 30f) h.Panic = MathX.Rand(4f, 8f);
                if (h.Kind == HumanKind.Cop && d < 40f) heard = true;
            }
            if (heard && !game.Missions.Busy) game.Police.Crime(.02f);
        }

        /* ---------- weapon actions ---------- */

        public void SelectGun(GunKind gun)
        {
            if (Human.Car != null || Human.Weapon == gun) return;
            Human.Arm(gun);
            reloadLeft = 0f;
            game.Audio.Click();
        }

        public void SwapGun() => SelectGun(Human.Weapon == GunKind.Tommy ? GunKind.Revolver : Human.Weapon == GunKind.Revolver ? GunKind.None : GunKind.Tommy);

        public void Reload()
        {
            var kind = GunInHand;
            if (kind == GunKind.None || Reloading) return;
            var ammo = Arsenal.Of(kind);
            if (ammo.Loaded >= GunSpec.Of(kind).Magazine || ammo.Spare <= 0) return;
            reloadLeft = ReloadTime;
            game.Audio.Reload();
            game.Hud.Note("Şarjör değişiyor", 1.1f);
        }

        public void Horn()
        {
            if (Human.Car == null || game.Clock - hornTime <= .5f) return;
            hornTime = game.Clock;
            game.Audio.Horn();
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
                if (humans[i].Kind == HumanKind.Civilian && MathX.DistXZ(humans[i].Pos, Human.Car.X, Human.Car.Z) < 14f) humans[i].Panic = Mathf.Max(humans[i].Panic, 1.6f);
        }

        /* ---------- cars ---------- */

        /// <summary>The closest car whose side can be reached from here.</summary>
        public Car CarInReach()
        {
            Car best = null;
            float bestDistance = 3.4f;
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var c = cars[i];
                if (c.Dead || c == Human.Car) continue;
                float d = MathX.DistXZ(Human.Pos, c.X, c.Z);
                if (d >= bestDistance + 1.2f) continue;
                var local = c.ToLocal(Human.Pos.x, Human.Pos.z);
                float gap = MathX.Hypot(Mathf.Max(0f, Mathf.Abs(local.x) - .9f), Mathf.Max(0f, Mathf.Abs(local.y) - 2.3f));
                if (gap >= 1.7f) continue;
                bestDistance = d;
                best = c;
            }
            return best;
        }

        /// <summary>Uses what is offered here, otherwise gets in or out of a car.</summary>
        public void UseOrDrive()
        {
            var offer = game.Shops.Current;
            if (offer != null && !Human.Dead) offer.Run();
            else ToggleCar();
        }

        public void ToggleCar()
        {
            if (Human.Dead) return;
            if (Human.Car != null)
            {
                if (Mathf.Abs(Human.Car.ForwardSpeed) < 6f) LeaveCar(false);
                else game.Hud.Note("Önce yavaşla", 1.2f);
                return;
            }
            var car = CarInReach();
            if (car != null) EnterCar(car);
        }

        public void EnterCar(Car car)
        {
            game.Audio.Door();
            var driver = car.Driver;
            bool police = car.Kind == CarKind.Police;
            if (driver != null)
            {
                if (driver.Traffic)
                {
                    var door = car.Door();
                    var victim = game.People.Spawn(HumanKind.Civilian, MathX.Chance(.5f) ? HumanTypes.Man : HumanTypes.Gent, door.x, door.z, car.Yaw - 1.5f);
                    victim.Panic = 9f;
                    game.Police.Crime(police ? 1.5f : .7f);
                }
                if (police && !driver.Traffic) game.Police.Crime(1f);
            }
            else if (police) game.Police.Crime(.8f);

            car.SetControls(0f, 0f, 0f);
            car.Driver = Driver.Player;
            car.Keep = true;
            Human.Car = car;
            Human.Aim = 0f;
            Human.Vel = Vector3.zero;
            Human.HideGun(true);
            Human.Sit = true;
            game.Camera.IdleTime = 9f;
            game.Audio.Music(game.Missions.Tense ? MusicTrack.Tension : MusicTrack.Radio);
        }

        public void LeaveCar(bool thrown)
        {
            var car = Human.Car;
            if (car == null) return;
            var door = car.Door();
            var free = door;
            game.City.Collision.PushOut(ref free, Human.Radius);
            if (MathX.DistXZ(free, door) > .7f) door = car.Door(-1); // a wall on this side
            door.y = CityLayout.Ground(door.x, door.z);
            Human.Pos = door;
            Human.Car = null;
            car.Driver = null;
            car.SetControls(0f, 0f, 0f);
            car.Lights = false;
            Human.Sit = false;
            Human.HideGun(false);
            Human.Yaw = car.Yaw;
            if (thrown) Human.Vel = new Vector3(MathX.Rand(-3f, 3f), 0f, MathX.Rand(-3f, 3f));
            game.Audio.Door();
            game.Audio.EngineOff();
            game.Audio.Music(game.Missions.Tense ? MusicTrack.Tension : MusicTrack.None);
        }

        /* ---------- health ---------- */

        public void TakeDamage(float damage)
        {
            if (Human.Car != null) damage *= .6f;
            Human.Hp -= damage;
            Human.Flinch = .5f;
            sinceHurt = 0f;
            HurtFlash = Mathf.Min(.5f, HurtFlash + .16f);
            game.Camera.AddShake(.25f);
            if (Human.Hp <= 0f) GoDown();
        }

        void GoDown()
        {
            if (Human.Dead) return;
            if (Human.Car != null) LeaveCar(true);
            Human.Die(-Mathf.Sin(Human.Yaw), -Mathf.Cos(Human.Yaw));
            Human.HideGun(true);
            game.OnPlayerDown();
        }

        /// <summary>Wakes up in front of the club with a lighter purse.</summary>
        public IEnumerator Recover()
        {
            for (float left = 3.6f; left > 0f; left -= game.FrameTime) yield return Routine.NextFrame;
            yield return game.Hud.Fade(() =>
            {
                game.Police.Heat = 0f;
                RemoveFoes();
                var club = game.City.Places.Club.Pos;
                Human.Revive();
                PlaceAt(club.x, club.z);
                game.Camera.IdleTime = 0f; // a close-up now would hide the button for the next try
                game.LoseMoney(Mathf.Min(150, MathX.Round(game.Money * .1f)));
                GiveOwnCar(true);
                game.SetMode(GameMode.Play);
            });
        }

        void RemoveFoes()
        {
            var humans = game.People.Humans;
            for (int i = humans.Count - 1; i >= 0; i--)
                if (humans[i] != Human && humans[i].Kind != HumanKind.Civilian) game.People.Remove(humans[i]);
            var cars = game.Fleet.Cars;
            for (int i = cars.Count - 1; i >= 0; i--)
                if (cars[i].Driver != null && cars[i].Driver.Cop) game.Fleet.Remove(cars[i]);
        }

        /// <summary>Puts Ziya on his feet at a spot, facing the street.</summary>
        public void PlaceAt(float x, float z)
        {
            Human.Pos = new Vector3(x, CityLayout.Ground(x, z), z);
            Human.Vel = Vector3.zero;
            Human.Yaw = MathX.Pi;
            game.Camera.FaceSouth();
        }

        /// <summary>Clean start of a mission.</summary>
        public void PrepareForMission()
        {
            if (Human.Car != null) LeaveCar(false);
            Human.Hp = 100f;
            var club = game.City.Places.Club.Pos;
            PlaceAt(club.x, club.z - .3f);
            GiveOwnCar(OwnCar == null || MathX.DistXZ(club, OwnCar.X, OwnCar.Z) > 16f);
            Arsenal.Prepare();
        }
    }
}
