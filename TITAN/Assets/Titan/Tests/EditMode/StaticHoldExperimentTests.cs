using System;
using NUnit.Framework;
using Titan.Core;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Session;

namespace Titan.Tests
{
    /// <summary>The acceptance experiment of V0.1: L = 0.5 m, 1 kg arm, 2 kg payload, 12.2625 N·m at horizontal.</summary>
    [Category("PhysicsValidation")]
    public sealed class StaticHoldExperimentTests
    {
        [Test]
        public void TenNewtonMetreMotor_CannotHoldTheArmHorizontal()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(10.0);
            ReferenceRig.StartHolding(simulation);
            HoldResult result = HoldExperiment.Run(simulation, 10.0, 2.0);

            Assert.That(result.Held, Is.False);
            Assert.That(Units.RadiansToDegrees(result.LargestSag), Is.GreaterThan(35.0));
        }

        [Test]
        public void TenNewtonMetreMotor_SagsToTheAngleWhereGravityEqualsItsTorque()
        {
            // Some joint damping lets the arm come to rest instead of swinging around the balance point.
            JointSimulation simulation = ReferenceRig.CreateSimulation(10.0, jointDamping: 2.0);
            ReferenceRig.StartHolding(simulation);
            HoldResult result = HoldExperiment.Run(simulation, 10.0, 1.0);

            double expected = ReferenceRig.CreateArm().SaggedEquilibriumAngle(10.0);
            Assert.That(Units.RadiansToDegrees(result.MeanAngle), Is.EqualTo(Units.RadiansToDegrees(expected)).Within(0.05));
            Assert.That(result.MeanTorque, Is.EqualTo(10.0).Within(0.01));
        }

        [Test]
        public void TwentyNewtonMetreMotor_HoldsWithExactlyTheCalculatedTorque()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation);
            HoldResult result = HoldExperiment.Run(simulation, 5.0, 1.0);

            Assert.That(result.Held, Is.True);
            Assert.That(result.MeanTorque, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(0.001));
            Assert.That(Units.RadiansToDegrees(result.LargestSag), Is.LessThan(2.0), "Sag while the controller finds the load.");
        }

        [Test]
        public void SmallestMotorThatHolds_IsTheCalculatedStaticTorque()
        {
            double tooWeak = 10.0;
            double strongEnough = 20.0;
            while (strongEnough - tooWeak > 0.005)
            {
                double candidate = 0.5 * (tooWeak + strongEnough);
                JointSimulation simulation = ReferenceRig.CreateSimulation(candidate, jointDamping: 2.0);
                ReferenceRig.StartHolding(simulation);
                if (HoldExperiment.Run(simulation, 12.0, 1.0).Held)
                {
                    strongEnough = candidate;
                }
                else
                {
                    tooWeak = candidate;
                }
            }

            // A motor a hair too weak still rests within the 0.5° tolerance, because cos(0.5°) = 0.99996.
            Assert.That(strongEnough, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(0.05));
        }

        [TestCase(0.3, 0.5, 1.0)]
        [TestCase(0.5, 1.0, 0.0)]
        [TestCase(0.8, 2.0, 1.5)]
        [TestCase(1.0, 1.0, 0.5)]
        public void HoldingTorque_MatchesTheFormulaForOtherDesigns(double length, double armMass, double payloadMass)
        {
            var arm = new SingleAxisArm(length, armMass, payloadMass);
            JointSimulation simulation = ReferenceRig.CreateSimulation(30.0, arm);
            ReferenceRig.StartHolding(simulation);
            HoldResult result = HoldExperiment.Run(simulation, 5.0, 1.0);

            double expected = armMass * 9.81 * length / 2.0 + payloadMass * 9.81 * length;
            Assert.That(result.Held, Is.True);
            Assert.That(result.MeanTorque, Is.EqualTo(expected).Within(0.001 * expected));
        }

        [Test]
        public void GearReduction_LetsAWeakMotorHoldTheSameLoad()
        {
            JointSimulation direct = ReferenceRig.CreateSimulation(0.5, jointDamping: 2.0);
            JointSimulation geared = ReferenceRig.CreateSimulation(0.5, gearRatio: 40.0, jointDamping: 2.0);
            ReferenceRig.StartHolding(direct);
            ReferenceRig.StartHolding(geared);

            Assert.That(HoldExperiment.Run(direct, 5.0, 1.0).Held, Is.False);
            HoldResult result = HoldExperiment.Run(geared, 5.0, 1.0);
            Assert.That(result.Held, Is.True);
            Assert.That(result.MeanTorque, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(0.01));
        }
    }
}
