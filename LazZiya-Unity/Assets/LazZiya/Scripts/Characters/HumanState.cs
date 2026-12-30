using UnityEngine;

namespace LazZiya
{
    public enum GunKind
    {
        None,
        Tommy,
        Revolver
    }

    public enum HumanPoseKind
    {
        Normal,
        Money,
        Scared
    }

    /// <summary>Everything the visible body needs to know about a person for one frame.</summary>
    public struct HumanState
    {
        /// <summary>Feet on the ground, Unity axes.</summary>
        public Vector3 Pos, Vel;
        /// <summary>Heading in radians, 0 = +Z, clockwise seen from above.</summary>
        public float Yaw;
        /// <summary>Smoothed ground speed in m/s and the step phase it drives (one step per PI).</summary>
        public float Speed, Phase;
        /// <summary>0 = gun lowered, 1 = gun at eye level. Pitch is the aim's elevation, up positive.</summary>
        public float Aim, Pitch;
        /// <summary>1 right after a shot, falls to 0.</summary>
        public float Recoil;
        /// <summary>1 right after being hit, falls to 0.</summary>
        public float Flinch;
        public bool Sit, Dead;
        /// <summary>Progress of the fall 0..1, forwards (+1) or backwards (-1), and a sideways roll in radians.</summary>
        public float Fall, FallDir, FallRoll;
        public HumanPoseKind Pose;
        /// <summary>The gun held, even while it is hidden.</summary>
        public GunKind Gun;
        public bool InCar;
        /// <summary>Where the head looks relative to the body, radians, right and up positive.</summary>
        public float LookYaw, LookPitch;
    }
}
