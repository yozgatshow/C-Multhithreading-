using Titan.Simulation.Electrical;
using Titan.Simulation.Sensors;

namespace Titan.Simulation.Control
{
    /// <summary>
    /// Runs the control law in-process. It sees the plant only through the same encoder and ADC resolution as the
    /// microcontroller, never through the exact simulation state.
    /// </summary>
    public sealed class LocalJointController : IJointController
    {
        private readonly double _period;
        private JointControlLaw _law;
        private double _measuredCurrent;

        public LocalJointController(double period)
        {
            _period = period;
            _law = new JointControlLaw(period);
        }

        public JointControllerStatus Status => new JointControllerStatus
        {
            Flags = _law.Flags,
            Faults = _law.Faults,
            EstimatedAngle = _law.Angle,
            EstimatedVelocity = _law.Speed,
            CurrentReference = _law.CurrentReference,
            MeasuredCurrent = _measuredCurrent,
        };

        public void Reset() => _law = new JointControlLaw(_period);

        public void Configure(JointControllerConfig config) => _law.Configure(config);

        public void SetTarget(in JointTarget target) => _law.SetTarget(target);

        public void SetEnabled(bool enabled) => _law.SetEnabled(enabled);

        public void ClearFaults() => _law.ClearFaults();

        public BridgeDrive Step(in JointSignals signals, double deltaTime)
        {
            double angle = MagneticEncoder.Decode(MagneticEncoder.Encode(signals.ShaftAngle));
            _measuredCurrent = AnalogFrontEnd.VoltsToCurrent(AnalogFrontEnd.Digitise(signals.CurrentSenseVolts));
            double busVoltage = AnalogFrontEnd.VoltsToBus(AnalogFrontEnd.Digitise(signals.BusSenseVolts));
            double temperature = AnalogFrontEnd.VoltsToTemperature(AnalogFrontEnd.Digitise(signals.TemperatureSenseVolts));

            bool enabled = _law.Step((float)angle, true, (float)_measuredCurrent, (float)busVoltage, (float)temperature, out float duty);
            return new BridgeDrive(enabled, duty);
        }
    }
}
