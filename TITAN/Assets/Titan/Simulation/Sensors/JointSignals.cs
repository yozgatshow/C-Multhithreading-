namespace Titan.Simulation.Sensors
{
    /// <summary>Physical quantities present at the controller's sensors and pins at the start of a control period.</summary>
    public readonly struct JointSignals
    {
        public JointSignals(
            double shaftAngle,
            double shaftVelocity,
            double currentSenseVolts,
            double busSenseVolts,
            double temperatureSenseVolts)
        {
            ShaftAngle = shaftAngle;
            ShaftVelocity = shaftVelocity;
            CurrentSenseVolts = currentSenseVolts;
            BusSenseVolts = busSenseVolts;
            TemperatureSenseVolts = temperatureSenseVolts;
        }

        /// <summary>True shaft angle, rad. The encoder in front of the controller quantises it.</summary>
        public double ShaftAngle { get; }

        /// <summary>True shaft speed, rad/s. Only used to move the encoder magnet between two synchronisation points.</summary>
        public double ShaftVelocity { get; }

        public double CurrentSenseVolts { get; }

        public double BusSenseVolts { get; }

        public double TemperatureSenseVolts { get; }

        public static JointSignals FromPhysical(
            double shaftAngle, double shaftVelocity, double current, double busVoltage, double temperature) =>
            new JointSignals(
                shaftAngle,
                shaftVelocity,
                AnalogFrontEnd.CurrentToVolts(current),
                AnalogFrontEnd.BusToVolts(busVoltage),
                AnalogFrontEnd.TemperatureToVolts(temperature));
    }
}
