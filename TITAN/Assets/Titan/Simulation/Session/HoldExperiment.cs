using System;

namespace Titan.Simulation.Session
{
    /// <summary>Outcome of holding a load at a fixed angle for a while.</summary>
    public readonly struct HoldResult
    {
        public HoldResult(
            bool held, double largestWindowError, double largestSag, double meanTorque, double meanCurrent, double meanAngle)
        {
            Held = held;
            LargestWindowError = largestWindowError;
            LargestSag = largestSag;
            MeanTorque = meanTorque;
            MeanCurrent = meanCurrent;
            MeanAngle = meanAngle;
        }

        public bool Held { get; }

        /// <summary>Largest |angle − target| during the evaluation window, rad.</summary>
        public double LargestWindowError { get; }

        /// <summary>Largest distance below the target at any time in the run, rad.</summary>
        public double LargestSag { get; }

        /// <summary>Joint torque averaged over the evaluation window, N·m. Equals the static load when the arm is at rest.</summary>
        public double MeanTorque { get; }

        public double MeanCurrent { get; }

        /// <summary>Joint angle averaged over the evaluation window, rad.</summary>
        public double MeanAngle { get; }
    }

    /// <summary>
    /// The V0.1 validation experiment: start at rest at the target angle, let the motor try to hold it, then judge the last
    /// part of the run. The same code judges the closed-form plant, the PhysX rig and the emulated microcontroller.
    /// </summary>
    public static class HoldExperiment
    {
        /// <summary>Half a degree. The controller has integral action, so a motor that can hold ends far inside this.</summary>
        public const double AngleTolerance = 0.5 * Math.PI / 180.0;

        /// <summary>
        /// Runs the experiment. The verdict uses the worst error of the whole window: an overloaded arm that swings can pass
        /// through the target for an instant, and a single final reading could mistake that for holding.
        /// </summary>
        public static HoldResult Run(JointSimulation simulation, double duration, double evaluationWindow)
        {
            int totalSteps = (int)Math.Round(duration / simulation.TimeStep);
            int windowSteps = (int)Math.Round(evaluationWindow / simulation.TimeStep);
            if (windowSteps < 1 || windowSteps > totalSteps)
            {
                throw new ArgumentOutOfRangeException(nameof(evaluationWindow));
            }

            double target = simulation.Target.Angle;
            double largestSag = 0.0;
            double largestWindowError = 0.0;
            double torqueSum = 0.0;
            double currentSum = 0.0;
            double angleSum = 0.0;
            for (int i = 0; i < totalSteps; i++)
            {
                ref readonly TelemetrySample sample = ref simulation.Step();
                largestSag = Math.Max(largestSag, target - sample.Angle);
                if (i >= totalSteps - windowSteps)
                {
                    largestWindowError = Math.Max(largestWindowError, Math.Abs(sample.Angle - target));
                    torqueSum += sample.JointTorque;
                    currentSum += sample.Current;
                    angleSum += sample.Angle;
                }
            }

            return new HoldResult(
                largestWindowError <= AngleTolerance,
                largestWindowError,
                largestSag,
                torqueSum / windowSteps,
                currentSum / windowSteps,
                angleSum / windowSteps);
        }
    }
}
