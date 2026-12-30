using UnityEngine;

namespace LazZiya
{
    /// <summary>Proportions and manners that differ between the types of people.</summary>
    public sealed class HumanShape
    {
        /// <summary>How far the arms hang away from the body, radians.</summary>
        public float Abduction = .13f;
        /// <summary>Front of the belly, metres from the axis of the body.</summary>
        public float Belly = .17f;
        /// <summary>How much the hips roll while walking.</summary>
        public float Sway = 1f;
        /// <summary>Distance of a standing foot from the middle.</summary>
        public float Stance = .105f;
        public float ArmSwing = 1f;
        /// <summary>Length of the steps; the pace makes up for it.</summary>
        public float Stride = 1f;
        /// <summary>Leans back a little when standing, like people with a belly do.</summary>
        public float Lean;
        /// <summary>Trousers or skirt around the upper leg and the knee, for the coat that hangs over them.</summary>
        public float ThighRadius = .112f, ThighSide = .084f, KneeRadius = .105f;
        /// <summary>How far down the front of a long coat is held together, in links of the coat bones; 0 = worn open.</summary>
        public int CoatButtons;
        /// <summary>How much the air holds the coat back, and how strongly it keeps its shape.</summary>
        public float CoatDrag = .055f, CoatStiffness = 1.5f;
        public float Smile;

        public static HumanShape For(string type)
        {
            switch (type)
            {
                case HumanTypes.Ziya: return new HumanShape { Abduction = .215f, Belly = .275f, Sway = 1.5f, Stance = .125f, ArmSwing = .85f, Lean = -.035f, ThighRadius = .132f, ThighSide = .116f, KneeRadius = .105f, CoatStiffness = 1f, Smile = .16f };
                case HumanTypes.Boss: return new HumanShape { Abduction = .19f, Belly = .23f, Sway = 1.3f, Stance = .12f, ArmSwing = .85f, Lean = -.02f };
                case HumanTypes.Goon: return new HumanShape { Abduction = .20f, Belly = .20f, Sway = 1.3f, Stance = .13f, ArmSwing = 1.1f, Lean = .02f, ThighRadius = .118f, ThighSide = .090f, KneeRadius = .112f, CoatButtons = 2 };
                case HumanTypes.Enemy: return new HumanShape { ThighRadius = .114f, ThighSide = .084f, KneeRadius = .110f, CoatButtons = 2 };
                case HumanTypes.Cop: return new HumanShape { Abduction = .17f, Belly = .18f, Stance = .11f };
                case HumanTypes.Woman: return new HumanShape { Abduction = .11f, Belly = .14f, Sway = 1.4f, Stance = .07f, ArmSwing = .9f, Stride = .74f, ThighRadius = .114f, ThighSide = .098f, KneeRadius = .104f, CoatButtons = 3, Smile = .1f };
                default: return new HumanShape();
            }
        }
    }

    /// <summary>
    /// Turns the state of a person into a pose: walking with planted feet, aiming with both hands on the gun,
    /// driving, hiding, falling over. Works on numbers only; <see cref="HumanVisual"/> writes the result to the model.
    /// </summary>
    public sealed class HumanPoser
    {
        // where the guns are held, in gun space: middle of the grip, up along the grip, radius
        static readonly Vector3 TommyGrip = new Vector3(0f, -.030f, -.066f), TommyGripUp = new Vector3(0f, .962f, .271f);
        static readonly Vector3 TommyFore = new Vector3(0f, -.022f, .297f), TommyForeUp = new Vector3(0f, .979f, .205f);
        static readonly Vector3 TommyButt = new Vector3(0f, -.025f, -.372f);
        static readonly Vector3 RevolverGrip = new Vector3(0f, -.006f, -.045f), RevolverGripUp = new Vector3(0f, .959f, .282f);

