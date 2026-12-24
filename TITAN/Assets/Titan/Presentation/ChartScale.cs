using System;
using Titan.Core;

namespace Titan.Presentation
{
    /// <summary>A chart axis with round limits and round tick distances.</summary>
    public readonly struct ChartScale
    {
        private ChartScale(double minimum, double step, int intervals)
        {
            Minimum = minimum;
            Step = step;
            Intervals = intervals;
        }

        public double Minimum { get; }

        /// <summary>Distance between two ticks: 1, 2 or 5 times a power of ten.</summary>
        public double Step { get; }

        public int Intervals { get; }

        public double Maximum => Tick(Intervals);

        /// <summary>
        /// Smallest round scale that covers the values with at most <paramref name="maxIntervals"/> intervals.
        /// </summary>
        /// <param name="smallestSpan">Keeps the noise of a resting signal from filling the whole chart.</param>
        public static ChartScale Cover(double lowest, double highest, double smallestSpan, int maxIntervals)
        {
            Guard.Positive(smallestSpan, nameof(smallestSpan));
            double missing = Math.Max(0.0, smallestSpan - (highest - lowest));
            lowest -= 0.5 * missing;
            highest += 0.5 * missing;

            double step = RoundUp((highest - lowest) / maxIntervals);
            while (true)
            {
                double first = Math.Floor(lowest / step);
                double last = Math.Ceiling(highest / step);
                if (last - first <= maxIntervals)
                {
                    return new ChartScale(first * step, step, (int)(last - first));
                }

                // Rounding the limits outwards can cost one interval too many.
                step = RoundUp(step * 1.5);
            }
        }

        /// <summary>Value of a tick, counted from the bottom.</summary>
        public double Tick(int index) => Minimum + index * Step;

        /// <summary>Position on the axis: 0 at the minimum, 1 at the maximum.</summary>
        public double Position(double value) => (value - Minimum) / (Intervals * Step);

        /// <summary>Tick value with just enough decimals for the tick distance.</summary>
        public string Label(int index)
        {
            int decimals = Math.Max(0, -(int)Math.Floor(Math.Log10(Step) + 1e-9));
            return NumberText.Of(Tick(index), decimals);
        }

        private static double RoundUp(double step)
        {
            double power = Math.Pow(10.0, Math.Floor(Math.Log10(step)));
            double fraction = step / power;
            double rounded = fraction <= 1.0 + 1e-9 ? 1.0 : fraction <= 2.0 + 1e-9 ? 2.0 : fraction <= 5.0 + 1e-9 ? 5.0 : 10.0;
            return rounded * power;
        }
    }
}
