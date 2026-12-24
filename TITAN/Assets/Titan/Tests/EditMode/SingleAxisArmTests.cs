using System;
using NUnit.Framework;
using Titan.Core;
using Titan.Simulation.Mechanics;

namespace Titan.Tests
{
    public sealed class SingleAxisArmTests
    {
        [Test]
        public void HorizontalGravityTorque_MatchesTheHandCalculation()
        {
            Assert.That(ReferenceRig.CreateArm().HorizontalGravityTorque, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(1e-12));
        }

        [TestCase(0.0, 12.2625)]
        [TestCase(60.0, 6.13125)]
        [TestCase(-60.0, 6.13125)]
        [TestCase(90.0, 0.0)]
        [TestCase(-90.0, 0.0)]
        public void GravityTorque_FollowsTheCosineOfTheAngle(double degrees, double expected)
        {
            Assert.That(ReferenceRig.CreateArm().GravityTorque(Units.DegreesToRadians(degrees)), Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void Inertia_IsThatOfASlenderRodPlusAPointMass()
        {
            // m·L²/3 + M·L² = 1 × 0.25 / 3 + 2 × 0.25
            Assert.That(ReferenceRig.CreateArm().Inertia, Is.EqualTo(0.25 / 3.0 + 0.5).Within(1e-12));
        }

        [Test]
        public void Inertia_IncludesTheBodiesOwnInertiaAndTheReflectedRotor()
        {
            var arm = new SingleAxisArm(0.5, 1.0, 2.0, beamHeight: 0.04, payloadRadius: 0.05, reflectedInertia: 0.1);
            double expected = 0.25 / 3.0 + 0.04 * 0.04 / 12.0 + 0.5 + 0.5 * 2.0 * 0.05 * 0.05 + 0.1;
            Assert.That(arm.Inertia, Is.EqualTo(expected).Within(1e-12));
        }

        [Test]
        public void CentreOfMass_IsTheMassWeightedMean()
        {
            // (1 × 0.25 + 2 × 0.5) / 3
            Assert.That(ReferenceRig.CreateArm().CentreOfMassDistance, Is.EqualTo(1.25 / 3.0).Within(1e-12));
        }

        [Test]
        public void TwiceTheLength_NeedsTwiceTheTorque()
        {
            var longArm = new SingleAxisArm(1.0, 1.0, 2.0);
            Assert.That(longArm.HorizontalGravityTorque, Is.EqualTo(2.0 * ReferenceRig.HandCalculatedTorque).Within(1e-12));
        }

        [Test]
        public void SaggedEquilibrium_BalancesTheTorque()
        {
            SingleAxisArm arm = ReferenceRig.CreateArm();
            double angle = arm.SaggedEquilibriumAngle(10.0);
            Assert.That(Units.RadiansToDegrees(angle), Is.EqualTo(-35.36).Within(0.01));
            Assert.That(arm.GravityTorque(angle), Is.EqualTo(10.0).Within(1e-12));
            Assert.That(arm.SaggedEquilibriumAngle(20.0), Is.Zero);
        }

        [TestCase(0.0, 1.0, 2.0)]
        [TestCase(0.5, 0.0, 2.0)]
        [TestCase(0.5, 1.0, -1.0)]
        [TestCase(double.NaN, 1.0, 2.0)]
        public void Constructor_RejectsImpossibleDesigns(double length, double beamMass, double payloadMass)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SingleAxisArm(length, beamMass, payloadMass));
        }
    }
}