        // bend of the finger joints in degrees: thumb (across, tip, tip), index, middle, ring, little
        static readonly float[] Relaxed = { 18, 10, 12, 16, 20, 12, 21, 26, 15, 25, 30, 17, 28, 32, 18 };
        static readonly float[] Fist = { 40, 26, 34, 58, 74, 44, 62, 78, 46, 64, 80, 46, 64, 78, 44 };
        static readonly float[] Trigger = { 38, 20, 26, 26, 40, 22, 60, 76, 46, 64, 80, 46, 64, 78, 44 };
        static readonly float[] Loose = { 24, 18, 22, 40, 52, 30, 46, 58, 34, 50, 60, 34, 52, 60, 34 };
        static readonly float[] Flat = { 4, 4, 6, 4, 10, 6, 5, 10, 6, 7, 12, 6, 9, 12, 8 };

        readonly HumanRig rig;
        readonly HumanShape shape;
        readonly float[] curl = new float[2 * HumanRig.FingersPerHand];
        readonly Quaternion[] tommyHand = new Quaternion[2];
        readonly Quaternion revolverHand;
        readonly float seed, noise0, noise1, noise2;
        readonly float ankle, heel, ball;
        readonly Vector3[] footTarget = new Vector3[2];
        readonly float[] footYaw = new float[2], footPitch = new float[2], toeBend = new float[2];

        float time, step, turning, lastYaw;
        float move, sit, scared, money, armed, dirX, dirZ = 1f;
        bool started;

        public Vector3 GunPosition;
        public Quaternion GunRotation = Quaternion.identity;
        public bool GunVisible;
        public Vector3 BodyPosition;
        public Quaternion BodyRotation = Quaternion.identity;
        /// <summary>Where the eyes look relative to the head, radians, right and up positive.</summary>
        public float EyeYaw, EyePitch;
        /// <summary>1 = the skirt of the coat lies on the thighs.</summary>
        public float Sitting => sit;
        /// <summary>True while finger joints still move.</summary>
        public bool FingersMoved { get; private set; }

        public HumanPoser(HumanRig rig, HumanShape shape)
        {
            this.rig = rig;
            this.shape = shape;
            seed = MathX.Rand(20f);
            noise0 = MathX.Rand(-1f, 1f);
            noise1 = MathX.Rand(-1f, 1f);
            noise2 = MathX.Rand(-1f, 1f);
            Vector3 foot = rig.Rest[HumanRig.Foot], toes = rig.Rest[HumanRig.Toes];
            ankle = foot.y;
            ball = Mathf.Max(.05f, toes.z - foot.z);
            heel = ball * .42f;
            tommyHand[1] = GripRotation(1, TommyGripUp, Vector3.left, 8f);
            tommyHand[0] = GripRotation(0, TommyForeUp, Vector3.right, 38f);
            revolverHand = GripRotation(1, RevolverGripUp, Vector3.left, 4f);
        }

        /// <summary>Orientation of a hand, in gun space, that holds a grip.</summary>
        /// <param name="up">Along the grip towards the index finger.</param>
        /// <param name="palm">Where the palm looks.</param>
        /// <param name="turn">Extra turn about the grip in degrees, brings the wrist behind the gun.</param>
        Quaternion GripRotation(int hand, Vector3 up, Vector3 palm, float turn)
        {
            palm = (palm - up * Vector3.Dot(palm, up)).normalized;
            Vector3 along = hand == 0 ? Vector3.Cross(palm, up) : Vector3.Cross(up, palm);
            return Quaternion.AngleAxis(hand == 0 ? turn : -turn, up) * HandRotation(hand, along, up);
        }

        /// <summary>Turn of the hand that brings its fingers along one direction and its thumb side to another.</summary>
        Quaternion HandRotation(int hand, Vector3 along, Vector3 across) =>
            Quaternion.LookRotation(along, across) * Quaternion.Inverse(Quaternion.LookRotation(rig.HandAlong[hand], rig.HandAcross[hand]));

