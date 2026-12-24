using System.Collections.Generic;
using Titan.Geometry;
using UnityEngine;
using UnityEngine.Rendering;

namespace Titan.Runtime
{
    /// <summary>Copies the engine-independent mesh data into Unity meshes.</summary>
    internal static class MeshConversion
    {
        // Reused, because the arm is rebuilt on every frame in which the player drags a slider.
        private static readonly List<Vector3> Positions = new List<Vector3>();
        private static readonly List<Vector3> Normals = new List<Vector3>();
        private static readonly List<Vector2> Uvs = new List<Vector2>();
        private static readonly List<int> Indices = new List<int>();

        public static void Fill(Mesh mesh, MeshData data)
        {
            Positions.Clear();
            Normals.Clear();
            Uvs.Clear();
            Indices.Clear();
            for (int i = 0; i < data.VertexCount; i++)
            {
                Positions.Add(ToUnity(data.Positions[i]));
                Normals.Add(ToUnity(data.Normals[i]));
                Uvs.Add(new Vector2(data.Uvs[i].X, data.Uvs[i].Y));
            }

            Indices.AddRange(data.Indices);

            mesh.Clear();
            mesh.indexFormat = data.VertexCount > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(Positions);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Indices, 0);

            // Normal maps and brushed metal need to know which way the texture runs.
            mesh.RecalculateTangents();
        }

        public static Vector3 ToUnity(System.Numerics.Vector3 vector) => new Vector3(vector.X, vector.Y, vector.Z);
    }
}
