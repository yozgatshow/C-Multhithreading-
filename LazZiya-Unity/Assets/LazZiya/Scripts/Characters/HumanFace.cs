using UnityEngine;

namespace LazZiya
{
    /// <summary>Blinking, wandering eyes and a few expressions. Numbers only, like <see cref="HumanPoser"/>.</summary>
    public sealed class HumanFace
    {
        public const int BlinkL = 0, BlinkR = 1, Smile = 2, BrowDown = 3, BrowUp = 4, JawOpen = 5, Count = 6;
        public static readonly string[] Names = { "BlinkL", "BlinkR", "Smile", "BrowDown", "BrowUp", "JawOpen" };

        /// <summary>0..1 for every shape.</summary>
        public readonly float[] Weight = new float[Count];
        public float EyeYaw, EyePitch;

        readonly float smile;
        float blinkIn, blink = -1f, glanceIn, glanceYaw, glancePitch, moodIn, mood, moodKind;

        public HumanFace(float smile)
        {
            this.smile = smile;
            blinkIn = MathX.Rand(.5f, 4f);
            glanceIn = MathX.Rand(.5f, 3f);
            moodIn = MathX.Rand(3f, 8f);
        }

        public void Tick(in HumanState s, bool armed, float dt)
        {
            float aim = armed ? s.Aim : 0f;
            bool scared = s.Pose == HumanPoseKind.Scared;

            // a blink takes a sixth of a second
            blinkIn -= dt;
            if (blinkIn < 0f)
            {
                blink = 0f;
                blinkIn = MathX.Chance(.15f) ? .25f : MathX.Rand(2f, 5.5f);
            }
            float lid = 0f;
            if (blink >= 0f)
            {
                blink += dt * 6f;
                lid = blink >= 1f ? 0f : Mathf.Sin(Mathf.Clamp01(blink) * Mathf.PI);
                if (blink >= 1f) blink = -1f;
            }

            // the eyes jump, the head follows slowly
            glanceIn -= dt;
            if (glanceIn < 0f)
            {
                glanceIn = MathX.Rand(.7f, 3.2f);
                bool rest = MathX.Chance(.45f);
                glanceYaw = rest ? 0f : MathX.Rand(-.22f, .22f);
                glancePitch = rest ? 0f : MathX.Rand(-.08f, .06f);
            }
            float free = 1f - aim;
            float jump = 1f - Mathf.Exp(-30f * dt);
            EyeYaw += (Mathf.Clamp(glanceYaw * free + s.LookYaw * .28f, -.42f, .42f) - EyeYaw) * jump;
            EyePitch += (Mathf.Clamp(glancePitch * free + s.LookPitch * .28f, -.30f, .26f) - EyePitch) * jump;

            // now and then a raised brow or half a smile
            moodIn -= dt;
            if (moodIn < 0f)
            {
                mood = 1f;
                moodKind = MathX.Rand();
                moodIn = MathX.Rand(5f, 11f);
            }
            mood = Mathf.Max(0f, mood - dt * .45f);
            float m = Mathf.Sin(Mathf.Min(1f, mood) * Mathf.PI) * free;

            float up = moodKind < .45f ? m * .7f : 0f, grin = smile + (moodKind >= .45f ? m * .45f : 0f), down = .10f + .75f * aim, jaw = 0f;
            if (scared)
            {
                up = 1f;
                grin = 0f;
                down = 0f;
                jaw = .45f + .12f * Mathf.Sin(glanceIn * 9f);
                lid *= .6f;
            }
            if (s.Flinch > 0f)
            {
                float f = Mathf.Clamp01(s.Flinch);
                jaw = Mathf.Max(jaw, f * .6f);
                lid = Mathf.Max(lid, f * .7f);
                down = Mathf.Max(down, f);
            }
            jaw = Mathf.Max(jaw, s.Recoil * aim * .10f);
            if (s.Dead)
            {
                float d = Mathf.Clamp01(s.Fall * 1.5f);
                lid = Mathf.Lerp(lid, .85f, d);
                jaw = .30f * d;
                up = down = 0f;
                grin = 0f;
            }
            lid = Mathf.Max(lid, .10f * aim);
            float k = dt > 0f ? 1f - Mathf.Exp(-9f * dt) : 1f;
            Weight[BlinkL] = Weight[BlinkR] = lid;
            Weight[Smile] += (grin * free - Weight[Smile]) * k;
            Weight[BrowDown] += (down - Weight[BrowDown]) * k;
            Weight[BrowUp] += (up - Weight[BrowUp]) * k;
            Weight[JawOpen] += (jaw - Weight[JawOpen]) * k;
        }
    }
}