        /// <summary>From the wrist to the middle of something held in the fist.</summary>
        Vector3 GripOffset(int hand, float radius) => rig.HandAlong[hand] * (rig.PalmLength[hand] * .80f) + rig.HandPalm[hand] * (.017f + radius);

        static Quaternion Rot(float x, float y, float z) => Quaternion.Euler(x * Mathf.Rad2Deg, y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);

        static float Toward(float from, float to, float rate, float dt) => dt > 0f ? MathX.Damp(from, to, rate, dt) : to;

        /// <param name="gun">The gun that is actually shown.</param>
        public void Tick(in HumanState s, GunKind gun, float dt)
        {
            if (!started) dt = 0f;
            time += dt;
            bool alive = !s.Dead;
            float down = s.Dead ? MathX.SStep(0f, .75f, s.Fall) : 0f, awake = 1f - down;
            sit = Toward(sit, s.Sit && alive ? 1f : 0f, 26f, dt);
            scared = Toward(scared, s.Pose == HumanPoseKind.Scared && alive ? 1f : 0f, 7f, dt);
            money = Toward(money, s.Pose == HumanPoseKind.Money && alive ? 1f : 0f, 7f, dt);
            armed = Toward(armed, gun == GunKind.Tommy && alive && !s.Sit ? 1f : 0f, 12f, dt);
            move = MathX.SStep(.10f, 1.05f, s.Speed) * (1f - sit) * awake;
            float run = Gait.RunBlend(s.Speed) * (1f - .8f * scared), aim = gun == GunKind.None ? 0f : MathX.SStep(0f, 1f, s.Aim) * (1f - sit) * awake;

            // direction of the feet relative to the body
            float speed = MathX.Hypot(s.Vel.x, s.Vel.z);
            if (speed > .2f)
            {
                float sy = Mathf.Sin(s.Yaw), cy = Mathf.Cos(s.Yaw);
                dirX = Toward(dirX, (s.Vel.x * cy - s.Vel.z * sy) / speed, 9f, dt);
                dirZ = Toward(dirZ, (s.Vel.x * sy + s.Vel.z * cy) / speed, 9f, dt);
            }
            // small steps when turning on the spot
            float rate = dt > 0f ? Mathf.Abs(MathX.AngleDiff(lastYaw, s.Yaw)) / dt : 0f;
            lastYaw = s.Yaw;
            turning = Toward(turning, MathX.SStep(.5f, 2.2f, rate) * (1f - move) * (1f - sit) * awake, 9f, dt);
            step += dt * 9f * turning;
            started = true;

            Fall(in s);
            Feet(in s, gun, run, aim);
            Torso(in s, gun, run, aim, awake);
            Legs(in s, down);
            Head(in s, gun, aim, down);
            Arms(in s, gun, run, aim, down);
            if (s.Dead) Settle(in s, gun);
            Hands(gun, run * move, dt);
        }

