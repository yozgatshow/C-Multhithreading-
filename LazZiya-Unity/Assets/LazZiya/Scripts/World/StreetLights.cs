using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>
    /// Cheap street lighting: every lamp has a glowing halo and a warm pool on the ground,
    /// while a handful of real point lights fade between the lamps nearest to the player.
    /// </summary>
    public sealed class StreetLights
    {
        // three.js 30 cd with decay 1.7, matched to an inverse square light at about four metres
        const float FullIntensity = 30f / Mathf.PI * 1.55f;
        const float LightRange = 24f;
        const float SearchRadius = 50f;
        const float HaloSize = 1.9f;

        sealed class PooledLight
        {
            public Light Light;
            public int Lamp = -1;
            public float Fade;
            public bool Leaving;
        }

        readonly List<StreetLamp> lamps;
        readonly Transform root;
        readonly List<PooledLight> pool = new List<PooledLight>();
        readonly List<int> nearest = new List<int>();
        readonly List<float> nearestDistance = new List<float>();
        readonly GameObject halos, pools;
        readonly Material haloMaterial, poolMaterial;
        readonly Color haloColor = Palette.Rgb(0xffa850), poolColor = Palette.Rgb(0xff9a45);
        float searchTimer;

        public StreetLights(City city, Transform parent, int noReflectLayer)
        {
            lamps = city.Lamps;
            root = new GameObject("Sokak lambaları").transform;
            root.SetParent(parent, false);
            haloMaterial = ResourceBank.MaterialCopy("Halo");
            poolMaterial = ResourceBank.MaterialCopy("Pool");
            halos = Overlay("Haleler", BuildHalos(), haloMaterial, noReflectLayer);
            pools = Overlay("Işık havuzları", BuildPools(), poolMaterial, noReflectLayer);
        }

        GameObject Overlay(string name, Mesh mesh, Material material, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        /// <summary>Billboards: all four corners sit at the bulb, the shader spreads them (corner, size, rotation in uv0).</summary>
        Mesh BuildHalos()
        {
            var positions = new List<Vector3>(lamps.Count * 4);
            var corners = new List<Vector4>(lamps.Count * 4);
            var indices = new List<int>(lamps.Count * 6);
            foreach (var lamp in lamps) SpriteMesh.AddQuad(positions, corners, indices, lamp.Pos, HaloSize, 0f);
            var mesh = new Mesh { name = "Haleler" };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, corners);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = SpriteMesh.Everywhere;
            return mesh;
        }

        Mesh BuildPools()
        {
            var positions = new List<Vector3>(lamps.Count * 4);
            var uvs = new List<Vector2>(lamps.Count * 4);
            var indices = new List<int>(lamps.Count * 6);
            foreach (var lamp in lamps)
            {
                float half = 6.5f * lamp.Strength;
                int k = positions.Count;
                positions.Add(new Vector3(lamp.Pos.x - half, .2f, lamp.Pos.z - half));
                positions.Add(new Vector3(lamp.Pos.x - half, .2f, lamp.Pos.z + half));
                positions.Add(new Vector3(lamp.Pos.x + half, .2f, lamp.Pos.z + half));
                positions.Add(new Vector3(lamp.Pos.x + half, .2f, lamp.Pos.z - half));
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(0, 1));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(1, 0));
                SpriteMesh.AddIndices(indices, k);
            }
            var mesh = new Mesh { name = "Işık havuzları" };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Changes how many real lights follow the player.</summary>
        public void SetLightCount(int count)
        {
            while (pool.Count > count)
            {
                Object.Destroy(pool[pool.Count - 1].Light.gameObject);
                pool.RemoveAt(pool.Count - 1);
            }
            while (pool.Count < count)
            {
                var go = new GameObject("Lamba ışığı");
                go.transform.SetParent(root, false);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = Palette.Rgb(0xffa650);
                light.range = LightRange;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                pool.Add(new PooledLight { Light = light });
            }
            searchTimer = 0f;
        }

        /// <summary>Lamp brightness from the darkness of the current mood, 0..1.</summary>
        public static float Glow(float night) => MathX.SStep(.3f, .85f, night);

        public void Update(float dt, Vector3 player, float night)
        {
            float n = Glow(night);
            bool visible = n > .02f;
            if (halos.activeSelf != visible)
            {
                halos.SetActive(visible);
                pools.SetActive(visible);
            }
            SetOpacity(haloMaterial, haloColor, .42f * n);
            SetOpacity(poolMaterial, poolColor, .13f * n);

            searchTimer -= dt;
            if (searchTimer < 0f)
            {
                searchTimer = .25f;
                AssignLights(player);
            }
            foreach (var p in pool)
            {
                bool free = p.Lamp < 0;
                p.Fade = Mathf.Clamp01(p.Fade + (p.Leaving || free ? -dt * 4f : dt * 4f));
                if (p.Leaving && p.Fade <= 0f) p.Lamp = -1;
                float strength = p.Lamp < 0 ? 1f : lamps[p.Lamp].Strength;
                p.Light.intensity = FullIntensity * n * p.Fade * strength;
                p.Light.enabled = p.Light.intensity > .001f;
            }
        }

        static void SetOpacity(Material material, Color color, float opacity)
        {
            if (material == null) return;
            color.a = opacity;
            material.SetColor(ShaderIds.BaseColor, color);
        }

        void AssignLights(Vector3 player)
        {
            FindNearest(player);
            foreach (var p in pool)
                if (p.Lamp >= 0) p.Leaving = !nearest.Contains(p.Lamp);
            foreach (int lamp in nearest)
            {
                PooledLight free = null;
                bool used = false;
                foreach (var p in pool)
                {
                    if (p.Lamp == lamp) used = true;
                    if (free == null && (p.Lamp < 0 || p.Leaving && p.Fade < .05f)) free = p;
                }
                if (used || free == null) continue;
                free.Lamp = lamp;
                free.Fade = 0f;
                free.Leaving = false;
                free.Light.transform.position = lamps[lamp].Pos + Vector3.down * .25f;
            }
        }

        /// <summary>The closest lamps, sorted by distance, at most one per pooled light.</summary>
        void FindNearest(Vector3 player)
        {
            nearest.Clear();
            nearestDistance.Clear();
            for (int i = 0; i < lamps.Count; i++)
            {
                float dx = lamps[i].Pos.x - player.x, dz = lamps[i].Pos.z - player.z, d = dx * dx + dz * dz;
                if (d >= SearchRadius * SearchRadius) continue;
                int at = nearest.Count;
                while (at > 0 && nearestDistance[at - 1] > d) at--;
                if (at >= pool.Count) continue;
                nearest.Insert(at, i);
                nearestDistance.Insert(at, d);
                if (nearest.Count <= pool.Count) continue;
                nearest.RemoveAt(nearest.Count - 1);
                nearestDistance.RemoveAt(nearestDistance.Count - 1);
            }
        }
    }
}
