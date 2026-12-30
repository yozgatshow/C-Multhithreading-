using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>An axis aligned box standing on the ground.</summary>
    public struct Solid
    {
        public float X0, Z0, X1, Z1, Height;
        public bool Low;   // street furniture rather than a building
        public bool Lamp;
    }

    /// <summary>
    /// Static collision of the city: boxes in a uniform grid, circle push-out and ray casts.
    /// No Unity physics is involved, which keeps the handling identical to the original.
    /// </summary>
    public sealed class CollisionWorld
    {
        const float CellSize = 16f;
        const int GridHalf = 20;          // cells on each side of the origin, 320 m
        const int GridSize = GridHalf * 2;

        readonly List<Solid> solids = new List<Solid>(1024);
        readonly List<int>[] cells = new List<int>[GridSize * GridSize];
        Solid[] fast = Array.Empty<Solid>();
        int[] stamps = Array.Empty<int>();
        int stamp;

        public IReadOnlyList<Solid> Solids => solids;

        static int Cell(float v) => Mathf.Clamp(Mathf.FloorToInt(v / CellSize) + GridHalf, 0, GridSize - 1);

        public void Add(float x0, float z0, float x1, float z1, float height = 20f, bool low = false, bool lamp = false)
        {
            int index = solids.Count;
            solids.Add(new Solid { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Height = height, Low = low, Lamp = lamp });
            for (int i = Cell(x0); i <= Cell(x1); i++)
            for (int j = Cell(z0); j <= Cell(z1); j++)
            {
                int k = i * GridSize + j;
                (cells[k] ?? (cells[k] = new List<int>(8))).Add(index);
            }
        }

        /// <summary>Call once after the last solid was added.</summary>
        public void Freeze()
        {
            fast = solids.ToArray();
            stamps = new int[fast.Length];
            stamp = 0;
        }

        /// <summary>Pushes a circle out of the static geometry. Returns true and the last contact normal on a hit.</summary>
        public bool PushOut(ref float x, ref float z, float radius, out float normalX, out float normalZ)
        {
            bool hit = false;
            normalX = normalZ = 0f;
            stamp++;
            int i0 = Cell(x - radius), i1 = Cell(x + radius), j0 = Cell(z - radius), j1 = Cell(z + radius);
            for (int i = i0; i <= i1; i++)
            for (int j = j1; j >= j0; j--)
            {
                var list = cells[i * GridSize + j];
                if (list == null) continue;
                for (int n = 0; n < list.Count; n++)
                {
                    int id = list[n];
                    if (stamps[id] == stamp) continue;
                    stamps[id] = stamp;
                    ref readonly Solid s = ref fast[id];
                    float cx = Mathf.Clamp(x, s.X0, s.X1), cz = Mathf.Clamp(z, s.Z0, s.Z1);
                    float dx = x - cx, dz = z - cz, d2 = dx * dx + dz * dz;
                    if (d2 >= radius * radius) continue;
                    hit = true;
                    if (d2 > 1e-8f)
                    {
                        float d = Mathf.Sqrt(d2);
                        normalX = dx / d;
                        normalZ = dz / d;
                        x = cx + normalX * radius;
                        z = cz + normalZ * radius;
                        continue;
                    }
                    // the centre is inside the box: leave through the nearest side
                    float west = x - s.X0, east = s.X1 - x, south = z - s.Z0, north = s.Z1 - z;
                    float best = Mathf.Min(Mathf.Min(west, east), Mathf.Min(south, north));
                    normalX = normalZ = 0f;
                    if (best == west) { x = s.X0 - radius; normalX = -1f; }
                    else if (best == east) { x = s.X1 + radius; normalX = 1f; }
                    else if (best == north) { z = s.Z1 + radius; normalZ = 1f; }
                    else { z = s.Z0 - radius; normalZ = -1f; }
                }
            }

            // the edge of the playable world
            float maxX = CityLayout.EdgeX - radius - .1f;
            float maxZ = CityLayout.NorthEdge - radius - .1f;
            float minZ = CityLayout.QuayEdge + radius + .6f;
            if (x > maxX) { x = maxX; hit = true; normalX = -1f; normalZ = 0f; }
            if (x < -maxX) { x = -maxX; hit = true; normalX = 1f; normalZ = 0f; }
            if (z > maxZ) { z = maxZ; hit = true; normalX = 0f; normalZ = -1f; }
            if (z < minZ) { z = minZ; hit = true; normalX = 0f; normalZ = 1f; }
            return hit;
        }

        public bool PushOut(ref Vector3 p, float radius) => PushOut(ref p.x, ref p.z, radius, out _, out _);

        /// <summary>
        /// Distance along a ray to the first box, or <paramref name="max"/>. Boxes that contain the origin are ignored.
        /// The direction does not have to be normalised; the result is in units of its length.
        /// </summary>
        public float RayCast(Vector3 origin, Vector3 dir, float max)
        {
            stamp++;
            float best = max;
            // walk the grid cells under the ray, nearest first
            int i = Cell(origin.x), j = Cell(origin.z);
            int stepX = dir.x > 0f ? 1 : -1, stepZ = dir.z > 0f ? 1 : -1;
            bool alongX = Mathf.Abs(dir.x) > 1e-9f, alongZ = Mathf.Abs(dir.z) > 1e-9f;
            float edgeX = (i - GridHalf + (stepX > 0 ? 1 : 0)) * CellSize, edgeZ = (j - GridHalf + (stepZ > 0 ? 1 : 0)) * CellSize;
            float nextX = alongX ? (edgeX - origin.x) / dir.x : float.PositiveInfinity;
            float nextZ = alongZ ? (edgeZ - origin.z) / dir.z : float.PositiveInfinity;
            float deltaX = alongX ? CellSize / Mathf.Abs(dir.x) : float.PositiveInfinity;
            float deltaZ = alongZ ? CellSize / Mathf.Abs(dir.z) : float.PositiveInfinity;
            while (true)
            {
                var list = cells[i * GridSize + j];
                if (list != null)
                    for (int n = 0; n < list.Count; n++)
                    {
                        int id = list[n];
                        if (stamps[id] == stamp) continue;
                        stamps[id] = stamp;
                        float t = Enter(in fast[id], origin, dir, best);
                        if (t > 0f && t < best) best = t;
                    }
                float leave = Mathf.Min(nextX, nextZ);
                if (leave >= best) return best;
                if (nextX < nextZ) { i += stepX; nextX += deltaX; }
                else { j += stepZ; nextZ += deltaZ; }
                if (i < 0 || j < 0 || i >= GridSize || j >= GridSize) return best;
            }
        }

        /// <summary>Slab test; returns the entry distance or -1.</summary>
        static float Enter(in Solid s, Vector3 o, Vector3 d, float max)
        {
            float a = 0f, b = max;
            if (!Slab(o.x, d.x, s.X0, s.X1, ref a, ref b)) return -1f;
            if (!Slab(o.z, d.z, s.Z0, s.Z1, ref a, ref b)) return -1f;
            if (Mathf.Abs(d.y) < 1e-9f) return o.y > s.Height ? -1f : a;
            return Slab(o.y, d.y, 0f, s.Height, ref a, ref b) ? a : -1f;
        }

        static bool Slab(float o, float d, float lo, float hi, ref float a, ref float b)
        {
            if (Mathf.Abs(d) < 1e-9f) return o >= lo && o <= hi;
            float u = (lo - o) / d, v = (hi - o) / d;
            if (u > v) { float t = u; u = v; v = t; }
            if (u > a) a = u;
            if (v < b) b = v;
            return a <= b;
        }

        /// <summary>True when nothing static stands between two points.</summary>
        public bool LineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-6f) return true;
            return RayCast(from, d / length, length) >= length - .01f;
        }
    }
}
