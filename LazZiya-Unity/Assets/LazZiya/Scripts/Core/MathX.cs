using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// Small maths helpers shared by the whole game.
    /// Angles are radians. Yaw 0 looks north (+Z), positive yaw turns clockwise seen from above.
    /// </summary>
    public static class MathX
    {
        public const float Pi = Mathf.PI;
        public const float TwoPi = 2f * Mathf.PI;
        public const float HalfPi = .5f * Mathf.PI;

        static uint state = 0x9E3779B9u;

        /// <summary>Restarts the gameplay random stream (the city uses its own fixed one).</summary>
        public static void Seed(int seed)
        {
            state = (uint)seed * 2654435761u ^ 0x9E3779B9u;
            if (state == 0) state = 1;
        }

        /// <summary>Random number in [0, 1).</summary>
        public static float Rand()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) * (1f / 16777216f);
        }

        public static float Rand(float max) => Rand() * max;

        public static float Rand(float min, float max) => min + Rand() * (max - min);

        public static bool Chance(float probability) => Rand() < probability;

        /// <summary>-1 or +1.</summary>
        public static int Side() => Rand() < .5f ? -1 : 1;

        public static T Pick<T>(T[] items) => items[Mathf.Min((int)(Rand() * items.Length), items.Length - 1)];

        public static T Pick<T>(List<T> items) => items[Mathf.Min((int)(Rand() * items.Count), items.Count - 1)];

        /// <summary>Smoothstep between two edges.</summary>
        public static float SStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Linear interpolation without clamping.</summary>
        public static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Frame-rate independent exponential approach.</summary>
        public static float Damp(float from, float to, float rate, float dt) => from + (to - from) * (1f - Mathf.Exp(-rate * dt));

        /// <summary>Shortest signed turn from one angle to another, in [-PI, PI].</summary>
        public static float AngleDiff(float from, float to)
        {
            float d = (to - from) % TwoPi;
            if (d > Pi) d -= TwoPi;
            if (d < -Pi) d += TwoPi;
            return d;
        }

        /// <summary>Rounds .5 upwards, like the original's Math.round.</summary>
        public static int Round(float x) => Mathf.FloorToInt(x + .5f);

        public static float Hypot(float x, float z) => Mathf.Sqrt(x * x + z * z);

        public static float DistXZ(Vector3 a, Vector3 b) => Hypot(a.x - b.x, a.z - b.z);

        public static float DistXZ(Vector3 a, float x, float z) => Hypot(a.x - x, a.z - z);

        /// <summary>Heading of a direction on the ground plane.</summary>
        public static float YawOf(float x, float z) => Mathf.Atan2(x, z);

        public static Quaternion YawRotation(float yaw) => Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
    }
}
