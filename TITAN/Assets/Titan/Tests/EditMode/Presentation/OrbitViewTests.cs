using System;
using System.Numerics;
using NUnit.Framework;
using Titan.Presentation;

namespace Titan.Tests.Presentation
{
    public sealed class OrbitViewTests
    {
        private static readonly Vector3 Lower = new Vector3(-4f, 0.1f, -5f);
        private static readonly Vector3 Upper = new Vector3(4f, 3f, 1.5f);
        private static readonly Vector3 Pivot = new Vector3(0.2f, 1.2f, 0f);

        [Test]
        public void Pose_AtZeroAngles_LooksAlongPositiveZ()
        {
            var pose = new OrbitPose(Pivot, 0f, 0f, 1f);

            AssertVector(pose.Forward, Vector3.UnitZ);
            AssertVector(pose.Right, Vector3.UnitX);
            AssertVector(pose.Up, Vector3.UnitY);
        }

        [Test]
        public void Pose_AxesArePerpendicular_AtAnyAngle([Values(-130f, 0f, 47f)] float yaw, [Values(-20f, 35f, 90f)] float pitch)
        {
            var pose = new OrbitPose(Pivot, yaw, pitch, 1f);

            Assert.That(Vector3.Dot(pose.Forward, pose.Right), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(Vector3.Dot(pose.Forward, pose.Up), Is.EqualTo(0f).Within(1e-6f));

            // In Unity's axes the forward vector is right × up.
            AssertVector(Vector3.Cross(pose.Right, pose.Up), pose.Forward);
        }

        [Test]
        public void Position_LiesBehindThePivot()
        {
            OrbitView view = CreateView(0f, 0f, 1f);

            AssertVector(view.Position, Pivot - Vector3.UnitZ);
        }

        [Test]
        public void Update_CoversTheSameDistance_AtAnyFrameRate()
        {
            OrbitView slow = CreateView(0f, 0f, 1f);
            OrbitView fast = CreateView(0f, 0f, 1f);
            slow.Orbit(40f, 10f);
            fast.Orbit(40f, 10f);

            slow.Update(0.1f);
            for (int i = 0; i < 10; i++)
            {
                fast.Update(0.01f);
            }

            Assert.That(fast.Yaw, Is.EqualTo(slow.Yaw).Within(1e-3f));
            Assert.That(slow.Yaw, Is.InRange(1f, 39.9f));
        }

        [Test]
        public void Pan_MovesThePivotInTheScreenPlane()
        {
            OrbitView view = CreateView(90f, 0f, 1f);
            Vector3 before = view.Position;

            view.Pan(0.2f, 0.1f);
            Settle(view);

            // Looking along +X, the right edge of the screen points along −Z.
            AssertVector(view.Position - before, new Vector3(0f, 0.1f, -0.2f));
        }

        [Test]
        public void MoveTo_TurnsTheShortWay()
        {
            OrbitView view = CreateView(170f, 0f, 1f);

            view.MoveTo(new OrbitPose(Pivot, -170f, 0f, 1f));
            Settle(view);

            Assert.That(view.Yaw, Is.EqualTo(190f).Within(0.01f));
        }

        [Test]
        public void Position_NeverLeavesTheBox()
        {
            OrbitView view = CreateView(0f, 0f, 1f);
            var random = new Random(1);
            for (int i = 0; i < 2000; i++)
            {
                view.Orbit(random.Next(-90, 90), random.Next(-60, 60));
                view.Pan((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
                view.Zoom(random.Next(-6, 6));
                view.Update((float)random.NextDouble() * 0.2f);

                Vector3 position = view.Position;
                float outside = Vector3.Distance(position, Vector3.Clamp(position, Lower, Upper));
                Assert.That(outside, Is.LessThan(1e-4f), $"step {i}");
            }
        }

        [Test]
        public void Zoom_StopsAtTheLimits()
        {
            OrbitView view = CreateView(0f, 0f, 1f);

            view.Zoom(1000f);
            Assert.That(view.Distance, Is.EqualTo(0.25f));

            view.Zoom(-1000f);
            Assert.That(view.Distance, Is.EqualTo(6f));
        }

        [Test]
        public void Magnify_FollowsTheFingers()
        {
            OrbitView view = CreateView(0f, 0f, 1f);

            view.Magnify(2f);
            Assert.That(view.Distance, Is.EqualTo(0.5f).Within(1e-6f));

            view.Magnify(0.25f);
            Assert.That(view.Distance, Is.EqualTo(2f).Within(1e-6f));
        }

        private static OrbitView CreateView(float yaw, float pitch, float distance) =>
            new OrbitView(new OrbitPose(Pivot, yaw, pitch, distance), Lower, Upper);

        private static void Settle(OrbitView view) => view.Update(10f);

        private static void AssertVector(Vector3 actual, Vector3 expected) =>
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-5f), $"expected {expected}, got {actual}");
    }
}
