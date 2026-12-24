using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Titan.Simulation.Control;

namespace Titan.Tests
{
    /// <summary>
    /// Replays a run recorded from the C firmware (Firmware/tests/test_firmware.c) through the C# port.
    /// Fails when one of the two control laws changes without the other.
    /// </summary>
    public sealed class JointControllerParityTests
    {
        [Test]
        public void CSharpPort_ReproducesTheFirmwareTrace()
        {
            var law = new JointControlLaw(0.001);
            string[] rows = File.ReadAllLines(TracePath());
            Assert.That(rows.Length, Is.EqualTo(2601));

            for (int step = 0; step < rows.Length - 1; step++)
            {
                ApplyScript(law, step);
                string[] cells = rows[step + 1].Split(',');
                bool enabled = law.Step(Cell(cells, 1), true, Cell(cells, 2), Cell(cells, 3), Cell(cells, 4), out float duty);

                Assert.That(int.Parse(cells[0], CultureInfo.InvariantCulture), Is.EqualTo(step));
                Assert.That(enabled, Is.EqualTo(cells[5] == "1"), "Bridge state at step " + step);
                Assert.That(duty, Is.EqualTo(Cell(cells, 6)).Within(1e-4f), "Duty at step " + step);
                Assert.That((int)law.Flags, Is.EqualTo(int.Parse(cells[7], CultureInfo.InvariantCulture)), "Status at step " + step);
            }
        }

        /// <summary>The same events as run_trace() in test_firmware.c.</summary>
        private static void ApplyScript(JointControlLaw law, int step)
        {
            switch (step)
            {
                case 0:
                    law.Configure(new JointControllerConfig(0.58333333, 2.0, 2.0, 0.4, 10.0, 9.0, 20.0, 120.0));
                    law.SetTarget(JointTarget.Position(0.3, 1.5));
                    law.SetEnabled(true);
                    break;
                case 800:
                    law.SetTarget(JointTarget.Velocity(-2.0));
                    break;
                case 1020:
                    law.Configure(new JointControllerConfig(0.58333333, 18.0, 20.0, 0.4, 10.0, 20.0, 20.0, 120.0));
                    law.ClearFaults();
                    law.SetTarget(JointTarget.Position(0.4, 3.0));
                    break;
                case 1400:
                    law.Configure(new JointControllerConfig(0.58333333, 1.0, 1.0, 0.4, 10.0, 2.0, 20.0, 120.0));
                    break;
            }
        }

        private static float Cell(string[] cells, int index) => float.Parse(cells[index], CultureInfo.InvariantCulture);

        private static string TracePath([CallerFilePath] string thisFile = "") =>
            Path.Combine(Path.GetDirectoryName(thisFile) ?? string.Empty, "Data", "joint_controller_trace.csv");
    }
}
