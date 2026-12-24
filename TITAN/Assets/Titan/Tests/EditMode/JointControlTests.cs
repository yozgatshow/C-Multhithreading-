using System;
using NUnit.Framework;
using Titan.Core;
using Titan.Simulation.Control;
using Titan.Simulation.Design;
using Titan.Simulation.Electrical;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Sensors;
using Titan.Simulation.Session;

namespace Titan.Tests
{
    public sealed class JointControlTests
    {
        [Test]
        public void PositionMove_ArrivesWithoutOvershootAndRespectsTheSpeedLimit()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartMoving(simulation, -90.0, 45.0, 90.0);

            double highestAngle = double.MinValue;
            double highestSpeed = 0.0;
            for (int i = 0; i < 4000; i++)
            {
                ref readonly TelemetrySample sample = ref simulation.Step();
                highestAngle = Math.Max(highestAngle, sample.Angle);
                highestSpeed = Math.Max(highestSpeed, Math.Abs(sample.Velocity));
            }

            Assert.That(Units.RadiansToDegrees(simulation.Latest.Angle), Is.EqualTo(45.0).Within(0.05));
            Assert.That(Units.RadiansToDegrees(highestAngle), Is.LessThan(45.5));
            Assert.That(Units.RadiansToDegrees(highestSpeed), Is.LessThan(90.0 * 1.1));
            Assert.That(simulation.Controller.Status.Has(JointStatusFlags.AtTarget), Is.True);
            Assert.That(simulation.Controller.Status.Faults, Is.EqualTo(JointFaults.None));
        }