        void Torso(in HumanState s, GunKind gun, float run, float aim, float awake)
        {
            float p = s.Phase, still = (1f - move) * (1f - sit) * awake, breath = Mathf.Sin(time * 1.7f + seed);
            float sway = Mathf.Sin(time * .52f + seed * 3f) * .013f * still * (1f - aim);
            Vector3 hips = rig.Rest[HumanRig.Hips];
            hips.x += sway - Mathf.Lerp(.020f, .009f, run) * shape.Sway * move * Mathf.Cos(p - 1.9f);
            hips.y += -.010f * still - Mathf.Lerp(.016f, .048f, run) * move - Mathf.Lerp(.014f, .034f, run) * move * Mathf.Cos(2f * (p - Mathf.Lerp(.30f, .94f, run)))
                      - .022f * aim * (1f - move) - .20f * scared - .004f * turning + breath * .0012f * still;
            hips.z += (.02f * run * dirZ - .05f * scared) * (1f - sit);
            if (s.Dead) hips.y -= Mathf.Sin(Mathf.Clamp01(s.Fall * 1.25f) * Mathf.PI) * .20f;

            float yaw = Mathf.Lerp(.085f, .13f, run) * move * Mathf.Cos(p) * dirZ;
            float roll = -.050f * shape.Sway * move * Mathf.Cos(p - 1.6f) + sway * 1.6f;
            float lean = shape.Lean * still + .03f + (.02f * move + .11f * run * move) * dirZ;
            Quaternion pelvis = Rot(lean * .35f - .10f * sit, yaw, roll);
            // a leg that is too short pulls the hips down instead of lifting its foot
            if (awake > .5f && sit < .5f)
                for (int side = 0; side < 2; side++)
                {
                    Vector3 joint = pelvis * rig.Offset[HumanRig.UpperLeg + side * HumanRig.Side], d = footTarget[side] - hips - joint;
                    float reach = rig.LegLength * .996f, high = Mathf.Sqrt(Mathf.Max(.04f, reach * reach - d.x * d.x - d.z * d.z));
                    if (-d.y > high) hips.y -= (-d.y - high) * Mathf.Clamp01((awake - .5f) * 2f);
                }
            rig.Joint[HumanRig.Hips] = hips;
            rig.World[HumanRig.Hips] = pelvis;

            bool tommy = gun == GunKind.Tommy;
            float turn = aim * (tommy ? .50f : -.36f), pitch = -s.Pitch * .32f * aim, hit = Mathf.Clamp01(s.Flinch);
            float bend = lean * .5f + pitch * .5f + .30f * scared + .06f * sit + .05f * aim - .16f * hit + .04f * money;
            rig.Turn(HumanRig.Spine, Rot(bend, -yaw * .85f + turn * .45f, -roll * .7f));
            rig.Turn(HumanRig.Chest, Rot(bend * .6f + breath * .010f, -yaw * .95f + turn * .55f - .24f * hit, -roll * .5f));
        }

        /// <summary>Where the ankles go and how the feet are turned.</summary>
        void Feet(in HumanState s, GunKind gun, float run, float aim)
        {
            for (int side = 0; side < 2; side++)
            {
                float sign = HumanRig.Sign(side);
                bool tommy = gun == GunKind.Tommy;
                // standing: feet apart, toes out; with a gun one foot ahead of the other
                float ahead = tommy ? -sign : sign;
                Vector3 stand = new Vector3(sign * (shape.Stance + .025f * aim + .02f * scared), ankle, -sign * .025f * (1f - aim) + ahead * .13f * aim);
                float yaw = sign * .16f + aim * (tommy ? .22f + sign * .10f : -.20f + sign * .10f);
                float lift = Mathf.Max(0f, Mathf.Sin(step + side * Mathf.PI)) * .045f * turning, pitch = -lift * 4f, toe = 0f;
                stand.y += lift;
                if (move > .001f)
                {
                    FootPose f = Gait.Foot(s.Phase + side * Mathf.PI, s.Speed, run, rig.LegLength, ankle, heel, ball, shape.Stride);
                    float width = sign * Mathf.Lerp(shape.Stance * .72f, .060f, run);
                    stand = Vector3.Lerp(stand, new Vector3(width + dirX * f.Forward * .85f, f.Lift, dirZ * f.Forward), move);
                    float facing = Mathf.Clamp(Mathf.Atan2(dirX, Mathf.Abs(dirZ) + .25f), -.6f, .6f) * (dirZ < -.2f ? -1f : 1f);
                    yaw = Mathf.Lerp(yaw, sign * .07f + facing * .55f, move);
                    pitch = Mathf.Lerp(pitch, f.Pitch * Mathf.Lerp(.35f, 1f, Mathf.Clamp01(dirZ * 1.5f)), move);
                    toe = f.ToeBend * move;
                }
                footTarget[side] = stand;
                footYaw[side] = yaw;
                footPitch[side] = pitch;
                toeBend[side] = toe;
            }
        }

