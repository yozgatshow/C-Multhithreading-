using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using NUnit.Framework;
using Titan.Core;
using Titan.Emulation;
using Titan.Emulation.Bridge;
using Titan.Emulation.Renode;
using Titan.Emulation.Serial;
using Titan.Presentation;
using Titan.Simulation.Control;
using Titan.Simulation.Sensors;
using Titan.Simulation.Session;

namespace Titan.Tests.Emulation
{
    /// <summary>
    /// End-to-end runs of the compiled firmware in Renode. Skipped when Renode is not installed: set TITAN_RENODE to its path.
    /// </summary>
    [Category("Renode")]
    public sealed class EmulatedJointControllerTests
    {
        private EmulatedJointController _controller;

        [OneTimeSetUp]
        public void StartEmulator()
        {
            _controller = EmulatedJointController
                .StartAsync(RequireRenode(), EmulationFolder(), JointSimulation.DefaultTimeStep)
                .GetAwaiter().GetResult();
        }

        [OneTimeTearDown]
        public void StopEmulator() => _controller?.Dispose();

        [Test]
        public void Firmware_BootsAndIntroducesItself()
        {
            JointSimulation simulation = CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation);
            ReferenceRig.Run(simulation, 0.05);

            Assert.That(_controller.Identity, Is.Not.Null);
            Assert.That(_controller.Identity.ControlRateHz, Is.EqualTo(1000));
            Assert.That(_controller.Status.Has(JointStatusFlags.Configured), Is.True);
            Assert.That(_controller.Status.Has(JointStatusFlags.Enabled), Is.True);
            Assert.That(_controller.Telemetry.RejectedFrames, Is.Zero);
        }

