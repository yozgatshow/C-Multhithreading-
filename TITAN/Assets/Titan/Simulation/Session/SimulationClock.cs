using System;
using Titan.Core;

namespace Titan.Simulation.Session
{
    /// <summary>
    /// Converts rendered frames into a whole number of fixed physics steps, so the result of a run does not depend on the
    /// frame rate. When the computer cannot keep up, simulated time falls behind instead of the step growing.
    /// </summary>
    public sealed class SimulationClock
    {
        public const double MinSpeed = 0.05;
        public const double MaxSpeed = 4.0;

        private readonly double _timeStep;
        private readonly int _maxStepsPerFrame;
        private double _pendingTime;
        private int _requestedSteps;
        private double _speed = 1.0;

        public SimulationClock(double timeStep, int maxStepsPerFrame)
        {
            _timeStep = Guard.Positive(timeStep, nameof(timeStep));
            _maxStepsPerFrame = maxStepsPerFrame > 0
                ? maxStepsPerFrame
                : throw new ArgumentOutOfRangeException(nameof(maxStepsPerFrame));
        }

        public bool IsPlaying { get; private set; }

        /// <summary>Simulated seconds per real second: below 1 is slow motion.</summary>
        public double Speed
        {
            get => _speed;
            set => _speed = Math.Max(MinSpeed, Math.Min(MaxSpeed, value));
        }

        /// <summary>True when the last frame had to drop time because the step limit was reached.</summary>
        public bool IsFallingBehind { get; private set; }

        public void Play() => IsPlaying = true;

        public void Pause()
        {
            IsPlaying = false;
            _pendingTime = 0.0;
        }

        /// <summary>Asks for a number of steps while paused.</summary>
        public void RequestSteps(int count)
        {
            if (!IsPlaying && count > 0)
            {
                _requestedSteps += count;
            }
        }

        public void Reset()
        {
            Pause();
            _requestedSteps = 0;
            IsFallingBehind = false;
        }

        /// <summary>Returns how many fixed steps to run for a frame that lasted <paramref name="frameTime"/> seconds.</summary>
        public int Advance(double frameTime)
        {
            IsFallingBehind = false;
            if (!IsPlaying)
            {
                int requested = Math.Min(_requestedSteps, _maxStepsPerFrame);
                _requestedSteps -= requested;
                return requested;
            }

            _pendingTime += Math.Max(0.0, frameTime) * _speed;

            // The small tolerance keeps sums such as 10 × 0.0001 from landing just under a whole step.
            int steps = (int)Math.Floor(_pendingTime / _timeStep + 1e-9);
            if (steps > _maxStepsPerFrame)
            {
                IsFallingBehind = true;
                _pendingTime = 0.0;
                return _maxStepsPerFrame;
            }

            _pendingTime -= steps * _timeStep;
            return steps;
        }
    }
}