        [Test]
        public void VelocityMode_KeepsTheSpeedWhileGravityChangesAroundTheTurn()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation, -90.0);
            simulation.Target = JointTarget.Velocity(1.0);
            ReferenceRig.Run(simulation, 1.0);

            // Around the turn the load changes by up to T·ω per second. An integral gain of J·ω_b² follows such a ramp with
            // the speed error T·ω / (J·ω_b²).
            double inertia = ReferenceRig.CreateArm().Inertia;
            double bandwidth = JointControllerConfig.DefaultBandwidth;
            double expectedError = ReferenceRig.HandCalculatedTorque / (inertia * bandwidth * bandwidth);
            double largestError = 0.0;
            for (int i = 0; i < 6500; i++)
            {
                largestError = Math.Max(largestError, Math.Abs(simulation.Step().Velocity - 1.0));
            }

            Assert.That(largestError, Is.EqualTo(expectedError).Within(20).Percent);
            Assert.That(largestError, Is.LessThan(0.065));
        }

        /// <summary>
        /// Covers the range of the panel, from motors that barely cope to gearboxes that leave the arm almost no speed. The latter once
        /// looked overloaded, because the motion profile ran ahead of what the supply voltage allows.
        /// </summary>
        [Test]
        public void EveryDriveThatCanCarryItsLoad_ArrivesWithoutAStallWarning()
        {
            foreach (double motorTorque in new[] { 0.5, 5.0, 20.0, 60.0 })
            {
                foreach (double gearRatio in new[] { 1.0, 10.0, 100.0 })
                {
                    foreach (double armLength in new[] { 0.2, 1.0 })
                    {
                        foreach (double payloadMass in new[] { 0.0, 10.0 })
                        {
                            CheckLift(ArmPresets.Lift
                                .With(ArmParameter.MotorTorque, motorTorque)
                                .With(ArmParameter.GearRatio, gearRatio)
                                .With(ArmParameter.ArmLength, armLength)
                                .With(ArmParameter.PayloadMass, payloadMass));
                        }
                    }
                }
            }
        }

        [Test]
        public void OverloadedMotor_IsReportedAsStalled()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(10.0);
            ReferenceRig.StartHolding(simulation);
            ReferenceRig.Run(simulation, 1.0);

            // Without friction the arm swings back up close to the target about every two seconds.
            // The warning must not go out each time it does.
            for (int i = 0; i < 6000; i++)
            {
                simulation.Step();
                Assert.That(simulation.Controller.Status.Has(JointStatusFlags.Stalled), Is.True);
            }
        }

        [Test]
        public void LoadThatBecomesBearable_ClearsTheStallWarning()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(10.0, jointDamping: 2.0);
            ReferenceRig.StartHolding(simulation);
            ReferenceRig.Run(simulation, 4.0);
            Assert.That(simulation.Controller.Status.Has(JointStatusFlags.Stalled), Is.True);

            // Straight down needs no torque at all.
            simulation.Target = JointTarget.Position(-0.5 * Math.PI, 1.5);
            ReferenceRig.Run(simulation, 4.0);
            Assert.That(simulation.Controller.Status.Has(JointStatusFlags.Stalled), Is.False);
            Assert.That(simulation.Controller.Status.Has(JointStatusFlags.AtTarget), Is.True);
        }

        [Test]
        public void Disabled_LeavesTheBridgeOff()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation);
            simulation.Controller.SetEnabled(false);
            ReferenceRig.Run(simulation, 0.1);
            Assert.That(simulation.Latest.BridgeEnabled, Is.False);
            Assert.That(simulation.Latest.Current, Is.Zero);
            Assert.That(simulation.Latest.Angle, Is.LessThan(-0.01), "An unpowered arm falls.");
        }

        [Test]
        public void ReenablingMidFall_CatchesTheArm()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation);
            simulation.Controller.SetEnabled(false);
            ReferenceRig.Run(simulation, 0.15);
            simulation.Controller.SetEnabled(true);
            ReferenceRig.Run(simulation, 3.0);
            Assert.That(simulation.Latest.Angle, Is.EqualTo(0.0).Within(1e-3));
        }

        [Test]
        public void HotWinding_TripsTheThermalProtectionAndDropsTheLoad()
        {
            // Same motor as the 20 N·m reference, but with a winding that heats up in seconds.
            var motor = new DcMotorSpecification(2.0, 0.4, 10.0, 24.0, thermalResistance: 30.0, thermalCapacity: 0.5);
            var plant = new RigidArmPlant(ReferenceRig.CreateArm());
            var simulation = new JointSimulation(plant, new GearedMotor(motor, GearReduction.Direct), new LocalJointController(0.001));
            ReferenceRig.StartHolding(simulation);

            double tripTemperature = double.NaN;
            for (int i = 0; i < 20000 && double.IsNaN(tripTemperature); i++)
            {
                ref readonly TelemetrySample sample = ref simulation.Step();
                if ((sample.Faults & JointFaults.OverTemperature) != 0)
                {
                    tripTemperature = sample.WindingTemperature;
                }
            }

            Assert.That(tripTemperature, Is.EqualTo(120.0).Within(0.5));
            Assert.That(simulation.Latest.BridgeEnabled, Is.False);
        }

        [Test]
        public void LowSupplyVoltage_IsAFault()
        {
            var law = new JointControlLaw(0.001);
            law.Configure(new JointControllerConfig(0.5, 2.0, 2.0, 0.4, 10.0, 10.0, 40.0, 120.0));
            law.SetTarget(JointTarget.Position(0.0, 1.0));
            law.SetEnabled(true);
            Assert.That(law.Step(0.0f, true, 0.0f, 24.0f, 25.0f, out _), Is.True);
            Assert.That(law.Step(0.0f, true, 0.0f, 9.0f, 25.0f, out _), Is.False);
            Assert.That(law.Faults, Is.EqualTo(JointFaults.UnderVoltage));
        }

        [Test]
        public void BrokenEncoder_IsAFaultAfterThreeBadSamples()
        {
            var law = new JointControlLaw(0.001);
            law.Configure(new JointControllerConfig(0.5, 2.0, 2.0, 0.4, 10.0, 10.0, 40.0, 120.0));
            law.SetTarget(JointTarget.Position(0.0, 1.0));
            law.SetEnabled(true);
            Assert.That(law.Step(0.0f, true, 0.0f, 24.0f, 25.0f, out _), Is.True);
            Assert.That(law.Step(0.0f, false, 0.0f, 24.0f, 25.0f, out _), Is.True);
            Assert.That(law.Step(0.0f, false, 0.0f, 24.0f, 25.0f, out _), Is.True);
            Assert.That(law.Step(0.0f, false, 0.0f, 24.0f, 25.0f, out _), Is.False);
            Assert.That(law.Faults, Is.EqualTo(JointFaults.Encoder));
        }

        [Test]
        public void UnconfiguredController_NeverDrivesTheBridge()
        {
            var controller = new LocalJointController(0.001);
            controller.SetEnabled(true);
            BridgeDrive drive = controller.Step(JointSignals.FromPhysical(0.0, 0.0, 0.0, 24.0, 25.0), 0.001);
            Assert.That(drive.Enabled, Is.False);
        }

        /// <summary>Guards the stability margin: an earlier default bandwidth passed all other tests with only 15° of phase margin.</summary>
        [TestCase(0.5)]
        [TestCase(2.0)]
        public void WrongInertiaInTheConfiguration_DoesNotDestabiliseTheLoop(double factor)
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            JointControllerConfig right = JointControllerConfig.ForDrive(
                simulation.Drive, ReferenceRig.CreateArm().Inertia, ReferenceRig.HandCalculatedTorque);
            var wrong = new JointControllerConfig(
                factor * right.Inertia, right.TorquePerAmp, right.BackEmfPerSpeed, right.WindingResistance,
                right.MaxCurrent, right.MaxAcceleration, right.Bandwidth, right.MaxTemperature);
            simulation.Start(0.0, wrong, JointTarget.Position(0.0, 1.5));

            HoldResult result = HoldExperiment.Run(simulation, 5.0, 1.0);
            Assert.That(Units.RadiansToDegrees(result.LargestWindowError), Is.LessThan(0.05));
        }

        [TestCase(-70.0)]
        [TestCase(0.0)]
        [TestCase(25.0)]
        [TestCase(60.0)]
        [TestCase(88.0)]
        public void HoldingCurrent_IsQuiet(double angleDegrees)
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation, angleDegrees);
            ReferenceRig.Run(simulation, 3.0);

            double sum = 0.0;
            double squares = 0.0;
            const int Samples = 1000;
            for (int i = 0; i < Samples; i++)
            {
                double current = simulation.Step().Current;
                sum += current;
                squares += current * current;
            }

            double mean = sum / Samples;
            double deviation = Math.Sqrt(Math.Max(0.0, squares / Samples - mean * mean));

            // The 14-bit encoder makes some ripple unavoidable. Limit: 5 % of the motor's peak current of 10 A.
            Assert.That(deviation, Is.LessThan(0.5));
        }

        private static void CheckLift(ArmDesign design)
        {
            const double TorqueReserve = 1.15;
            const double SettlingTime = 3.0;
            GearedMotor drive = design.CreateDrive();
            SingleAxisArm arm = design.CreateArm();
            if (drive.PeakJointTorque < TorqueReserve * arm.HorizontalGravityTorque)
            {
                return;
            }

            string name = $"{design[ArmParameter.MotorTorque]} N·m, {design[ArmParameter.GearRatio]}:1, "
                + $"{design[ArmParameter.ArmLength]} m, {design[ArmParameter.PayloadMass]} kg";
            var simulation = new JointSimulation(new RigidArmPlant(arm), drive, new LocalJointController(0.001));
            simulation.Start(design.StartAngle, design.CreateControllerConfig(), design.Target);

            double usableSpeed = Math.Min(design.Target.Speed, 0.6 * drive.NoLoadJointSpeed);
            double end = SettlingTime + (design.Target.Angle - design.StartAngle) / usableSpeed;
            double highestAngle = double.MinValue;
            while (simulation.Time < end)
            {
                ref readonly TelemetrySample sample = ref simulation.Step();
                highestAngle = Math.Max(highestAngle, sample.Angle);
                if ((sample.Status & JointStatusFlags.Stalled) != 0)
                {
                    Assert.Fail($"{name}: stall warning at {sample.Time:0.000} s");
                }
            }

            Assert.That(simulation.Controller.Status.Has(JointStatusFlags.AtTarget), Is.True, name);
            Assert.That(Units.RadiansToDegrees(highestAngle - design.Target.Angle), Is.LessThan(3.0), name);
        }
    }
}
