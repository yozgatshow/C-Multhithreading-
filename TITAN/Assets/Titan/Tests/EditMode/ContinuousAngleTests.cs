using System;
using NUnit.Framework;
using Titan.Simulation.Mechanics;

namespace Titan.Tests
{
    public sealed class ContinuousAngleTests
    {
        [TestCase(0.03)]
        [TestCase(-0.03)]
        public void Follow_CountsTurns_WhenTheReadingWrapsLikePhysX(double step)
        {
            var angle = new ContinuousAngle(0.5);
            double reading = 0.5;
            for (int i = 1; i <= 2000; i++)
            {
                reading += step;
                if (Math.Abs(reading) > 2.0 * Math.PI)
                {
                    reading -= Math.Sign(reading) * 4.0 * Math.PI;
                }

                angle.Follow(reading);
                Assert.That(angle.Value, Is.EqualTo(0.5 + i * step).Within(1e-9));
            }
        }
    }
}
