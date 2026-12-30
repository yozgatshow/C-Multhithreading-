using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>All cars in town: creation, crashes between them, wheels, and the dirt and noise they make.</summary>
    public sealed class CarFleet
    {
        const float PairDistance = 1.86f;
        static readonly float[] Circles = { 1.45f, 0f, -1.45f };
        static readonly Vector3[] WheelPositions =
        {
            new Vector3(-.735f, .375f, 1.52f), new Vector3(.735f, .375f, 1.52f), new Vector3(-.735f, .375f, -1.42f), new Vector3(.735f, .375f, -1.42f)
        };

        sealed class WheelSet
        {
            public List<ModelPart> Parts;
            public Matrix4x4[] Matrices;
            public Matrix4x4[] Scratch;
            public int Count;
        }

        public readonly List<Car> Cars = new List<Car>();
        public readonly CarMaterials Materials;
        public readonly CollisionWorld World;
        public readonly Transform Root;

        /// <summary>A car blew up.</summary>
        public Action<Car> OnExploded;
        /// <summary>Two cars met at the given speed.</summary>
        public Action<Car, Car, float> OnCollision;

        readonly Effects fx;
        readonly AudioDirector audio;
        readonly Atmosphere atmosphere;
        readonly WheelSet plainWheels, detailedWheels;
        readonly RenderParams wheelParams;
        readonly bool wheelsUsable;

        public float Wetness => atmosphere.Wet;
        public float Night => atmosphere.Night;
        public float Clock => atmosphere.Clock;

        public CarFleet(CollisionWorld world, Effects fx, AudioDirector audio, Atmosphere atmosphere, Transform parent)
        {
            World = world;
            this.fx = fx;
            this.audio = audio;
            this.atmosphere = atmosphere;
            Root = new GameObject("Arabalar").transform;
            Root.SetParent(parent, false);
            Materials = new CarMaterials();
            plainWheels = new WheelSet { Parts = ResourceBank.Parts("Vehicles/WheelL"), Matrices = new Matrix4x4[96], Scratch = new Matrix4x4[96] };
            detailedWheels = new WheelSet { Parts = ResourceBank.Parts("Vehicles/Wheel"), Matrices = new Matrix4x4[8], Scratch = new Matrix4x4[8] };
            wheelsUsable = Materials.Trim != null;
            if (wheelsUsable)
                wheelParams = new RenderParams(Materials.Trim) { worldBounds = SpriteMesh.Everywhere, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
        }

        public Car Create(CarKind kind, float x, float z, float yaw, CarOptions options = null)
        {
            var car = new Car(this, kind, x, z, yaw, options);
            Cars.Add(car);
            return car;
        }

        public void Remove(Car car)
        {
            if (car == null || car.Removed) return;
            Cars.Remove(car);
            car.Dispose();
        }

        /* ---------- things a car reports ---------- */

        internal void Exploded(Car car)
        {
            for (int i = 0; i < 34; i++)
                fx.Puff(car.X + MathX.Rand(-1.3f, 1.3f), car.Y + MathX.Rand(.5f, 1.5f), car.Z + MathX.Rand(-1.3f, 1.3f), new Puff
                {
                    Velocity = new Vector3(MathX.Rand(-4f, 4f), MathX.Rand(2f, 8f), MathX.Rand(-4f, 4f)), Life = MathX.Rand(.4f, 1.1f),
                    Color = new Vector3(1f, MathX.Rand(.35f, .6f), .12f), Alpha = 4f, Size = MathX.Rand(.7f, 1.8f), Growth = 1.2f
                });
            fx.Particles.Sparks(new Vector3(car.X, car.Y + 1f, car.Z), 26);
            fx.Particles.Smoke(new Vector3(car.X, car.Y + 1.2f, car.Z), 18, .08f, 1.4f);
            audio.Boom(car.Position);
            OnExploded?.Invoke(car);
        }

        internal void Crashed(Car car, float impact, float s, float c)
        {
            audio.Crash(car.Position, impact);
            car.Damage((impact - 3f) * 1.7f * car.Options.Toughness, null);
            fx.Particles.Sparks(new Vector3(car.X + s * 2f, car.Y + .6f, car.Z + c * 2f), 5);
        }

        internal void Exhaust(Car car, float dt, float v, float s, float c, float throttle)
        {
            if (car.Hp < 35f && MathX.Chance(dt * (car.Dead ? 9f : 7f)))
                fx.Particles.Smoke(new Vector3(car.X + s * 1.5f, car.Y + 1.1f, car.Z + c * 1.5f), 1, car.Dead ? .06f : car.Hp < 15f ? .1f : .35f, .45f);
            if (MathX.Chance(dt * 2.2f) && !car.Dead && (car.Driver != null || throttle != 0f))
                fx.Puff(car.ToWorld(.42f, .3f, -2.5f), new Puff
                {
                    Velocity = new Vector3(-s * .6f, .35f, -c * .6f), Life = 1.3f, Color = new Vector3(.55f, .55f, .57f), Alpha = .14f, Size = .16f, Growth = .7f
                });
            if (Wetness > .5f && Mathf.Abs(v) > 8f && CityLayout.OnRoad(car.X, car.Z) && MathX.Chance(dt * 24f))
                fx.Puff(car.X - s * 1.4f + MathX.Rand(-.8f, .8f), car.Y + .1f, car.Z - c * 1.4f + MathX.Rand(-.8f, .8f), new Puff
                {
                    Velocity = new Vector3(-s * 2f, MathX.Rand(.5f, 1.4f), -c * 2f), Life = .5f, Color = new Vector3(.6f, .66f, .72f), Alpha = .13f, Size = .3f, Growth = 1.4f
                });
        }

        /* ---------- car against car ---------- */

        /// <summary>Every car is three circles; overlapping pairs are pushed apart and swap momentum.</summary>
        public void ResolvePairs()
        {
            for (int i = 0; i < Cars.Count; i++)
            for (int j = i + 1; j < Cars.Count; j++)
            {
                Car a = Cars[i], b = Cars[j];
                float dx = b.X - a.X, dz = b.Z - a.Z;
                if (dx * dx + dz * dz > 30f) continue;
                foreach (float f in Circles)
                foreach (float g in Circles)
                    ResolveCircles(a, b, f, g);
            }
        }

        void ResolveCircles(Car a, Car b, float f, float g)
        {
            float ax = a.X + Mathf.Sin(a.Yaw) * f, az = a.Z + Mathf.Cos(a.Yaw) * f, bx = b.X + Mathf.Sin(b.Yaw) * g, bz = b.Z + Mathf.Cos(b.Yaw) * g;
            float nx = bx - ax, nz = bz - az, d = MathX.Hypot(nx, nz);
            if (d >= PairDistance || d < 1e-4f) return;
            nx /= d;
            nz /= d;
            float overlap = PairDistance - d;
            a.X -= nx * overlap * .5f;
            a.Z -= nz * overlap * .5f;
            b.X += nx * overlap * .5f;
            b.Z += nz * overlap * .5f;
            a.Pushed = b.Pushed = true;
            float closing = (b.Vx - a.Vx) * nx + (b.Vz - a.Vz) * nz;
            if (closing >= 0f) return;
            float impulse = -closing * .62f, impact = -closing;
            a.Vx -= nx * impulse;
            a.Vz -= nz * impulse;
            b.Vx += nx * impulse;
            b.Vz += nz * impulse;
            if (impact > 2.5f)
            {
                audio.Crash(new Vector3(ax, 0f, az), impact);
                fx.Particles.Sparks(new Vector3((ax + bx) * .5f, .8f, (az + bz) * .5f), 5);
                a.Damage((impact - 2.5f) * 1.9f * a.Options.Toughness, b);
                b.Damage((impact - 2.5f) * 1.9f * b.Options.Toughness, a);
                OnCollision?.Invoke(a, b, impact);
            }
            float turnA = (Mathf.Cos(a.Yaw) * nx - Mathf.Sin(a.Yaw) * nz) * f, turnB = (Mathf.Cos(b.Yaw) * nx - Mathf.Sin(b.Yaw) * nz) * g;
            float push = .02f * Mathf.Min(5f, impact);
            a.Yaw -= turnA * push;
            b.Yaw += turnB * push;
        }

        /* ---------- drawing ---------- */

        /// <summary>Places the four wheels of every visible car.</summary>
        public void SyncWheels()
        {
            plainWheels.Count = detailedWheels.Count = 0;
            foreach (var car in Cars)
            {
                if (!car.Visible) continue;
                var set = car.IsDetailed ? detailedWheels : plainWheels;
                if (set.Count + 4 > set.Matrices.Length) continue;
                var root = Matrix4x4.TRS(car.Position, MathX.YawRotation(car.Yaw), Vector3.one);
                for (int i = 0; i < 4; i++)
                {
                    var p = WheelPositions[i];
                    if (car.Kind == CarKind.Truck && i > 1) p.z -= .25f;
                    var turn = Quaternion.Euler(car.Spin * Mathf.Rad2Deg, i < 2 ? car.Steer * Mathf.Rad2Deg : 0f, 0f);
                    set.Matrices[set.Count++] = root * Matrix4x4.TRS(p, turn, Vector3.one);
                }
            }
        }

        public void Render()
        {
            if (!wheelsUsable) return;
            Draw(plainWheels);
            Draw(detailedWheels);
        }

        void Draw(WheelSet set)
        {
            if (set.Count == 0) return;
            foreach (var part in set.Parts)
            {
                var matrices = set.Matrices;
                if (!part.Matrix.isIdentity)
                {
                    matrices = set.Scratch;
                    for (int i = 0; i < set.Count; i++) matrices[i] = set.Matrices[i] * part.Matrix;
                }
                Graphics.RenderMeshInstanced(in wheelParams, part.Mesh, 0, matrices, set.Count);
            }
        }
    }
}
