using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>Bullet traces, muzzle flash sprite and the short light it throws on the walls.</summary>
    public sealed class GunEffects
    {
        const int TracerCount = 14;
        const float TracerWidth = .028f;
        const float TracerLife = .055f;
        const float FlashLife = .045f;
        // the original's 26 cd fade with distance^-1.8; equal at three metres with the falloff of our shaders
        const float FlashIntensity = 26f / Mathf.PI * 1.39f;

        struct Tracer
        {
            public Vector3 From, To;
            public float Left;
        }

        readonly Tracer[] tracers = new Tracer[TracerCount];
        readonly Vector3[] tracerPositions = new Vector3[TracerCount * 4];
        readonly Mesh tracerMesh;
        readonly GameObject tracerObject, flashObject;
        readonly Light flashLight;
        readonly Mesh flashMesh;
        readonly Vector4[] flashCorners = new Vector4[4];
        readonly Vector3[] flashPositions = new Vector3[4];
        readonly ParticleField particles;
        int next;
        float flashLeft;

        public GunEffects(Transform parent, int layer, ParticleField particles)
        {
            this.particles = particles;
            tracerMesh = new Mesh { name = "Mermi izleri" };
            tracerMesh.MarkDynamic();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var indices = new List<int>();
            for (int i = 0; i < TracerCount; i++)
            {
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(0, 1));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(1, 0));
                for (int k = 0; k < 4; k++) colors.Add(Color.white);
                SpriteMesh.AddIndices(indices, i * 4);
            }
            tracerMesh.SetVertices(tracerPositions);
            tracerMesh.SetUVs(0, uvs);
            tracerMesh.SetColors(colors);
            tracerMesh.SetTriangles(indices, 0);
            tracerMesh.bounds = SpriteMesh.Everywhere;
            tracerObject = Overlay("Mermi izleri", tracerMesh, "Tracer", parent, layer);

            flashMesh = new Mesh { name = "Namlu alevi" };
            flashMesh.MarkDynamic();
            var flashIndices = new List<int>();
            SpriteMesh.AddIndices(flashIndices, 0);
            flashMesh.SetVertices(flashPositions);
            flashMesh.SetUVs(0, flashCorners);
            flashMesh.SetTriangles(flashIndices, 0);
            flashMesh.bounds = SpriteMesh.Everywhere;
            flashObject = Overlay("Namlu alevi", flashMesh, "Flash", parent, layer);

            var lightObject = new GameObject("Namlu ışığı");
            lightObject.transform.SetParent(parent, false);
            flashLight = lightObject.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = Palette.Rgb(0xffa850);
            flashLight.range = 14f;
            flashLight.intensity = 0f;
            flashLight.shadows = LightShadows.None;
            flashLight.enabled = false;
            tracerObject.SetActive(false);
            flashObject.SetActive(false);
        }

        static GameObject Overlay(string name, Mesh mesh, string material, Transform parent, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ResourceBank.Material(material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        /// <summary>Shows a short piece somewhere along the bullet's way.</summary>
        public void Trace(Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to), piece = Mathf.Min(length, 9f), start = MathX.Rand(0f, Mathf.Max(0f, length - piece));
            Vector3 dir = length > 1e-4f ? (to - from) / length : Vector3.forward;
            next = (next + 1) % TracerCount;
            tracers[next] = new Tracer { From = from + dir * start, To = from + dir * (start + piece), Left = TracerLife };
        }

        public void Flash(Vector3 pos, float strength = 1f)
        {
            flashLight.transform.position = pos;
            flashLight.intensity = FlashIntensity * strength;
            flashLight.enabled = true;
            float size = MathX.Rand(.45f, .8f) * strength, turn = MathX.Rand(6f);
            for (int i = 0; i < 4; i++)
            {
                flashPositions[i] = pos;
                flashCorners[i] = new Vector4(SpriteMesh.Corners[i].x, SpriteMesh.Corners[i].y, size, turn);
            }
            flashMesh.SetVertices(flashPositions);
            flashMesh.SetUVs(0, flashCorners);
            flashMesh.bounds = SpriteMesh.Everywhere;
            flashLeft = FlashLife;
            flashObject.SetActive(true);
            particles.Emit(pos, Puff.Grey(.45f, .18f, .18f, .6f, .8f, .5f));
        }

        public void Update(float dt, Vector3 eye)
        {
            bool any = false;
            for (int i = 0; i < TracerCount; i++)
            {
                ref var t = ref tracers[i];
                int k = i * 4;
                if (t.Left > 0f) t.Left -= dt;
                if (t.Left <= 0f)
                {
                    tracerPositions[k] = tracerPositions[k + 1] = tracerPositions[k + 2] = tracerPositions[k + 3] = Vector3.zero;
                    continue;
                }
                any = true;
                Vector3 side = Vector3.Cross(t.To - t.From, eye - t.From).normalized * (TracerWidth * .5f);
                tracerPositions[k] = t.From - side;
                tracerPositions[k + 1] = t.To - side;
                tracerPositions[k + 2] = t.To + side;
                tracerPositions[k + 3] = t.From + side;
            }
            if (tracerObject.activeSelf != any) tracerObject.SetActive(any);
            if (any) tracerMesh.SetVertices(tracerPositions, 0, tracerPositions.Length, MeshUpdateFlags.DontRecalculateBounds);

            if (flashLeft > 0f && (flashLeft -= dt) <= 0f) flashObject.SetActive(false);
            if (!flashLight.enabled) return;
            flashLight.intensity *= Mathf.Exp(-dt * 38f);
            if (flashLight.intensity < .01f) flashLight.enabled = false;
        }
    }
}
