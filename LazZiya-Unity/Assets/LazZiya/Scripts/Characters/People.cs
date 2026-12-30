using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>The last loud thing in the street.</summary>
    public struct Noise
    {
        public Vector3 Pos;
        public float Time;
    }

    /// <summary>Everybody on the streets: the list, spawning, and what happens between people and cars.</summary>
    public sealed class People
    {
        // a car plus the radius of a person
        const float CarHalfWidth = 1.25f, CarHalfLength = 2.65f;

        public readonly List<Human> Humans = new List<Human>();
        public Noise LastNoise = new Noise { Time = -100f };

        readonly Game game;
        readonly Transform root;
        readonly CivilianBrain civilians;
        readonly FighterBrain fighters;

        public People(Game game, Transform parent)
        {
            this.game = game;
            root = new GameObject("İnsanlar").transform;
            root.SetParent(parent, false);
            civilians = new CivilianBrain(game);
            fighters = new FighterBrain(game);
        }

        public Human Spawn(HumanKind kind, string type, float x, float z, float yaw, GunKind gun = GunKind.None)
        {
            var human = new Human(type, kind, x, z, yaw, game.City.Collision, root);
            if (gun != GunKind.None) human.Arm(gun);
            Humans.Add(human);
            return human;
        }

        /// <summary>A Kuzgun; without a given weapon the dice decide.</summary>
        public Human SpawnGangster(float x, float z, float yaw, GunKind gun = GunKind.None)
        {
            if (gun == GunKind.None) gun = MathX.Chance(.45f) ? GunKind.Tommy : GunKind.Revolver;
            var human = Spawn(HumanKind.Gang, HumanTypes.Enemy, x, z, yaw, gun);
            human.Hp = 75f;
            return human;
        }

        public void Remove(Human human)
        {
            human.Remove();
            Humans.Remove(human);
        }

        public void MakeNoise(Vector3 at)
        {
            if (LastNoise.Time < game.Clock - .5f) LastNoise = new Noise { Pos = at, Time = game.Clock };
        }

        public int CountAlive(HumanKind kind)
        {
            int count = 0;
            for (int i = 0; i < Humans.Count; i++)
                if (Humans[i].Kind == kind && !Humans[i].Dead) count++;
            return count;
        }

        /// <summary>One game step for everybody.</summary>
        public void Update(float dt)
        {
            var player = game.Player.Human;
            var eye = game.Camera.Position;
            for (int i = 0; i < Humans.Count; i++)
            {
                var h = Humans[i];
                if (h != player && !h.Dead) Think(h, player, dt);
                if (!h.Dead && h.Car == null) MeetCars(h, player);
                float distance = Vector3.Distance(h.Pos, eye);
                if (h != player) h.SetVisible(Human.InSight(distance));
                if (h.Car == null || h.Car.IsDetailed) h.Sync(dt, h == player ? 0 : Human.LodFor(distance));
            }
            KeepApart();
        }

        void Think(Human h, Human player, float dt)
        {
            switch (h.Kind)
            {
                case HumanKind.Civilian:
                    civilians.Update(h, dt);
                    break;
                case HumanKind.Npc:
                    h.Move(0f, 0f, dt);
                    bool near = MathX.DistXZ(h.Pos, player.Pos) < 9f;
                    if (near) h.Turn(Mathf.Atan2(player.Pos.x - h.Pos.x, player.Pos.z - h.Pos.z), 4f, dt);
                    h.LookTarget = near ? player.Eye : (Vector3?)null;
                    break;
                default:
                    fighters.Update(h, dt);
                    break;
            }
        }

        /// <summary>Slow cars push people aside, fast ones knock them down.</summary>
        void MeetCars(Human h, Human player)
        {
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i];
                var local = car.ToLocal(h.Pos.x, h.Pos.z);
                if (Mathf.Abs(local.x) > CarHalfWidth || Mathf.Abs(local.y) > CarHalfLength) continue;
                float speed = car.GroundSpeed;
                if (speed > 3.8f)
                {
                    float nx = car.Vx / speed, nz = car.Vz / speed, push = Mathf.Min(4f, speed * .35f);
                    game.Audio.Hit(h.Pos);
                    game.Combat.Hurt(h, speed * (h == player ? 3.4f : 9.5f), car.DrivenByPlayer ? (object)player : car, nx * push, nz * push);
                    car.Vx *= .96f;
                    car.Vz *= .96f;
                    h.Pos.x += nx * .5f;
                    h.Pos.z += nz * .5f;
                    continue;
                }
                float gapX = CarHalfWidth - Mathf.Abs(local.x), gapZ = CarHalfLength - Mathf.Abs(local.y);
                float s = Mathf.Sin(car.Yaw), c = Mathf.Cos(car.Yaw);
                if (gapX < gapZ)
                {
                    float q = System.Math.Sign(local.x) * gapX;
                    h.Pos.x += c * q;
                    h.Pos.z -= s * q;
                }
                else
                {
                    float q = System.Math.Sign(local.y) * gapZ;
                    h.Pos.x += s * q;
                    h.Pos.z += c * q;
                }
            }
        }

        void KeepApart()
        {
            for (int i = 0; i < Humans.Count; i++)
            {
                var a = Humans[i];
                if (a.Dead || a.Car != null) continue;
                for (int j = i + 1; j < Humans.Count; j++)
                {
                    var b = Humans[j];
                    if (b.Dead || b.Car != null) continue;
                    float dx = b.Pos.x - a.Pos.x, dz = b.Pos.z - a.Pos.z, square = dx * dx + dz * dz;
                    if (square >= .49f || square <= 1e-6f) continue;
                    float d = Mathf.Sqrt(square), push = (.7f - d) * .5f / d;
                    a.Pos.x -= dx * push;
                    a.Pos.z -= dz * push;
                    b.Pos.x += dx * push;
                    b.Pos.z += dz * push;
                }
            }
        }
    }
}
