using System;
using NUnit.Framework;
using Titan.Simulation.Electrical;
using Titan.Simulation.Mechanics;

namespace Titan.Tests
{
    [Category("PhysicsValidation")]
    public sealed class GearedMotorTests
    {
        private const double TimeStep = 0.001;
        private const double TestInertia = 0.05;
        private static readonly BridgeDrive FullForward = new BridgeDrive(true, 1.0);

        [Test]
        public void StalledMotor_GivesItsPeakTorqueAtTheCurrentLimit()
        {
            var drive = CreateDrive(peakTorque: 2.0);
            double torque = drive.Step(FullForward, 0.0, gravityTorque: 1000.0, inertia: 1e9, TimeStep);
            Assert.That(drive.Current, Is.EqualTo(10.0).Within(1e-9));
            Assert.That(torque, Is.EqualTo(2.0).Within(1e-9));
        }

        [Test]
        public void CurrentFollowsOhmsLaw_WhenTheRotorIsHeld()
        {
            var drive = CreateDrive(peakTorque: 2.0);

            // 0.1 × 24 V across 0.4 Ω. The winding is at 25 °C, 5 K above the reference of the resistance.
            drive.Step(new BridgeDrive(true, 0.1), 0.0, gravityTorque: 0.0, inertia: 1e9, TimeStep);
            double resistance = 0.4 * (1.0 + 0.0039 * 5.0);
            Assert.That(drive.Current, Is.EqualTo(2.4 / resistance).Within(1e-6));
        }

        [TestCase(1.0)]
        [TestCase(5.0)]
        [TestCase(50.0)]
        public void UnloadedJoint_SettlesAtNoLoadSpeedDividedByTheGearRatio(double ratio)
        {
            var drive = CreateDrive(peakTorque: 2.0, ratio: ratio);
            double speed = SpinUp(drive, 0.0, TestInertia * ratio * ratio, 20.0);

            // 24 V / 0.2 V·s/rad = 120 rad/s at the motor shaft.
            Assert.That(speed, Is.EqualTo(120.0 / ratio).Within(1e-6 * 120.0));
        }

        [Test]
        public void GearRatio_MultipliesTorqueAndDividesSpeed()
        {
            var direct = CreateDrive(peakTorque: 2.0, ratio: 1.0);
            var geared = CreateDrive(peakTorque: 2.0, ratio: 10.0);
            Assert.That(geared.PeakJointTorque, Is.EqualTo(10.0 * direct.PeakJointTorque).Within(1e-12));
            Assert.That(geared.NoLoadJointSpeed, Is.EqualTo(direct.NoLoadJointSpeed / 10.0).Within(1e-12));
        }

        [Test]
        public void LoadedMotor_DrawsMoreCurrentAndRunsSlower()
        {
            var light = CreateDrive(peakTorque: 2.0);
            var heavy = CreateDrive(peakTorque: 2.0);
            double lightSpeed = SpinUp(light, 0.2, TestInertia, 20.0);
            double heavySpeed = SpinUp(heavy, 1.0, TestInertia, 20.0);
            Assert.That(heavySpeed, Is.LessThan(lightSpeed));

            // Steady speed means motor torque equals load torque: i = τ / Kt.
            Assert.That(light.Current, Is.EqualTo(1.0).Within(1e-3));
            Assert.That(heavy.Current, Is.EqualTo(5.0).Within(1e-3));
        }

        [Test]
        public void ElectricalPower_EqualsHeatPlusMechanicalPower()
        {
            var drive = CreateDrive(peakTorque: 20.0);
            var plant = new RigidArmPlant(ReferenceRig.CreateArm());
            for (int i = 0; i < 3000; i++)
            {
                double duty = 0.4 * Math.Sin(2.0 * Math.PI * i / 1500.0);
                double torque = drive.Step(new BridgeDrive(true, duty), plant.Velocity, plant.GravityTorque, plant.Inertia, TimeStep);
                plant.Step(torque, TimeStep);
                double mechanical = drive.DriveTorque * plant.Velocity;
                Assert.That(drive.ElectricalPower, Is.EqualTo(drive.CopperLoss + mechanical).Within(1e-9));
            }
        }

