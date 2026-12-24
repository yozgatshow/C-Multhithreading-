using System;
using Titan.Core;
using Titan.Simulation.Electrical;

namespace Titan.Simulation.Control
{
    /// <summary>
    /// Everything the joint controller must know about the hardware it drives. All values are referred to the joint side
    /// of the gearbox. The same eight numbers are sent to the STM32 firmware over the serial link.
    /// </summary>
    public sealed class JointControllerConfig
    {
        /// <summary>
        /// Default closed-loop bandwidth, rad/s. With the fixed speed observer of the controller this leaves a phase margin of
        /// about 42°; 40 rad/s would leave 15° and make the motor buzz. See PHYSICS_MODEL.md, section 7.
        /// </summary>
        public const double DefaultBandwidth = 20.0;

        public JointControllerConfig(
            double inertia,
            double torquePerAmp,
            double backEmfPerSpeed,
            double windingResistance,
            double maxCurrent,
            double maxAcceleration,
            double bandwidth,
            double maxTemperature)
        {
            Inertia = Guard.Positive(inertia, nameof(inertia));
            TorquePerAmp = Guard.Positive(torquePerAmp, nameof(torquePerAmp));
            BackEmfPerSpeed = Guard.Positive(backEmfPerSpeed, nameof(backEmfPerSpeed));
            WindingResistance = Guard.Positive(windingResistance, nameof(windingResistance));
            MaxCurrent = Guard.Positive(maxCurrent, nameof(maxCurrent));
            MaxAcceleration = Guard.Positive(maxAcceleration, nameof(maxAcceleration));
            Bandwidth = Guard.Positive(bandwidth, nameof(bandwidth));
            MaxTemperature = Guard.Finite(maxTemperature, nameof(maxTemperature));
        }

        /// <summary>Inertia used to turn an acceleration demand into torque, kg·m².</summary>
        public double Inertia { get; }

        /// <summary>Joint torque per ampere, N·m/A.</summary>
        public double TorquePerAmp { get; }

        /// <summary>Back-EMF per joint speed, V·s/rad.</summary>
        public double BackEmfPerSpeed { get; }

        public double WindingResistance { get; }

        public double MaxCurrent { get; }

        /// <summary>Acceleration limit of the motion profile, rad/s².</summary>
        public double MaxAcceleration { get; }

        /// <summary>Closed-loop design bandwidth, rad/s.</summary>
        public double Bandwidth { get; }

        /// <summary>Winding temperature at which the controller switches the bridge off, °C.</summary>
        public double MaxTemperature { get; }

        /// <summary>
        /// Derives a configuration from the drive and the load it was sized for. The profile acceleration uses 70 % of the
        /// torque left after holding gravity, so a healthy design never saturates while moving.
        /// </summary>
        public static JointControllerConfig ForDrive(GearedMotor drive, double inertia, double peakGravityTorque)
        {
            const double ReserveFraction = 0.7;
            const double MinAcceleration = 2.0;
            const double MaxAccelerationLimit = 60.0;

            double reserveTorque = drive.PeakJointTorque - peakGravityTorque;
            double acceleration = Math.Max(MinAcceleration, Math.Min(MaxAccelerationLimit, ReserveFraction * reserveTorque / inertia));
            double ratio = drive.Gear.Ratio;
            return new JointControllerConfig(
                inertia,
                ratio * drive.Gear.Efficiency * drive.Motor.TorqueConstant,
                ratio * drive.Motor.TorqueConstant,
                drive.Motor.WindingResistance,
                drive.Motor.MaxCurrent,
                acceleration,
                DefaultBandwidth,
                drive.Motor.MaxWindingTemperature);
        }
    }
}
