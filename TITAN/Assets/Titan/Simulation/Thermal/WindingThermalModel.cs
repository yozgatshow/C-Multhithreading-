using System;
using Titan.Core;
using Titan.Simulation.Electrical;

namespace Titan.Simulation.Thermal
{
    /// <summary>
    /// Single-node thermal model: C·dT/dt = P − (T − T_ambient)/R_th.
    /// The step uses the exact exponential solution, so it stays correct for any time step.
    /// </summary>
    public sealed class WindingThermalModel
    {
        private readonly double _thermalResistance;
        private readonly double _timeConstant;

        public WindingThermalModel(DcMotorSpecification motor, double ambientTemperature)
        {
            _thermalResistance = motor.ThermalResistance;
            _timeConstant = motor.ThermalResistance * motor.ThermalCapacity;
            AmbientTemperature = Guard.Finite(ambientTemperature, nameof(ambientTemperature));
            Temperature = ambientTemperature;
        }

        public double AmbientTemperature { get; }

        /// <summary>Winding temperature, °C.</summary>
        public double Temperature { get; private set; }

        public void Step(double heatPower, double deltaTime)
        {
            double steadyState = AmbientTemperature + heatPower * _thermalResistance;
            Temperature = steadyState + (Temperature - steadyState) * Math.Exp(-deltaTime / _timeConstant);
        }

        public void Reset() => Temperature = AmbientTemperature;
    }
}
