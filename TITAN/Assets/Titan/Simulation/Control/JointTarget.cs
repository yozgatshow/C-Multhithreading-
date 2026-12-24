using Titan.Core;

namespace Titan.Simulation.Control
{
    public enum JointTargetMode : byte
    {
        Position = 0,
        Velocity = 1,
    }

    /// <summary>Set-point given by the player: go to an angle at a maximum speed, or keep turning at a speed.</summary>
    public readonly struct JointTarget
    {
        private JointTarget(JointTargetMode mode, double angle, double speed)
        {
            Mode = mode;
            Angle = angle;
            Speed = speed;
        }

        public JointTargetMode Mode { get; }

        /// <summary>Target angle, rad. Ignored in velocity mode.</summary>
        public double Angle { get; }

        /// <summary>Speed limit in position mode, signed target speed in velocity mode, rad/s.</summary>
        public double Speed { get; }

        public static JointTarget Position(double angle, double maxSpeed) =>
            new JointTarget(
                JointTargetMode.Position,
                Guard.Finite(angle, nameof(angle)),
                Guard.Positive(maxSpeed, nameof(maxSpeed)));

        public static JointTarget Velocity(double speed) =>
            new JointTarget(JointTargetMode.Velocity, 0.0, Guard.Finite(speed, nameof(speed)));
    }
}
