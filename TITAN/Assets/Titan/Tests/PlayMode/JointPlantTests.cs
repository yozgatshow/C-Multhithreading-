using System;
using NUnit.Framework;
using Titan.Core;
using Titan.Simulation.Control;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Session;

namespace Titan.Tests
{
    /// <summary>
    /// The V0.1 experiments on a joint that PhysX moves, compared with closed-form results. The Play Mode tests run them on the
    /// articulation in Unity. Dotnet/Titan.PhysX.Tests compiles the same file and runs them on PhysX 4.1 without Unity.
    /// </summary>
    public abstract class JointPlantTests
    {
        protected const double TimeStep = 0.001;

        /// <summary>Builds the mechanism of a design. It replaces the previous one.</summary>
        protected abstract IJointPlant Build(ArmDesign design);

        [Test]
        public void SmallOscillation_HasTheCalculatedPeriod()
        {
            const double Amplitude = 0.02;
            double expected = ArmDesign.Default.CreateArm().SmallOscillationPeriod;
            IJointPlant plant = Build(ArmDesign.Default);
            plant.Reset(-0.5 * Math.PI + Amplitude);

            // Time between the first and the 21st pass through the lowest point covers ten periods.
            double first = double.NaN;
            double last = double.NaN;
            int passes = 0;
            double previous = Amplitude;
            for (int i = 1; passes < 21 && i < 20_000; i++)
            {
                plant.Step(0.0, TimeStep);
                double deflection = plant.Angle + 0.5 * Math.PI;
                if (previous * deflection < 0.0)
                {
                    double time = (i - 1 + previous / (previous - deflection)) * TimeStep;
                    first = passes == 0 ? time : first;
                    last = time;
                    passes++;
                }

                previous = deflection;
            }

            double period = (last - first) / 10.0;
            TestContext.WriteLine($"period {period:F5} s, calculated {expected:F5} s");
            Assert.That(passes, Is.EqualTo(21));
            Assert.That(period, Is.EqualTo(expected).Within(0.05).Percent);
        }

        [Test]
        public void FallingArm_FollowsTheExactMotion()
        {
            double error = LargestFallError(TimeStep, out double sameSchemeDifference);
            TestContext.WriteLine(
                $"1 ms step: {error:F3}° from the exact motion, {sameSchemeDifference:F4}° from semi-implicit Euler in double precision");
            Assert.That(error, Is.LessThan(0.5));
            Assert.That(sameSchemeDifference, Is.LessThan(0.02));
        }

        [Test]
        public void UnityDefaultTimeStep_IsTooCoarseForThisJoint()
        {
            double fine = LargestFallError(TimeStep, out _);
            double coarse = LargestFallError(0.02, out _);
            TestContext.WriteLine($"largest error in 2 s of free swing: {fine:F2}° at 1 ms, {coarse:F2}° at 20 ms");
            Assert.That(coarse, Is.GreaterThan(5.0 * fine));
        }

        [Test]
        public void FreeSwing_KeepsItsEnergy()
        {
            SingleAxisArm arm = ArmDesign.Default.CreateArm();
            IJointPlant plant = Build(ArmDesign.Default);
            plant.Reset(0.0);
            double worst = 0.0;
            for (int i = 0; i < 60_000; i++)
            {
                plant.Step(0.0, TimeStep);
                double energy = arm.KineticEnergy(plant.Velocity) + arm.PotentialEnergy(plant.Angle);
                worst = Math.Max(worst, Math.Abs(energy) / arm.HorizontalGravityTorque);
            }

            TestContext.WriteLine($"largest energy error in 60 s: {100.0 * worst:F2} % of the swing's energy");
            Assert.That(worst, Is.LessThan(0.02));
        }

        [TestCase(30.0)]
        [TestCase(-30.0)]
        public void SpinningJoint_CountsItsTurns(double torque)
        {
            IJointPlant plant = Build(ArmDesign.Default);
            var closedForm = new RigidArmPlant(ArmDesign.Default.CreateArm());
            plant.Reset(0.0);
            closedForm.Reset(0.0);
            for (int i = 0; i < 1500; i++)
            {
                plant.Step(torque, TimeStep);
                closedForm.Step(torque, TimeStep);
            }

            TestContext.WriteLine($"{plant.Angle / (2.0 * Math.PI):F3} turns, closed form {closedForm.Angle / (2.0 * Math.PI):F3}");
            Assert.That(Math.Abs(closedForm.Angle), Is.GreaterThan(4.0 * Math.PI));
            Assert.That(plant.Angle, Is.EqualTo(closedForm.Angle).Within(0.2).Percent);
        }

        [Test]
        public void TwentyNewtonMetreMotor_HoldsWithTheCalculatedTorque()
        {
            HoldResult result = Hold(ArmDesign.Default, 5.0);
            TestContext.WriteLine(
                $"torque {result.MeanTorque:F4} N·m, largest sag {Units.RadiansToDegrees(result.LargestSag):F2}°");
            Assert.That(result.Held, Is.True);
            Assert.That(result.MeanTorque, Is.EqualTo(12.2625).Within(0.005));
        }