        void Legs(in HumanState s, float down)
        {
            for (int side = 0; side < 2; side++)
            {
                int k = side * HumanRig.Side;
                float sign = HumanRig.Sign(side), yaw = footYaw[side];
                rig.Follow(HumanRig.UpperLeg + k);
                rig.Reach(2 + side, footTarget[side], Rot(0f, yaw, 0f) * Rot(-footPitch[side], 0f, 0f), new Vector3(Mathf.Sin(yaw) + sign * .06f, 0f, 1f));
                if (sit > .001f)
                {
                    Blend(HumanRig.UpperLeg + k, Rot(0f, sign * .13f, 0f) * Rot(-1.42f, 0f, 0f), sit);
                    Blend(HumanRig.LowerLeg + k, Rot(0f, sign * .10f, 0f) * Rot(-.27f, 0f, 0f), sit);
                    Blend(HumanRig.Foot + k, Rot(-.20f, sign * .15f, 0f), sit);
                }
                if (down > .001f)
                {
                    // one knee stays bent
                    float n = side == 0 ? noise0 : noise1, bent = side == (noise2 > 0f ? 0 : 1) ? 1f : 0f;
                    bool back = s.FallDir < 0f;
                    Blend(HumanRig.UpperLeg + k, Rot(back ? -.10f - .42f * bent : .07f - .30f * bent, sign * (.12f + .35f * bent), sign * (.10f + .10f * n + .12f * bent)), down);
                    Blend(HumanRig.LowerLeg + k, Rot(back ? .02f + .38f * bent : .10f + .30f * bent, sign * (.10f + .35f * bent), sign * (.08f + .06f * n)), down);
                    Blend(HumanRig.Foot + k, Rot(back ? .55f : 1.15f, sign * (.55f + .2f * n), 0f), down);
                }
                rig.Turn(HumanRig.Toes + k, Rot(-toeBend[side], 0f, 0f));
            }
        }

        /// <summary>Mixes a bone towards an orientation in body space.</summary>
        void Blend(int bone, Quaternion world, float w)
        {
            int p = HumanRig.Parents[bone];
            rig.Joint[bone] = rig.Joint[p] + rig.World[p] * rig.Offset[bone];
            rig.World[bone] = Quaternion.Slerp(rig.World[bone], world, w);
        }

        void Head(in HumanState s, GunKind gun, float aim, float down)
        {
            float cheek = gun == GunKind.Tommy ? aim : 0f;
            Quaternion chest = rig.World[HumanRig.Chest];
            Quaternion look = Rot(-s.LookPitch * .75f * (1f - aim) - s.Pitch * .85f * aim + .11f * cheek + .30f * scared + .20f * money - .25f * Mathf.Clamp01(s.Flinch),
                s.LookYaw * .75f * (1f - aim) + .03f * cheek, -.15f * cheek);
            Quaternion head = Quaternion.Slerp(chest, look, .90f);
            if (down > 0f)
                head = Quaternion.Slerp(head, chest * Rot(s.FallDir < 0f ? .10f : .06f, noise0 * .75f, noise1 * .16f), down);
            rig.Face(HumanRig.Neck, Quaternion.Slerp(chest, head, .5f));
            rig.Face(HumanRig.Head, head);
            rig.Follow(HumanRig.Jaw);
            Quaternion gaze = Rot(-EyePitch, EyeYaw, 0f);
            rig.Turn(HumanRig.LeftEye, gaze);
            rig.Turn(HumanRig.RightEye, gaze);
        }

