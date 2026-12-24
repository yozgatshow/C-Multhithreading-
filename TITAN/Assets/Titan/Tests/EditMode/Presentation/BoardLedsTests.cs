using NUnit.Framework;
using Titan.Presentation;
using Titan.Simulation.Session;

namespace Titan.Tests.Presentation
{
    /// <summary>EmulatedJointControllerTests compares the same rules with the LEDs that the firmware switches.</summary>
    public sealed class BoardLedsTests
    {
        [TestCase(20.0, BoardLeds.BridgeEnabled | BoardLeds.AtTarget)]
        [TestCase(10.0, BoardLeds.BridgeEnabled | BoardLeds.Trouble)]
        public void Of_TellsWhetherTheMotorHoldsTheArm(double motorTorque, int expected)
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(motorTorque);
            ReferenceRig.StartHolding(simulation);
            ReferenceRig.Run(simulation, 4.0);

            Assert.That(BoardLeds.Of(simulation.Latest), Is.EqualTo(expected));
        }

        [Test]
        public void Of_IsDarkWithoutPower() => Assert.That(BoardLeds.Of(default), Is.Zero);
    }
}
