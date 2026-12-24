using System;
using Titan.Simulation.Control;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;

namespace Titan.Simulation.Session
{
    /// <summary>
    /// The experiment on the bench: the design, the mechanism built from it, the controller, the clock and the recording.
    /// The scene passes frame times in and reads the state back. Nothing in here knows about Unity.
    /// </summary>
    public sealed class WorkbenchSession
    {
        /// <summary>Upper bound of the work done in one frame: 4× speed at 40 frames per second.</summary>
        private const int MaxStepsPerFrame = 100;

        /// <summary>100 samples per simulated second, 10 s of history.</summary>
        private const int RecordingDecimation = 10;

        private const int RecordingCapacity = 1000;

        private readonly Func<ArmDesign, IJointPlant> _createPlant;
        private IJointController _controller;
        private bool _restartPending;

        /// <param name="createPlant">Builds the mechanism of a design and replaces the previous one.</param>
        public WorkbenchSession(Func<ArmDesign, IJointPlant> createPlant, IJointController controller, ArmDesign design)
        {
            _createPlant = createPlant ?? throw new ArgumentNullException(nameof(createPlant));
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            Design = design ?? throw new ArgumentNullException(nameof(design));
            Restart();
        }

        /// <summary>The design as last set. Mechanical changes reach the simulation at the next <see cref="Advance"/>.</summary>
        public ArmDesign Design { get; private set; }

        public JointSimulation Simulation { get; private set; }

        public SimulationClock Clock { get; } = new SimulationClock(JointSimulation.DefaultTimeStep, MaxStepsPerFrame);

        public TelemetryRecorder Recorder { get; } = new TelemetryRecorder(RecordingCapacity, RecordingDecimation);

        /// <summary>
        /// Changes one parameter. A new target reaches the running controller at once, like a command to a real machine.
        /// Anything else needs a different mechanism, so the experiment starts again from the beginning.
        /// </summary>
        public void SetParameter(ArmParameter parameter, double value)
        {
            ArmDesign changed = Design.With(parameter, value);
            if (changed[parameter] == Design[parameter])
            {
                return;
            }

            Design = changed;
            if (parameter == ArmParameter.TargetAngle || parameter == ArmParameter.TargetSpeed)
            {
                Simulation.Target = changed.Target;
            }
            else
            {
                _restartPending = true;
            }
        }

        public void LoadDesign(ArmDesign design)
        {
            Design = design ?? throw new ArgumentNullException(nameof(design));
            _restartPending = true;
        }

        /// <summary>Continues with another controller from the beginning of the experiment.</summary>
        public void UseController(IJointController controller)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _restartPending = true;
        }

        /// <summary>Back to the start of the experiment, paused.</summary>
        public void Reset()
        {
            Clock.Reset();
            _restartPending = true;
        }

        /// <summary>Runs the simulation for one rendered frame that lasted <paramref name="frameTime"/> seconds.</summary>
        public void Advance(double frameTime)
        {
            // Dragging a slider changes the design many times per frame; rebuilding here does it once.
            if (_restartPending)
            {
                Restart();
            }

            int steps = Clock.Advance(frameTime);
            for (int i = 0; i < steps; i++)
            {
                Recorder.Record(Simulation.Step());
            }
        }

        private void Restart()
        {
            _restartPending = false;
            Simulation = new JointSimulation(_createPlant(Design), Design.CreateDrive(), _controller);
            Simulation.Start(Design.StartAngle, Design.CreateControllerConfig(), Design.Target);
            Recorder.Clear();
        }
    }
}
