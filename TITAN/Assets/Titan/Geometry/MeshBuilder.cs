using System;
using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry
{
    /// <summary>
    /// Builds machine-like shapes: chamfered boxes, turned parts, extruded plates and cables. Shapes are added at the current
    /// <see cref="Transform"/>, which may rotate and move but not scale or mirror.
    /// </summary>
    public sealed class MeshBuilder
    {
        /// <summary>Neighbouring faces of a turned part that meet at less than this angle are shaded as one smooth surface.</summary>
        private const double SmoothingAngle = 30.0 * Math.PI / 180.0;

        private readonly MeshData _mesh = new MeshData();

        public Matrix4x4 Transform { get; set; } = Matrix4x4.Identity;

        public MeshData Mesh => _mesh;

        /// <summary>Box with bevelled edges. Real parts have no perfectly sharp edges, and the bevels catch the light.</summary>
        public void AddBox(Vector3 centre, Vector3 size, float chamfer = 0.0f)
        {
            Vector3 half = 0.5f * size;
            float limit = Math.Min(half.X, Math.Min(half.Y, half.Z));
            if (!(limit > 0.0f))
            {
                throw new ArgumentOutOfRangeException(nameof(size), size, "All edges must be longer than zero.");
            }

            float c = Math.Max(0.0f, Math.Min(chamfer, 0.999f * limit));
            for (int axis = 0; axis < 3; axis++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    AddBoxFace(centre, half, c, axis, side);
                }
            }

            if (c <= 0.0f)
            {
                return;
            }

            for (int axis = 0; axis < 3; axis++)
            {
                for (int s1 = -1; s1 <= 1; s1 += 2)
                {
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                    {
                        AddBoxEdge(centre, half, c, axis, s1, s2);
                    }
                }
            }

            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        var sign = new Vector3(x, y, z);
                        AddFacet(
                            sign,
                            centre + sign * new Vector3(half.X, half.Y - c, half.Z - c),
                            centre + sign * new Vector3(half.X - c, half.Y, half.Z - c),
                            centre + sign * new Vector3(half.X - c, half.Y - c, half.Z));
                    }
                }
            }
        }

        /// <summary>
        /// Turned part around the Z axis. The profile lists (radius, z) points; walking along it, the material is on the left
        /// when radius points right and z points up. Profiles that start and end at radius 0 give closed parts.
        /// </summary>
        public void AddLathe(IReadOnlyList<Vector2> profile, int segments = 48)
        {
            if (profile == null || profile.Count < 2)
            {
                throw new ArgumentException("A profile needs at least two points.", nameof(profile));
            }

            if (segments < 3)
            {
                throw new ArgumentOutOfRangeException(nameof(segments));
            }

            // Vertices are shared between neighbouring bands only where the profile bends gently.
            float along = 0.0f;
            for (int i = 0; i + 1 < profile.Count; i++)
            {
                Vector2 from = profile[i];
                Vector2 to = profile[i + 1];
                float length = Vector2.Distance(from, to);
                if (length < 1e-9f)
                {
                    throw new ArgumentException($"Profile points {i} and {i + 1} coincide.", nameof(profile));
                }

                Vector2 normal = BandNormal(from, to);
                Vector2 startNormal = i > 0 ? SharedNormal(BandNormal(profile[i - 1], from), normal) : normal;
                Vector2 endNormal = i + 2 < profile.Count ? SharedNormal(BandNormal(to, profile[i + 2]), normal) : normal;
                AddLatheBand(from, to, startNormal, endNormal, along, length, segments);
                along += length;
            }
        }

        /// <summary>Solid cylinder around Z from z0 to z1 with bevelled rims.</summary>
        public void AddCylinder(float radius, float z0, float z1, float chamfer = 0.0f, int segments = 48)
        {
            float c = Math.Max(0.0f, Math.Min(chamfer, 0.999f * Math.Min(radius, 0.5f * (z1 - z0))));
            var profile = new List<Vector2> { new Vector2(0.0f, z0), new Vector2(radius - c, z0) };
            if (c > 0.0f)
            {
                profile.Add(new Vector2(radius, z0 + c));
                profile.Add(new Vector2(radius, z1 - c));
            }

            profile.Add(new Vector2(radius - c, z1));
            profile.Add(new Vector2(0.0f, z1));
            AddLathe(profile, segments);
        }

        /// <summary>
        /// Plate cut from a flat outline in the XY plane, from z0 to z1. The outline runs counter-clockwise with X to the right and
        /// Y up; holes may run either way. Side walls are smooth where the outline bends gently, such as around holes.
        /// </summary>
        public void AddExtrusion(
            IReadOnlyList<Vector2> outline, float z0, float z1, IReadOnlyList<IReadOnlyList<Vector2>> holes = null)
        {
            if (!(z1 > z0))
            {
                throw new ArgumentException("z1 must be above z0.");
            }

            List<Vector2> points = Polygon.WithDirection(outline, counterClockwise: true);
            var loops = new List<List<Vector2>> { points };
            if (holes != null)
            {
                foreach (IReadOnlyList<Vector2> hole in holes)
                {
                    loops.Add(Polygon.WithDirection(hole, counterClockwise: false));
                }
            }

            List<Vector2> triangles = Polygon.Triangulate(loops);
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector2 a = triangles[i];
                Vector2 b = triangles[i + 1];
                Vector2 c = triangles[i + 2];
                AddFacet(Vector3.UnitZ, At(a, z1), At(b, z1), At(c, z1));
                AddFacet(-Vector3.UnitZ, At(a, z0), At(b, z0), At(c, z0));
            }

            foreach (List<Vector2> loop in loops)
            {
                AddWall(loop, z0, z1);
            }
        }

        /// <summary>Round cable or pipe that follows a smooth curve through the given points.</summary>
        public void AddTube(IReadOnlyList<Vector3> points, float radius, int segments = 12, int samplesPerSpan = 10)
        {
            if (points == null || points.Count < 2)
            {
                throw new ArgumentException("A tube needs at least two points.", nameof(points));
            }

            List<Vector3> path = SampleCurve(points, samplesPerSpan);
            Vector3 tangent = Vector3.Normalize(path[1] - path[0]);
            Vector3 side = Perpendicular(tangent);
            int previousRing = -1;
            float along = 0.0f;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 next = i + 1 < path.Count ? path[i + 1] : path[i];
                Vector3 previous = i > 0 ? path[i - 1] : path[i];
                along += Vector3.Distance(previous, path[i]);
                Vector3 newTangent = Vector3.Normalize(next - previous);

                // Carrying the side vector along instead of deriving it anew keeps the tube from twisting.
                side = Vector3.Normalize(side - Vector3.Dot(side, newTangent) * newTangent);
                Vector3 up = Vector3.Cross(newTangent, side);
                int ring = _mesh.VertexCount;
                for (int s = 0; s <= segments; s++)
                {
                    double angle = 2.0 * Math.PI * s / segments;
                    Vector3 normal = (float)Math.Cos(angle) * side + (float)Math.Sin(angle) * up;
                    AddVertex(path[i] + radius * normal, normal, new Vector2((float)angle * radius, along));
                }

                if (previousRing >= 0)
                {
                    ConnectRings(previousRing, ring, segments);
                }

                previousRing = ring;
            }

            AddDisc(path[0], -Vector3.Normalize(path[1] - path[0]), radius, segments);
            AddDisc(path[path.Count - 1], Vector3.Normalize(path[path.Count - 1] - path[path.Count - 2]), radius, segments);
        }

        /// <summary>Hexagon socket head cap screw on a surface at z = 0, head towards +Z. The size is the thread diameter, m.</summary>
        public void AddSocketScrew(Vector3 position, float size)
        {
            Matrix4x4 previous = Transform;
            Transform = Matrix4x4.CreateTranslation(position) * previous;

            // Head proportions of ISO 4762: diameter 1.5 d, height d, socket about 0.8 d wide and 0.5 d deep.
            float radius = 0.75f * size;
            float chamfer = 0.08f * size;
            float socketRadius = 0.8f * size / (float)Math.Sqrt(3.0);
            List<Vector2> socket = Polygon.Regular(6, socketRadius);
            AddLathe(
                new[]
                {
                    new Vector2(radius, 0.0f), new Vector2(radius, size - chamfer), new Vector2(radius - chamfer, size),
                },
                24);
            List<Vector2> triangles = Polygon.Triangulate(new List<List<Vector2>>
            {
                Polygon.Regular(24, radius - chamfer),
                Polygon.WithDirection(socket, counterClockwise: false),
            });
            for (int i = 0; i < triangles.Count; i += 3)
            {
                AddFacet(Vector3.UnitZ, At(triangles[i], size), At(triangles[i + 1], size), At(triangles[i + 2], size));
            }

            AddWall(Polygon.WithDirection(socket, counterClockwise: false), 0.5f * size, size);
            for (int i = 1; i + 1 < socket.Count; i++)
            {
                AddFacet(Vector3.UnitZ, At(socket[0], 0.5f * size), At(socket[i], 0.5f * size), At(socket[i + 1], 0.5f * size));
            }

            Transform = previous;
        }

        /// <summary>Raised lettering in the XY plane, readable when looking along +Z.</summary>
        public void AddText(string text, Vector3 position, float height, float strokeWidth, float depth, TextAlignment alignment)
        {
            float x = position.X - StrokeFont.Width(text) * height * ((int)alignment * 0.5f);
            foreach (StrokeFont.Stroke stroke in StrokeFont.Layout(text))
            {
                var from = new Vector2(x + stroke.From.X * height, position.Y + stroke.From.Y * height);
                var to = new Vector2(x + stroke.To.X * height, position.Y + stroke.To.Y * height);
                AddExtrusion(Polygon.Capsule(from, to, 0.5f * strokeWidth, 3), position.Z - depth, position.Z);
            }
        }

        private static Vector3 At(Vector2 point, float z) => new Vector3(point, z);

        private static Vector2 BandNormal(Vector2 from, Vector2 to)
        {
            Vector2 direction = Vector2.Normalize(to - from);
            return new Vector2(direction.Y, -direction.X);
        }

        private static Vector2 SharedNormal(Vector2 neighbour, Vector2 own) =>
            Vector2.Dot(neighbour, own) > Math.Cos(SmoothingAngle) ? Vector2.Normalize(neighbour + own) : own;

        private static Vector3 Perpendicular(Vector3 direction)
        {
            Vector3 helper = Math.Abs(direction.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            return Vector3.Normalize(Vector3.Cross(helper, direction));
        }

        /// <summary>
        /// Centripetal Catmull-Rom curve through all points. Unlike the uniform variant it forms no loops when the points are
        /// unevenly spaced.
        /// </summary>
        private static List<Vector3> SampleCurve(IReadOnlyList<Vector3> points, int samplesPerSpan)
        {
            var path = new List<Vector3>();
            int last = points.Count - 1;
            for (int i = 0; i < last; i++)
            {
                Vector3 p1 = points[i];
                Vector3 p2 = points[i + 1];
                Vector3 p0 = i > 0 ? points[i - 1] : 2.0f * p1 - p2;
                Vector3 p3 = i + 2 <= last ? points[i + 2] : 2.0f * p2 - p1;
                float t1 = Knot(p0, p1);
                float t2 = t1 + Knot(p1, p2);
                float t3 = t2 + Knot(p2, p3);
                for (int s = 0; s < samplesPerSpan; s++)
                {
                    float t = t1 + (t2 - t1) * s / samplesPerSpan;
                    Vector3 a1 = Vector3.Lerp(p0, p1, t / t1);
                    Vector3 a2 = Vector3.Lerp(p1, p2, (t - t1) / (t2 - t1));
                    Vector3 a3 = Vector3.Lerp(p2, p3, (t - t2) / (t3 - t2));
                    Vector3 b1 = Vector3.Lerp(a1, a2, t / t2);
                    Vector3 b2 = Vector3.Lerp(a2, a3, (t - t1) / (t3 - t1));
                    path.Add(Vector3.Lerp(b1, b2, (t - t1) / (t2 - t1)));
                }
            }

            path.Add(points[last]);
            return path;
        }

        private static float Knot(Vector3 from, Vector3 to) => (float)Math.Sqrt(Vector3.Distance(from, to));

        private void AddBoxFace(Vector3 centre, Vector3 half, float chamfer, int axis, int side)
        {
            Vector3 normal = side * Axis(axis);
            Vector3 u = (Component(half, (axis + 1) % 3) - chamfer) * Axis((axis + 1) % 3);
            Vector3 v = (Component(half, (axis + 2) % 3) - chamfer) * Axis((axis + 2) % 3);
            Vector3 middle = centre + Component(half, axis) * normal;
            AddQuad(normal, middle - u - v, middle + u - v, middle + u + v, middle - u + v);
        }

        private void AddBoxEdge(Vector3 centre, Vector3 half, float chamfer, int axis, int s1, int s2)
        {
            int a1 = (axis + 1) % 3;
            int a2 = (axis + 2) % 3;
            Vector3 along = (Component(half, axis) - chamfer) * Axis(axis);
            Vector3 p = centre + s1 * Component(half, a1) * Axis(a1) + s2 * (Component(half, a2) - chamfer) * Axis(a2);
            Vector3 q = centre + s1 * (Component(half, a1) - chamfer) * Axis(a1) + s2 * Component(half, a2) * Axis(a2);
            AddQuad(s1 * Axis(a1) + s2 * Axis(a2), p - along, p + along, q + along, q - along);
        }

        private void AddLatheBand(
            Vector2 from, Vector2 to, Vector2 startNormal, Vector2 endNormal, float along, float length, int segments)
        {
            int first = _mesh.VertexCount;
            float textureRadius = Math.Max(from.X, to.X);
            for (int s = 0; s <= segments; s++)
            {
                double angle = 2.0 * Math.PI * s / segments;
                var radial = new Vector3((float)Math.Cos(angle), (float)Math.Sin(angle), 0.0f);
                float u = (float)angle * textureRadius;
                AddVertex(from.X * radial + from.Y * Vector3.UnitZ, startNormal.X * radial + startNormal.Y * Vector3.UnitZ, new Vector2(u, along));
                AddVertex(to.X * radial + to.Y * Vector3.UnitZ, endNormal.X * radial + endNormal.Y * Vector3.UnitZ, new Vector2(u, along + length));
            }

            for (int s = 0; s < segments; s++)
            {
                int a = first + 2 * s;
                if (from.X > 0.0f)
                {
                    _mesh.AddTriangle(a, a + 2, a + 1);
                }

                if (to.X > 0.0f)
                {
                    _mesh.AddTriangle(a + 1, a + 2, a + 3);
                }
            }
        }

        private void AddWall(List<Vector2> loop, float z0, float z1)
        {
            float along = 0.0f;
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 from = loop[i];
                Vector2 to = loop[(i + 1) % loop.Count];
                Vector2 normal = BandNormal(from, to);
                Vector2 startNormal = SharedNormal(BandNormal(loop[(i + loop.Count - 1) % loop.Count], from), normal);
                Vector2 endNormal = SharedNormal(BandNormal(to, loop[(i + 2) % loop.Count]), normal);
                float length = Vector2.Distance(from, to);
                int a = AddVertex(At(from, z0), new Vector3(startNormal, 0.0f), new Vector2(along, z0));
                int b = AddVertex(At(to, z0), new Vector3(endNormal, 0.0f), new Vector2(along + length, z0));
                int c = AddVertex(At(to, z1), new Vector3(endNormal, 0.0f), new Vector2(along + length, z1));
                int d = AddVertex(At(from, z1), new Vector3(startNormal, 0.0f), new Vector2(along, z1));
                _mesh.AddTriangle(a, b, c);
                _mesh.AddTriangle(a, c, d);
                along += length;
            }
        }

        private void AddDisc(Vector3 centre, Vector3 normal, float radius, int segments)
        {
            Vector3 side = Perpendicular(normal);
            Vector3 up = Vector3.Cross(normal, side);
            Vector3 Rim(int s)
            {
                double angle = 2.0 * Math.PI * s / segments;
                return centre + radius * ((float)Math.Cos(angle) * side + (float)Math.Sin(angle) * up);
            }

            for (int s = 0; s < segments; s++)
            {
                AddFacet(normal, centre, Rim(s), Rim(s + 1));
            }
        }

        private void ConnectRings(int lower, int upper, int segments)
        {
            for (int s = 0; s < segments; s++)
            {
                _mesh.AddTriangle(lower + s, lower + s + 1, upper + s + 1);
                _mesh.AddTriangle(lower + s, upper + s + 1, upper + s);
            }
        }

        private void AddQuad(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddFacet(normal, a, b, c);
            AddFacet(normal, a, c, d);
        }

        /// <summary>Flat triangle that faces roughly along <paramref name="towards"/>, whatever the order of its corners.</summary>
        private void AddFacet(Vector3 towards, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 cross = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(cross, towards) < 0.0f)
            {
                (b, c) = (c, b);
                cross = -cross;
            }

            Vector3 normal = Vector3.Normalize(cross);
            int first = AddVertex(a, normal, Project(a, normal));
            AddVertex(b, normal, Project(b, normal));
            AddVertex(c, normal, Project(c, normal));
            _mesh.AddTriangle(first, first + 1, first + 2);
        }

        /// <summary>Drops the axis the surface faces most, which maps textures onto flat faces without distortion.</summary>
        private static Vector2 Project(Vector3 point, Vector3 normal)
        {
            Vector3 size = Vector3.Abs(normal);
            if (size.X >= size.Y && size.X >= size.Z)
            {
                return new Vector2(point.Z, point.Y);
            }

            return size.Y >= size.Z ? new Vector2(point.X, point.Z) : new Vector2(point.X, point.Y);
        }

        private static Vector3 Axis(int index) => index == 0 ? Vector3.UnitX : index == 1 ? Vector3.UnitY : Vector3.UnitZ;

        private static float Component(Vector3 vector, int index) => index == 0 ? vector.X : index == 1 ? vector.Y : vector.Z;

        private int AddVertex(Vector3 position, Vector3 normal, Vector2 uv) =>
            _mesh.AddVertex(
                Vector3.Transform(position, Transform), Vector3.Normalize(Vector3.TransformNormal(normal, Transform)), uv);
    }

    public enum TextAlignment
    {
        Left,
        Centre,
        Right,
    }
}
