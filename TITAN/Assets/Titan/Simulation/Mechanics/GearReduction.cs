using System;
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
                throw new ArgumentOutOfRangeException(nameof(efficiency), efficiency, "Efficiency cannot exceed 1.");
            }
        }

        /// <summary>
        /// Planetary gearbox with stages of up to 10:1 and 95 % efficiency each, typical catalogue values. 1:1 means no gearbox.
        /// </summary>
        public static GearReduction Planetary(double ratio)
        {
            const double StageEfficiency = 0.95;
            const double LargestStageRatio = 10.0;
            const double Rounding = 1e-9;

            if (ratio <= 1.0)
            {
                return ratio == 1.0 ? Direct : new GearReduction(ratio, StageEfficiency);
            }

            double stages = Math.Ceiling(Math.Log(ratio) / Math.Log(LargestStageRatio) - Rounding);
            return new GearReduction(ratio, Math.Pow(StageEfficiency, stages));
        }

        /// <summary>Motor speed divided by joint speed.</summary>
        public double Ratio { get; }

        /// <summary>Fraction of the motor torque that reaches a moving load, 0..1.</summary>
        public double Efficiency { get; }

        /// <summary>Rotor inertia seen from the joint side, kg·m².</summary>
        public double ReflectInertia(double rotorInertia) => Ratio * Ratio * rotorInertia;
    }
}
