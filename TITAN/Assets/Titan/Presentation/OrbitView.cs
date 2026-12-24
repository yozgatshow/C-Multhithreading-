using System;
using System.Numerics;

namespace Titan.Presentation
{
    /// <summary>
    /// Camera that circles a point of interest. Input moves the goal; the camera follows it smoothly and at the same rate
    /// on every frame rate. It never leaves the given box, so it cannot end up behind a wall of the laboratory.
    /// </summary>
    public sealed class OrbitView
    {
        private const float MinDistance = 0.25f;
        private const float MaxDistance = 6f;
        private const float MinPitch = -30f;
        private const float MaxPitch = 90f;

        /// <summary>Each zoom step brings the camera this much closer.</summary>
        private const float ZoomFactor = 0.88f;

        /// <summary>Time in which the camera covers 63 % of the way to its goal, s.</summary>
        private const float SmoothingTime = 0.07f;

        private readonly Vector3 _lowerCorner;
        private readonly Vector3 _upperCorner;
        private OrbitPose _goal;
        private OrbitPose _shown;

        public OrbitView(in OrbitPose start, Vector3 lowerCorner, Vector3 upperCorner)
        {
            _lowerCorner = lowerCorner;
            _upperCorner = upperCorner;
            _goal = Limit(start);
            _shown = _goal;
        }

        public float Yaw => _shown.Yaw;

        public float Pitch => _shown.Pitch;

        /// <summary>Distance the goal is viewed from; converts pointer movement into metres when panning.</summary>
        public float Distance => _goal.Distance;

        public Vector3 Position => _shown.Pivot - _shown.Forward * Math.Min(_shown.Distance, DistanceToWall(_shown));

        public void Orbit(float yaw, float pitch) =>
            _goal = Limit(new OrbitPose(_goal.Pivot, _goal.Yaw + yaw, _goal.Pitch + pitch, _goal.Distance));

        /// <summary>Moves the point of interest in the plane of the screen, m.</summary>
        public void Pan(float right, float up) =>
            _goal = Limit(new OrbitPose(
                _goal.Pivot + _goal.Right * right + _goal.Up * up, _goal.Yaw, _goal.Pitch, _goal.Distance));

        /// <summary>Positive steps move closer.</summary>
        public void Zoom(float steps) => Magnify((float)Math.Pow(ZoomFactor, -steps));

        /// <summary>Makes the point of interest appear larger by a factor, as when two fingers move apart.</summary>
        public void Magnify(float factor) =>
            _goal = Limit(new OrbitPose(_goal.Pivot, _goal.Yaw, _goal.Pitch, _goal.Distance / factor));

        /// <summary>Travels to another pose, turning the short way round.</summary>
        public void MoveTo(in OrbitPose pose)
        {
            float turn = (float)Math.IEEERemainder(pose.Yaw - _goal.Yaw, 360.0);
            _goal = Limit(new OrbitPose(pose.Pivot, _goal.Yaw + turn, pose.Pitch, pose.Distance));
        }

        /// <summary>Looks at a point from a given distance without turning.</summary>
        public void Focus(Vector3 pivot, float distance) =>
            _goal = Limit(new OrbitPose(pivot, _goal.Yaw, _goal.Pitch, distance));

        public void Update(float deltaTime)
        {
            float amount = 1f - (float)Math.Exp(-Math.Max(0f, deltaTime) / SmoothingTime);
            _shown = OrbitPose.Lerp(_shown, _goal, amount);
        }

        private OrbitPose Limit(in OrbitPose pose) =>
            new OrbitPose(
                Vector3.Clamp(pose.Pivot, _lowerCorner, _upperCorner),
                pose.Yaw,
                Math.Max(MinPitch, Math.Min(MaxPitch, pose.Pitch)),
                Math.Max(MinDistance, Math.Min(MaxDistance, pose.Distance)));

        /// <summary>How far the camera can move back from the pivot before it meets a side of the box.</summary>
        private float DistanceToWall(in OrbitPose pose)
        {
            Vector3 back = -pose.Forward;
            float x = DistanceToWall(pose.Pivot.X, back.X, _lowerCorner.X, _upperCorner.X);
            float y = DistanceToWall(pose.Pivot.Y, back.Y, _lowerCorner.Y, _upperCorner.Y);
            float z = DistanceToWall(pose.Pivot.Z, back.Z, _lowerCorner.Z, _upperCorner.Z);
            return Math.Min(x, Math.Min(y, z));
        }

        private static float DistanceToWall(float position, float direction, float lower, float upper)
        {
            if (Math.Abs(direction) < 1e-6f)
            {
                return float.PositiveInfinity;
            }

            return ((direction > 0f ? upper : lower) - position) / direction;
        }
    }
}
