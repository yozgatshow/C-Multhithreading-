using NUnit.Framework;
using Titan.Simulation.Session;

namespace Titan.Tests
{
    public sealed class SimulationClockTests
    {
        [TestCase(30.0)]
        [TestCase(60.0)]
        [TestCase(144.0)]
        [TestCase(1000.0)]
        public void OneSecondOfFrames_GivesAThousandSteps(double framesPerSecond)
        {
            var clock = new SimulationClock(0.001, 100);
            clock.Play();
            int steps = 0;
            for (int i = 0; i < (int)framesPerSecond; i++)
            {
                steps += clock.Advance(1.0 / framesPerSecond);
            }

            Assert.That(steps, Is.InRange(999, 1000));
        }

        [Test]
        public void Result_DoesNotDependOnTheFrameRate()
        {
            Assert.That(AngleAfterTwoThousandSteps(1.0 / 30.0), Is.EqualTo(AngleAfterTwoThousandSteps(1.0 / 144.0)));
        }

        [Test]
        public void SlowMotion_RunsFewerSteps()
        {
            var clock = new SimulationClock(0.001, 100) { Speed = 0.1 };
            clock.Play();
            int steps = 0;
            for (int i = 0; i < 100; i++)
            {
                steps += clock.Advance(0.01);
            }

            Assert.That(steps, Is.InRange(99, 100));
        }

        [Test]
        public void SlowComputer_DropsTimeInsteadOfPilingUpSteps()
        {
            var clock = new SimulationClock(0.001, 50);
            clock.Play();
            Assert.That(clock.Advance(0.2), Is.EqualTo(50));
            Assert.That(clock.IsFallingBehind, Is.True);
            Assert.That(clock.Advance(0.01), Is.EqualTo(10));
            Assert.That(clock.IsFallingBehind, Is.False);
        }

        [Test]
        public void PausedClock_RunsOnlyRequestedSteps()
        {
            var clock = new SimulationClock(0.001, 50);
            Assert.That(clock.Advance(0.1), Is.Zero);
            clock.RequestSteps(1);
            Assert.That(clock.Advance(0.1), Is.EqualTo(1));
            Assert.That(clock.Advance(0.1), Is.Zero);
        }

        private static double AngleAfterTwoThousandSteps(double frameTime)
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartMoving(simulation, 0.0, 60.0, 90.0);
            var clock = new SimulationClock(simulation.TimeStep, 100);
            clock.Play();
            int remaining = 2000;
            while (remaining > 0)
            {
                int steps = System.Math.Min(remaining, clock.Advance(frameTime));
                for (int i = 0; i < steps; i++)
                {
                    simulation.Step();
                }

                remaining -= steps;
            }

            return simulation.Latest.Angle;
        }
    }
}
