using System;

namespace Titan.Simulation.Control
{
    /// <summary>Bit values match JC_STATUS_* in Firmware/src/joint_controller.h.</summary>
    [Flags]
    public enum JointStatusFlags : byte
    {
        None = 0,
        Configured = 1 << 0,
        Enabled = 1 << 1,

        /// <summary>The controller asks for more torque than the current limit allows.</summary>
        TorqueLimited = 1 << 2,

        /// <summary>The joint has been well behind its set-point for a while: the motor cannot carry the load.</summary>
        Stalled = 1 << 3,

        /// <summary>The motion profile has arrived at the target and the joint is there too.</summary>
        AtTarget = 1 << 4,
    }

    /// <summary>Bit values match JC_FAULT_* in Firmware/src/joint_controller.h.</summary>
    [Flags]
    public enum JointFaults : byte
    {
        None = 0,
        Encoder = 1 << 0,
        OverTemperature = 1 << 1,
        OverCurrent = 1 << 2,
        UnderVoltage = 1 << 3,
        HostTimeout = 1 << 4,
    }

    /// <summary>What the controller believes and wants, as opposed to what the simulation knows to be true.</summary>
    public struct JointControllerStatus
    {
        public JointStatusFlags Flags;
        public JointFaults Faults;

        /// <summary>Angle estimated from the encoder, rad.</summary>
        public double EstimatedAngle;

        /// <summary>Speed estimated by the tracking observer, rad/s.</summary>
        public double EstimatedVelocity;

        /// <summary>Current demanded by the control law, A.</summary>
        public double CurrentReference;

        /// <summary>Current read back through the shunt amplifier, A.</summary>
        public double MeasuredCurrent;

        public bool Has(JointStatusFlags flag) => (Flags & flag) != 0;
    }
}
