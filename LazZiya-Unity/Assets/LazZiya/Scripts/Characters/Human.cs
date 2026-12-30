using UnityEngine;

namespace LazZiya
{
    public enum HumanKind
    {
        Player,
        Civilian,
        Npc,      // story figures that only stand and turn to the player
        Gang,
        Cop,
        Ally
    }

    /// <summary>The look of a person; the names are the models in Resources/Characters.</summary>
    public static class HumanTypes
    {
        public const string Ziya = "Ziya", Goon = "Goon", Enemy = "Enemy", Boss = "Boss", Cop = "Cop", Man = "Man", Gent = "Gent", Woman = "Woman";
    }

    /// <summary>What the AI remembers between frames.</summary>
    public struct HumanMind
    {
        public float DecisionTimer;    // until the next change of plan
        public int Strafe;             // -1, 0, 1
        public int Burst;              // shots left in the current burst
        public float Cooldown;
        public float WanderYaw;
        public bool Wandering;
        public float SightTimer;
        public float PreferredRange;
        public float DetourTime;       // walking around an obstacle
        public int DetourSide;
    }

    /// <summary>A civilian's walk around a block.</summary>
    public sealed class RingWalk
    {
        public int Column, Row;
        public float S;
        public int Direction;
        public float Speed;
    }

    /// <summary>One person: movement, health and state. The body on screen belongs to <see cref="HumanVisual"/>.</summary>
    public sealed class Human
    {
        public const float Radius = .36f;
        const float FarDistance = 120f;

        public readonly HumanVisual Visual;
        public readonly string Type;
        public HumanKind Kind;
        public bool IsBoss;

        public Vector3 Pos, Vel;
        public float Yaw;
        public float Speed;
        public float Phase;
        public float Aim, Pitch, Recoil, Flinch;
        public float Hp = 100f;
        public bool Sit, Dead;
        public float Fall;
        public GunKind Weapon { get; private set; }
        public HumanPoseKind Pose;
        public Car Car;

        // relations and AI
        public HumanMind Mind;
        public RingWalk Ring;
        public bool Alert, Safe, Keep, SeesTarget, Ran;
        public float HoldRange;
        public float Panic, Stand;
        public float FormationAngle;
        public float RemoveAt;
        /// <summary>What the head turns to, if anything.</summary>
        public Vector3? LookTarget;

        public bool Removed { get; private set; }
        public bool Visible { get; private set; } = true;
        public bool HatOn => Visual.HatOn;

        readonly CollisionWorld world;
        float fallDir = 1f, fallRoll;
        float lookYaw, lookPitch;
        bool gunHidden;

        public Human(string type, HumanKind kind, float x, float z, float yaw, CollisionWorld world, Transform parent)
        {
            Type = type;
            Kind = kind;
            Yaw = yaw;
            this.world = world;
            Pos = new Vector3(x, CityLayout.Ground(x, z), z);
            Phase = MathX.Rand(6f);
            Mind = new HumanMind { DecisionTimer = MathX.Rand(1f), Strafe = MathX.Side(), Cooldown = MathX.Rand(.4f, 1.6f) };
            Visual = new HumanVisual(type, parent);
            Sync(0f, 0);
        }

        public Vector3 Center => new Vector3(Pos.x, Pos.y + 1.25f, Pos.z);
        public Vector3 Eye => new Vector3(Pos.x, Pos.y + 1.5f, Pos.z);

        public void Arm(GunKind gun)
        {
            Weapon = gun;
            Visual.Arm(gunHidden ? GunKind.None : gun);
        }

        public void HideGun(bool hidden)
        {
            gunHidden = hidden;
            Visual.Arm(hidden ? GunKind.None : Weapon);
        }

        public void FlipHat() => Visual.SetHat(!Visual.HatOn);

        /// <summary>Walks with the wanted velocity and slides along walls. Returns true when something was touched.</summary>
        public bool Move(float wantX, float wantZ, float dt, float acceleration = 12f)
        {
            Vel.x = MathX.Damp(Vel.x, wantX, acceleration, dt);
            Vel.z = MathX.Damp(Vel.z, wantZ, acceleration, dt);
            Pos.x += Vel.x * dt;
            Pos.z += Vel.z * dt;
            bool hit = world.PushOut(ref Pos, Radius);
            Pos.y = MathX.Damp(Pos.y, CityLayout.Ground(Pos.x, Pos.z), 18f, dt);
            return hit;
        }