        [Test]
        public void GearboxLoss_RaisesTheCurrentNeededToLift()
        {
            double ideal = LiftingCurrent(1.0);
            double lossy = LiftingCurrent(0.8);
            Assert.That(lossy / ideal, Is.EqualTo(1.0 / 0.8).Within(0.002));
        }

        [Test]
        public void ShortedMotorBrakes_AndOpenMotorCoasts()
        {
            var braking = CreateDrive(peakTorque: 2.0);
            var coasting = CreateDrive(peakTorque: 2.0);
            double brakedSpeed = 10.0;
            double coastingSpeed = 10.0;
            for (int i = 0; i < 100; i++)
            {
                brakedSpeed += braking.Step(new BridgeDrive(true, 0.0), brakedSpeed, 0.0, TestInertia, TimeStep) / TestInertia * TimeStep;
                coastingSpeed += coasting.Step(BridgeDrive.Off, coastingSpeed, 0.0, TestInertia, TimeStep) / TestInertia * TimeStep;
            }

            Assert.That(coastingSpeed, Is.EqualTo(10.0).Within(1e-9));
            Assert.That(brakedSpeed, Is.LessThan(9.0));
            Assert.That(braking.ElectricalPower, Is.EqualTo(0.0).Within(1e-9));
        }

        [Test]
        public void VeryStiffDrive_StaysStableAtTheFullTimeStep()
        {
            // Mechanical time constant R·J/(Kt·Ke) = 0.4 × 0.0004 / 100 = 1.6 µs, far below the 1 ms step.
            var drive = CreateDrive(peakTorque: 100.0, coulomb: 1.0);
            double speed = 0.0;
            for (int i = 0; i < 1000; i++)
            {
                double before = speed;
                speed += drive.Step(new BridgeDrive(true, 0.5), speed, 0.0, 4e-4, TimeStep) / 4e-4 * TimeStep;
                Assert.That(speed, Is.GreaterThanOrEqualTo(before - 1e-6), "The speed must rise smoothly, without ringing.");
            }

            // 12 V minus the drop from 1 N·m of dry friction (0.1 A × ~0.41 Ω), divided by 10 V·s/rad.
            Assert.That(speed, Is.EqualTo((12.0 - 0.1 * drive.Motor.ResistanceAt(drive.WindingTemperature)) / 10.0).Within(1e-3));
        }

        [Test]
        public void HeldLoad_HeatsTheWindingToTheAnalyticTemperature()
        {
            var motor = new DcMotorSpecification(
                torqueConstant: 1.0, windingResistance: 0.4, maxCurrent: 10.0, ratedVoltage: 24.0,
                thermalResistance: 2.0, thermalCapacity: 5.0);
            var drive = new GearedMotor(motor, GearReduction.Direct);
            // Resistance rises with temperature, which stretches the 10 s time constant to 14.5 s. Wait 14 of those.
            for (int i = 0; i < 200000; i++)
            {
                drive.Step(FullForward, 0.0, 1000.0, 1e9, TimeStep);
            }

            // At 10 A: ΔT = I²·R20·Rth·(1 + α(T − 20)). Solve the linear equation for T.
            double gain = 100.0 * 0.4 * 2.0;
            double expected = (25.0 + gain * (1.0 - 0.0039 * 20.0)) / (1.0 - gain * 0.0039);
            Assert.That(drive.WindingTemperature, Is.EqualTo(expected).Within(0.01));
        }

        private static GearedMotor CreateDrive(double peakTorque, double ratio = 1.0, double efficiency = 1.0, double coulomb = 0.0) =>
            new GearedMotor(DcMotorSpecification.FromPeakTorque(peakTorque), new GearReduction(ratio, efficiency), 0.0, coulomb);

        private static double SpinUp(GearedMotor drive, double loadTorque, double inertia, double seconds)
        {
            double speed = 0.0;
            for (int i = 0; i < seconds / TimeStep; i++)
            {
                double torque = drive.Step(FullForward, speed, loadTorque, inertia, TimeStep);
                speed += (torque - loadTorque) / inertia * TimeStep;
            }

            return speed;
        }

        private static double LiftingCurrent(double efficiency)
        {
            var drive = CreateDrive(peakTorque: 2.0, efficiency: efficiency);
            SpinUp(drive, 1.0, TestInertia, 20.0);
            return drive.Current;
        }
    }
}
