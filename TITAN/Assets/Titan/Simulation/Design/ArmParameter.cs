using System;

namespace Titan.Simulation.Design
{
    /// <summary>The values the player can change on the single-axis test rig.</summary>
    public enum ArmParameter
    {
        ArmLength,
        ArmMass,
        PayloadMass,
        MotorTorque,
        GearRatio,
        JointDamping,
        StartAngle,
        TargetAngle,
        TargetSpeed,
    }

    /// <summary>Range, unit and resolution of a parameter as shown on the panel.</summary>
    public readonly struct ArmParameterInfo
    {
        private static readonly ArmParameterInfo[] Infos =
        {
            new ArmParameterInfo("m", 0.2, 1.0, 0.5, 0.01),
            new ArmParameterInfo("kg", 0.2, 5.0, 1.0, 0.1),
            new ArmParameterInfo("kg", 0.0, 10.0, 2.0, 0.1),
            new ArmParameterInfo("N·m", 0.5, 60.0, 20.0, 0.5),
            new ArmParameterInfo(":1", 1.0, 100.0, 1.0, 1.0),
            new ArmParameterInfo("N·m·s/rad", 0.0, 5.0, 0.0, 0.1),
            new ArmParameterInfo("°", -90.0, 90.0, 0.0, 1.0),
            new ArmParameterInfo("°", -90.0, 90.0, 0.0, 1.0),
            new ArmParameterInfo("°/s", 5.0, 360.0, 90.0, 5.0),
        };

        private ArmParameterInfo(string unit, double minimum, double maximum, double defaultValue, double step)
        {
            Unit = unit;
            Minimum = minimum;
            Maximum = maximum;
            Default = defaultValue;
            Step = step;
        }

        public string Unit { get; }

        public double Minimum { get; }

        public double Maximum { get; }

        public double Default { get; }

        /// <summary>Smallest change the panel offers.</summary>
        public double Step { get; }

        public static ArmParameterInfo Of(ArmParameter parameter) => Infos[(int)parameter];

        /// <summary>Nearest allowed value. NaN is refused, because no value is nearest to it.</summary>
        public double Clamp(double value)
        {
            if (double.IsNaN(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Value must be a number.");
            }

            return Math.Max(Minimum, Math.Min(Maximum, value));
        }
    }
}