        void Arms(in HumanState s, GunKind gun, float run, float aim, float down)
        {
            bool revolver = gun == GunKind.Revolver;
            float p = s.Phase, breath = Mathf.Sin(time * 1.7f + seed);
            for (int side = 0; side < 2; side++)
            {
                int k = side * HumanRig.Side;
                float sign = HumanRig.Sign(side), busy = side == 1 && revolver ? .55f : 1f;
                // each arm swings against the leg of its side
                float wave = Mathf.Cos(p - .15f) * sign, swing = wave * Mathf.Lerp(.34f, .60f, run) * shape.ArmSwing * busy * move * Mathf.Lerp(.35f, 1f, Mathf.Clamp01(Mathf.Abs(dirZ)));
                float elbow = Mathf.Lerp(.05f + .16f * move * (1f + wave), 1.38f + .25f * wave, run * move) * Mathf.Lerp(1f, .55f, 1f - busy);
                float raise = (breath * .006f + .05f * run * move + .10f * scared) * sign;
                float reach = -sign * (side == 0 ? .24f * armed * aim : (revolver ? .20f : -.02f) * aim);
                rig.Turn(HumanRig.Shoulder + k, Rot(0f, reach, raise));
                rig.Turn(HumanRig.UpperArm + k, Rot(-swing - .03f + .14f * run * move, 0f, sign * (.05f * run * move + .015f * breath * (1f - move))));
                rig.Turn(HumanRig.LowerArm + k, Rot(-elbow, -sign * .34f * run * move, 0f));
                rig.Turn(HumanRig.Hand + k, Rot(-.05f * run, 0f, 0f));
                if (down > .001f)
                {
                    float n = side == 0 ? noise1 : noise2;
                    bool back = s.FallDir < 0f;
                    Quaternion spread = Rot(back ? .05f : -.12f, 0f, sign * (n > 0f ? 1.05f + n * .9f : .45f - n * .3f));
                    Blend(HumanRig.UpperArm + k, rig.World[HumanRig.Chest] * spread, down);
                    Blend(HumanRig.LowerArm + k, rig.World[HumanRig.Chest] * spread * Rot(back ? -.18f : -.10f, 0f, sign * (.25f + .3f * n)), down);
                    Blend(HumanRig.Hand + k, rig.World[HumanRig.LowerArm + k], down);
                }
            }

            GunVisible = gun != GunKind.None && sit < .5f;
            if (gun == GunKind.Tommy) HoldTommy(in s, run, aim, down);
            else if (revolver) HoldRevolver(in s, aim);

            Vector3 rest = rig.Joint[HumanRig.Head];
            for (int side = 0; side < 2; side++)
            {
                float sign = HumanRig.Sign(side);
                if (sit > .001f)
                {
                    Vector3 along = new Vector3(-sign * .30f, .42f, .86f), up = new Vector3(-sign * .35f, .85f, -.35f);
                    Quaternion q = HandRotation(side, along.normalized, up);
                    rig.Reach(side, new Vector3(sign * .165f, 1.10f, .40f) - q * (rig.HandAlong[side] * .07f), q, new Vector3(sign * .8f, -1f, -.2f), sit);
                }
                if (scared > .001f)
                {
                    Vector3 along = new Vector3(-sign * .28f, .88f, -.30f).normalized, palm = new Vector3(-sign, -.18f, .1f);
                    Quaternion q = HandRotation(side, along, side == 0 ? Vector3.Cross(along, palm) : Vector3.Cross(palm, along));
                    rig.Reach(side, rest + rig.World[HumanRig.Head] * new Vector3(sign * .135f, .02f, .045f), q, new Vector3(sign * .8f, -.35f, .55f), scared);
                }
                if (money > .001f)
                {
                    Vector3 along = new Vector3(-sign * .45f, .12f, .88f).normalized, palm = new Vector3(-sign * .35f, .9f, 0f);
                    Quaternion q = HandRotation(side, along, side == 0 ? Vector3.Cross(along, palm) : Vector3.Cross(palm, along));
                    rig.Reach(side, new Vector3(sign * .105f, rig.Rest[HumanRig.Hips].y + .20f, shape.Belly + .09f), q, new Vector3(sign * .8f, -1f, -.4f), money);
                }
            }
        }

