using System;
using NUnit.Framework;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;

namespace Titan.Tests
{
    public sealed class ArmDesignTests
    {
        [Test]
        public void DefaultDesign_IsTheReferenceExperiment()
        {
            ArmDesign design = ArmDesign.Default;
            Assert.That(design.CreateArm().HorizontalGravityTorque, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(1e-9));
            Assert.That(design.CreateDrive().PeakJointTorque, Is.EqualTo(20.0).Within(1e-9));
        }

        [Test]
        public void With_ChangesOneValueAndLeavesTheOriginalAlone()
        {
            ArmDesign changed = ArmDesign.Default.With(ArmParameter.PayloadMass, 3.0);
            Assert.That(changed.PayloadMass, Is.EqualTo(3.0));
            Assert.That(changed.ArmLength, Is.EqualTo(ArmDesign.Default.ArmLength));
            Assert.That(ArmDesign.Default.PayloadMass, Is.EqualTo(2.0));
        }

        [Test]
        public void ValuesOutsideTheRange_AreMovedToItsEnd()
        {
            Assert.That(ArmDesign.Default.With(ArmParameter.ArmLength, 50.0).ArmLength, Is.EqualTo(1.0));
            Assert.That(ArmDesign.Default.With(ArmParameter.PayloadMass, -1.0).PayloadMass, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => ArmDesign.Default.With(ArmParameter.ArmMass, double.NaN));
        }

        [Test]
        public void BodiesForThePhysicsEngine_AddUpToTheClosedFormInertia()
        {
            ArmDesign design = ArmDesign.Default.With(ArmParameter.GearRatio, 25.0).With(ArmParameter.MotorTorque, 1.0);
            MassProperties beam = design.ArmBody;
            MassProperties payload = design.PayloadBody;
            double aboutJoint = beam.InertiaZ + beam.Mass * beam.CentreX * beam.CentreX
                + payload.InertiaZ + payload.Mass * design.ArmLength * design.ArmLength;

            Assert.That(aboutJoint, Is.EqualTo(design.CreateArm().Inertia).Within(1e-12));
        }

        [Test]
        public void PayloadDisc_HasTheVolumeOfItsSteel()
        {
            double radius = ArmDesign.Default.PayloadRadius;
            double volume = Math.PI * radius * radius * ArmDesign.PayloadThickness;
            Assert.That(volume * 7850.0, Is.EqualTo(2.0).Within(1e-9));
        }

        [Test]
        public void AngleAndSpeed_AreShownInDegreesAndUsedInRadians()
        {
            ArmDesign design = ArmDesign.Default.With(ArmParameter.TargetAngle, 45.0).With(ArmParameter.TargetSpeed, 180.0);
            Assert.That(design[ArmParameter.TargetAngle], Is.EqualTo(45.0));
            Assert.That(design.Target.Angle, Is.EqualTo(Math.PI / 4.0).Within(1e-12));
            Assert.That(design.Target.Speed, Is.EqualTo(Math.PI).Within(1e-12));
        }

        [TestCase(1.0, 1.0)]
        [TestCase(10.0, 0.95)]
        [TestCase(11.0, 0.9025)]
        [TestCase(100.0, 0.9025)]
        public void PlanetaryGearbox_LosesFivePercentPerStage(double ratio, double efficiency)
        {
            Assert.That(GearReduction.Planetary(ratio).Efficiency, Is.EqualTo(efficiency).Within(1e-12));
        }

        [Test]
        public void EveryParameter_HasAUsableRange()
        {
            foreach (ArmParameter parameter in Enum.GetValues(typeof(ArmParameter)))
            {
                ArmParameterInfo info = ArmParameterInfo.Of(parameter);
                Assert.That(info.Minimum, Is.LessThan(info.Maximum), parameter.ToString());
                Assert.That(info.Default, Is.InRange(info.Minimum, info.Maximum), parameter.ToString());
                Assert.That(info.Step, Is.GreaterThan(0.0), parameter.ToString());
                Assert.That(() => ArmDesign.Default.With(parameter, info.Minimum).CreateControllerConfig(), Throws.Nothing);
                Assert.That(() => ArmDesign.Default.With(parameter, info.Maximum).CreateControllerConfig(), Throws.Nothing);
            }
        }
    }
}
