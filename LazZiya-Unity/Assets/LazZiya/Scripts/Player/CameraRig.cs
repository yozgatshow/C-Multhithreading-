using UnityEngine;

namespace LazZiya
{
    /// <summary>The camera behind Ziya's shoulder or car, and the close-up of his face.</summary>
    public sealed class CameraRig
    {
        const float FaceHeight = 1.635f;
        const float MinPitch = -.85f, MaxPitch = .62f;

        readonly Game game;
        readonly Camera camera;
        readonly Transform view;

        /// <summary>View direction in radians; pitch is positive when looking up.</summary>
        public float Yaw = MathX.Pi;
        public float Pitch = -.06f;
        /// <summary>Seconds without the player moving the camera.</summary>
        public float IdleTime = 9f;
        /// <summary>Remaining time of a requested close-up.</summary>
        public float CloseUpTime;
        public float Shake;

        float distance = 4.4f, shoulder = .46f, height = .15f;

        public bool IsCloseUp { get; private set; }
        public Vector3 Position { get; private set; }
        public Vector3 Forward { get; private set; } = Vector3.back;
        /// <summary>Heading of the picture that is on screen, which lags behind <see cref="Yaw"/> by a frame.</summary>
        public float ViewYaw => Mathf.Atan2(Forward.x, Forward.z);

        public CameraRig(Game game, Camera camera)
        {
            this.game = game;
            this.camera = camera;
            view = camera.transform;
            view.SetParent(null, false);
        }

        /* ---------- control ---------- */

        public void Turn(float yaw, float pitch)
        {
            Yaw += yaw;
            Pitch = Mathf.Clamp(Pitch + pitch, MinPitch, MaxPitch);
            IdleTime = 0f;
        }

        public void Kick(float pitch) => Pitch = Mathf.Min(MaxPitch, Pitch + pitch);

        public void AddShake(float amount) => Shake = Mathf.Max(Shake, amount);

        public void FaceSouth()
        {
            Yaw = MathX.Pi;
            Pitch = -.05f;
        }

        /// <summary>A gentle pull that keeps a target in the picture on a touch screen.</summary>
        public void PullTowards(Vector3 target, float share) =>
            Yaw += MathX.AngleDiff(Yaw, Mathf.Atan2(target.x - Position.x, target.z - Position.z)) * share;

        /// <summary>Swings in behind the car when the player leaves the camera alone.</summary>
        public void FollowCar(Car car, float dt)
        {
            float speed = car.ForwardSpeed;
            if (IdleTime <= 1.1f || Mathf.Abs(speed) <= 1.5f) return;
            Yaw += MathX.AngleDiff(Yaw, car.Yaw + (speed < -2f ? MathX.Pi : 0f)) * (1f - Mathf.Exp(-2.6f * dt));
            Pitch = MathX.Damp(Pitch, -.12f, 1.5f, dt);
        }

        /// <summary>Is a spot on the street on screen and not behind a house?</summary>
        public bool InView(float x, float z)
        {
            float dx = x - Position.x, dz = z - Position.z, d = MathX.Hypot(dx, dz);
            return (dx * Forward.x + dz * Forward.z) / d > .45f && d < 95f && game.City.Collision.LineOfSight(Position, new Vector3(x, 1.5f, z));
        }

        /* ---------- every frame ---------- */

        public void Update(float dt)
        {
            var human = game.Player.Human;
            bool bored = IdleTime > 11f && human.Speed < .1f && !game.Missions.Tense && game.Police.Heat < 1f && game.Mode == GameMode.Play;
            IsCloseUp = human.Car == null && !human.Dead && (CloseUpTime > 0f || bored);
            if (IsCloseUp) CloseUp(human, dt);
            else Follow(human, dt);
            game.Audio.Listen(Position, Yaw);
        }

        /// <summary>Walks round to the front of Ziya's face.</summary>
        void CloseUp(Human human, float dt)
        {
            CloseUpTime = Mathf.Max(0f, CloseUpTime - dt);
            var face = new Vector3(human.Pos.x, human.Pos.y + FaceHeight, human.Pos.z);
            float angle = human.Yaw - .42f * Mathf.Sin(game.Clock * .45f), wanted = camera.aspect < 1f ? 1.55f : .98f;
            var side = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            float r = Mathf.Max(.5f, Mathf.Min(wanted, game.City.Collision.RayCast(face, side, wanted + .2f) - .15f));
            camera.fieldOfView = MathX.Damp(camera.fieldOfView, 34f, 9f, dt);
            Place(face + side * r + Vector3.up * .03f, face + Vector3.down * .02f);
            game.Fx.Headlight.Face(Position, face, game.Atmosphere.Night);
            human.SetVisible(true);
            human.LookTarget = Position;
        }

        void Follow(Human human, float dt)
        {
            var car = human.Car;
            bool aim = game.Input.Aim, portrait = camera.aspect < 1f;
            float fov = car != null ? 62f + Mathf.Min(14f, Mathf.Abs(car.ForwardSpeed) * .55f) : aim ? 44f : 58f;
            camera.fieldOfView = MathX.Damp(camera.fieldOfView, portrait ? Mathf.Min(82f, fov * 1.24f) : fov, 8f, dt);

            float back = car != null ? (portrait ? 8.4f : 6.6f) : aim ? (portrait ? 3.1f : 2.25f) : portrait ? 4.3f : 3.7f;
            float aside = car != null ? 0f : aim ? (portrait ? .42f : .66f) : portrait ? .276f : .46f;
            shoulder = MathX.Damp(shoulder, aside, 9f, dt);
            Vector3 at = car != null ? car.Position : human.Pos;
            height = MathX.Damp(height, at.y, 14f, dt);

            var walls = game.City.Collision;
            float level = Mathf.Cos(Pitch);
            var look = new Vector3(Mathf.Sin(Yaw) * level, Mathf.Sin(Pitch), Mathf.Cos(Yaw) * level);
            var right = new Vector3(Mathf.Cos(Yaw), 0f, -Mathf.Sin(Yaw));
            var pivot = new Vector3(at.x, height + (car != null ? 1.75f : 1.58f), at.z);
            float step = Mathf.Min(shoulder, Mathf.Max(0f, walls.RayCast(pivot, right, shoulder + .25f) - .25f));
            pivot += right * step;

            // pull in at once when something is in the way, ease out again
            Vector3 boom = -look * back + Vector3.up * (car != null ? .55f : 0f);
            float length = boom.magnitude;
            boom /= length;
            float free = Mathf.Clamp(walls.RayCast(pivot, boom, length + .3f) - .3f, .35f, length);
            distance = free < distance ? free : MathX.Damp(distance, free, 5f, dt);
            Vector3 eye = pivot + boom * distance;
            eye.y = Mathf.Max(eye.y, CityLayout.Ground(eye.x, eye.z) + .28f);

            Shake = Mathf.Max(0f, Shake - dt * 1.8f);
            float q = Shake * .09f;
            eye.x += MathX.Rand(-q, q);
            eye.y += MathX.Rand(-q, q);
            Place(eye, pivot + look * 30f);
            human.SetVisible(car != null ? car.IsDetailed : distance > .75f);
            human.LookTarget = pivot + look * 30f;
        }

        void Place(Vector3 eye, Vector3 target)
        {
            view.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
            Position = eye;
            Forward = (target - eye).normalized;
        }
    }
}
