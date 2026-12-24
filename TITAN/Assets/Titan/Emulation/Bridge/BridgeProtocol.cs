namespace Titan.Emulation.Bridge
{
    /// <summary>
    /// Frames between TITAN and the Renode plugin: u32 length of what follows, u8 type, payload; little-endian.
    /// Counterpart: StreamingAssets/TitanEmulation/HostLink.cs and JointBoard.cs.
    /// <code>
    /// Hello     (emulator) u32 magic, u16 version, u8 token length, token
    /// Welcome   (host)     u32 step length in µs
    /// Step      (host)     u32 sequence, f64 angle, f64 speed, 3 × f32 ADC volts, u16 count, UART bytes for the firmware
    /// StepDone  (emulator) u32 sequence, u64 virtual time in µs, f32 average duty, u8 bridge, u8 LEDs, u64 instructions,
    ///                      u16 count, UART bytes from the firmware
    /// Reset     (host)     empty
    /// ResetDone (emulator) empty
    /// </code>
    /// </summary>
    internal static class BridgeProtocol
    {
        public const uint Magic = 0x4E415454;
        public const ushort Version = 1;
        public const int MaxFrame = 4096;
        public const int HeaderSize = 5;

        public const byte Step = 0x01;
        public const byte Reset = 0x02;
        public const byte Welcome = 0x04;
        public const byte Hello = 0x10;
        public const byte StepDone = 0x11;
        public const byte ResetDone = 0x12;

        public const byte BridgeEnabledFlag = 1;
        public const byte BoardFaultFlag = 2;
    }
}
