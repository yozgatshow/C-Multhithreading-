using System;
using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry
{
    /// <summary>Flat outlines with X to the right and Y up.</summary>
    public static class Polygon
    {
        /// <summary>Quality of a corner that points inwards and cannot be cut off.</summary>
        private const double NotAnEar = double.NegativeInfinity;

        /// <summary>Quality of a corner that has to be looked at.</summary>
        private const double Unknown = double.NaN;

        public static List<Vector2> Regular(int corners, float radius, Vector2 centre = default)
        {
            var points = new List<Vector2>(corners);
            for (int i = 0; i < corners; i++)
            {
                double angle = 2.0 * Math.PI * i / corners;
                points.Add(centre + radius * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)));
            }

            return points;
        }

        public static List<Vector2> RoundedRectangle(Vector2 centre, Vector2 size, float radius, int segmentsPerCorner = 6)
        {
            Vector2 half = 0.5f * size;
            float r = Math.Min(radius, 0.999f * Math.Min(half.X, half.Y));
            var points = new List<Vector2>();
            for (int corner = 0; corner < 4; corner++)
            {
                var sign = new Vector2(corner == 0 || corner == 3 ? 1.0f : -1.0f, corner < 2 ? 1.0f : -1.0f);
                Vector2 middle = centre + sign * (half - new Vector2(r));
                AddArc(points, middle, r, 0.5 * Math.PI * corner, 0.5 * Math.PI * (corner + 1), segmentsPerCorner);
            }

            return points;
        }

        /// <summary>Thick line with round ends.</summary>
        public static List<Vector2> Capsule(Vector2 from, Vector2 to, float radius, int segmentsPerEnd = 8)
        {
            Vector2 direction = to - from;
            double angle = direction == Vector2.Zero ? 0.0 : Math.Atan2(direction.Y, direction.X);
            var points = new List<Vector2>();
            AddArc(points, to, radius, angle - 0.5 * Math.PI, angle + 0.5 * Math.PI, segmentsPerEnd);
            AddArc(points, from, radius, angle + 0.5 * Math.PI, angle + 1.5 * Math.PI, segmentsPerEnd);
            return points;
        }

        /// <summary>Cross-section of an aluminium building profile with a T-slot in each side.</summary>
        public static List<Vector2> SlotProfile(float size)
        {
            float half = 0.5f * size;
            float opening = 0.11f * size;
            float inner = 0.22f * size;
            float lip = half - 0.10f * size;
            float bottom = half - 0.30f * size;
            float bevel = 0.04f * size;
            var side = new[]
            {
                new Vector2(half, bevel - half), new Vector2(half, -opening), new Vector2(lip, -opening), new Vector2(lip, -inner),
                new Vector2(bottom, -0.5f * inner), new Vector2(bottom, 0.5f * inner), new Vector2(lip, inner),
                new Vector2(lip, opening), new Vector2(half, opening), new Vector2(half, half - bevel),
            };
            var points = new List<Vector2>();
            for (int quarter = 0; quarter < 4; quarter++)
            {
                foreach (Vector2 p in side)
                {
                    points.Add(quarter == 0 ? p : quarter == 1 ? new Vector2(-p.Y, p.X) : quarter == 2 ? -p : new Vector2(p.Y, -p.X));
                }
            }

            return points;
        }

        /// <summary>Holes on a pitch circle, as in a flange.</summary>
        public static List<IReadOnlyList<Vector2>> BoltCircle(int count, float circleRadius, float holeRadius, double firstAngle = 0.0)
        {
            var holes = new List<IReadOnlyList<Vector2>>();
            foreach (Vector2 position in CirclePositions(count, circleRadius, firstAngle))
            {
                holes.Add(Regular(16, holeRadius, position));
            }

            return holes;
        }

        public static IEnumerable<Vector2> CirclePositions(int count, float radius, double firstAngle = 0.0)
        {
            for (int i = 0; i < count; i++)
            {
                double angle = firstAngle + 2.0 * Math.PI * i / count;
                yield return radius * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
            }
        }

        /// <summary>Positive for counter-clockwise outlines.</summary>
        public static double SignedArea(IReadOnlyList<Vector2> points)
        {
            double twice = 0.0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                twice += (double)a.X * b.Y - (double)b.X * a.Y;
            }

            return 0.5 * twice;
        }

        public static List<Vector2> WithDirection(IReadOnlyList<Vector2> points, bool counterClockwise)
        {
            if (points == null || points.Count < 3)
            {
                throw new ArgumentException("An outline needs at least three points.", nameof(points));
            }

            var result = new List<Vector2>(points);
            if (SignedArea(result) > 0.0 != counterClockwise)
            {
                result.Reverse();
            }

            return result;
        }

        /// <summary>
        /// Splits an outline with holes into triangles by ear clipping. The first loop is the outline (counter-clockwise), the
        /// others are holes (clockwise). Returns three corners per triangle, counter-clockwise.
        /// </summary>
        public static List<Vector2> Triangulate(IReadOnlyList<List<Vector2>> loops)
        {
            var outline = new List<Vector2>(loops[0]);
            var holes = new List<List<Vector2>>();
            for (int i = 1; i < loops.Count; i++)
            {
                holes.Add(loops[i]);
            }

            // Cutting a slit to each hole turns the shape into one outline. Rightmost holes first, so slits never cross a hole.
            holes.Sort((a, b) => MaxX(b).CompareTo(MaxX(a)));
            foreach (List<Vector2> hole in holes)
            {
                outline = JoinHole(outline, hole);
            }

            // Cutting off a corner never puts another one into a triangle, so a quality stays the same until one of the neighbours goes. Only
            // corners that others were in the way of have to be looked at again.
            var qualities = new List<double>(outline.Count);
            for (int i = 0; i < outline.Count; i++)
            {
                qualities.Add(Unknown);
            }

            var triangles = new List<Vector2>(3 * outline.Count);
            while (outline.Count > 3)
            {
                int ear = FindEar(outline, qualities);
                AddTriangle(triangles, outline, ear);
                outline.RemoveAt(ear);
                qualities.RemoveAt(ear);
                qualities[(ear + qualities.Count - 1) % qualities.Count] = Unknown;
                qualities[ear % qualities.Count] = Unknown;
            }

            AddTriangle(triangles, outline, 1);
            return triangles;
        }

        private static void AddArc(List<Vector2> points, Vector2 centre, float radius, double from, double to, int segments)
        {
            for (int i = 0; i <= segments; i++)
            {
                double angle = from + (to - from) * i / segments;
                points.Add(centre + radius * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)));
            }
        }

        private static void AddTriangle(List<Vector2> triangles, List<Vector2> outline, int middle)
        {
            Vector2 a = outline[(middle + outline.Count - 1) % outline.Count];
            Vector2 b = outline[middle];
            Vector2 c = outline[(middle + 1) % outline.Count];

            // Corners on a straight line, for example next to a slit, enclose nothing.
            if (Cross(a, b, c) > 1e-14)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
        }

        /// <summary>The best corner to cut off. Fills in the qualities that are not known yet.</summary>
        private static int FindEar(List<Vector2> outline, List<double> qualities)
        {
            int best = -1;
            double bestQuality = NotAnEar;
            for (int i = 0; i < outline.Count; i++)
            {
                if (double.IsNaN(qualities[i]))
                {
                    qualities[i] = EarQuality(outline, i);
                }

                if (qualities[i] > bestQuality)
                {
                    bestQuality = qualities[i];
                    best = i;
                }
            }

            return best >= 0 ? best : throw new ArgumentException("The outline crosses itself or a hole.");
        }

        private static double EarQuality(List<Vector2> outline, int corner)
        {
            Vector2 a = outline[(corner + outline.Count - 1) % outline.Count];
            Vector2 b = outline[corner];
            Vector2 c = outline[(corner + 1) % outline.Count];
            double cross = Cross(a, b, c);
            if (cross < -1e-14)
            {
                return NotAnEar;
            }

            if (ContainsCorner(outline, a, b, c))
            {
                return Unknown;
            }

            // Fat triangles first: slivers shade badly.
            double longest = Math.Max(Vector2.DistanceSquared(a, b), Math.Max(Vector2.DistanceSquared(b, c), Vector2.DistanceSquared(c, a)));
            return longest > 0.0 ? cross / longest : 0.0;
        }

        private static bool ContainsCorner(List<Vector2> outline, Vector2 a, Vector2 b, Vector2 c)
        {
            foreach (Vector2 p in outline)
            {
                if (p != a && p != b && p != c && Cross(a, b, p) >= 0.0 && Cross(b, c, p) >= 0.0 && Cross(c, a, p) >= 0.0)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<Vector2> JoinHole(List<Vector2> outline, List<Vector2> hole)
        {
            int start = 0;
            for (int i = 1; i < hole.Count; i++)
            {
                if (hole[i].X > hole[start].X)
                {
                    start = i;
                }
            }

            int target = -1;
            float shortest = float.MaxValue;
            for (int i = 0; i < outline.Count; i++)
            {
                float distance = Vector2.DistanceSquared(outline[i], hole[start]);
                if (distance < shortest && IsVisible(outline, hole, i, hole[start]))
                {
                    shortest = distance;
                    target = i;
                }
            }

            if (target < 0)
            {
                throw new ArgumentException("A hole lies outside the outline or touches it.");
            }

            var joined = new List<Vector2>(outline.Count + hole.Count + 2);
            joined.AddRange(outline.GetRange(0, target + 1));
            for (int i = 0; i <= hole.Count; i++)
            {
                joined.Add(hole[(start + i) % hole.Count]);
            }

            joined.AddRange(outline.GetRange(target, outline.Count - target));
            return joined;
        }

        private static bool IsVisible(List<Vector2> outline, List<Vector2> hole, int corner, Vector2 from)
        {
            Vector2 a = outline[(corner + outline.Count - 1) % outline.Count];
            Vector2 b = outline[corner];
            Vector2 c = outline[(corner + 1) % outline.Count];
            bool inside = Cross(a, b, c) >= 0.0
                ? Cross(a, b, from) > 0.0 && Cross(b, c, from) > 0.0
                : Cross(a, b, from) > 0.0 || Cross(b, c, from) > 0.0;
            return inside && !CrossesAny(outline, from, b) && !CrossesAny(hole, from, b);
        }

        private static bool CrossesAny(List<Vector2> loop, Vector2 from, Vector2 to)
        {
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 p = loop[i];
                Vector2 q = loop[(i + 1) % loop.Count];
                if (p == from || p == to || q == from || q == to)
                {
                    continue;
                }

                if (Cross(from, to, p) > 0.0 != Cross(from, to, q) > 0.0 && Cross(p, q, from) > 0.0 != Cross(p, q, to) > 0.0)
                {
                    return true;
                }
            }

            return false;
        }

        private static float MaxX(List<Vector2> points)
        {
            float max = float.MinValue;
            foreach (Vector2 point in points)
            {
                max = Math.Max(max, point.X);
            }

            return max;
        }

        private static double Cross(Vector2 a, Vector2 b, Vector2 c) =>
            ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);
    }
}
