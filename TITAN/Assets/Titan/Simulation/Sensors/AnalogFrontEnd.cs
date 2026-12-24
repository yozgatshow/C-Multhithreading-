using System;

namespace Titan.Simulation.Sensors
{
    /// <summary>
    /// Signal conditioning between the power stage and the 12-bit, 3.3 V ADC of the controller.
    /// The firmware uses the same scaling in Firmware/src/board_config.h; the emulation tests compare the two ends.
    /// </summary>
    public static class AnalogFrontEnd
    {
        public const double ReferenceVoltage = 3.3;
        public const int AdcCounts = 4096;

        /// <summary>Shunt amplifier: 1.65 V at zero current, ±15 A full scale.</summary>
        public const double CurrentOffsetVolts = 1.65;
        public const double CurrentVoltsPerAmp = 0.11;

        /// <summary>10:1 divider on the motor supply.</summary>
        public const double BusDividerRatio = 0.1;

        /// <summary>Linear temperature sensor: 0.5 V at 0 °C, 10 mV/°C.</summary>
        public const double TemperatureOffsetVolts = 0.5;
        public const double TemperatureVoltsPerDegree = 0.01;

        public static double CurrentToVolts(double amps) => CurrentOffsetVolts + amps * CurrentVoltsPerAmp;

        public static double VoltsToCurrent(double volts) => (volts - CurrentOffsetVolts) / CurrentVoltsPerAmp;

        public static double BusToVolts(double busVoltage) => busVoltage * BusDividerRatio;

        public static double VoltsToBus(double volts) => volts / BusDividerRatio;

        public static double TemperatureToVolts(double celsius) => TemperatureOffsetVolts + celsius * TemperatureVoltsPerDegree;

        public static double VoltsToTemperature(double volts) => (volts - TemperatureOffsetVolts) / TemperatureVoltsPerDegree;

        /// <summary>Quantises a pin voltage the way a 12-bit converter does, saturating at the supply rails.</summary>
        public static double Digitise(double volts)
        {
            double code = Math.Floor(volts / ReferenceVoltage * AdcCounts);
            code = Math.Max(0.0, Math.Min(AdcCounts - 1, code));
            return (code + 0.5) * ReferenceVoltage / AdcCounts;
        }
    }
}
