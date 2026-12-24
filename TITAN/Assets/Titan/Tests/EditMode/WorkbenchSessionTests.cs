using System;
using NUnit.Framework;
using Titan.Core;
using Titan.Simulation.Control;
using Titan.Simulation.Design;
using Titan.Simulation.Electrical;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Sensors;
using Titan.Simulation.Session;

namespace Titan.Tests
{
    public sealed class WorkbenchSessionTests
    {
        private const double FrameTime = 1.0 / 60.0;

        private int _plantsBuilt;

        [Test]
        public void NewSession_WaitsAtTheStartAngle()
        {
            WorkbenchSession session = CreateSession(ArmPresets.Lift);
            Run(session, 1.0);

            Assert.That(session.Simulation.Time, Is.Zero);
            Assert.That(Units.RadiansToDegrees(session.Simulation.Latest.Angle), Is.EqualTo(-90.0).Within(1e-9));
        }

        [Test]
        public void StrongMotor_HoldsAndWeakMotorDrops()
        {
            WorkbenchSession strong = CreateSession(ArmPresets.StrongMotor);
            strong.Clock.Play();
            Run(strong, 3.0);
            Assert.That(strong.Simulation.Latest.JointTorque, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(0.1));
            Assert.That(strong.Simulation.Latest.Status & JointStatusFlags.AtTarget, Is.EqualTo(JointStatusFlags.AtTarget));

            WorkbenchSession weak = CreateSession(ArmPresets.WeakMotor);
            weak.Clock.Play();
            Run(weak, 1.0);
            Assert.That(Units.RadiansToDegrees(weak.Simulation.Latest.Angle), Is.LessThan(-10.0));
        }

        [Test]
        public void GearedMotor_HoldsTheSameLoad()
        {
            WorkbenchSession session = CreateSession(ArmPresets.GearedMotor);
            session.Clock.Play();
            Run(session, 3.0);

            Assert.That(Units.RadiansToDegrees(session.Simulation.Latest.Angle), Is.Zero.Within(0.5));
            Assert.That(session.Simulation.Drive.Motor.PeakTorque, Is.EqualTo(0.5));
        }

        [Test]
        public void Lift_ReachesTheTarget()
        {
            WorkbenchSession session = CreateSession(ArmPresets.Lift);
            session.Clock.Play();
            Run(session, 4.0);

            Assert.That(Units.RadiansToDegrees(session.Simulation.Latest.Angle), Is.EqualTo(45.0).Within(0.2));
        }

        [Test]
        public void ManyChangesInOneFrame_BuildOneNewMechanism()
        {
            WorkbenchSession session = CreateSession(ArmPresets.StrongMotor);
            session.Clock.Play();
            Run(session, 0.5);
            int before = _plantsBuilt;
            for (double mass = 2.1; mass < 4.0; mass += 0.1)
            {
                session.SetParameter(ArmParameter.PayloadMass, mass);
            }

            session.Advance(FrameTime);

            Assert.That(_plantsBuilt, Is.EqualTo(before + 1));
            Assert.That(session.Simulation.Time, Is.LessThan(0.02), "The experiment starts again.");
            Assert.That(session.Clock.IsPlaying, Is.True);
            Assert.That(session.Recorder.Count, Is.LessThanOrEqualTo(2));
        }

        [Test]
        public void NewTarget_IsFollowedWithoutRestart()
        {
            WorkbenchSession session = CreateSession(ArmPresets.StrongMotor);
            session.Clock.Play();
            Run(session, 1.0);
            int before = _plantsBuilt;
            session.SetParameter(ArmParameter.TargetAngle, 30.0);
            Run(session, 2.0);

            Assert.That(_plantsBuilt, Is.EqualTo(before));
            Assert.That(session.Simulation.Time, Is.EqualTo(3.0).Within(0.02));
            Assert.That(Units.RadiansToDegrees(session.Simulation.Latest.Angle), Is.EqualTo(30.0).Within(0.2));
        }

