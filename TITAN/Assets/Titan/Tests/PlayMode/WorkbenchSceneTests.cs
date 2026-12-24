using System.Collections;
using NUnit.Framework;
using Titan.Presentation;
using Titan.Runtime;
using Titan.Simulation.Design;
using Titan.Simulation.Session;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Titan.Tests
{
    /// <summary>
    /// Runs the real scene with its graphics and panels. An error in the console fails a test, so a missing material, text or element is
    /// found here as well.
    /// </summary>
    [Category("Scene")]
    public sealed class WorkbenchSceneTests
    {
        /// <summary>Real seconds. The experiments need about 2 s at fourfold speed.</summary>
        private const float Patience = 60f;

        private Workbench _workbench;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync("Workbench");
            _workbench = Object.FindFirstObjectByType<Workbench>();
        }

        [UnityTest]
        public IEnumerator StrongMotor_HoldsTheArmWithTheCalculatedTorque()
        {
            yield return RunExperiment(ArmPresets.StrongMotor, 6.0);

            TelemetryRecorder recorder = _workbench.Session.Recorder;
            double torque = 0.0;
            const int Samples = 100;
            for (int i = recorder.Count - Samples; i < recorder.Count; i++)
            {
                torque += recorder[i].JointTorque / Samples;
            }

            Assert.That(JointConditions.Of(_workbench.Session.Simulation.Latest), Is.EqualTo(JointCondition.HoldingTarget));
            Assert.That(torque, Is.EqualTo(12.2625).Within(0.02));

            // One number that has come all the way from the design to the screen.
            VisualElement panels = _workbench.GetComponent<UIDocument>().rootVisualElement;
            Assert.That(panels.Q<Label>("torque-needed-level").text, Is.EqualTo("12.2625"));
        }

        [UnityTest]
        public IEnumerator WeakMotor_CannotHoldTheArm()
        {
            yield return RunExperiment(ArmPresets.WeakMotor, 6.0);
            Assert.That(JointConditions.Of(_workbench.Session.Simulation.Latest), Is.EqualTo(JointCondition.Overloaded));
        }

        /// <summary>The labels are placed in pixels, which do not exist until the first layout.</summary>
        [UnityTest]
        public IEnumerator TimeAxis_IsLabelledBeforeTheFirstRun()
        {
            yield return null;
            yield return null;
            VisualElement panels = _workbench.GetComponent<UIDocument>().rootVisualElement;
            VisualElement secondLabel = panels.Query(className: "chart__tick--time").AtIndex(1);
            Assert.That(secondLabel.resolvedStyle.translate.x, Is.GreaterThan(0f));
        }

        private IEnumerator RunExperiment(ArmDesign design, double seconds)
        {
            // The scene builds itself in its first frame.
            yield return null;
            WorkbenchSession session = _workbench.Session;
            session.LoadDesign(design);
            session.Clock.Speed = SimulationClock.MaxSpeed;
            session.Clock.Play();
            float deadline = Time.realtimeSinceStartup + Patience;
            do
            {
                yield return null;
            }
            while (session.Simulation.Latest.Time < seconds && Time.realtimeSinceStartup < deadline);

            Assert.That(session.Simulation.Latest.Time, Is.GreaterThanOrEqualTo(seconds), "The simulation did not get there in time.");
        }
    }
}
