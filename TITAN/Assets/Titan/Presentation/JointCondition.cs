using Titan.Simulation.Control;
using Titan.Simulation.Session;

namespace Titan.Presentation
{
    /// <summary>What the joint is doing, in the words the player sees.</summary>
    public enum JointCondition
    {
        Ready,
        Moving,
        HoldingTarget,

        /// <summary>The motor gives all it can and the arm still falls short.</summary>
        Overloaded,

        /// <summary>The controller switched the motor off.</summary>
        Fault,
    }

    public static class JointConditions
    {
        /// <summary>Summarises a sample. The worst news wins.</summary>
        public static JointCondition Of(in TelemetrySample sample)
        {
            if (sample.Faults != JointFaults.None)
            {
                return JointCondition.Fault;
            }

            if ((sample.Status & JointStatusFlags.Stalled) != 0)
            {
                return JointCondition.Overloaded;
            }

            if (sample.Time <= 0.0)
            {
                return JointCondition.Ready;
            }

            return (sample.Status & JointStatusFlags.AtTarget) != 0 ? JointCondition.HoldingTarget : JointCondition.Moving;
        }
    }
}
