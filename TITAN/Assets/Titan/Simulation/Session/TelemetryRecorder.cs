using System;

namespace Titan.Simulation.Session
{
    /// <summary>
    /// Fixed-size ring buffer of samples, taken every <see cref="Decimation"/> steps.
    /// Memory is allocated once, so recording never triggers the garbage collector during a run.
    /// </summary>
    public sealed class TelemetryRecorder
    {
        private readonly TelemetrySample[] _samples;
        private int _next;
        private int _stepsUntilSample;

        public TelemetryRecorder(int capacity, int decimation = 1)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            if (decimation < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(decimation));
            }

            _samples = new TelemetrySample[capacity];
            Decimation = decimation;
        }

        public int Decimation { get; }

        public int Capacity => _samples.Length;

        public int Count { get; private set; }

        /// <summary>Total samples ever stored; lets a view detect new data without comparing contents.</summary>
        public long Version { get; private set; }

        /// <summary>Samples from oldest (0) to newest (Count − 1).</summary>
        public ref readonly TelemetrySample this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                int start = Count < _samples.Length ? 0 : _next;
                return ref _samples[(start + index) % _samples.Length];
            }
        }

        public void Record(in TelemetrySample sample)
        {
            if (_stepsUntilSample > 0)
            {
                _stepsUntilSample--;
                return;
            }

            _stepsUntilSample = Decimation - 1;
            _samples[_next] = sample;
            _next = (_next + 1) % _samples.Length;
            Count = Math.Min(Count + 1, _samples.Length);
            Version++;
        }

        public void Clear()
        {
            _next = 0;
            Count = 0;
            _stepsUntilSample = 0;
            Version++;
        }
    }
}
