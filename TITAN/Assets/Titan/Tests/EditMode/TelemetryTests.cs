using System.Globalization;
using System.IO;
using System.Threading;
using NUnit.Framework;
using Titan.Simulation.Session;

namespace Titan.Tests
{
    public sealed class TelemetryTests
    {
        [Test]
        public void Recorder_KeepsTheNewestSamplesInOrder()
        {
            var recorder = new TelemetryRecorder(capacity: 3);
            for (int i = 0; i < 5; i++)
            {
                recorder.Record(new TelemetrySample { Time = i });
            }

            Assert.That(recorder.Count, Is.EqualTo(3));
            Assert.That(recorder[0].Time, Is.EqualTo(2.0));
            Assert.That(recorder[2].Time, Is.EqualTo(4.0));
        }

        [Test]
        public void Recorder_StoresOneSamplePerDecimationPeriod()
        {
            var recorder = new TelemetryRecorder(capacity: 100, decimation: 10);
            for (int i = 0; i < 95; i++)
            {
                recorder.Record(new TelemetrySample { Time = i });
            }

            Assert.That(recorder.Count, Is.EqualTo(10));
            Assert.That(recorder[1].Time, Is.EqualTo(10.0));
        }

        [Test]
        public void Csv_UsesADecimalPointOnATurkishSystem()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
                var recorder = new TelemetryRecorder(capacity: 2);
                recorder.Record(new TelemetrySample { Time = 0.5, Angle = 1.25 });
                var writer = new StringWriter();
                TelemetryCsv.Write(recorder, writer);
                string[] lines = writer.ToString().Trim().Split('\n');
                Assert.That(lines[1], Does.StartWith("0.5,1.25,"));
                Assert.That(lines[1].Split(',').Length, Is.EqualTo(lines[0].Split(',').Length));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Test]
        public void TwoIdenticalRuns_ProduceIdenticalTelemetry()
        {
            JointSimulation first = ReferenceRig.CreateSimulation(20.0);
            JointSimulation second = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartMoving(first, -30.0, 60.0, 120.0);
            ReferenceRig.StartMoving(second, -30.0, 60.0, 120.0);
            for (int i = 0; i < 2000; i++)
            {
                first.Step();
                second.Step();
                Assert.That(second.Latest.Angle, Is.EqualTo(first.Latest.Angle));
                Assert.That(second.Latest.Current, Is.EqualTo(first.Latest.Current));
            }
        }

        [Test]
        public void RestartedRun_RepeatsTheFirstRun()
        {
            JointSimulation simulation = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartMoving(simulation, 0.0, 60.0, 120.0);
            ReferenceRig.Run(simulation, 1.0);
            double first = simulation.Latest.Angle;

            ReferenceRig.StartMoving(simulation, 0.0, 60.0, 120.0);
            Assert.That(simulation.Latest.Time, Is.Zero);
            Assert.That(simulation.Latest.Angle, Is.Zero);
            ReferenceRig.Run(simulation, 1.0);
            Assert.That(simulation.Latest.Angle, Is.EqualTo(first));
        }
    }
}