        [Test]
        public void TenNewtonMetreMotor_CannotHold()
        {
            HoldResult result = Hold(ArmDesign.Default.With(ArmParameter.MotorTorque, 10.0), 5.0);
            TestContext.WriteLine($"largest sag {Units.RadiansToDegrees(result.LargestSag):F1}°");
            Assert.That(result.Held, Is.False);
            Assert.That(Units.RadiansToDegrees(result.LargestSag), Is.GreaterThan(35.0));
        }

        [Test]
        public void SmallestMotorThatHolds_IsTheCalculatedStaticTorque()
        {
            double tooWeak = 10.0;
            double strongEnough = 20.0;
            while (strongEnough - tooWeak > 0.01)
            {
                double candidate = 0.5 * (tooWeak + strongEnough);
                ArmDesign design = ArmDesign.Default
                    .With(ArmParameter.MotorTorque, candidate)
                    .With(ArmParameter.JointDamping, 2.0);
                if (Hold(design, 12.0).Held)
                {
                    strongEnough = candidate;
                }
                else
                {
                    tooWeak = candidate;
                }
            }

            TestContext.WriteLine($"smallest motor {strongEnough:F3} N·m");
            Assert.That(strongEnough, Is.EqualTo(12.2625).Within(0.05));
        }

        [TestCase(0.5, 40.0)]
        [TestCase(2.0, 10.0)]
        [TestCase(5.0, 100.0)]
        public void SmallMotorBehindAGearbox_HoldsToo(double motorTorque, double ratio)
        {
            ArmDesign design = ArmDesign.Default
                .With(ArmParameter.MotorTorque, motorTorque)
                .With(ArmParameter.GearRatio, ratio);
            HoldResult result = Hold(design, 5.0);
            TestContext.WriteLine($"{motorTorque} N·m at {ratio}:1: largest sag {Units.RadiansToDegrees(result.LargestSag):F3}°");
            Assert.That(result.Held, Is.True);
        }

        [Test]
        public void Move_AgreesWithTheClosedFormPlant()
        {
            ArmDesign design = ArmDesign.Default.With(ArmParameter.TargetAngle, 45.0);
            JointSimulation physX = Start(design, Build(design), Units.DegreesToRadians(-30.0));
            JointSimulation closedForm = Start(design, new RigidArmPlant(design.CreateArm()), Units.DegreesToRadians(-30.0));
            double largest = 0.0;
            for (int i = 0; i < 2000; i++)
            {
                largest = Math.Max(largest, Math.Abs(physX.Step().Angle - closedForm.Step().Angle));
            }

            TestContext.WriteLine($"largest difference {Units.RadiansToDegrees(largest):F4}°");
            Assert.That(Units.RadiansToDegrees(largest), Is.LessThan(0.1));
        }

        protected static JointSimulation Start(ArmDesign design, IJointPlant plant, double initialAngle)
        {
            var simulation = new JointSimulation(plant, design.CreateDrive(), new LocalJointController(TimeStep), TimeStep);
            simulation.Start(initialAngle, design.CreateControllerConfig(), design.Target);
            return simulation;
        }

        private HoldResult Hold(ArmDesign design, double duration) =>
            HoldExperiment.Run(Start(design, Build(design), 0.0), duration, 1.0);

        /// <summary>Drops the arm from horizontal for 2 s and returns the largest distance from the exact motion, degrees.</summary>
        private double LargestFallError(double timeStep, out double sameSchemeDifference)
        {
            SingleAxisArm arm = ArmDesign.Default.CreateArm();
            IJointPlant plant = Build(ArmDesign.Default);
            var euler = new RigidArmPlant(arm);
            plant.Reset(0.0);
            euler.Reset(0.0);
            double angle = 0.0;
            double velocity = 0.0;
            double worst = 0.0;
            double worstDifference = 0.0;
            int steps = (int)Math.Round(2.0 / timeStep);
            for (int i = 0; i < steps; i++)
            {
                plant.Step(0.0, timeStep);
                euler.Step(0.0, timeStep);
                AdvanceExactly(arm, ref angle, ref velocity, timeStep);
                worst = Math.Max(worst, Math.Abs(plant.Angle - angle));
                worstDifference = Math.Max(worstDifference, Math.Abs(plant.Angle - euler.Angle));
            }

            sameSchemeDifference = Units.RadiansToDegrees(worstDifference);
            return Units.RadiansToDegrees(worst);
        }

        /// <summary>Fourth-order Runge-Kutta with 50 µs substeps, accurate far beyond the differences measured here.</summary>
        private static void AdvanceExactly(SingleAxisArm arm, ref double angle, ref double velocity, double duration)
        {
            int substeps = (int)Math.Round(duration / 5e-5);
            double h = duration / substeps;
            double Acceleration(double a) => -arm.GravityTorque(a) / arm.Inertia;
            for (int i = 0; i < substeps; i++)
            {
                double k1 = Acceleration(angle);
                double k2 = Acceleration(angle + 0.5 * h * velocity);
                double k3 = Acceleration(angle + 0.5 * h * velocity + 0.25 * h * h * k1);
                double k4 = Acceleration(angle + h * velocity + 0.5 * h * h * k2);
                angle += h * velocity + h * h * (k1 + k2 + k3) / 6.0;
                velocity += h * (k1 + 2.0 * k2 + 2.0 * k3 + k4) / 6.0;
            }
        }
    }
}