        [Test]
        public void VirtualTime_AdvancesByExactlyOneStepPerStep()
        {
            JointSimulation simulation = CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation);
            simulation.Step();
            long start = _controller.LastStep.VirtualMicroseconds;
            for (int i = 1; i <= 500; i++)
            {
                simulation.Step();
                Assert.That(_controller.LastStep.VirtualMicroseconds - start, Is.EqualTo(i * 1000L));
            }
        }

        [Test]
        public void TwentyNewtonMetreMotor_HoldsWithTheCalculatedTorque()
        {
            JointSimulation simulation = CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation);
            HoldResult result = HoldExperiment.Run(simulation, 4.0, 1.0);
            TestContext.WriteLine(
                $"torque {result.MeanTorque:F4} N·m, largest sag {Units.RadiansToDegrees(result.LargestSag):F2}°");

            Assert.That(result.Held, Is.True);
            Assert.That(result.MeanTorque, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(0.005));
            Assert.That(_controller.Status.Has(JointStatusFlags.AtTarget), Is.True);
            Assert.That(_controller.Status.Has(JointStatusFlags.Stalled), Is.False);
            Assert.That(_controller.LastStep.Leds, Is.EqualTo(BoardLeds.Of(simulation.Latest)));
        }

        [Test]
        public void TenNewtonMetreMotor_CannotHold_AndTheFirmwareReportsTheStall()
        {
            JointSimulation simulation = CreateSimulation(10.0, jointDamping: 2.0);
            ReferenceRig.StartHolding(simulation);
            HoldResult result = HoldExperiment.Run(simulation, 6.0, 0.5);
            double expected = ReferenceRig.CreateArm().SaggedEquilibriumAngle(10.0);
            TestContext.WriteLine($"rests at {Units.RadiansToDegrees(result.MeanAngle):F2}°");

            Assert.That(result.Held, Is.False);
            Assert.That(Units.RadiansToDegrees(result.MeanAngle), Is.EqualTo(Units.RadiansToDegrees(expected)).Within(0.3));
            Assert.That(_controller.Status.Has(JointStatusFlags.Stalled), Is.True);
            Assert.That(_controller.Status.Has(JointStatusFlags.TorqueLimited), Is.True);
            Assert.That(_controller.LastStep.Leds, Is.EqualTo(BoardLeds.Of(simulation.Latest)));
        }

        [Test]
        public void Firmware_MovesTheArmLikeTheCSharpController()
        {
            JointSimulation emulated = CreateSimulation(20.0);
            JointSimulation local = ReferenceRig.CreateSimulation(20.0);
            ReferenceRig.StartMoving(emulated, -30.0, 45.0, 90.0);
            ReferenceRig.StartMoving(local, -30.0, 45.0, 90.0);

            const int Steps = 2000;
            var emulatedAngles = new double[Steps];
            var localAngles = new double[Steps];
            for (int i = 0; i < Steps; i++)
            {
                emulatedAngles[i] = emulated.Step().Angle;
                localAngles[i] = local.Step().Angle;
            }

            // Booting and three commands at 115 200 baud take time; the C# controller starts at once. Apart from this shift
            // the two runs have to agree.
            int bestDelay = 0;
            double smallestDifference = double.MaxValue;
            for (int delay = 0; delay <= 40; delay++)
            {
                double difference = 0.0;
                for (int i = 0; i < Steps - delay; i++)
                {
                    difference = Math.Max(difference, Math.Abs(emulatedAngles[i + delay] - localAngles[i]));
                }

                if (difference < smallestDifference)
                {
                    smallestDifference = difference;
                    bestDelay = delay;
                }
            }

            TestContext.WriteLine($"delay {bestDelay} ms, largest difference {Units.RadiansToDegrees(smallestDifference):F3}°");
            Assert.That(bestDelay, Is.InRange(5, 25));
            Assert.That(Units.RadiansToDegrees(smallestDifference), Is.LessThan(0.25));
        }

        [Test]
        public void EmulatedRun_IsRepeatable()
        {
            Assert.That(FinalAngle(), Is.EqualTo(FinalAngle()));

            double FinalAngle()
            {
                JointSimulation simulation = CreateSimulation(20.0);
                ReferenceRig.StartMoving(simulation, 0.0, 30.0, 60.0);
                ReferenceRig.Run(simulation, 0.4);
                return simulation.Latest.Angle;
            }
        }

        [Test]
        public void Firmware_ReadsTheSensorsAsTheyAre()
        {
            JointSimulation simulation = CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation, 60.0);
            ReferenceRig.Run(simulation, 1.5);

            // Telemetry is a few milliseconds old, so the reading has to lie within the recent range of the true value.
            double lowestCurrent = double.MaxValue;
            double highestCurrent = double.MinValue;
            for (int i = 0; i < 25; i++)
            {
                lowestCurrent = Math.Min(lowestCurrent, simulation.Drive.Current);
                highestCurrent = Math.Max(highestCurrent, simulation.Drive.Current);
                simulation.Step();
            }

            // One encoder count is 0.022°, one ADC count 7.3 mA, 8 mV or 0.08 °C.
            McuTelemetry telemetry = _controller.Telemetry;
            Assert.That(Units.RadiansToDegrees(telemetry.Angle), Is.EqualTo(Units.RadiansToDegrees(simulation.Latest.Angle)).Within(0.03));
            Assert.That((double)telemetry.Current, Is.InRange(lowestCurrent - 0.01, highestCurrent + 0.01));
            Assert.That(telemetry.BusVoltage, Is.EqualTo(simulation.Drive.BusVoltage).Within(0.01));
            Assert.That(telemetry.Temperature, Is.EqualTo(simulation.Drive.WindingTemperature).Within(0.2));
        }

        [Test]
        public void SilentHost_StopsTheMotor_AndClosingTheLinkEndsRenode()
        {
            using (var server = new LockStepServer(JointSimulation.DefaultTimeStep))
            using (RenodeProcess process = RenodeProcess.Start(RequireRenode(), ScriptPath(), server.Port, server.Token))
            {
                server.AcceptAsync(TimeSpan.FromSeconds(60), CancellationToken.None).GetAwaiter().GetResult();
                JointSignals atRest = JointSignals.FromPhysical(0.0, 0.0, 0.0, 24.0, 25.0);
                var step = new EmulatedStep();
                var parser = new SerialFrameParser();
                var telemetry = default(McuTelemetry);
                var frame = new byte[McuProtocol.MaxFrame];
                Run(20);

                var config = new JointControllerConfig(0.6, 2.0, 2.0, 0.4, 10.0, 9.0, 20.0, 120.0);
                server.Exchange(atRest, frame, McuProtocol.WriteConfigure(frame, config), step);
                server.Exchange(atRest, frame, McuProtocol.WriteSetTarget(frame, JointTarget.Position(0.0, 1.0)), step);
                server.Exchange(atRest, frame, McuProtocol.WriteSetEnabled(frame, true), step);

                Run(490);
                Assert.That(step.BridgeEnabled, Is.True, "The motor runs while the last command is recent.");
                Run(40);
                Assert.That(step.BridgeEnabled, Is.False, "After 0.5 s of silence the motor must be off.");
                Assert.That(telemetry.Faults, Is.EqualTo(JointFaults.HostTimeout));

                server.Dispose();
                Assert.That(() => process.HasExited, Is.True.After(5000, 50), "No orphaned emulator.");

                void Run(int steps)
                {
                    for (int i = 0; i < steps; i++)
                    {
                        server.Exchange(atRest, frame, 0, step);
                        for (int k = 0; k < step.UartCount; k++)
                        {
                            if (parser.Push(step.UartData[k]) && parser.Type == McuFrameType.Telemetry)
                            {
                                McuProtocol.TryReadTelemetry(parser.Payload, parser.Length, out telemetry);
                            }
                        }
                    }
                }
            }
        }

        [Test]
        [Explicit("Measures speed; the result depends on the computer.")]
        public void Speed()
        {
            JointSimulation simulation = CreateSimulation(20.0);
            ReferenceRig.StartHolding(simulation);
            for (int second = 1; second <= 8; second++)
            {
                var watch = Stopwatch.StartNew();
                ReferenceRig.Run(simulation, 1.0);
                TestContext.WriteLine($"simulated second {second}: {watch.Elapsed.TotalMilliseconds:F0} µs per step");
            }
        }

        private JointSimulation CreateSimulation(double peakTorque, double jointDamping = 0.0) =>
            ReferenceRig.CreateSimulation(peakTorque, jointDamping: jointDamping, controller: _controller);

        private static RenodeInstallation RequireRenode()
        {
            RenodeInstallation renode = RenodeInstallation.Find();
            if (renode == null)
            {
                Assert.Ignore("Renode is not installed. Set " + RenodeInstallation.EnvironmentVariable + " to its path to run these tests.");
            }

            return renode;
        }

        private static string ScriptPath() => Path.Combine(EmulationFolder(), EmulatedJointController.ScriptName);

        private static string EmulationFolder([CallerFilePath] string thisFile = "")
        {
            string assets = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile) ?? string.Empty, "..", "..", "..", ".."));
            return Path.Combine(assets, "StreamingAssets", "TitanEmulation");
        }
    }
}
