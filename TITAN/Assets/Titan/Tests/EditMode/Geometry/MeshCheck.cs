using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using Titan.Geometry;

namespace Titan.Tests.Geometry
{
    internal static class MeshCheck
    {
        /// <summary>
        /// Every edge must be used equally often in both directions, so the surface has no gaps; every triangle must face the same
        /// way as its normals; and the enclosed volume must be positive, so the outside is really the outside.
        /// </summary>
        public static void IsClosedAndFacesOutward(MeshData mesh)
        {
            FacesMatchNormals(mesh);

            var balance = new Dictionary<((long, long, long), (long, long, long)), int>();
            for (int i = 0; i < mesh.Indices.Count; i += 3)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    var from = Key(mesh.Positions[mesh.Indices[i + corner]]);
                    var to = Key(mesh.Positions[mesh.Indices[i + (corner + 1) % 3]]);
                    if (from.CompareTo(to) == 0)
                    {
                        continue;
                    }

                    bool forward = from.CompareTo(to) < 0;
                    var edge = forward ? (from, to) : (to, from);
                    balance.TryGetValue(edge, out int count);
                    balance[edge] = count + (forward ? 1 : -1);
                }
            }

            int open = 0;
            foreach (int count in balance.Values)
            {
                open += count == 0 ? 0 : 1;
            }

            Assert.That(open, Is.Zero, "open edges");
            Assert.That(Volume(mesh), Is.GreaterThan(0.0));
        }

        public static void FacesMatchNormals(MeshData mesh)
        {
            Assert.That(mesh.TriangleCount, Is.GreaterThan(0));
            Assert.That(mesh.Normals.Count, Is.EqualTo(mesh.VertexCount));
            Assert.That(mesh.Uvs.Count, Is.EqualTo(mesh.VertexCount));
            for (int i = 0; i < mesh.Indices.Count; i += 3)
            {
                Vector3 a = mesh.Positions[mesh.Indices[i]];
                Vector3 face = Vector3.Cross(mesh.Positions[mesh.Indices[i + 1]] - a, mesh.Positions[mesh.Indices[i + 2]] - a);
                Assert.That(face.Length(), Is.GreaterThan(0.0f), $"triangle {i / 3} is empty");
                for (int corner = 0; corner < 3; corner++)
                {
                    Vector3 normal = mesh.Normals[mesh.Indices[i + corner]];
                    Assert.That(normal.Length(), Is.EqualTo(1.0f).Within(1e-4f));
                    Assert.That(Vector3.Dot(Vector3.Normalize(face), normal), Is.GreaterThan(0.8f), $"triangle {i / 3}");
                }
            }
        }

        public static double Volume(MeshData mesh)
        {
            double sum = 0.0;
            for (int i = 0; i < mesh.Indices.Count; i += 3)
            {
                Vector3 a = mesh.Positions[mesh.Indices[i]];
                Vector3 b = mesh.Positions[mesh.Indices[i + 1]];
                Vector3 c = mesh.Positions[mesh.Indices[i + 2]];
                sum += Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0;
            }

            return sum;
        }

        /// <summary>Position on a 1 µm grid.</summary>
        private static (long, long, long) Key(Vector3 position) =>
            ((long)Math.Round(position.X * 1e6), (long)Math.Round(position.Y * 1e6), (long)Math.Round(position.Z * 1e6));
    }
}
