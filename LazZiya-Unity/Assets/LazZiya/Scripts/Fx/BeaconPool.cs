using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>The red light columns that mark where to go. Unused ones wait in a pool.</summary>
    public sealed class BeaconPool
    {
        const float Radius = 1.25f, Height = 2.6f;
        const int Segments = 28;

        readonly Stack<GameObject> free = new Stack<GameObject>();
        readonly Transform parent;
        readonly Mesh mesh;
        readonly int layer;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public BeaconPool(Transform parent, int layer)
        {
            this.parent = parent;
            this.layer = layer;
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            for (int i = 0; i <= Segments; i++)
            {
                float a = i * MathX.TwoPi / Segments;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                positions.Add(d * Radius + Vector3.down * Height * .5f);
                positions.Add(d * Radius + Vector3.up * Height * .5f);
                normals.Add(d);
                normals.Add(d);
                uvs.Add(new Vector2((float)i / Segments, 0f));
                uvs.Add(new Vector2((float)i / Segments, 1f));
                if (i == Segments) break;
                int k = i * 2;
                indices.Add(k);
                indices.Add(k + 2);
                indices.Add(k + 1);
                indices.Add(k + 1);
                indices.Add(k + 2);
                indices.Add(k + 3);
            }
            mesh = new Mesh { name = "İşaret" };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        public GameObject Take(Vector3 scale)
        {
            GameObject beacon;
            if (free.Count > 0) beacon = free.Pop();
            else
            {
                beacon = new GameObject("İşaret") { layer = layer };
                beacon.transform.SetParent(parent, false);
                beacon.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = beacon.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ResourceBank.Material("Beacon");
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            beacon.transform.localScale = scale;
            beacon.SetActive(true);
            return beacon;
        }

        /// <summary>Brightness 0..1; at zero the column is switched off.</summary>
        public void Shine(GameObject beacon, float brightness)
        {
            bool visible = brightness > .01f;
            if (beacon.activeSelf != visible) beacon.SetActive(visible);
            if (!visible) return;
            var renderer = beacon.GetComponent<MeshRenderer>();
            renderer.GetPropertyBlock(block);
            if (Mathf.Abs(block.GetFloat(ShaderIds.Opacity) - brightness) < .004f) return;
            block.SetFloat(ShaderIds.Opacity, brightness);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>How much of a column to show to a camera at this distance from its middle. From inside it would tint half the screen.</summary>
        public static float SeenFrom(float distance, float scale) => MathX.SStep(Radius * scale + .2f, Radius * scale + 2.8f, distance);

        public void Return(GameObject beacon)
        {
            if (beacon == null) return;
            beacon.SetActive(false);
            free.Push(beacon);
        }
    }
}
