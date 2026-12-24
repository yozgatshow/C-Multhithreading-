using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Titan.Geometry;
using Titan.Geometry.Models;

namespace Titan.Web
{
    /// <summary>
    /// Packs a model for the page. 32-bit values: the number of parts, then for each part its <see cref="Finish"/>, the number of
    /// vertices, the number of indices, the vertices (position, normal and texture coordinates, eight floats) and the indices.
    /// </summary>
    internal static class ModelBytes
    {
        private const int VertexSize = 8;

        /// <summary>
        /// The models use the left-handed axes of Unity and the page draws with right-handed ones, so Z changes its sign. That mirrors
        /// every triangle; swapping two corners turns its front side back out.
        /// </summary>
        public static byte[] Of(Model model)
        {
            var parts = new List<KeyValuePair<Finish, MeshData>>(model.Parts);
            int size = 1;
            foreach (KeyValuePair<Finish, MeshData> part in parts)
            {
                size += 3 + VertexSize * part.Value.VertexCount + part.Value.Indices.Count;
            }

            var bytes = new byte[sizeof(int) * size];
            Span<int> integers = MemoryMarshal.Cast<byte, int>(bytes);
            Span<float> floats = MemoryMarshal.Cast<byte, float>(bytes);
            int at = 0;
            integers[at++] = parts.Count;
            foreach (KeyValuePair<Finish, MeshData> part in parts)
            {
                MeshData mesh = part.Value;
                integers[at++] = (int)part.Key;
                integers[at++] = mesh.VertexCount;
                integers[at++] = mesh.Indices.Count;
                for (int i = 0; i < mesh.VertexCount; i++, at += VertexSize)
                {
                    Vector3 position = mesh.Positions[i];
                    Vector3 normal = mesh.Normals[i];
                    Vector2 uv = mesh.Uvs[i];
                    floats[at] = position.X;
                    floats[at + 1] = position.Y;
                    floats[at + 2] = -position.Z;
                    floats[at + 3] = normal.X;
                    floats[at + 4] = normal.Y;
                    floats[at + 5] = -normal.Z;
                    floats[at + 6] = uv.X;
                    floats[at + 7] = uv.Y;
                }

                for (int i = 0; i < mesh.Indices.Count; i += 3, at += 3)
                {
                    integers[at] = mesh.Indices[i];
                    integers[at + 1] = mesh.Indices[i + 2];
                    integers[at + 2] = mesh.Indices[i + 1];
                }
            }

            return bytes;
        }
    }
}
