using System;
using Titan.Core;

namespace Titan.Simulation.Electrical
{
    /// <summary>
    /// Immutable data of a permanent-magnet DC motor. In SI units the torque constant (N·m/A) and
    /// the back-EMF constant (V·s/rad) of an ideal motor are the same number, so only one is stored.
    /// </summary>
    public sealed class DcMotorSpecification
    {
        /// <summary>Temperature coefficient of copper resistance around 20 °C, 1/K.</summary>
        public const double CopperTemperatureCoefficient = 0.0039;

        public const double ReferenceTemperature = 20.0;

        public DcMotorSpecification(
            double torqueConstant,
            double windingResistance,
            double maxCurrent,
            double ratedVoltage,
            double rotorInertia = 0.0,
            double thermalResistance = 2.5,
            double thermalCapacity = 120.0,
            double maxWindingTemperature = 120.0)
        {
            TorqueConstant = Guard.Positive(torqueConstant, nameof(torqueConstant));
            WindingResistance = Guard.Positive(windingResistance, nameof(windingResistance));
            MaxCurrent = Guard.Positive(maxCurrent, nameof(maxCurrent));
            RatedVoltage = Guard.Positive(ratedVoltage, nameof(ratedVoltage));
            RotorInertia = Guard.NonNegative(rotorInertia, nameof(rotorInertia));
            ThermalResistance = Guard.Positive(thermalResistance, nameof(thermalResistance));
            ThermalCapacity = Guard.Positive(thermalCapacity, nameof(thermalCapacity));
            MaxWindingTemperature = Guard.Finite(maxWindingTemperature, nameof(maxWindingTemperature));
        }

        /// <summary>Kt in N·m/A, numerically equal to Ke in V·s/rad.</summary>
        public double TorqueConstant { get; }

        /// <summary>Winding resistance at 20 °C, Ω.</summary>
        public double WindingResistance { get; }

        /// <summary>Limit enforced by the motor driver, A.</summary>
        public double MaxCurrent { get; }

        public double RatedVoltage { get; }

        /// <summary>Rotor inertia on the motor side of the gearbox, kg·m².</summary>
        public double RotorInertia { get; }

        /// <summary>Winding to ambient, K/W.</summary>
        public double ThermalResistance { get; }

        /// <summary>Heat stored per kelvin, J/K.</summary>
        public double ThermalCapacity { get; }

        public double MaxWindingTemperature { get; }

        /// <summary>Largest torque the motor can give with the driver's current limit in place, N·m.</summary>
        public double PeakTorque => TorqueConstant * MaxCurrent;

        /// <summary>Speed at which back-EMF equals the supply and torque reaches zero, rad/s.</summary>
        public double NoLoadSpeed => RatedVoltage / TorqueConstant;

        /// <summary>Winding resistance at a given temperature, Ω.</summary>
        public double ResistanceAt(double windingTemperature)
        {
            double factor = 1.0 + CopperTemperatureCoefficient * (windingTemperature - ReferenceTemperature);
            return WindingResistance * Math.Max(0.5, factor);
        }

        /// <summary>
        /// Builds a motor from the one number the workbench exposes: its peak torque.
        /// Supply, current limit and winding resistance stay fixed, so every motor of the family has the same
        /// electrical power and a stronger motor is a slower one (no-load speed = V·I/τ).
        /// </summary>
        public static DcMotorSpecification FromPeakTorque(
            double peakTorque,
            double rotorInertia = 0.0,
            double maxCurrent = 10.0,
            double ratedVoltage = 24.0,
            double windingResistance = 0.4)
        {
            Guard.Positive(peakTorque, nameof(peakTorque));
            return new DcMotorSpecification(peakTorque / maxCurrent, windingResistance, maxCurrent, ratedVoltage, rotorInertia);
        }
    }
}
