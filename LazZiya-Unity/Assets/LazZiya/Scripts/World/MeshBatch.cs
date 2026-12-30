using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>
    /// Collects quads and boxes of one material for one part of the city.
    /// Input uses the axes of the city plan (x east, z SOUTH, counter-clockwise faces);
    /// the finished mesh is in Unity's axes (z north, clockwise faces).
    /// </summary>
    public sealed class MeshBatch
    {
        readonly List<Vector3> positions = new List<Vector3>(1024);
        readonly List<Vector3> normals = new List<Vector3>(1024);
        readonly List<Vector2> uvs = new List<Vector2>(1024);
        readonly List<Color> colors = new List<Color>(1024);
        readonly List<int> indices = new List<int>(1536);

        public int VertexCount => positions.Count;

        static Vector3 FromPlan(Vector3 p) => new Vector3(p.x, p.y, -p.z);

        /// <summary>Four corners counter-clockwise seen from the front, uv rectangle from corner a to corner c.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvMin, Vector2 uvMax, Color color)
        {
            int k = positions.Count;
            positions.Add(FromPlan(a));
            positions.Add(FromPlan(b));
            positions.Add(FromPlan(c));
            positions.Add(FromPlan(d));
            var n = FromPlan(normal);
            for (int i = 0; i < 4; i++)
            {
                normals.Add(n);
                colors.Add(color);
            }
            uvs.Add(uvMin);
            uvs.Add(new Vector2(uvMax.x, uvMin.y));
            uvs.Add(uvMax);
            uvs.Add(new Vector2(uvMin.x, uvMax.y));
            indices.Add(k);
            indices.Add(k + 2);
            indices.Add(k + 1);
            indices.Add(k);
            indices.Add(k + 3);
            indices.Add(k + 2);
        }

        /// <summary>A box without its underside.</summary>
        public void Box(double x0, double x1, double y0, double y1, double z0, double z1, Color color, float uvScale = .25f)
        {
            float ax = (float)x0, bx = (float)x1, ay = (float)y0, by = (float)y1, az = (float)z0, bz = (float)z1;
            float w = (bx - ax) * uvScale, h = (by - ay) * uvScale, l = (bz - az) * uvScale;
            Quad(new Vector3(ax, ay, bz), new Vector3(bx, ay, bz), new Vector3(bx, by, bz), new Vector3(ax, by, bz), new Vector3(0, 0, 1), Vector2.zero, new Vector2(w, h), color);
            Quad(new Vector3(bx, ay, az), new Vector3(ax, ay, az), new Vector3(ax, by, az), new Vector3(bx, by, az), new Vector3(0, 0, -1), Vector2.zero, new Vector2(w, h), color);
            Quad(new Vector3(bx, ay, bz), new Vector3(bx, ay, az), new Vector3(bx, by, az), new Vector3(bx, by, bz), new Vector3(1, 0, 0), Vector2.zero, new Vector2(l, h), color);
            Quad(new Vector3(ax, ay, az), new Vector3(ax, ay, bz), new Vector3(ax, by, bz), new Vector3(ax, by, az), new Vector3(-1, 0, 0), Vector2.zero, new Vector2(l, h), color);
            Quad(new Vector3(ax, by, bz), new Vector3(bx, by, bz), new Vector3(bx, by, az), new Vector3(ax, by, az), new Vector3(0, 1, 0), Vector2.zero, new Vector2(w, l), color);
        }

        /// <summary>A flat rectangle on the ground, facing up.</summary>
        public void Floor(double x0, double x1, double y, double z0, double z1, Vector2 uvAtSouthWest, Vector2 uvAtNorthEast, Color color)
        {
            float ax = (float)x0, bx = (float)x1, h = (float)y, az = (float)z0, bz = (float)z1;
            Quad(new Vector3(ax, h, bz), new Vector3(bx, h, bz), new Vector3(bx, h, az), new Vector3(ax, h, az), Vector3.up, uvAtSouthWest, uvAtNorthEast, color);
        }

        /// <summary>
        /// A closed cone or cylinder with smooth sides, like three.js' CylinderGeometry. The caps are flat.
        /// </summary>
        public void Cylinder(Vector3 center, float radiusTop, float radiusBottom, float height, int segments, Color color, bool smooth = true)
        {
            float y0 = center.y - height * .5f, y1 = center.y + height * .5f;
            float slope = (radiusBottom - radiusTop) / height;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathX.TwoPi / segments, a1 = (i + 1) * MathX.TwoPi / segments;
                Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
                Vector3 c0 = new Vector3(center.x, y0, center.z), c1 = new Vector3(center.x, y1, center.z);
                int k = positions.Count;
                Quad(c0 + d0 * radiusBottom, c0 + d1 * radiusBottom, c1 + d1 * radiusTop, c1 + d0 * radiusTop, Vector3.up,
                    new Vector2((float)i / segments, 0f), new Vector2((i + 1f) / segments, 1f), color);
                Vector3 mid = (d0 + d1).normalized;
                Vector3 n0 = FromPlan(((smooth ? d0 : mid) + Vector3.up * slope).normalized), n1 = FromPlan(((smooth ? d1 : mid) + Vector3.up * slope).normalized);
                normals[k] = normals[k + 3] = n0;
                normals[k + 1] = normals[k + 2] = n1;
                if (radiusTop > 0f) Fan(c1, d0 * radiusTop, d1 * radiusTop, Vector3.up, color);
            }
        }

        void Fan(Vector3 center, Vector3 a, Vector3 b, Vector3 normal, Color color)
        {
            int k = positions.Count;
            positions.Add(FromPlan(center));
            positions.Add(FromPlan(center + a));
            positions.Add(FromPlan(center + b));
            var n = FromPlan(normal);
            for (int i = 0; i < 3; i++)
            {
                normals.Add(n);
                colors.Add(color);
                var p = positions[k + i];
                uvs.Add(new Vector2(p.x, p.z));
            }
            indices.Add(k);
            indices.Add(k + 2);
            indices.Add(k + 1);
        }

        /// <summary>A flat disc facing up.</summary>
        public void Disc(Vector3 center, float radius, int segments, Color color)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathX.TwoPi / segments, a1 = (i + 1) * MathX.TwoPi / segments;
                Fan(center, new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)) * radius, new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1)) * radius, Vector3.up, color);
            }
        }

        /// <summary>Builds the mesh; 32 bit indices only when 16 bits are not enough.</summary>
        public Mesh ToMesh(string name)
        {
            if (indices.Count == 0) return null;
            var mesh = new Mesh { name = name, indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
