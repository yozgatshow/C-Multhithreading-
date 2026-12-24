using Titan.Simulation.Electrical;
using Titan.Simulation.Sensors;

namespace Titan.Simulation.Control
{
    /// <summary>
    /// Turns sensor signals into a power-stage command once per simulation step.
    /// Implemented by <see cref="LocalJointController"/> in C# and by the emulated STM32F429ZI.
    /// </summary>
    public interface IJointController
    {
        JointControllerStatus Status { get; }

        /// <summary>Restarts the controller as if power had been cycled. Configuration must be sent again.</summary>
        void Reset();

        void Configure(JointControllerConfig config);

        void SetTarget(in JointTarget target);

        void SetEnabled(bool enabled);

        void ClearFaults();

        /// <summary>Advances the controller by one simulation step and returns the average drive over that step.</summary>
        BridgeDrive Step(in JointSignals signals, double deltaTime);
    }
}