        void HoldTommy(in HumanState s, float run, float aim, float down)
        {
            float p = s.Phase, swing = move * Mathf.Cos(p);
            Vector3 drift = rig.Joint[HumanRig.Chest] - rig.Rest[HumanRig.Chest];
            // carried across the belly, muzzle down to the left
            Vector3 low = new Vector3(.055f + .018f * swing, rig.Rest[HumanRig.Hips].y + .075f + .06f * run * move, shape.Belly + .085f) + drift;
            Quaternion lowRotation = Rot(.36f - .20f * run * move, -.98f + .07f * swing, -.20f);

            // shouldered: the butt sits in front of the right shoulder joint
            Quaternion aimed = Rot(-s.Pitch - s.Recoil * .035f, 0f, 0f);
            Vector3 pocket = rig.Joint[HumanRig.UpperArm + HumanRig.Side] + rig.World[HumanRig.Chest] * new Vector3(-.060f, .012f, .010f) + aimed * new Vector3(0f, 0f, .070f);
            Vector3 high = pocket - aimed * (TommyButt + new Vector3(0f, 0f, s.Recoil * .030f));

            float side = Mathf.Sin(aim * Mathf.PI) * .04f;
            GunPosition = Vector3.Lerp(low, high, aim) + new Vector3(0f, 0f, side);
            GunRotation = Quaternion.Slerp(lowRotation, aimed, aim);
            if (down > 0f)
            {
                // drops beside the body
                GunPosition = Vector3.Lerp(GunPosition, new Vector3(.42f, .95f, s.FallDir * .10f), down);
                GunRotation = Quaternion.Slerp(GunRotation, Rot(-1.45f, 0f, .4f), down);
            }
            float w = armed * (1f - down);
            Quaternion right = GunRotation * tommyHand[1], left = GunRotation * tommyHand[0];
            rig.Reach(1, GunPosition + GunRotation * TommyGrip - right * GripOffset(1, .020f), right, Vector3.Lerp(new Vector3(.75f, -1f, -.6f), new Vector3(.95f, -.75f, -.2f), aim), w);
            rig.Reach(0, GunPosition + GunRotation * TommyFore - left * GripOffset(0, .018f), left, Vector3.Lerp(new Vector3(-.8f, -1f, -.2f), new Vector3(-.45f, -1f, .1f), aim), w);
        }

        void HoldRevolver(in HumanState s, float aim)
        {
            const int right = 1;
            if (aim > .001f)
            {
                Quaternion aimed = Rot(-s.Pitch - s.Recoil * .22f, 0f, 0f);
                Vector3 shoulder = rig.Joint[HumanRig.UpperArm + HumanRig.Side];
                Vector3 grip = shoulder + aimed * new Vector3(-.085f, .050f, rig.ArmLength * .955f + rig.PalmLength[right] * .62f - s.Recoil * .045f);
                Quaternion q = aimed * revolverHand;
                rig.Reach(right, grip - q * GripOffset(right, .017f), q, new Vector3(.55f, -1f, -.1f), aim);
            }
            RevolverInHand();
        }

        void RevolverInHand()
        {
            const int right = 1, hand = HumanRig.Hand + HumanRig.Side;
            GunRotation = rig.World[hand] * Quaternion.Inverse(revolverHand);
            GunPosition = rig.Joint[hand] + rig.World[hand] * GripOffset(right, .017f) - GunRotation * RevolverGrip;
        }

