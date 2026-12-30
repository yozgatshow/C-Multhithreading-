using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>
    /// Rain streaks in a box that travels with the camera. The mesh is static:
    /// the shader moves every streak from its random start position.
    /// </summary>
    public sealed class RainField
    {
        const int MaxDrops = 2600;

        readonly GameObject field;
        readonly Material material;
        readonly Mesh mesh;

        public RainField(Transform parent, int layer)
        {
            var positions = new List<Vector3>(MaxDrops * 4);
            var ends = new List<Vector2>(MaxDrops * 4);
            var indices = new List<int>(MaxDrops * 6);
            for (int i = 0; i < MaxDrops; i++)
            {
                var p = new Vector3(MathX.Rand(40f), MathX.Rand(22f), MathX.Rand(40f));
                int k = positions.Count;
                for (int n = 0; n < 4; n++) positions.Add(p);
                ends.Add(new Vector2(0, -1));
                ends.Add(new Vector2(1, -1));
                ends.Add(new Vector2(1, 1));
                ends.Add(new Vector2(0, 1));
                SpriteMesh.AddIndices(indices, k);
            }
            mesh = new Mesh { name = "Yağmur" };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, ends);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = SpriteMesh.Everywhere;

            material = ResourceBank.MaterialCopy("Rain");
            field = new GameObject("Yağmur") { layer = layer };
            field.transform.SetParent(parent, false);
            field.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = field.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            field.SetActive(false);
        }

        /// <summary>Weaker phones draw only the first part of the drops.</summary>
        public void SetDropCount(int count) =>
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, Mathf.Clamp(count, 1, MaxDrops) * 6), MeshUpdateFlags.DontRecalculateBounds);

        public void SetStrength(float rain)
        {
            if (material != null) material.SetFloat(ShaderIds.Opacity, rain * .34f);
            field.SetActive(rain > 0f);
        }
    }
}
