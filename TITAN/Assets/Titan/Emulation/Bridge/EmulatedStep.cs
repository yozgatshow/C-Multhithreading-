namespace Titan.Emulation.Bridge
{
    /// <summary>What the board did during one simulation step. One instance is reused for all steps.</summary>
    public sealed class EmulatedStep
    {
        /// <summary>Virtual time of the microcontroller at the end of the step, µs.</summary>
        public long VirtualMicroseconds { get; internal set; }

        /// <summary>Average of PWM channel 1 minus channel 2 over the step, −1…1.</summary>
        public double Duty { get; internal set; }

        public bool BridgeEnabled { get; internal set; }

        /// <summary>The firmware switched the bridge on although its clocks, pins or peripherals are not set up for this board.</summary>
        public bool BoardFault { get; internal set; }

        /// <summary>Bit 0 green, bit 1 blue, bit 2 red.</summary>
        public byte Leds { get; internal set; }

        /// <summary>Instructions executed since power-up. Sleeping does not count.</summary>
        public long ExecutedInstructions { get; internal set; }

        public byte[] UartData { get; } = new byte[BridgeProtocol.MaxFrame];

        public int UartCount { get; internal set; }
    }
}
