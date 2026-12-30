using System;

namespace LazZiya
{
    /// <summary>
    /// The linear congruential generator the original city was laid out with. It is reproduced bit for bit,
    /// including the rounding of the double precision product, so Karaliman has the same streets and shops here.
    /// </summary>
    public sealed class SeededRandom
    {
        int state;

        public SeededRandom(int seed)
        {
            state = seed;
        }

        /// <summary>Random number in [0, 1].</summary>
        public double Next()
        {
            // the exact product is rounded once to double, then the increment is added and rounded again
            double product = (double)((long)state * 1103515245L);
            double sum = product + 12345.0;
            state = (int)((long)sum & 0x7fffffff);
            return state / (double)0x7fffffff;
        }

        public double Next(double max) => Next() * max;

        public double Next(double min, double max) => min + Next() * (max - min);

        public int NextInt(double max) => (int)Math.Floor(Next(max));

        public int NextInt(double min, double max) => (int)Math.Floor(Next(min, max));

        public T Pick<T>(T[] items) => items[Math.Min((int)Math.Floor(Next() * items.Length), items.Length - 1)];
    }
}
