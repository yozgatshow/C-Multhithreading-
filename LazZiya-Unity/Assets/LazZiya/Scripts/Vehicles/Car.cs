using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>
    /// A period car with simple arcade physics: speed along the nose, sideways slip that the tyres eat up,
    /// and three circles against the walls. Local x is to the right, local z ahead.
    /// </summary>
    public sealed class Car
    {
        const float WheelBase = 2.94f;
        const float WheelRadius = .375f;
        const float BodyRadius = .95f;
        static readonly float[] Circles = { 1.45f, 0f, -1.45f };

        public readonly CarKind Kind;
        public readonly CarOptions Options;
        /// <summary>The detailed model whose driver can be seen.</summary>
        public readonly bool IsDetailed;
        public readonly GameObject Root;

        public float X, Y, Z, Yaw;
        public float Vx, Vz;
        public float Hp;
        public float Slip;
        public float Steer, Spin, Pitch, Roll;
        public Driver Driver;
        public bool Lights, SirenOn;
        public bool Dead, Removed;
        public bool Keep;              // not cleaned up when far away
        public bool Parked;
        public int ParkingSlot = -1;
        public bool Pushed;
        /// <summary>Who damaged it last: a Human or a Car.</summary>
        public object HitBy;

        // controls: throttle -1..1, steering -1..1 (right positive), handbrake 0..1
        public float Throttle, Steering, Handbrake;

        public bool Visible { get; private set; } = true;

        readonly CarFleet fleet;
        readonly float topSpeed, acceleration;
        readonly Transform body;
        readonly Material sirenMaterial;
        MeshRenderer paint, lightFront, lightRear;
        bool braking;

        public Car(CarFleet fleet, CarKind kind, float x, float z, float yaw, CarOptions options)
        {
            this.fleet = fleet;
            Kind = kind;
            Options = options ?? CarOptions.Default;
            IsDetailed = kind == CarKind.Sedan;
            X = x;
            Z = z;
            Y = CityLayout.Ground(x, z);
            Yaw = yaw;
            Hp = Options.Hp;
            topSpeed = Options.TopSpeed > 0f ? Options.TopSpeed : kind == CarKind.Truck ? 17f : 22f;
            acceleration = kind == CarKind.Truck ? 6.5f : 9.5f;

            Root = new GameObject(kind.ToString());
            Root.transform.SetParent(fleet.Root, false);
            body = new GameObject("body").transform;
            body.SetParent(Root.transform, false);
            if (kind == CarKind.Police) sirenMaterial = ResourceBank.MaterialCopy("Siren");
            BuildModel();
            Sync();
        }

        static string ModelName(CarKind kind)
        {
            switch (kind)
            {
                case CarKind.Sedan: return "Sedan";
                case CarKind.Police: return "Police";
                case CarKind.Truck: return "Truck";
                default: return "SedanL";
            }
        }

        void BuildModel()
        {
            var materials = fleet.Materials;
            foreach (var part in ResourceBank.Parts("Vehicles/" + ModelName(Kind)))
            {
                var go = new GameObject(part.Name);
                go.transform.SetParent(body, false);
                go.transform.localPosition = part.Matrix.GetColumn(3);
                go.transform.localRotation = part.Matrix.rotation;
                go.transform.localScale = part.Matrix.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                bool isPaint = part.Name == "paint";
                renderer.shadowCastingMode = isPaint ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = isPaint;
                switch (part.Name)
                {
                    case "paint": renderer.sharedMaterial = materials.PaintFor(Kind, Options); paint = renderer; break;
                    case "glass": renderer.sharedMaterial = IsDetailed ? materials.Glass : materials.GlassDark; break;
                    case "lightF": renderer.sharedMaterial = materials.LightFront; lightFront = renderer; break;
                    case "lightR": renderer.sharedMaterial = materials.LightRear; lightRear = renderer; break;
                    case "siren": renderer.sharedMaterial = sirenMaterial; break;
                    default: renderer.sharedMaterial = materials.Trim; break;
                }
            }
        }

        public Vector3 Position => new Vector3(X, Y, Z);
        /// <summary>Speed along the nose, negative in reverse.</summary>
        public float ForwardSpeed => Vx * Mathf.Sin(Yaw) + Vz * Mathf.Cos(Yaw);
        public float GroundSpeed => MathX.Hypot(Vx, Vz);
        public bool DrivenByPlayer => Driver == Driver.Player;

        /// <summary>World position to car space: x to the right, y ahead.</summary>
        public Vector2 ToLocal(float x, float z)
        {
            float dx = x - X, dz = z - Z, s = Mathf.Sin(Yaw), c = Mathf.Cos(Yaw);
            return new Vector2(dx * c - dz * s, dx * s + dz * c);
        }

        public Vector3 ToWorld(float right, float up, float ahead)
        {
            float s = Mathf.Sin(Yaw), c = Mathf.Cos(Yaw);
            return new Vector3(X + right * c + ahead * s, Y + up, Z - right * s + ahead * c);
        }

        /// <summary>Where to stand beside the front door: +1 is the driver's side (left), -1 the other one.</summary>
        public Vector3 Door(int side = 1)
        {
            var p = ToWorld(-1.55f * side, 0f, .1f);
            p.y = 0f;
            return p;
        }

        public void SetControls(float throttle, float steering, float handbrake)
        {
            Throttle = throttle;
            Steering = steering;
            Handbrake = handbrake;
        }

        public void Damage(float amount, object source)
        {
            if (Dead) return;
            Hp -= amount;
            HitBy = source;
            if (Hp <= 0f) Explode();
        }

        void Explode()
        {
            Dead = true;
            Hp = 0f;
            if (paint != null) paint.sharedMaterial = fleet.Materials.Burnt;
            if (lightFront != null) lightFront.sharedMaterial = fleet.Materials.LightFront;
            fleet.Exploded(this);
        }

        public void Update(float dt)
        {
            float s = Mathf.Sin(Yaw), c = Mathf.Cos(Yaw);
            float v = Vx * s + Vz * c, side = Vx * c - Vz * s, before = v;
            float throttle = Dead ? 0f : Throttle;
            bool handbrake = Handbrake > 0f;
            if (Hp < 25f) throttle *= .75f;
            braking = throttle * v < -.3f || handbrake;

            if (throttle > 0f) v += v < 0f ? 16f * dt * throttle : acceleration * throttle * dt * (1f - Mathf.Max(0f, v) / topSpeed);
            else if (throttle < 0f) v += v > .3f ? 17f * dt * throttle : acceleration * .7f * throttle * dt * (1f - Mathf.Max(0f, -v) / 7.5f);
            float drag = .35f + Mathf.Abs(v) * .022f + (throttle != 0f ? 0f : 1.1f) + (Dead ? 5f : 0f) + (handbrake ? 7f : 0f);
            v = Mathf.MoveTowards(v, 0f, drag * dt);

            Steer = MathX.Damp(Steer, Steering * (.62f / (1f + Mathf.Abs(v) * .062f)), 9f, dt);
            float yawRate = v * Mathf.Tan(Steer) / WheelBase * (handbrake ? 1.35f : 1f);
            Yaw += yawRate * dt;
            float grip = (handbrake ? 1.7f : 7.5f) * (1f - .32f * fleet.Wetness);
            side *= Mathf.Exp(-grip * dt);
            s = Mathf.Sin(Yaw);
            c = Mathf.Cos(Yaw);
            // slide outward a touch in fast corners
            float memory = handbrake ? .22f : .06f;
            Vx = MathX.Mix(v * s + side * c, Vx, memory);
            Vz = MathX.Mix(v * c - side * s, Vz, memory);
            Slip = Mathf.Abs(side) + (handbrake && Mathf.Abs(v) > 4f ? 2f : 0f);
            X += Vx * dt;
            Z += Vz * dt;

            float impact = 0f;
            if (Mathf.Abs(v) > .05f || Mathf.Abs(side) > .05f || Pushed) impact = HitWalls(s, c);
            if (impact > 3f) fleet.Crashed(this, impact, s, c);

            Y = MathX.Damp(Y, CityLayout.Ground(X, Z), 12f, dt);
            Pitch = MathX.Damp(Pitch, Mathf.Clamp((before - v) / dt * .0045f, -.05f, .06f), 6f, dt);
            Roll = MathX.Damp(Roll, Mathf.Clamp(yawRate * v * .006f, -.07f, .07f), 6f, dt);
            Spin = Mathf.Repeat(Spin + v * dt / WheelRadius, MathX.TwoPi);
            fleet.Exhaust(this, dt, v, s, c, throttle);
        }

        /// <summary>Pushes the three body circles out of the walls; returns the hardest impact speed.</summary>
        float HitWalls(float s, float c)
        {
            Pushed = false;
            float impact = 0f;
            foreach (float f in Circles)
            {
                float px = X + s * f, pz = Z + c * f, oldX = px, oldZ = pz;
                if (!fleet.World.PushOut(ref px, ref pz, BodyRadius, out float nx, out float nz)) continue;
                X += px - oldX;
                Z += pz - oldZ;
                float into = Vx * nx + Vz * nz;
                if (into >= 0f) continue;
                Vx -= nx * into * 1.25f;
                Vz -= nz * into * 1.25f;
                impact = Mathf.Max(impact, -into);
                Yaw += (nx * c - nz * s) * f * .012f * Mathf.Min(6f, -into);
            }
            return impact;
        }

        /// <summary>Moves the model and switches its lights.</summary>
        public void Sync()
        {
            Root.transform.SetPositionAndRotation(new Vector3(X, Y, Z), MathX.YawRotation(Yaw));
            body.localRotation = Quaternion.Euler(Pitch * Mathf.Rad2Deg, 0f, Roll * Mathf.Rad2Deg);
            var materials = fleet.Materials;
            bool beams = !Dead && (Driver != null || Lights) && fleet.Night > .4f;
            if (lightFront != null) Swap(lightFront, beams ? materials.LightFrontOn : materials.LightFront);
            if (lightRear != null) Swap(lightRear, braking && Driver != null && !Dead ? materials.LightRearOn : materials.LightRear);
            if (sirenMaterial != null) sirenMaterial.SetFloat(ShaderIds.EmissionStrength, SirenOn && !Dead ? 3f + 3f * Mathf.Sin(fleet.Clock * 11f) : 0f);
        }

        static void Swap(MeshRenderer renderer, Material material)
        {
            if (renderer.sharedMaterial != material) renderer.sharedMaterial = material;
        }

        public void SetVisible(bool visible)
        {
            if (Visible == visible) return;
            Visible = visible;
            Root.SetActive(visible);
        }

        internal void Dispose()
        {
            Removed = true;
            if (sirenMaterial != null) Object.Destroy(sirenMaterial);
            Object.Destroy(Root);
        }
    }
}
