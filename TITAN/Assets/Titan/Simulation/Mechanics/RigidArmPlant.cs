using System;
using Titan.Core;

namespace Titan.Simulation.Mechanics
{
    /// <summary>
    /// Integrates <see cref="SingleAxisArm"/> with semi-implicit Euler, the same scheme PhysX uses,
    /// so differences against the physics engine are model differences rather than integrator differences.
    /// </summary>
    public sealed class RigidArmPlant : IJointPlant
    {
        private readonly double _lowerLimit;
        private readonly double _upperLimit;

        public RigidArmPlant(
            SingleAxisArm arm,
            double lowerLimit = double.NegativeInfinity,
            double upperLimit = double.PositiveInfinity)
        {
            Arm = arm ?? throw new ArgumentNullException(nameof(arm));
            if (!(lowerLimit < upperLimit))
            {
                throw new ArgumentException("The lower joint limit must be below the upper limit.");
            }

            _lowerLimit = lowerLimit;
            _upperLimit = upperLimit;
        }

        public SingleAxisArm Arm { get; }

        public double Angle { get; private set; }

        public double Velocity { get; private set; }

        public double Inertia => Arm.Inertia;

        public double GravityTorque => Arm.GravityTorque(Angle);

        /// <summary>True while the joint rests on one of its end stops.</summary>
        public bool AtLimit { get; private set; }

        public void Step(double jointTorque, double deltaTime)
        {
            double acceleration = (jointTorque - Arm.GravityTorque(Angle)) / Arm.Inertia;
            Velocity += acceleration * deltaTime;
            Angle += Velocity * deltaTime;

            AtLimit = Angle < _lowerLimit || Angle > _upperLimit;
            if (AtLimit)
            {
                // Perfectly inelastic end stop.
                Angle = Math.Max(_lowerLimit, Math.Min(_upperLimit, Angle));
                Velocity = 0.0;
            }
        }

        public void Reset(double angle)
        {
            Angle = Guard.Finite(angle, nameof(angle));
            Velocity = 0.0;
            AtLimit = false;
        }

        /// <summary>Test hook for starting a motion that is already under way.</summary>
        public void Reset(double angle, double velocity)
        {
            Reset(angle);
            Velocity = Guard.Finite(velocity, nameof(velocity));
        }
    }
}
