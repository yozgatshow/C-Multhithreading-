using Titan.Core;

namespace Titan.Simulation.Mechanics
{
    /// <summary>
    /// Speed reducer between the motor and the joint: speed divides by <see cref="Ratio"/>, torque multiplies by it.
    /// Losses are modelled as friction proportional to the transmitted torque (see PHYSICS_MODEL.md, section 5).
    /// </summary>
    public sealed class GearReduction
    {
        public static readonly GearReduction Direct = new GearReduction(1.0, 1.0);

        public GearReduction(double ratio, double efficiency)
        {
            Ratio = Guard.Positive(ratio, nameof(ratio));
            Efficiency = Guard.Positive(efficiency, nameof(efficiency));
            if (efficiency > 1.0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(efficiency), efficiency, "Efficiency cannot exceed 1.");
            }
        }

        /// <summary>Motor speed divided by joint speed.</summary>
        public double Ratio { get; }

        /// <summary>Fraction of the motor torque that reaches a moving load, 0..1.</summary>
        public double Efficiency { get; }

        /// <summary>Rotor inertia seen from the joint side, kg·m².</summary>
        public double ReflectInertia(double rotorInertia) => Ratio * Ratio * rotorInertia;
    }
}
