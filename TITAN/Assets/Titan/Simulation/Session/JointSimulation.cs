using System;
using Titan.Core;
using Titan.Simulation.Control;
using Titan.Simulation.Electrical;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Sensors;

namespace Titan.Simulation.Session
{
    /// <summary>
    /// Runs one motorised joint: sensors → controller → bridge → motor → mechanism, always in that order and always with the
    /// same time step. It knows nothing about frames, rendering or which physics engine sits behind the plant.
    /// </summary>
    public sealed class JointSimulation
    {
        /// <summary>1 ms, equal to the control period of the firmware.</summary>
        public const double DefaultTimeStep = 0.001;

        private readonly IJointPlant _plant;
        private readonly GearedMotor _drive;
        private readonly IJointController _controller;
        private long _stepCount;
        private JointTarget _target = JointTarget.Position(0.0, 1.0);
        private TelemetrySample _latest;

        public JointSimulation(
            IJointPlant plant, GearedMotor drive, IJointController controller, double timeStep = DefaultTimeStep)
        {
            _plant = plant ?? throw new ArgumentNullException(nameof(plant));
            _drive = drive ?? throw new ArgumentNullException(nameof(drive));
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            TimeStep = Guard.Positive(timeStep, nameof(timeStep));
            CaptureInitialState();
        }

        public double TimeStep { get; }

        /// <summary>Derived from the step counter instead of summed, so it does not drift.</summary>
        public double Time => _stepCount * TimeStep;

        public ref readonly TelemetrySample Latest => ref _latest;

        public IJointPlant Plant => _plant;

        public GearedMotor Drive => _drive;

        public IJointController Controller => _controller;

        public JointTarget Target
        {
            get => _target;
            set
            {
                _target = value;
                _controller.SetTarget(value);
            }
        }

        /// <summary>Returns everything to rest, powers the controller up again and enables it.</summary>
        public void Start(double initialAngle, JointControllerConfig config, in JointTarget target)
        {
            _stepCount = 0;
            _plant.Reset(initialAngle);
            _drive.Reset();
            _controller.Reset();
            _controller.Configure(config);
            Target = target;
            _controller.SetEnabled(true);
            CaptureInitialState();
        }

        public ref readonly TelemetrySample Step()
        {
            double velocity = _plant.Velocity;
            double gravityTorque = _plant.GravityTorque;
            JointSignals signals = JointSignals.FromPhysical(
                _plant.Angle, velocity, _drive.Current, _drive.BusVoltage, _drive.WindingTemperature);

            BridgeDrive bridge = _controller.Step(signals, TimeStep);
            double torque = _drive.Step(bridge, velocity, gravityTorque, _plant.Inertia, TimeStep);
            _plant.Step(torque, TimeStep);
            _stepCount++;

            Capture(bridge);
            return ref _latest;
        }

        private void CaptureInitialState() => Capture(BridgeDrive.Off);

        private void Capture(in BridgeDrive bridge)
        {
            JointControllerStatus status = _controller.Status;
            _latest = new TelemetrySample
            {
                Time = Time,
                Angle = _plant.Angle,
                Velocity = _plant.Velocity,
                JointTorque = _drive.JointTorque,
                DriveTorque = _drive.DriveTorque,
                Current = _drive.Current,
                Voltage = _drive.Voltage,
                Duty = bridge.Duty,
                BridgeEnabled = bridge.Enabled,
                ElectricalPower = _drive.ElectricalPower,
                WindingTemperature = _drive.WindingTemperature,
                GravityTorque = _plant.GravityTorque,
                TargetAngle = _target.Mode == JointTargetMode.Position ? _target.Angle : _plant.Angle,
                EstimatedAngle = status.EstimatedAngle,
                EstimatedVelocity = status.EstimatedVelocity,
                MeasuredCurrent = status.MeasuredCurrent,
                Status = status.Flags,
                Faults = status.Faults,
            };
        }
    }
}
