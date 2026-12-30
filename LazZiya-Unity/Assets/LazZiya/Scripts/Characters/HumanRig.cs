using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// The skeleton as plain numbers. All poses are built in the space of the body (feet at zero, facing +Z, right = +X)
    /// on top of a relaxed reference pose with hanging arms, so a pose never depends on how a model was bound.
    /// World[i] is the turn of bone i away from the reference pose, Joint[i] its position.
    /// </summary>
    public sealed class HumanRig
    {
        public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, Jaw = 5, LeftEye = 6, RightEye = 7;

        // limbs of the left side, add Side for the right one
        public const int Shoulder = 8, UpperArm = 9, LowerArm = 10, Hand = 11, UpperLeg = 12, LowerLeg = 13, Foot = 14, Toes = 15;
        public const int Side = 8;

        // thumb, index, middle, ring, little with three joints each, left hand first
        public const int Fingers = 24, FingersPerHand = 15;

        // front left, left, back left, back right, right, front right with three links each
        public const int Coat = 54, CoatChains = 6, CoatLinks = 3;
        public const int Count = 72;

        public static readonly string[] Names = BuildNames();
        public static readonly int[] Parents = BuildParents();

        public readonly bool[] Has;
        public readonly Vector3[] Joint = new Vector3[Count];
        public readonly Quaternion[] World = new Quaternion[Count];

        /// <summary>From the parent joint, in the reference pose.</summary>
        public readonly Vector3[] Offset = new Vector3[Count];

        /// <summary>Joints of the reference pose with the hips where the model has them.</summary>
        public readonly Vector3[] Rest = new Vector3[Count];

        readonly Quaternion[] mount = new Quaternion[Count], post = new Quaternion[Count];
        readonly Limb[] limbs = new Limb[4];

        // how a hand lies in the reference pose: along the fingers, across the knuckles to the thumb side, out of the palm
        public readonly Vector3[] HandAlong = new Vector3[2], HandAcross = new Vector3[2], HandPalm = new Vector3[2];
        public readonly float[] PalmLength = new float[2];

        struct Limb
        {
            public float Upper, Lower;
            public Vector3 LowerAxis;
            public Quaternion UpperFrame, LowerFrame;
        }

        public float LegLength => limbs[2].Upper + limbs[2].Lower;
        public float ArmLength => limbs[0].Upper + limbs[0].Lower;

        /// <param name="position">Joints of the bind pose in body space.</param>
        /// <param name="rotation">Bone rotations of the bind pose in body space.</param>
        /// <param name="parentRotation">Rotation of the object each bone hangs on, in body space.</param>
        /// <param name="abduction">How far the arms hang away from the body, radians.</param>
        public HumanRig(Vector3[] position, Quaternion[] rotation, Quaternion[] parentRotation, bool[] has, float abduction)
        {
            Has = has;
            var reference = new Quaternion[Count];
            for (int i = 0; i < Count; i++) reference[i] = Quaternion.identity;
            for (int side = 0; side < 2; side++) HangArm(side, position, reference, abduction);

            for (int i = 0; i < Count; i++)
            {
                int p = Parents[i];
                if (!has[i])
                {
                    // a missing bone moves with its parent
                    position[i] = p < 0 ? Vector3.zero : position[p];
                    rotation[i] = parentRotation[i] = Quaternion.identity;
                }
                Quaternion hang = p < 0 ? Quaternion.identity : reference[p];
                Offset[i] = p < 0 ? position[i] : hang * (position[i] - position[p]);
                Rest[i] = p < 0 ? position[i] : Rest[p] + Offset[i];
                mount[i] = hang * parentRotation[i];
                post[i] = reference[i] * rotation[i];
            }
            for (int side = 0; side < 2; side++)
            {
                int k = side * Side;
                limbs[side] = MakeLimb(UpperArm + k, new Vector3(Sign(side) * .25f, 0f, -1f));
                limbs[side + 2] = MakeLimb(UpperLeg + k, Vector3.forward);
                int f = Fingers + side * FingersPerHand;
                Vector3 along = Rest[f + 6] - Rest[Hand + k], across = Rest[f + 3] - Rest[f + 12];
                PalmLength[side] = Mathf.Max(.05f, along.magnitude);
                along = along.normalized;
                across = (across - along * Vector3.Dot(along, across)).normalized;
                HandAlong[side] = along;
                HandAcross[side] = across;
                HandPalm[side] = side == 0 ? Vector3.Cross(across, along) : Vector3.Cross(along, across);
            }
            Reset();
        }

        /// <summary>-1 for the left side, +1 for the right side.</summary>
        public static float Sign(int side) => side == 0 ? -1f : 1f;

        static void HangArm(int side, Vector3[] position, Quaternion[] reference, float abduction)
        {
            int k = side * Side, f = Fingers + side * FingersPerHand;
            float s = Sign(side);
            Vector3 upper = position[LowerArm + k] - position[UpperArm + k], lower = position[Hand + k] - position[LowerArm + k];
            Quaternion a = Quaternion.FromToRotation(upper, new Vector3(s * abduction, -1f, -.03f));
            Quaternion b = Quaternion.FromToRotation(a * lower, new Vector3(s * abduction * .4f, -1f, .22f)) * a;
            Vector3 along = position[f + 6] - position[Hand + k], across = position[f + 3] - position[f + 12];
            Quaternion c = Quaternion.FromToRotation(b * along, new Vector3(-s * .03f, -1f, .16f)) * b;

            // the thumb side looks forward and a little inwards; the forearm takes half of that turn
            Vector3 axis = (c * along).normalized;
            float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(c * across, axis), Vector3.ProjectOnPlane(new Vector3(-s * .45f, 0f, 1f), axis), axis);
            c = Quaternion.AngleAxis(turn, axis) * c;
            b = Quaternion.AngleAxis(turn * .5f, (b * lower).normalized) * b;
            reference[UpperArm + k] = a;
            reference[LowerArm + k] = b;
            reference[Hand + k] = c;
            for (int i = 0; i < FingersPerHand; i++) reference[f + i] = c;
        }

        Limb MakeLimb(int upper, Vector3 pole)
        {
            Vector3 a = Offset[upper + 1], b = Offset[upper + 2], reach = (a + b).normalized;
            pole = (pole - reach * Vector3.Dot(pole, reach)).normalized;
            Vector3 hinge = Vector3.Cross(pole, reach);
            return new Limb
            {
                Upper = a.magnitude,
                Lower = b.magnitude,
                LowerAxis = b.normalized,
                UpperFrame = Quaternion.Inverse(Quaternion.LookRotation(a, hinge)),
                LowerFrame = Quaternion.Inverse(Quaternion.LookRotation(b, hinge))
            };
        }

        /// <summary>Back to the reference pose.</summary>
        public void Reset()
        {
            for (int i = 0; i < Count; i++)
            {
                World[i] = Quaternion.identity;
                Joint[i] = Rest[i];
            }
        }

        /// <summary>Turns a bone relative to its parent.</summary>
        public void Turn(int bone, Quaternion local)
        {
            int p = Parents[bone];
            Joint[bone] = Joint[p] + World[p] * Offset[bone];
            World[bone] = World[p] * local;
        }

        /// <summary>Gives a bone an orientation of its own; the parent only carries its position.</summary>
        public void Face(int bone, Quaternion world)
        {
            int p = Parents[bone];
            Joint[bone] = Joint[p] + World[p] * Offset[bone];
            World[bone] = world;
        }

        public void Follow(int bone) => Turn(bone, Quaternion.identity);

        /// <summary>
        /// Two-bone reach of an arm (0, 1) or a leg (2, 3).
        /// </summary>
        /// <param name="target">Wrist or ankle.</param>
        /// <param name="end">Orientation of the hand or foot.</param>
        /// <param name="pole">Where the elbow or knee points.</param>
        /// <param name="weight">0 keeps the pose the limb already has.</param>
        public void Reach(int limb, Vector3 target, Quaternion end, Vector3 pole, float weight = 1f)
        {
            if (weight <= .001f) return;
            int upper = (limb < 2 ? UpperArm : UpperLeg) + (limb & 1) * Side, lower = upper + 1, tip = upper + 2;
            ref Limb l = ref limbs[limb];
            Vector3 root = Joint[upper], to = target - root;
            float distance = Mathf.Max(to.magnitude, .001f);
            Vector3 dir = to / distance;
            distance = Mathf.Clamp(distance, Mathf.Abs(l.Upper - l.Lower) + .02f, (l.Upper + l.Lower) * .9985f);
            pole = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float cos = Mathf.Clamp((l.Upper * l.Upper + distance * distance - l.Lower * l.Lower) / (2f * l.Upper * distance), -1f, 1f);
            Vector3 a = dir * (l.Upper * cos) + pole * (l.Upper * Mathf.Sqrt(1f - cos * cos)), b = dir * distance - a;
            Vector3 hinge = Vector3.Cross(pole, dir);
            Quaternion qa = Quaternion.LookRotation(a, hinge) * l.UpperFrame, qb = Quaternion.LookRotation(b, hinge) * l.LowerFrame;
            if (limb < 2) qb *= Quaternion.AngleAxis(Twist(Quaternion.Inverse(qb) * end, l.LowerAxis) * .5f, l.LowerAxis);

            World[upper] = Mix(World[upper], qa, weight);
            Joint[lower] = root + World[upper] * Offset[lower];
            World[lower] = Mix(World[lower], qb, weight);
            Joint[tip] = Joint[lower] + World[lower] * Offset[tip];
            World[tip] = Mix(World[tip], end, weight);
        }

        static Quaternion Mix(Quaternion a, Quaternion b, float w) => w >= .999f ? b : Quaternion.Slerp(a, b, w);

        /// <summary>The part of a rotation that turns about an axis, degrees.</summary>
        static float Twist(Quaternion q, Vector3 axis)
        {
            float d = q.x * axis.x + q.y * axis.y + q.z * axis.z;
            return 2f * Mathf.Atan2(q.w < 0f ? -d : d, Mathf.Abs(q.w)) * Mathf.Rad2Deg;
        }

        /// <summary>Rotation of the bone itself in body space.</summary>
        public Quaternion BoneRotation(int bone) => World[bone] * post[bone];

        /// <summary>What to write into the transform of a bone.</summary>
        public Quaternion LocalRotation(int bone)
        {
            int p = Parents[bone];
            Quaternion parent = p < 0 ? mount[bone] : World[p] * mount[bone];
            return Quaternion.Inverse(parent) * (World[bone] * post[bone]);
        }

        static string[] BuildNames()
        {
            var names = new string[Count];
            string[] core = { "Hips", "Spine", "Chest", "Neck", "Head", "Jaw", "LeftEye", "RightEye" };
            string[] limb = { "Shoulder", "UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot", "Toes" };
            string[] finger = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] chain = { "FL", "L", "BL", "BR", "R", "FR" };
            core.CopyTo(names, 0);
            for (int side = 0; side < 2; side++)
            {
                string s = side == 0 ? "Left" : "Right";
                for (int i = 0; i < limb.Length; i++) names[Shoulder + side * Side + i] = s + limb[i];
                for (int i = 0; i < FingersPerHand; i++) names[Fingers + side * FingersPerHand + i] = s + finger[i / 3] + (i % 3 + 1);
            }
            for (int i = 0; i < CoatChains * CoatLinks; i++) names[Coat + i] = "Coat" + chain[i / CoatLinks] + (i % CoatLinks + 1);
            return names;
        }

        static int[] BuildParents()
        {
            var parents = new int[Count];
            parents[Hips] = -1;
            parents[Spine] = Hips;
            parents[Chest] = Spine;
            parents[Neck] = Chest;
            parents[Head] = Neck;
            parents[Jaw] = parents[LeftEye] = parents[RightEye] = Head;
            for (int side = 0; side < 2; side++)
            {
                int k = side * Side, f = Fingers + side * FingersPerHand;
                for (int i = Shoulder; i <= Toes; i++) parents[i + k] = i + k - 1;
                parents[Shoulder + k] = Chest;
                parents[UpperLeg + k] = Hips;
                for (int i = 0; i < FingersPerHand; i++) parents[f + i] = i % 3 == 0 ? Hand + k : f + i - 1;
            }
            for (int i = 0; i < CoatChains * CoatLinks; i++) parents[Coat + i] = i % CoatLinks == 0 ? Hips : Coat + i - 1;
            return parents;
        }
    }
}
