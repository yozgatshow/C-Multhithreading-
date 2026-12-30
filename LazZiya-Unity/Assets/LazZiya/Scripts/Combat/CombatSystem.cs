using UnityEngine;

namespace LazZiya
{
    /// <summary>The first thing a bullet meets.</summary>
    public struct RayHit
    {
        public float Distance;
        public Human Human;
        public Car Car;
        public bool Head;
    }

    /// <summary>What the gun is drawn to.</summary>
    public struct AimTarget
    {
        public bool Found;
        public Vector3 Pos, Vel;
    }

    /// <summary>Bullets, wounds and explosions.</summary>
    public sealed class CombatSystem
    {
        const float BodyRadiusSquared = .15f;
        const float BodyHeight = 1.86f, HeadHeight = 1.5f;
        const float BulletRange = 90f;

        // body and cabin of a car: x0 y0 z0 x1 y1 z1 in car space
        static readonly float[][] CarBoxes =
        {
            new[] { -.9f, .3f, -2.3f, .9f, 1.08f, 2.1f }, new[] { -.68f, 1f, -1.6f, .68f, 1.68f, .4f }
        };

        readonly Game game;

        public CombatSystem(Game game)
        {
            this.game = game;
        }

        /* ---------- rays ---------- */

        /// <summary>Nearest wall, ground, person or car along a unit ray.</summary>
        public RayHit Cast(Vector3 origin, Vector3 dir, float max, Human skip, Car skipCar = null)
        {
            var hit = new RayHit { Distance = game.City.Collision.RayCast(origin, dir, max) };
            if (dir.y < 0f)
            {
                float ground = (.02f - origin.y) / dir.y;
                if (ground > 0f && ground < hit.Distance) hit.Distance = ground;
            }
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
            {
                var h = humans[i];
                if (h.Dead || h == skip || h.Car != null) continue;
                float dx = h.Pos.x - origin.x, dz = h.Pos.z - origin.z, a = dir.x * dir.x + dir.z * dir.z;
                float b = dx * dir.x + dz * dir.z, c = dx * dx + dz * dz - BodyRadiusSquared, root = b * b - a * c;
                if (root < 0f || a < 1e-6f) continue;
                float t = (b - Mathf.Sqrt(root)) / a;
                if (t <= 0f || t >= hit.Distance) continue;
                float y = origin.y + dir.y * t - h.Pos.y;
                if (y < 0f || y > BodyHeight) continue;
                hit.Distance = t;
                hit.Human = h;
                hit.Head = y > HeadHeight;
            }
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i];
                if (car == skipCar) continue;
                float ox = origin.x - car.X, oz = origin.z - car.Z, reach = hit.Distance + 4f;
                if (ox * ox + oz * oz > reach * reach) continue;
                float s = Mathf.Sin(car.Yaw), k = Mathf.Cos(car.Yaw);
                var from = new Vector3(ox * k - oz * s, origin.y - car.Y, ox * s + oz * k);
                var along = new Vector3(dir.x * k - dir.z * s, dir.y, dir.x * s + dir.z * k);
                foreach (var box in CarBoxes)
                {
                    float t = EnterBox(box, from, along, hit.Distance);
                    if (t <= 0f || t >= hit.Distance) continue;
                    hit.Distance = t;
                    hit.Car = car;
                    hit.Human = null;
                }
            }
            return hit;
        }

        static float EnterBox(float[] box, Vector3 from, Vector3 along, float max)
        {
            float a = 0f, b = max;
            for (int i = 0; i < 3; i++)
            {
                float o = from[i], d = along[i];
                if (Mathf.Abs(d) < 1e-8f)
                {
                    if (o < box[i] || o > box[i + 3]) return -1f;
                    continue;
                }
                float u = (box[i] - o) / d, v = (box[i + 3] - o) / d;
                a = Mathf.Max(a, Mathf.Min(u, v));
                b = Mathf.Min(b, Mathf.Max(u, v));
                if (a > b) return -1f;
            }
            return a;
        }

        /* ---------- bullets ---------- */

        public void Fire(Human shooter, Vector3 from, Vector3 dir, float damage)
        {
            bool own = shooter == game.Player.Human;
            var hit = Cast(from, dir, BulletRange, shooter, shooter.Car);
            Vector3 end = from + dir * hit.Distance;
            game.Fx.Guns.Trace(from, end);
            if (hit.Human != null)
            {
                Hurt(hit.Human, damage * (hit.Head ? 2.4f : 1f), shooter, dir.x, dir.z);
                game.Fx.Puff(end, new Puff { Velocity = new Vector3(0f, .3f, 0f), Life = .4f, Color = new Vector3(.16f, .03f, .03f), Alpha = .55f, Size = .14f, Growth = .7f });
                game.Audio.Hit(end);
                if (own) game.Hud.HitMark(hit.Human.Dead);
            }
            else if (hit.Car != null)
            {
                bool playersCar = hit.Car == game.Player.Human.Car;
                hit.Car.Damage(damage * (playersCar ? .32f : .42f) * hit.Car.Options.Softness, shooter);
                game.Fx.Particles.Sparks(end, 4);
                game.Audio.Ricochet(end);
                if (playersCar && MathX.Chance(.3f)) Hurt(game.Player.Human, damage * .5f, shooter, dir.x, dir.z);
                if (own) game.Hud.HitMark(false);
            }
            else if (hit.Distance < BulletRange - 1f)
            {
                game.Fx.Particles.Sparks(end, 3);
                game.Fx.Puff(end, new Puff { Life = .5f, Color = new Vector3(.5f, .45f, .4f), Alpha = .35f, Size = .12f, Growth = .8f });
                if (MathX.Chance(.3f)) game.Audio.Ricochet(end);
            }
            game.People.MakeNoise(from);
        }

        /// <summary>Takes health; the attacker is a Human, a Car or null.</summary>
        public void Hurt(Human victim, float damage, object attacker, float dirX, float dirZ)
        {
            if (victim.Dead || victim.Safe) return;
            if (victim == game.Player.Human)
            {
                game.Player.TakeDamage(damage);
                return;
            }
            victim.Hp -= damage;
            victim.Flinch = 1f;
            victim.Alert = true;
            if (victim.Kind == HumanKind.Ally) victim.Hp = Mathf.Max(victim.Hp, 20f);
            var player = game.Player.Human;
            bool byPlayer = attacker != null && (attacker == player || attacker == player.Car);
            if (victim.Hp <= 0f)
            {
                victim.Die(dirX, dirZ);
                victim.HideGun(true);
                victim.RemoveAt = game.Clock + 14f;
                if (!byPlayer) return;
                if (victim.Kind == HumanKind.Gang) game.Pay(20);
                if (victim.Kind == HumanKind.Civilian) game.Police.Crime(1.1f);
                if (victim.Kind == HumanKind.Cop) game.Police.Crime(1f);
            }
            else if (victim.Kind == HumanKind.Cop && byPlayer) game.Police.Crime(.35f);
        }

        /* ---------- cars ---------- */

        public void OnCarExploded(Car car)
        {
            game.Camera.Shake = .8f;
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
            {
                var h = humans[i];
                float d = MathX.DistXZ(h.Pos, car.X, car.Z);
                if (d >= 7f || h.Car == car) continue;
                float n = d > 0f ? d : 1f;
                Hurt(h, (7f - d) * 24f, car.HitBy, (h.Pos.x - car.X) / n, (h.Pos.z - car.Z) / n);
            }
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
                if (cars[i] != car && MathX.Hypot(cars[i].X - car.X, cars[i].Z - car.Z) < 6f)
                    cars[i].Damage(40f, car);
            var player = game.Player;
            if (player.Human.Car != car) return;
            player.LeaveCar(true);
            Hurt(player.Human, 55f, null, 0f, -1f);
        }

        public void OnCarsCollided(Car a, Car b, float impact)
        {
            var own = game.Player.Human.Car;
            if (own == null || a != own && b != own) return;
            game.Camera.AddShake(Mathf.Min(.6f, impact * .05f));
            var other = a == own ? b : a;
            if (other.Kind == CarKind.Police && impact > 5f && own == a) game.Police.Crime(.25f);
        }

        /* ---------- aiming help ---------- */

        /// <summary>Gangsters always, policemen only while they are after the player.</summary>
        public bool IsHostile(Human h) => !h.Dead && (h.Kind == HumanKind.Gang || h.Kind == HumanKind.Cop && game.Police.Heat >= 1f);

        /// <summary>The best enemy inside a cone around the view direction.</summary>
        public AimTarget FindTarget(float cone, float range = 42f)
        {
            var player = game.Player.Human;
            var eye = game.Camera.Position;
            float view = game.Camera.ViewYaw, bestScore = 1e9f;
            var best = new AimTarget();
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
            {
                var h = humans[i];
                if (!IsHostile(h)) continue;
                float d = MathX.DistXZ(h.Pos, player.Pos);
                if (d > range) continue;
                float angle = Mathf.Abs(MathX.AngleDiff(view, Mathf.Atan2(h.Pos.x - eye.x, h.Pos.z - eye.z)));
                if (angle > cone && d > 4f) continue;
                float score = angle * 30f + d * .5f;
                if (score >= bestScore) continue;
                if (!game.City.Collision.LineOfSight(player.Eye, new Vector3(h.Pos.x, h.Pos.y + 1.4f, h.Pos.z))) continue;
                bestScore = score;
                best = new AimTarget { Found = true, Pos = h.Pos, Vel = h.Vel };
            }
            var quarry = game.Missions.Quarry;
            if (quarry != null && !quarry.Dead)
            {
                float d = MathX.DistXZ(player.Pos, quarry.X, quarry.Z);
                if (d < range + 10f && (!best.Found || d < 14f)) best = new AimTarget { Found = true, Pos = new Vector3(quarry.X, quarry.Y - .55f, quarry.Z) };
            }
            return best;
        }
    }
}
