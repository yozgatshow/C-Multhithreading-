namespace Titan.Simulation.Mechanics
{
    /// <summary>
    /// The mechanical side of one powered joint. Implemented by the closed-form arm and by the Unity ArticulationBody rig,
    /// so the same motor, controller and tests run against both.
    /// </summary>
    public interface IJointPlant
    {
        /// <summary>Joint angle, rad. 0 is horizontal, positive is up.</summary>
        double Angle { get; }

        /// <summary>Joint angular velocity, rad/s.</summary>
        double Velocity { get; }

        /// <summary>Moment of inertia about the joint axis including reflected rotor inertia, kg·m².</summary>
        double Inertia { get; }

        /// <summary>Torque needed to hold the present pose against gravity, N·m.</summary>
        double GravityTorque { get; }

        /// <summary>Applies a joint torque for one time step and integrates the motion.</summary>
        void Step(double jointTorque, double deltaTime);

        /// <summary>Puts the joint at rest at the given angle.</summary>
        void Reset(double angle);
    }
}
