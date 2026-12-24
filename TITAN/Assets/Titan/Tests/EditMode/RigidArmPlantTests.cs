using System;
using NUnit.Framework;
using Titan.Simulation.Mechanics;

namespace Titan.Tests
{
    [Category("PhysicsValidation")]
    public sealed class RigidArmPlantTests
    {
        private const double TimeStep = 0.001;

        [Test]
        public void SmallOscillation_HasTheTextbookPeriod()
        {
            const double Amplitude = 0.05;
            SingleAxisArm arm = ReferenceRig.CreateArm();
            var plant = new RigidArmPlant(arm);
            plant.Reset(-0.5 * Math.PI + Amplitude);

            const int Cycles = 10;
            double period = MeasurePeriod(plant, Cycles);

            // First amplitude correction of the exact pendulum period.
            double expected = arm.SmallOscillationPeriod * (1.0 + Amplitude * Amplitude / 16.0);
            Assert.That(period, Is.EqualTo(expected).Within(1e-5 * expected));
        }

        [Test]
        public void FreeFall_ReachesTheSpeedGivenByEnergyConservation()
        {
            SingleAxisArm arm = ReferenceRig.CreateArm();
            var plant = new RigidArmPlant(arm);
            plant.Reset(0.0);
            while (plant.Angle > -0.5 * Math.PI)
            {
                plant.Step(0.0, TimeStep);
            }

            double expected = Math.Sqrt(2.0 * arm.HorizontalGravityTorque / arm.Inertia);
            Assert.That(Math.Abs(plant.Velocity), Is.EqualTo(expected).Within(0.002 * expected));
        }

        [Test]
        public void UndampedSwing_DoesNotGainOrLoseEnergyOverAMinute()
        {
            SingleAxisArm arm = ReferenceRig.CreateArm();
            var plant = new RigidArmPlant(arm);
            plant.Reset(0.0);
            double swingEnergy = arm.HorizontalGravityTorque;

            double worst = 0.0;
            for (int i = 0; i < 60000; i++)
            {
                plant.Step(0.0, TimeStep);
                double energy = arm.KineticEnergy(plant.Velocity) + arm.PotentialEnergy(plant.Angle);
                worst = Math.Max(worst, Math.Abs(energy));
            }

            // Semi-implicit Euler makes the energy ripple by O(dt) without drifting.
            Assert.That(worst / swingEnergy, Is.LessThan(0.005));
        }

        [Test]
        public void IntegrationError_ShrinksInProportionToTheTimeStep()
        {
            double coarse = FallError(0.002);
            double fine = FallError(0.001);
            Assert.That(coarse / fine, Is.EqualTo(2.0).Within(0.1));
        }

        [Test]
        public void EndStop_StopsTheArmWithoutBounce()
        {
            var plant = new RigidArmPlant(ReferenceRig.CreateArm(), -0.5, 0.5);
            plant.Reset(0.0);
            for (int i = 0; i < 2000; i++)
            {
                plant.Step(0.0, TimeStep);
                Assert.That(plant.Angle, Is.GreaterThanOrEqualTo(-0.5));
            }

            Assert.That(plant.Angle, Is.EqualTo(-0.5));
            Assert.That(plant.Velocity, Is.Zero);
            Assert.That(plant.AtLimit, Is.True);
        }

        private static double MeasurePeriod(RigidArmPlant plant, int cycles)
        {
            const double Centre = -0.5 * Math.PI;
            double first = double.NaN;
            int crossings = 0;
            double previous = plant.Angle - Centre;
            for (int step = 1; ; step++)
            {
                plant.Step(0.0, TimeStep);
                double current = plant.Angle - Centre;
                if (previous < 0.0 && current >= 0.0)
                {
                    double time = (step - current / (current - previous)) * TimeStep;
                    if (double.IsNaN(first))
                    {
                        first = time;
                    }
                    else if (++crossings == cycles)
                    {
                        return (time - first) / cycles;
                    }
                }

                previous = current;
            }
        }

        /// <summary>Angle error after a 0.3 s fall against a fourth-order Runge-Kutta solution with a 10 µs step.</summary>
        private static double FallError(double timeStep)
        {
            const double Duration = 0.3;
            SingleAxisArm arm = ReferenceRig.CreateArm();
            var plant = new RigidArmPlant(arm);
            plant.Reset(0.0);
            for (int i = 0; i < (int)Math.Round(Duration / timeStep); i++)
            {
                plant.Step(0.0, timeStep);
            }

            return Math.Abs(plant.Angle - IntegrateWithRungeKutta(arm, Duration, 1e-5));
        }

        private static double IntegrateWithRungeKutta(SingleAxisArm arm, double duration, double h)
        {
            double Acceleration(double a) => -arm.GravityTorque(a) / arm.Inertia;
            double angle = 0.0;
            double speed = 0.0;
            for (int i = 0; i < (int)Math.Round(duration / h); i++)
            {
                double k1a = speed, k1v = Acceleration(angle);
                double k2a = speed + 0.5 * h * k1v, k2v = Acceleration(angle + 0.5 * h * k1a);
                double k3a = speed + 0.5 * h * k2v, k3v = Acceleration(angle + 0.5 * h * k2a);
                double k4a = speed + h * k3v, k4v = Acceleration(angle + h * k3a);
                angle += h / 6.0 * (k1a + 2.0 * k2a + 2.0 * k3a + k4a);
                speed += h / 6.0 * (k1v + 2.0 * k2v + 2.0 * k3v + k4v);
            }

            return angle;
        }
    }
}
