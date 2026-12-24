using System;
using NUnit.Framework;
using Titan.Simulation.Sensors;

namespace Titan.Tests
{
    public sealed class SensorTests
    {
        [Test]
        public void Encoder_ErrorStaysWithinHalfACount()
        {
            for (int i = -1000; i <= 1000; i++)
            {
                double angle = i * 0.00314;
                double measured = MagneticEncoder.Decode(MagneticEncoder.Encode(angle));
                Assert.That(measured - angle, Is.EqualTo(0.0).Within(0.5 * MagneticEncoder.Resolution + 1e-12));
            }
        }

        [TestCase(0.0, 0)]
        [TestCase(0.25, 4096)]
        [TestCase(-0.25, 12288)]
        [TestCase(1.0, 0)]
        [TestCase(0.999999, 0)]
        public void Encoder_WrapsOncePerTurn(double turns, int expectedCode)
        {
            Assert.That(MagneticEncoder.Encode(turns * 2.0 * Math.PI), Is.EqualTo(expectedCode));
        }

        [TestCase(0.0)]
        [TestCase(6.13)]
        [TestCase(-9.99)]
        public void CurrentChannel_ReadsBackWithinOneAdcStep(double amps)
        {
            double volts = AnalogFrontEnd.Digitise(AnalogFrontEnd.CurrentToVolts(amps));
            double step = AnalogFrontEnd.ReferenceVoltage / AnalogFrontEnd.AdcCounts / AnalogFrontEnd.CurrentVoltsPerAmp;
            Assert.That(AnalogFrontEnd.VoltsToCurrent(volts), Is.EqualTo(amps).Within(step));
        }

        [Test]
        public void Adc_SaturatesAtTheRails()
        {
            Assert.That(AnalogFrontEnd.Digitise(-1.0), Is.EqualTo(0.0).Within(1e-3));
            Assert.That(AnalogFrontEnd.Digitise(5.0), Is.EqualTo(AnalogFrontEnd.ReferenceVoltage).Within(1e-3));
        }
    }
}
