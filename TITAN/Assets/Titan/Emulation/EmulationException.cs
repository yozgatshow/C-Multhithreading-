using System;

namespace Titan.Emulation
{
    /// <summary>The emulated controller could not be started or stopped answering. The message is written for the player.</summary>
    public sealed class EmulationException : Exception
    {
        public EmulationException(string message)
            : base(message)
        {
        }

        public EmulationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
