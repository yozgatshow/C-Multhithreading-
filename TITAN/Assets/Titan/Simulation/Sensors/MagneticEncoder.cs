using System;

namespace Titan.Simulation.Sensors
{
    /// <summary>14-bit absolute magnetic encoder (AS5047 class) mounted on the joint shaft.</summary>
    public static class MagneticEncoder
    {
        public const int CountsPerTurn = 1 << 14;

        /// <summary>Angle of one count, rad (about 0.022°).</summary>
        public const double Resolution = 2.0 * Math.PI / CountsPerTurn;

        /// <summary>Converts a shaft angle into the code the chip reports.</summary>
        public static int Encode(double angle)
        {
            double turns = angle / (2.0 * Math.PI);
            double fraction = turns - Math.Floor(turns);
            return (int)Math.Floor(fraction * CountsPerTurn + 0.5) & (CountsPerTurn - 1);
        }

        /// <summary>Converts a code into an angle in the range −π..π.</summary>
        public static double Decode(int code)
        {
            int signed = code >= CountsPerTurn / 2 ? code - CountsPerTurn : code;
            return signed * Resolution;
        }
    }
}