        [Test]
        public void SettingTheSameValue_ChangesNothing()
        {
            WorkbenchSession session = CreateSession(ArmPresets.StrongMotor);
            int before = _plantsBuilt;
            session.SetParameter(ArmParameter.PayloadMass, 2.0);
            session.Advance(FrameTime);

            Assert.That(_plantsBuilt, Is.EqualTo(before));
        }

        [Test]
        public void SingleStep_AdvancesOneMillisecondWhilePaused()
        {
            WorkbenchSession session = CreateSession(ArmPresets.StrongMotor);
            session.Clock.RequestSteps(1);
            Run(session, 0.5);

            Assert.That(session.Simulation.Time, Is.EqualTo(0.001).Within(1e-12));
        }

        [Test]
        public void Reset_ReturnsToTheStartAndPauses()
        {
            WorkbenchSession session = CreateSession(ArmPresets.WeakMotor);
            session.Clock.Play();
            Run(session, 1.0);
            session.Reset();
            Run(session, 0.5);

            Assert.That(session.Clock.IsPlaying, Is.False);
            Assert.That(session.Simulation.Time, Is.Zero);
            Assert.That(session.Simulation.Latest.Angle, Is.Zero);
            Assert.That(session.Recorder.Count, Is.Zero);
        }

        [Test]
        public void RunAfterReset_RepeatsTheFirstRunExactly()
        {
            WorkbenchSession session = CreateSession(ArmPresets.Lift);
            session.Clock.Play();
            Run(session, 1.0);
            double first = session.Simulation.Latest.Angle;
            session.Reset();
            session.Clock.Play();
            Run(session, 1.0);

            Assert.That(session.Simulation.Latest.Angle, Is.EqualTo(first));
        }

        /// <summary>Memory allocated in every step would make the garbage collector interrupt the picture sooner or later.</summary>
        [Test]
        public void RunningExperiment_AllocatesNoMemory()
        {
            WorkbenchSession session = CreateSession(ArmPresets.StrongMotor);
            session.Clock.Play();
            Run(session, 0.5);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run(session, 2.0);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(session.Simulation.Time, Is.EqualTo(2.5).Within(0.02));
            Assert.That(allocated, Is.Zero);
        }

        [Test]
        public void FailingController_CanBeReplaced()
        {
            var session = new WorkbenchSession(CreatePlant, new FailingController(), ArmPresets.StrongMotor);
            session.Clock.Play();
            Assert.Throws<InvalidOperationException>(() => session.Advance(FrameTime));

            session.UseController(new LocalJointController(JointSimulation.DefaultTimeStep));
            Run(session, 2.0);
            Assert.That(session.Simulation.Latest.JointTorque, Is.EqualTo(ReferenceRig.HandCalculatedTorque).Within(0.1));
        }

        private WorkbenchSession CreateSession(ArmDesign design) =>
            new WorkbenchSession(CreatePlant, new LocalJointController(JointSimulation.DefaultTimeStep), design);

        private IJointPlant CreatePlant(ArmDesign design)
        {
            _plantsBuilt++;
            return new RigidArmPlant(design.CreateArm());
        }

        private static void Run(WorkbenchSession session, double seconds)
        {
            int frames = (int)Math.Round(seconds / FrameTime);
            for (int i = 0; i < frames; i++)
            {
                session.Advance(FrameTime);
            }
        }

        private sealed class FailingController : IJointController
        {
            public JointControllerStatus Status => default;

            public void Reset()
            {
            }

            public void Configure(JointControllerConfig config)
            {
            }

            public void SetTarget(in JointTarget target)
            {
            }

            public void SetEnabled(bool enabled)
            {
            }

            public void ClearFaults()
            {
            }

            public BridgeDrive Step(in JointSignals signals, double deltaTime) =>
                throw new InvalidOperationException("The link broke.");
        }
    }
}
