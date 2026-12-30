using UnityEngine;

namespace LazZiya
{
    /// <summary>One foot at one moment of the step cycle.</summary>
    public struct FootPose
    {
        /// <summary>Ankle along the walking direction, measured from under the hip, and its height above the sole.</summary>
        public float Forward, Lift;
        /// <summary>Radians, toes up positive. The toes stay flat while the heel rises.</summary>
        public float Pitch, ToeBend;
        /// <summary>1 while the foot carries weight.</summary>
        public float Contact;
    }

    /// <summary>
    /// Walking and running as foot paths instead of joint angles: a foot on the ground moves back exactly as fast
    /// as the body moves forward, so it never slides. The left foot lands at phase 0, the right one at PI.
    /// </summary>
    public static class Gait
    {
        // swing phase, ankle: 0 = the toes leave the ground, 1 = the heel lands
        static readonly float[] WalkT = { 0f, .22f, .48f, .74f, .92f, 1f };
        static readonly float[] WalkZ = { 0f, .24f, .56f, .86f, 1.01f, 1f };
        static readonly float[] WalkY = { .073f, .120f, .092f, .046f, .030f, .008f };
        static readonly float[] WalkP = { -.96f, -.80f, -.22f, .16f, .32f, .30f };
        static readonly float[] RunT = { 0f, .20f, .42f, .62f, .82f, 1f };
        static readonly float[] RunZ = { 0f, .10f, .42f, .78f, 1.04f, 1f };
        static readonly float[] RunY = { .078f, .270f, .345f, .235f, .080f, .006f };
        static readonly float[] RunP = { -1.05f, -1.35f, -1.10f, -.45f, .06f, .14f };

        public static float RunBlend(float speed) => MathX.SStep(2.1f, 4.4f, speed);

        /// <summary>Length of one step in metres: short when strolling, long when running.</summary>
        /// <param name="stride">Below 1 = more and shorter steps at the same speed.</param>
        public static float StepLength(float speed, float stride = 1f) => Mathf.Clamp(.36f + .25f * speed, .46f, 1.74f) * stride;

        /// <summary>Phase per metre. One step is PI.</summary>
        public static float PhaseRate(float speed, float stride = 1f) => Mathf.PI / StepLength(speed, stride);

        /// <param name="phase">Phase of this foot, 0 = landing.</param>
        /// <param name="ankle">Height of the ankle over the sole.</param>
        /// <param name="heel">Distance from the ankle back to the heel, <paramref name="ball"/> forward to the ball of the foot.</param>
        public static FootPose Foot(float phase, float speed, float run, float leg, float ankle, float heel, float ball, float stride = 1f)
        {
            float size = leg / .87f;
            float step = StepLength(speed, stride);
            float travel = Mathf.Min(1.04f, .60f + .16f * speed) * size * stride;
            float duty = Mathf.Clamp(travel / (2f * step), .26f, .64f);
            travel = duty * 2f * step;
            float front = travel * Mathf.Lerp(.44f, .33f, run);
            float u = Mathf.Repeat(phase / (2f * Mathf.PI), 1f);
            var foot = new FootPose();
            if (u < duty)
            {
                float k = u / duty;
                foot.Forward = front - travel * k;
                foot.Contact = 1f;
                // heel strike, flat, then the heel peels off the ground
                float strike = Mathf.Lerp(.30f, .14f, run) * (1f - MathX.SStep(0f, .16f, k));
                float peel = Mathf.Lerp(.96f, 1.05f, run) * MathX.SStep(Mathf.Lerp(.58f, .42f, run), 1.04f, k) * 1.04f;
                foot.Pitch = strike - peel;
                Roll(ref foot, ankle, heel, ball);
                return foot;
            }

            float w = (u - duty) / (1f - duty);
            // the swing starts and ends exactly where the stance phase left the ankle
            var off = new FootPose { Forward = front - travel, Pitch = -Mathf.Lerp(.96f, 1.05f, run) };
            Roll(ref off, ankle, heel, ball);
            var on = new FootPose { Forward = front, Pitch = Mathf.Lerp(.30f, .14f, run) };
            Roll(ref on, ankle, heel, ball);
            float z = Mathf.Lerp(Curve(WalkT, WalkZ, w), Curve(RunT, RunZ, w), run);
            float y = Mathf.Lerp(Curve(WalkT, WalkY, w), Curve(RunT, RunY, w), run) * size;
            float y0 = Mathf.Lerp(WalkY[0], RunY[0], run) * size, y1 = Mathf.Lerp(WalkY[5], RunY[5], run) * size;
            foot.Forward = Mathf.LerpUnclamped(off.Forward, on.Forward, z);
            foot.Lift = Mathf.Max(ankle, y + Mathf.Lerp(off.Lift - y0, on.Lift - y1, w));
            foot.Pitch = Mathf.Lerp(Curve(WalkT, WalkP, w), Curve(RunT, RunP, w), run);
            // neither the ball nor the heel may touch the ground on the way
            float sin = Mathf.Sin(foot.Pitch), clear = ankle * Mathf.Cos(foot.Pitch) + (sin < 0f ? -ball : heel) * sin;
            foot.Lift = Mathf.Max(foot.Lift, clear + .012f * Mathf.Sin(w * Mathf.PI));
            foot.ToeBend = Mathf.Max(0f, -off.Pitch * .55f * (1f - w * 3f));
            return foot;
        }

        /// <summary>Turns the foot about the heel (toes up) or the ball (heel up) that stays on the ground.</summary>
        static void Roll(ref FootPose foot, float ankle, float heel, float ball)
        {
            float s = Mathf.Sin(foot.Pitch), c = Mathf.Cos(foot.Pitch);
            float pivot = foot.Pitch > 0f ? -heel : ball;
            // ankle seen from the pivot: (-pivot, ankle); toes up tilts it backwards
            float z = -pivot * c - ankle * s, y = ankle * c - pivot * s;
            foot.Forward += pivot + z;
            foot.Lift = y;
            foot.ToeBend = foot.Pitch < 0f ? -foot.Pitch * .8f : 0f;
        }

        /// <summary>Catmull-Rom through unevenly spaced points.</summary>
        static float Curve(float[] t, float[] v, float x)
        {
            int n = t.Length, i = 0;
            while (i < n - 2 && x > t[i + 1]) i++;
            float h = t[i + 1] - t[i], s = Mathf.Clamp01((x - t[i]) / h);
            float a = i > 0 ? (v[i + 1] - v[i - 1]) / (t[i + 1] - t[i - 1]) : (v[1] - v[0]) / h;
            float b = i < n - 2 ? (v[i + 2] - v[i]) / (t[i + 2] - t[i]) : (v[n - 1] - v[n - 2]) / h;
            float s2 = s * s, s3 = s2 * s;
            return (2f * s3 - 3f * s2 + 1f) * v[i] + (s3 - 2f * s2 + s) * h * a + (3f * s2 - 2f * s3) * v[i + 1] + (s3 - s2) * h * b;
        }
    }
}