        void Hands(GunKind gun, float running, float dt)
        {
            float k = dt > 0f ? 1f - Mathf.Exp(-14f * dt) : 1f, change = 0f;
            for (int side = 0; side < 2; side++)
            {
                float[] pose = Relaxed;
                if (sit > .5f) pose = Fist;
                else if (scared > .5f) pose = Flat;
                else if (money > .5f) pose = Loose;
                else if (gun == GunKind.Tommy && armed > .3f) pose = side == 1 ? Trigger : Fist;
                else if (gun == GunKind.Revolver && side == 1) pose = Trigger;
                else if (running > .5f) pose = Loose;
                int first = HumanRig.Fingers + side * HumanRig.FingersPerHand;
                Vector3 along = rig.HandAlong[side], palm = rig.HandPalm[side], across = rig.HandAcross[side];
                Vector3 bend = Vector3.Cross(along, palm), oppose = Vector3.Cross(across, palm), close = Vector3.Cross(across, along);
                for (int i = 0; i < HumanRig.FingersPerHand; i++)
                {
                    int c = side * HumanRig.FingersPerHand + i;
                    float d = (pose[i] - curl[c]) * k;
                    curl[c] += d;
                    change += Mathf.Abs(d);
                    Quaternion q;
                    if (i == 0) q = Quaternion.AngleAxis(curl[c], oppose) * Quaternion.AngleAxis(18f, close);
                    else if (i < 3) q = Quaternion.AngleAxis(curl[c], (bend + oppose * .55f - along * .35f * HumanRig.Sign(side)).normalized);
                    else q = Quaternion.AngleAxis(curl[c], bend);
                    rig.Turn(first + i, q);
                }
            }
            FingersMoved = change > .02f;
        }

        void Fall(in HumanState s)
        {
            if (!s.Dead)
            {
                BodyRotation = Quaternion.identity;
                BodyPosition = Vector3.zero;
                return;
            }
            float f = s.Fall * s.Fall;
            BodyRotation = Rot(s.FallDir * f * 1.5f, 0f, -f * s.FallRoll);
            BodyPosition = new Vector3(0f, f * (s.FallDir < 0f ? .085f : shape.Belly - .055f), 0f);
        }

        /// <summary>Lets the arms and legs of somebody who has fallen come to rest on the ground.</summary>
        void Settle(in HumanState s, GunKind gun)
        {
            float w = MathX.SStep(.5f, 1f, s.Fall);
            if (w <= .001f) return;
            bool back = s.FallDir < 0f;
            Vector3 up = Quaternion.Inverse(BodyRotation) * Vector3.up;
            for (int limb = 0; limb < 4; limb++)
            {
                bool arm = limb < 2;
                int side = limb & 1, upper = (arm ? HumanRig.UpperArm : HumanRig.UpperLeg) + side * HumanRig.Side, tip = upper + 2;
                Vector3 root = rig.Joint[upper], target = rig.Joint[tip];
                float height = Vector3.Dot(target, up) + BodyPosition.y;
                target += up * ((arm ? .042f : back ? .062f : .098f) - height);

                // elbows and bent knees lie to the side, a knee of somebody on the back may stand up
                Vector3 line = (target - root).normalized, pole = rig.Joint[upper + 1] - root;
                pole -= line * Vector3.Dot(pole, line);
                float rise = Vector3.Dot(pole, up);
                if (arm || !back || rise < 0f) pole -= up * rise;
                if (pole.sqrMagnitude < .0004f) pole = arm ? new Vector3(HumanRig.Sign(side), 0f, 0f) : Vector3.forward;

                Quaternion end = rig.World[tip];
                if (arm)
                {
                    Vector3 along = end * rig.HandAlong[side];
                    along = (along - up * Vector3.Dot(along, up)).normalized;
                    Vector3 palm = back ? up : -up;
                    end = HandRotation(side, along, side == 0 ? Vector3.Cross(along, palm) : Vector3.Cross(palm, along));
                }
                rig.Reach(limb, target, end, pole, w);
                if (!arm) rig.Follow(HumanRig.Toes + side * HumanRig.Side);
            }
            if (gun == GunKind.Revolver) RevolverInHand();
        }
    }
}
