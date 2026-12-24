using System;
using System.IO;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Titan.Core;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;

namespace Titan.PhysX.Tests
{
    /// <summary>The rig as a PhysX 4.1 articulation (Validation/PhysX/titan_physx.cpp). Set TITAN_PHYSX to the built library.</summary>
    internal sealed class PhysXArmPlant : IJointPlant, IDisposable
    {
        private const string Library = "titan_physx";

        private readonly IntPtr _rig;
        private readonly SingleAxisArm _arm;
        private ContinuousAngle _angle;

        static PhysXArmPlant()
        {
            string path = Environment.GetEnvironmentVariable("TITAN_PHYSX");
            NativeLibrary.SetDllImportResolver(
                typeof(PhysXArmPlant).Assembly,
                (name, assembly, search) => name == Library ? NativeLibrary.Load(path) : IntPtr.Zero);
        }

        /// <param name="positionIterations">Unity's default is 6.</param>
        /// <param name="velocityIterations">Unity's default is 1.</param>
        public PhysXArmPlant(ArmDesign design, int positionIterations = 6, int velocityIterations = 1)
        {
            _arm = design.CreateArm();
            var description = new RigDescription
            {
                Arm = new BodyDescription(design.ArmBody),
                Payload = design.PayloadMass > 0.0 ? new BodyDescription(design.PayloadBody) : default,
                PayloadX = (float)design.ArmLength,
                Gravity = (float)Units.StandardGravity,
                PositionIterations = positionIterations,
                VelocityIterations = velocityIterations,
            };
            _rig = titan_rig_create(in description);
        }

        public double Angle => _angle.Value;

        public double Velocity { get; private set; }

        public double Inertia => _arm.Inertia;

        public double GravityTorque => _arm.GravityTorque(Angle);

        public static void RequireLibrary()
        {
            if (!File.Exists(Environment.GetEnvironmentVariable("TITAN_PHYSX")))
            {
                Assert.Ignore("The PhysX library is not built. See Validation/PhysX/README.md.");
            }
        }

        public void Step(double jointTorque, double deltaTime)
        {
            titan_rig_step(_rig, (float)jointTorque, (float)deltaTime);
            titan_rig_get_state(_rig, out float angle, out float velocity);
            _angle.Follow(angle);
            Velocity = velocity;
        }

        public void Reset(double angle)
        {
            titan_rig_set_state(_rig, (float)angle, 0.0f);
            _angle = new ContinuousAngle(angle);
            Velocity = 0.0;
        }

        public void Dispose() => titan_rig_destroy(_rig);

        [DllImport(Library)]
        private static extern IntPtr titan_rig_create(in RigDescription description);

        [DllImport(Library)]
        private static extern void titan_rig_destroy(IntPtr rig);

        [DllImport(Library)]
        private static extern void titan_rig_set_state(IntPtr rig, float angle, float velocity);

        [DllImport(Library)]
        private static extern void titan_rig_step(IntPtr rig, float torque, float timeStep);

        [DllImport(Library)]
        private static extern void titan_rig_get_state(IntPtr rig, out float angle, out float velocity);

        [StructLayout(LayoutKind.Sequential)]
        private readonly struct BodyDescription
        {
            private readonly float _mass;
            private readonly float _centreX;
            private readonly float _inertiaX;
            private readonly float _inertiaY;
            private readonly float _inertiaZ;

            public BodyDescription(in MassProperties body)
            {
                _mass = (float)body.Mass;
                _centreX = (float)body.CentreX;
                _inertiaX = (float)body.InertiaX;
                _inertiaY = (float)body.InertiaY;
                _inertiaZ = (float)body.InertiaZ;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RigDescription
        {
            public BodyDescription Arm;
            public BodyDescription Payload;
            public float PayloadX;
            public float Gravity;
            public int PositionIterations;
            public int VelocityIterations;
        }
    }
}
