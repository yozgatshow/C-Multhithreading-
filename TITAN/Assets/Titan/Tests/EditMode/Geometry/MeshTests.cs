using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using Titan.Geometry;

namespace Titan.Tests.Geometry
{
    public sealed class MeshTests
    {
        [Test]
        public void Box_IsClosedAndHasTheRightVolume()
        {
            var builder = new MeshBuilder();
            builder.AddBox(new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0.4f, 0.5f, 0.6f));
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);
            Assert.That(MeshCheck.Volume(builder.Mesh), Is.EqualTo(0.12).Within(0.01).Percent);
        }

        [Test]
        public void ChamferedBox_IsClosedAndSlightlySmaller()
        {
            var builder = new MeshBuilder();
            builder.AddBox(Vector3.Zero, new Vector3(1.0f, 1.0f, 1.0f), 0.1f);
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);

            // Each of the 12 edges loses a triangular prism, each of the 8 corners a further c³/6 beyond the prisms' overlap.
            double prisms = 12.0 * 0.5 * 0.1 * 0.1 * 0.8;
            double corners = 8.0 * (0.001 - 0.001 / 6.0);
            Assert.That(MeshCheck.Volume(builder.Mesh), Is.EqualTo(1.0 - prisms - corners).Within(0.01).Percent);
        }

        [Test]
        public void Cylinder_IsClosedAndHasTheRightVolume()
        {
            var builder = new MeshBuilder();
            builder.AddCylinder(0.05f, -0.02f, 0.02f, segments: 256);
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);
            Assert.That(MeshCheck.Volume(builder.Mesh), Is.EqualTo(Math.PI * 0.05 * 0.05 * 0.04).Within(0.1).Percent);
        }

        [Test]
        public void PlateWithHoles_LosesExactlyTheVolumeOfTheHoles()
        {
            List<Vector2> outline = Polygon.RoundedRectangle(Vector2.Zero, new Vector2(0.2f, 0.1f), 0.01f);
            List<IReadOnlyList<Vector2>> holes = Polygon.BoltCircle(8, 0.04f, 0.004f);
            holes.Add(Polygon.Regular(48, 0.03f));
            var builder = new MeshBuilder();
            builder.AddExtrusion(outline, 0.0f, 0.012f, holes);
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);

            double area = Polygon.SignedArea(outline);
            foreach (IReadOnlyList<Vector2> hole in holes)
            {
                area -= Math.Abs(Polygon.SignedArea(hole));
            }

            Assert.That(MeshCheck.Volume(builder.Mesh), Is.EqualTo(0.012 * area).Within(0.01).Percent);
        }

        [Test]
        public void ConcaveOutline_IsTriangulatedCompletely()
        {
            var cross = new List<Vector2>
            {
                new Vector2(1, 0), new Vector2(2, 0), new Vector2(2, 1), new Vector2(3, 1), new Vector2(3, 2), new Vector2(2, 2),
                new Vector2(2, 3), new Vector2(1, 3), new Vector2(1, 2), new Vector2(0, 2), new Vector2(0, 1), new Vector2(1, 1),
            };
            var builder = new MeshBuilder();
            builder.AddExtrusion(cross, 0.0f, 2.0f);
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);
            Assert.That(MeshCheck.Volume(builder.Mesh), Is.EqualTo(10.0).Within(0.001).Percent);
        }

        [Test]
        public void HoleOutsideTheOutline_IsRefused()
        {
            var builder = new MeshBuilder();
            var holes = new List<IReadOnlyList<Vector2>> { Polygon.Regular(12, 0.1f, new Vector2(5.0f, 0.0f)) };
            Assert.Throws<ArgumentException>(() => builder.AddExtrusion(Polygon.Regular(32, 1.0f), 0.0f, 1.0f, holes));
        }

        [Test]
        public void Tube_IsClosedAndKeepsItsRadius()
        {
            var builder = new MeshBuilder();
            builder.AddTube(new[] { Vector3.Zero, new Vector3(0.0f, 0.0f, 0.5f), new Vector3(0.0f, 0.0f, 1.0f) }, 0.01f, 64);
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);
            Assert.That(MeshCheck.Volume(builder.Mesh), Is.EqualTo(Math.PI * 1e-4).Within(0.5).Percent);
        }

        [Test]
        public void SocketScrew_IsClosedExceptForItsHiddenUnderside()
        {
            var builder = new MeshBuilder();
            builder.AddSocketScrew(new Vector3(0.1f, 0.0f, 0.0f), 0.006f);
            MeshCheck.FacesMatchNormals(builder.Mesh);
            foreach (Vector3 position in builder.Mesh.Positions)
            {
                Assert.That(position.Z, Is.InRange(-1e-7f, 0.006f + 1e-7f));
            }
        }

        [Test]
        public void Transform_RotatesNormalsToo()
        {
            var builder = new MeshBuilder { Transform = Matrix4x4.CreateRotationX(0.7f) * Matrix4x4.CreateTranslation(1.0f, 2.0f, 3.0f) };
            builder.AddCylinder(0.1f, 0.0f, 0.3f, 0.01f);
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);
        }

        [Test]
        public void Text_HasAGlyphForEveryLabelAndFacesTheReader()
        {
            var builder = new MeshBuilder();
            builder.AddText("TITAN 0123456789 STM32F429ZI -90° 2.5 kg N·m", Vector3.Zero, 0.01f, 0.001f, 0.0002f, TextAlignment.Centre);
            MeshCheck.IsClosedAndFacesOutward(builder.Mesh);

            float left = float.MaxValue;
            float right = float.MinValue;
            foreach (Vector3 position in builder.Mesh.Positions)
            {
                left = Math.Min(left, position.X);
                right = Math.Max(right, position.X);
            }

            Assert.That(left, Is.EqualTo(-right).Within(0.002f));
            Assert.Throws<ArgumentException>(() => builder.AddText("é", Vector3.Zero, 0.01f, 0.001f, 0.0002f, TextAlignment.Left));
        }
    }
}
