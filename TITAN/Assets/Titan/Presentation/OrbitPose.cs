using System;
using System.Numerics;
using Titan.Core;

namespace Titan.Presentation
{
    /// <summary>
    /// Where a camera looks from: a point of interest, two angles and a distance. Axes and angles follow Unity:
    /// Y is up, yaw turns about Y, a positive pitch looks down, both in degrees.
    /// </summary>
    public readonly struct OrbitPose
    {
        public OrbitPose(Vector3 pivot, float yaw, float pitch, float distance)
        {
            Pivot = pivot;
            Yaw = yaw;
            Pitch = pitch;
            Distance = distance;
        }

        public Vector3 Pivot { get; }

        public float Yaw { get; }

        public float Pitch { get; }

        public float Distance { get; }

        public Vector3 Forward =>
            new Vector3(Sin(Yaw) * Cos(Pitch), -Sin(Pitch), Cos(Yaw) * Cos(Pitch));

        public Vector3 Right => new Vector3(Cos(Yaw), 0f, -Sin(Yaw));

        public Vector3 Up => new Vector3(Sin(Yaw) * Sin(Pitch), Cos(Pitch), Cos(Yaw) * Sin(Pitch));

        public static OrbitPose Lerp(in OrbitPose from, in OrbitPose to, float amount) =>
            new OrbitPose(
                Vector3.Lerp(from.Pivot, to.Pivot, amount),
                from.Yaw + (to.Yaw - from.Yaw) * amount,
                from.Pitch + (to.Pitch - from.Pitch) * amount,
                from.Distance + (to.Distance - from.Distance) * amount);

        private static float Sin(float degrees) => (float)Math.Sin(Units.DegreesToRadians(degrees));

        private static float Cos(float degrees) => (float)Math.Cos(Units.DegreesToRadians(degrees));
    }
}
