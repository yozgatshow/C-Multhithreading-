using Titan.Core;
using Titan.Simulation.Control;
using Titan.Simulation.Electrical;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Session;

namespace Titan.Tests
{
    /// <summary>The hand-calculated design from the V0.1 specification and helpers to run it.</summary>
    internal static class ReferenceRig
    {
        public const double ArmLength = 0.5;
        public const double ArmMass = 1.0;
        public const double PayloadMass = 2.0;

        /// <summary>(1 × 9.81 × 0.25) + (2 × 9.81 × 0.5)</summary>
        public const double HandCalculatedTorque = 12.2625;

        /// <summary>Slender beam and point payload, exactly as in the hand calculation.</summary>
        public static SingleAxisArm CreateArm() => new SingleAxisArm(ArmLength, ArmMass, PayloadMass);

        public static JointSimulation CreateSimulation(
            double peakMotorTorque,
            SingleAxisArm arm = null,
            double gearRatio = 1.0,
            double gearEfficiency = 1.0,
            double jointDamping = 0.0,
            double timeStep = JointSimulation.DefaultTimeStep,
            IJointController controller = null)
        {
            var drive = new GearedMotor(
                DcMotorSpecification.FromPeakTorque(peakMotorTorque),
                new GearReduction(gearRatio, gearEfficiency),
                jointDamping);
            return new JointSimulation(
                new RigidArmPlant(arm ?? CreateArm()), drive, controller ?? new LocalJointController(timeStep), timeStep);
        }

        public static void StartHolding(JointSimulation simulation, double angleDegrees = 0.0) =>
            StartMoving(simulation, angleDegrees, angleDegrees, 90.0);

        public static void StartMoving(JointSimulation simulation, double fromDegrees, double toDegrees, double maxDegreesPerSecond)
        {
            SingleAxisArm arm = ((RigidArmPlant)simulation.Plant).Arm;
            simulation.Start(
                Units.DegreesToRadians(fromDegrees),
                JointControllerConfig.ForDrive(simulation.Drive, arm.Inertia, arm.HorizontalGravityTorque),
                JointTarget.Position(Units.DegreesToRadians(toDegrees), Units.DegreesToRadians(maxDegreesPerSecond)));
        }

        public static void Run(JointSimulation simulation, double seconds)
        {
            int steps = (int)System.Math.Round(seconds / simulation.TimeStep);
            for (int i = 0; i < steps; i++)
            {
                simulation.Step();
            }
        }
    }
}
