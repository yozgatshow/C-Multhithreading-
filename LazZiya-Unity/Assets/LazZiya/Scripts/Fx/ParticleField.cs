using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>What a puff looks like and how it moves. Alpha above 1 makes it glow instead of covering.</summary>
    public struct Puff
    {
        public Vector3 Velocity;
        public float Life;
        public Vector3 Color;
        public float Alpha;
        public float Size;
        public float Gravity;
        public float Growth;

        public static Puff Grey(float shade, float alpha, float size, float life, float growth = 0f, float rise = 0f) => new Puff
        {
            Velocity = new Vector3(0f, rise, 0f), Life = life, Color = new Vector3(shade, shade, shade), Alpha = alpha, Size = size, Growth = growth
        };
    }

    /// <summary>Smoke, sparks and splashes: a ring buffer of camera facing sprites in one dynamic mesh.</summary>
    public sealed class ParticleField
    {
        const int Count = 520;

        struct Particle
        {
            public Vector3 Pos, Vel, Color;
            public float Left, Life, Alpha, Size, Gravity, Growth;
        }

        readonly Particle[] particles = new Particle[Count];
        readonly Vector3[] positions = new Vector3[Count * 4];
        readonly Vector4[] corners = new Vector4[Count * 4];
        readonly Vector4[] colors = new Vector4[Count * 4];
        readonly Mesh mesh;
        int next;
        bool wasEmpty;

        public int Alive { get; private set; }

        public ParticleField(Transform parent, int layer)
        {
            mesh = new Mesh { name = "Parçacıklar" };
            mesh.MarkDynamic();
            var indices = new List<int>(Count * 6);
            for (int i = 0; i < Count; i++)
            {
                for (int k = 0; k < 4; k++) corners[i * 4 + k] = new Vector4(SpriteMesh.Corners[k].x, SpriteMesh.Corners[k].y, 0f, 0f);
                SpriteMesh.AddIndices(indices, i * 4);
            }
            mesh.SetVertices(positions);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, colors);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = SpriteMesh.Everywhere;

            var go = new GameObject("Parçacıklar") { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ResourceBank.Material("Particle");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Emit(Vector3 pos, in Puff puff)
        {
            next = (next + 1) % Count;
            particles[next] = new Particle
            {
                Pos = pos, Vel = puff.Velocity, Color = puff.Color, Left = puff.Life, Life = puff.Life,
                Alpha = puff.Alpha, Size = puff.Size, Gravity = puff.Gravity, Growth = puff.Growth
            };
        }

        public void Sparks(Vector3 pos, int count = 6)
        {
            for (int i = 0; i < count; i++)
                Emit(pos, new Puff
                {
                    Velocity = new Vector3(MathX.Rand(-3f, 3f), MathX.Rand(.5f, 4f), MathX.Rand(-3f, 3f)),
                    Life = MathX.Rand(.12f, .4f), Color = new Vector3(1f, .6f, .25f), Alpha = 3.5f, Size = MathX.Rand(.05f, .1f), Gravity = 9f
                });
        }

        public void Smoke(Vector3 pos, int count = 3, float shade = .4f, float size = .5f)
        {
            for (int i = 0; i < count; i++)
                Emit(pos + new Vector3(MathX.Rand(-.2f, .2f), 0f, MathX.Rand(-.2f, .2f)), new Puff
                {
                    Velocity = new Vector3(MathX.Rand(-.4f, .4f), MathX.Rand(.4f, 1.3f), MathX.Rand(-.4f, .4f)),
                    Life = MathX.Rand(.8f, 1.9f), Color = new Vector3(shade, shade, shade), Alpha = .32f, Size = MathX.Rand(size, size * 1.8f), Growth = 1.4f
                });
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++) particles[i].Left = 0f;
        }

        public void Update(float dt)
        {
            Alive = 0;
            for (int i = 0; i < Count; i++)
            {
                ref var p = ref particles[i];
                int k = i * 4;
                if (p.Left <= 0f)
                {
                    corners[k].z = corners[k + 1].z = corners[k + 2].z = corners[k + 3].z = 0f;
                    continue;
                }
                Alive++;
                p.Left -= dt;
                p.Vel.y -= p.Gravity * dt;
                p.Pos += p.Vel * dt;
                p.Size += p.Growth * dt;
                float fade = Mathf.Max(p.Left / p.Life, 0f);
                float alpha = p.Alpha > 1f ? 1.001f + (p.Alpha - 1f) * fade : p.Alpha * fade;
                var color = new Vector4(p.Color.x, p.Color.y, p.Color.z, alpha);
                for (int n = 0; n < 4; n++)
                {
                    positions[k + n] = p.Pos;
                    corners[k + n].z = p.Size;
                    colors[k + n] = color;
                }
            }
            if (Alive == 0 && wasEmpty) return;
            wasEmpty = Alive == 0;
            mesh.SetVertices(positions, 0, positions.Length, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, colors);
        }
    }
}
