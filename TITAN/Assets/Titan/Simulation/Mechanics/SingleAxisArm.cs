using System;
using Titan.Core;

namespace Titan.Simulation.Mechanics
{
    /// <summary>
    /// Closed-form model of a uniform beam that turns about a horizontal axis at one end and carries a payload
    /// whose centre sits at the other end. This is the analytic reference every physics engine result is checked against.
    /// Angle convention: 0 rad is horizontal and positive is up, so the gravity torque peaks at 0 rad.
    /// </summary>
    public sealed class SingleAxisArm
    {
        /// <param name="length">Joint axis to payload centre, m.</param>
        /// <param name="beamMass">Mass of the uniform beam, kg.</param>
        /// <param name="payloadMass">Mass at the tip, kg.</param>
        /// <param name="beamHeight">Beam height in the plane of motion, m. Zero gives the slender-rod formula.</param>
        /// <param name="payloadRadius">Radius of the cylindrical payload (axis parallel to the joint), m. Zero gives a point mass.</param>
        /// <param name="reflectedInertia">Rotor inertia seen through the gearbox (N²·J), kg·m².</param>
        public SingleAxisArm(
            double length,
            double beamMass,
            double payloadMass,
            double beamHeight = 0.0,
            double payloadRadius = 0.0,
            double reflectedInertia = 0.0,
            double gravity = Units.StandardGravity)
        {
            Length = Guard.Positive(length, nameof(length));
            BeamMass = Guard.Positive(beamMass, nameof(beamMass));
            PayloadMass = Guard.NonNegative(payloadMass, nameof(payloadMass));
            BeamHeight = Guard.NonNegative(beamHeight, nameof(beamHeight));
            PayloadRadius = Guard.NonNegative(payloadRadius, nameof(payloadRadius));
            ReflectedInertia = Guard.NonNegative(reflectedInertia, nameof(reflectedInertia));
            Gravity = Guard.NonNegative(gravity, nameof(gravity));

            BeamInertiaAboutCentre = beamMass * (length * length + beamHeight * beamHeight) / 12.0;
            PayloadInertiaAboutCentre = 0.5 * payloadMass * payloadRadius * payloadRadius;

            double halfLength = 0.5 * length;
            Inertia = BeamInertiaAboutCentre + beamMass * halfLength * halfLength
                + PayloadInertiaAboutCentre + payloadMass * length * length
                + reflectedInertia;
            HorizontalGravityTorque = (beamMass * halfLength + payloadMass * length) * gravity;
        }

        public double Length { get; }

        public double BeamMass { get; }

        public double PayloadMass { get; }

        public double BeamHeight { get; }

        public double PayloadRadius { get; }

        public double ReflectedInertia { get; }

        public double Gravity { get; }

        public double BeamInertiaAboutCentre { get; }

        public double PayloadInertiaAboutCentre { get; }

        /// <summary>Total moment of inertia about the joint axis, kg·m² (parallel-axis theorem).</summary>
        public double Inertia { get; }

        /// <summary>τ = Σ m·g·d with the arm horizontal, N·m. The reference design gives 12.2625 N·m.</summary>
        public double HorizontalGravityTorque { get; }

        /// <summary>Distance from the joint axis to the combined centre of mass, m.</summary>
        public double CentreOfMassDistance =>
            (BeamMass * 0.5 * Length + PayloadMass * Length) / (BeamMass + PayloadMass);

        /// <summary>Torque an actuator must supply to hold the arm still at the given angle, N·m.</summary>
        public double GravityTorque(double angle) => HorizontalGravityTorque * Math.Cos(angle);

        /// <summary>Gravitational potential energy relative to the horizontal pose, J.</summary>
        public double PotentialEnergy(double angle) => HorizontalGravityTorque * Math.Sin(angle);

        public double KineticEnergy(double angularVelocity) => 0.5 * Inertia * angularVelocity * angularVelocity;

        /// <summary>
        /// Angle below horizontal at which a constant upward torque balances gravity.
        /// Returns 0 when the torque is enough to hold the arm horizontal.
        /// </summary>
        public double SaggedEquilibriumAngle(double constantTorque)
        {
            if (constantTorque >= HorizontalGravityTorque)
            {
                return 0.0;
            }

            return -Math.Acos(Math.Max(-1.0, constantTorque / HorizontalGravityTorque));
        }

        /// <summary>Period of small oscillations about the hanging pose, s.</summary>
        public double SmallOscillationPeriod => 2.0 * Math.PI * Math.Sqrt(Inertia / HorizontalGravityTorque);
    }
}
