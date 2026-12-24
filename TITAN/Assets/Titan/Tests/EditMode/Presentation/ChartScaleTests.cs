using System;
using System.Linq;
using NUnit.Framework;
using Titan.Presentation;

namespace Titan.Tests.Presentation
{
    public sealed class ChartScaleTests
    {
        [TestCase(0.0, 12.2625, "0|5|10|15")]
        [TestCase(-35.4, 0.0, "-40|-30|-20|-10|0")]
        [TestCase(-90.0, 45.0, "-100|-50|0|50")]
        [TestCase(-0.95, 0.02, "-1.0|-0.5|0.0|0.5")]
        public void Cover_GivesRoundTicks(double lowest, double highest, string expected)
        {
            ChartScale scale = ChartScale.Cover(lowest, highest, 0.1, 4);

            string ticks = string.Join("|", Enumerable.Range(0, scale.Intervals + 1).Select(scale.Label));
            Assert.That(ticks, Is.EqualTo(expected));
        }

        [Test]
        public void Cover_KeepsARestingSignalInTheMiddle()
        {
            ChartScale scale = ChartScale.Cover(12.2625, 12.2625, 4.0, 4);

            Assert.That(scale.Maximum - scale.Minimum, Is.GreaterThanOrEqualTo(4.0));
            Assert.That(scale.Position(12.2625), Is.InRange(0.25, 0.75));
        }

        [Test]
        public void Cover_ContainsTheRange_ForAnyValues()
        {
            var random = new Random(7);
            for (int i = 0; i < 5000; i++)
            {
                double lowest = (random.NextDouble() - 0.5) * Math.Pow(10.0, random.Next(-3, 4));
                double highest = lowest + random.NextDouble() * Math.Pow(10.0, random.Next(-3, 4));
                int maxIntervals = random.Next(2, 7);

                ChartScale scale = ChartScale.Cover(lowest, highest, 1e-3, maxIntervals);

                Assert.That(scale.Intervals, Is.InRange(1, maxIntervals));
                Assert.That(scale.Position(lowest), Is.GreaterThanOrEqualTo(-1e-6));
                Assert.That(scale.Position(highest), Is.LessThanOrEqualTo(1.0 + 1e-6));
            }
        }

        [Test]
        public void Cover_WithoutASpan_IsRefused() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => ChartScale.Cover(1.0, 1.0, 0.0, 4));
    }
}
