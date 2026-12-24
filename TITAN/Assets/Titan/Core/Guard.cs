using System;

namespace Titan.Core
{
    /// <summary>Argument checks that keep invalid physical quantities out of the simulation.</summary>
    public static class Guard
    {
        public static double Positive(double value, string name)
        {
            if (!(value > 0.0) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(name, value, "Value must be finite and greater than zero.");
            }

            return value;
        }

        public static double NonNegative(double value, string name)
        {
            if (!(value >= 0.0) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(name, value, "Value must be finite and not negative.");
            }

            return value;
        }

        public static double Finite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(name, value, "Value must be finite.");
            }

            return value;
        }
    }
}
