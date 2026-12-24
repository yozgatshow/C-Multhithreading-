using Titan.Simulation.Control;
using Titan.Simulation.Session;

namespace Titan.Presentation
{
    /// <summary>
    /// The three LEDs of the NUCLEO board while the C# model drives the joint. They follow the same rules as in the firmware (main.c).
    /// </summary>
    public static class BoardLeds
    {
        /// <summary>Motor bridge switched on. LD1, green.</summary>
        public const int BridgeEnabled = 1;

        /// <summary>Arm at the target. LD2, blue.</summary>
        public const int AtTarget = 2;

        /// <summary>Overloaded or faulty. LD3, red.</summary>
        public const int Trouble = 4;

        /// <summary>One bit per LED.</summary>
        public static int Of(in TelemetrySample sample)
        {
            bool atTarget = (sample.Status & JointStatusFlags.AtTarget) != 0;
            bool isInTrouble = (sample.Status & JointStatusFlags.Stalled) != 0 || sample.Faults != JointFaults.None;
            return (sample.BridgeEnabled ? BridgeEnabled : 0) | (atTarget ? AtTarget : 0) | (isInTrouble ? Trouble : 0);
        }
    }
}
