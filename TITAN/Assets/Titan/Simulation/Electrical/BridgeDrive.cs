namespace Titan.Simulation.Electrical
{
    /// <summary>What the H-bridge does to the motor during one control period.</summary>
    public readonly struct BridgeDrive
    {
        public static readonly BridgeDrive Off = default;

        public BridgeDrive(bool enabled, double duty)
        {
            Enabled = enabled;
            Duty = duty;
        }

        /// <summary>False leaves the winding open, so the motor coasts. True with zero duty shorts it, so it brakes.</summary>
        public bool Enabled { get; }

        /// <summary>Average of (channel A − channel B) over the period, −1..1. Motor voltage = Duty × bus voltage.</summary>
        public double Duty { get; }
    }
}
