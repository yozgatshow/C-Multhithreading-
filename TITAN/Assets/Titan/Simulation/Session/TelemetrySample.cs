using Titan.Simulation.Control;

namespace Titan.Simulation.Session
{
    /// <summary>
    /// One row of simulation data. The three groups are kept apart on purpose: the interface must be able to tell the
    /// player whether a number was computed by the physics, derived from a formula or merely estimated by the controller.
    /// </summary>
    public struct TelemetrySample
    {
        /// <summary>Simulated time at the end of the step, s.</summary>
        public double Time;

        // Simulation state (computed by the plant and the motor model).
        public double Angle;
        public double Velocity;
        public double JointTorque;
        public double DriveTorque;
        public double Current;
        public double Voltage;
        public double Duty;
        public double ElectricalPower;
        public double WindingTemperature;
        public bool BridgeEnabled;

        // Analytic reference (closed-form formula, independent of the physics engine).
        public double GravityTorque;

        // Set-point.
        public double TargetAngle;

        // Controller view (estimated from quantised sensors).
        public double EstimatedAngle;
        public double EstimatedVelocity;
        public double MeasuredCurrent;
        public JointStatusFlags Status;
        public JointFaults Faults;

        /// <summary>Mechanical power delivered by the motor to the joint, W.</summary>
        public double MechanicalPower => DriveTorque * Velocity;
    }
}