        public void Turn(float yaw, float rate, float dt) => Yaw += MathX.AngleDiff(Yaw, yaw) * (1f - Mathf.Exp(-rate * dt));

        /// <summary>Turns towards where the feet are going.</summary>
        public void TurnToVelocity(float rate, float dt) => Turn(Mathf.Atan2(Vel.x, Vel.z), rate, dt);

        /// <summary>Falls over, away from the push.</summary>
        public void Die(float dx, float dz)
        {
            if (Dead) return;
            Dead = true;
            Hp = 0f;
            Fall = 0f;
            fallDir = Mathf.Cos(Mathf.Atan2(dx, dz) - Yaw) > 0f ? 1f : -1f;
            fallRoll = MathX.Rand(-.35f, .35f);
            Vel = new Vector3(dx * 1.6f, 0f, dz * 1.6f);
        }

        public void Revive()
        {
            Dead = false;
            Fall = 0f;
            Hp = 100f;
            Vel = Vector3.zero;
            HideGun(false);
        }

        /// <summary>Advances the state that belongs to the body and hands it to the visual.</summary>
        public void Sync(float dt, int lod)
        {
            float speed = MathX.Hypot(Vel.x, Vel.z);
            Speed = MathX.Damp(Speed, speed, 10f, dt > 0f ? dt : 1f);
            Phase += dt * Speed * Gait.PhaseRate(Speed, Visual.Stride); // planted feet do not slide
            if (Dead)
            {
                Fall = Mathf.Min(1f, Fall + dt * (1.4f + Fall * 4f));
                Vel *= Mathf.Exp(-dt * 5f);
                Pos += Vel * dt;
            }
            else if (Flinch > 0f && !Sit) Flinch = Mathf.Max(0f, Flinch - dt * 4f);
            Recoil = Mathf.Max(0f, Recoil - dt * 9f);
            UpdateLook(dt);

            var state = new HumanState
            {
                Pos = Pos, Vel = Vel, Yaw = Yaw, Speed = Speed, Phase = Phase, Aim = Aim, Pitch = Pitch, Recoil = Recoil, Flinch = Flinch,
                Sit = Sit, Dead = Dead, Fall = Fall, FallDir = fallDir, FallRoll = fallRoll, Pose = Pose, Gun = Weapon, InCar = Car != null,
                LookYaw = lookYaw, LookPitch = lookPitch
            };
            Visual.Tick(in state, dt, lod);
        }

        void UpdateLook(float dt)
        {
            float yaw = 0f, pitch = 0f;
            if (LookTarget.HasValue && !Dead)
            {
                Vector3 d = LookTarget.Value - new Vector3(Pos.x, Pos.y + 1.62f, Pos.z);
                float turn = MathX.AngleDiff(Yaw, Mathf.Atan2(d.x, d.z));
                if (Mathf.Abs(turn) < 1.9f)
                {
                    yaw = Mathf.Clamp(turn, -1.1f, 1.1f);
                    pitch = Mathf.Clamp(Mathf.Atan2(d.y, MathX.Hypot(d.x, d.z)), -.5f, .5f);
                }
            }
            float k = dt > 0f ? 1f - Mathf.Exp(-6f * dt) : 0f;
            lookYaw += (yaw - lookYaw) * k;
            lookPitch += (pitch - lookPitch) * k;
        }

        public void SetVisible(bool visible)
        {
            if (Visible == visible) return;
            Visible = visible;
            Visual.SetVisible(visible);
        }

        /// <summary>0 = every detail, 1 = simplified, 2 = far away.</summary>
        public static int LodFor(float distance) => distance < 18f ? 0 : distance < 45f ? 1 : 2;

        public static bool InSight(float distance) => distance <= FarDistance;

        public void Remove()
        {
            if (Removed) return;
            Removed = true;
            Visual.Dispose();
        }
    }
}
