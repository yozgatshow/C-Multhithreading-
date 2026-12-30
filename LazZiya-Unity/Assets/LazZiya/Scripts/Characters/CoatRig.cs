using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// The skirt of a long coat: six chains of three links hang from the hips and swing with the body.
    /// Every chain keeps to its own side of the legs, and so does the cloth between two chains.
    /// </summary>
    public sealed class CoatRig
    {
        const int Chains = HumanRig.CoatChains, Links = HumanRig.CoatLinks, First = HumanRig.Coat;
        const int Passes = 3, Samples = 5;
        const float Step = 1f / 60f, Gravity = 9.81f, Gap = .010f;   // Gap: the cloth stays this far away from moving knees

        readonly HumanRig rig;
        readonly HumanShape shape;
        readonly Vector3[] tip = new Vector3[Chains * Links], old = new Vector3[Chains * Links], head = new Vector3[Chains];
        readonly Vector3[] rest = new Vector3[Chains * Links];
        readonly float[] length = new float[Chains * Links], side = new float[Chains * Links];
        // the direction in which the legs push a chain, and how far the cloth bulges between two chains
        readonly Vector3[] away = new Vector3[Chains], push = new Vector3[Chains];
        readonly Vector3[] bulge = new Vector3[Chains * Links * Samples * 2];
        static readonly float[] Share = { .0741f, .2593f, .5f, .7407f, .9259f };   // how the skin divides the cloth between two chains
        // room that the ends and the middles of the links have in the bind pose
        readonly Vector3[] room = new Vector3[Chains * Links * 2];
        // the loose edges of the front below the last button, seen from their chains
        readonly Vector3[] edge = new Vector3[Links * 8];
        // thighs and calves as cones
        readonly Vector3[] from = new Vector3[4], axis = new Vector3[4];
        readonly float[] span = new float[4], wide = new float[4], narrow = new float[4], wideSide = new float[4], narrowSide = new float[4];
        Vector3 right;
        float pending;
        bool started;

        /// <param name="ends">Lower ends of the six chains in the bind pose.</param>
        public CoatRig(HumanRig rig, Vector3[] ends, HumanShape shape)
        {
            this.rig = rig;
            this.shape = shape;
            float middle = 0f;
            for (int c = 0; c < Chains; c++)
            {
                middle += ends[c].z / Chains;
                for (int k = 0; k < Links; k++)
                {
                    int i = c * Links + k;
                    rest[i] = (k == Links - 1 ? ends[c] : rig.Rest[First + i + 1]) - rig.Rest[First + i];
                    length[i] = rest[i].magnitude;
                }
            }
            for (int c = 0; c < Chains; c++)
            {
                float angle = Mathf.Atan2(ends[c].x, ends[c].z - middle);
                // the front of an open coat lets the legs out, a buttoned one lies on top of them
                if (c == 0 || c == Chains - 1) angle = shape.CoatButtons == 0 ? Mathf.Sign(angle) * 1.25f : angle * .55f;
                away[c] = push[c] = new Vector3(Mathf.Sin(angle), .5f, Mathf.Cos(angle)).normalized;
            }
            // in the bind pose nothing touches the legs, whatever the cones say
            right = Vector3.right;
            for (int s = 0; s < 2; s++)
            {
                int k = s * HumanRig.Side;
                Leg(s, rig.Rest[HumanRig.UpperLeg + k], Quaternion.identity, rig.Rest[HumanRig.LowerLeg + k], rig.Rest[HumanRig.Foot + k], Vector3.zero, Quaternion.identity, 0f);
            }
            for (int c = 0; c < Chains; c++)
            {
                int next = (c + 1) % Chains;
                Vector3 direction = (away[c] + away[next]).normalized;
                for (int k = 0; k < Links; k++)
                {
                    int i = c * Links + k;
                    Vector3 a = RestTip(c, k), b = RestTip(next, k), a0 = rig.Rest[First + i], b0 = rig.Rest[First + next * Links + k];
                    side[i] = (b - a).magnitude;
                    room[i * 2] = Outside(a, away[c]) - a;
                    room[i * 2 + 1] = Outside((a0 + a) * .5f, away[c]) - (a0 + a) * .5f;
                    for (int s = 0; s < Samples; s++)
                    {
                        float t = (s + 1f) / (Samples + 1f);
                        int n = (i * Samples + s) * 2;
                        bulge[n] = Outside(Arc(a, b, t, middle), direction) - Vector3.Lerp(a, b, Share[s]);
                        bulge[n + 1] = Outside(Arc((a0 + a) * .5f, (b0 + b) * .5f, t, middle), direction) - Vector3.Lerp((a0 + a) * .5f, (b0 + b) * .5f, Share[s]);
                    }
                    if (c != Chains - 1) continue;
                    for (int s = 0; s < 4; s++)
                    {
                        float t = s == 0 ? .24f : s == 1 ? .45f : s == 2 ? .55f : .76f;
                        Vector3 way = (direction + away[s < 2 ? c : next]).normalized, own = s < 2 ? a : b, own0 = s < 2 ? a0 : b0;
                        edge[(k * 4 + s) * 2] = Outside(Arc(a, b, t, middle), way) - own;
                        edge[(k * 4 + s) * 2 + 1] = Outside(Arc((a0 + a) * .5f, (b0 + b) * .5f, t, middle), way) - (own0 + own) * .5f;
                    }
                }
            }
        }

        /// <summary>A point on the way from a to b around the body.</summary>
        static Vector3 Arc(Vector3 a, Vector3 b, float t, float middle)
        {
            float ra = Mathf.Sqrt(a.x * a.x + (a.z - middle) * (a.z - middle)), rb = Mathf.Sqrt(b.x * b.x + (b.z - middle) * (b.z - middle));
            float fa = Mathf.Atan2(a.x, a.z - middle), turn = Mathf.Repeat(Mathf.Atan2(b.x, b.z - middle) - fa + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
            float r = Mathf.Lerp(ra, rb, t), f = fa + turn * t;
            return new Vector3(Mathf.Sin(f) * r, Mathf.Lerp(a.y, b.y, t), middle + Mathf.Cos(f) * r);
        }

        Vector3 RestTip(int chain, int link) => rig.Rest[First + chain * Links + link] + rest[chain * Links + link];

        /// <summary>Forgets the motion so far, for teleports.</summary>
        public void Restart() => started = false;

        /// <param name="origin">Where the body stands and how it is turned in the world.</param>
        /// <param name="sit">1 = the skirt lies along the thighs.</param>
        public void Tick(Vector3 origin, Quaternion turn, float ground, float sit, float stiffness, float dt)
        {
            if (!started)
            {
                started = true;
                pending = 0f;
                for (int c = 0; c < Chains; c++)
                {
                    Vector3 p = Head(c);
                    Quaternion q = Base(c, sit);
                    for (int k = 0; k < Links; k++) tip[c * Links + k] = old[c * Links + k] = origin + turn * (p += q * rest[c * Links + k]);
                }
            }
            pending = Mathf.Min(pending + dt, Step * 4f);
            if (pending >= Step) Legs(origin, turn);
            while (pending >= Step)
            {
                pending -= Step;
                Simulate(origin, turn, ground, sit, stiffness);
            }
            Apply(origin, Quaternion.Inverse(turn), sit);
        }

        Vector3 Head(int chain) => rig.Joint[HumanRig.Hips] + rig.World[HumanRig.Hips] * rig.Offset[First + chain * Links];

        Quaternion Base(int chain, float sit)
        {
            Quaternion hips = rig.World[HumanRig.Hips];
            if (sit <= .001f) return hips;
            return Quaternion.Slerp(hips, rig.World[HumanRig.UpperLeg + (chain < 3 ? 0 : HumanRig.Side)], sit);
        }

        /// <summary>The legs with their trousers in the world. The thigh is thicker in front of the bone than behind it.</summary>
        void Legs(Vector3 origin, Quaternion turn)
        {
            for (int s = 0; s < 2; s++)
            {
                int k = s * HumanRig.Side;
                Leg(s, rig.Joint[HumanRig.UpperLeg + k], rig.World[HumanRig.UpperLeg + k], rig.Joint[HumanRig.LowerLeg + k], rig.Joint[HumanRig.Foot + k], origin, turn, Gap);
            }
        }

        void Leg(int s, Vector3 hip, Quaternion thigh, Vector3 knee, Vector3 ankle, Vector3 origin, Quaternion turn, float gap)
        {
            hip += thigh * new Vector3(0f, 0f, shape.ThighRadius * .17f);
            float r = shape.KneeRadius;
            Cone(s * 2, origin + turn * hip, origin + turn * knee, shape.ThighRadius, r + gap, shape.ThighSide, r * .88f + gap);
            Cone(s * 2 + 1, origin + turn * knee, origin + turn * ankle, r + gap, r * .85f + gap, r * .88f + gap, r * .85f + gap);
        }

        void Cone(int i, Vector3 a, Vector3 b, float ra, float rb, float sa, float sb)
        {
            from[i] = a;
            span[i] = Mathf.Max((b - a).magnitude, .001f);
            axis[i] = (b - a) / span[i];
            wide[i] = ra;
            narrow[i] = rb;
            wideSide[i] = sa;
            narrowSide[i] = sb;
        }

        void Simulate(Vector3 origin, Quaternion turn, float ground, float sit, float stiffness)
        {
            Quaternion hips = turn * rig.World[HumanRig.Hips];
            right = hips * Vector3.right;
            for (int c = 0; c < Chains; c++)
            {
                Vector3 h = head[c] = origin + turn * Head(c);
                Quaternion q = turn * Base(c, sit);
                push[c] = q * away[c];
                for (int k = 0; k < Links; k++)
                {
                    int i = c * Links + k;
                    Vector3 p = tip[i], move = p - old[i];
                    float speed = move.magnitude;
                    if (speed > .12f) move *= .12f / speed;
                    old[i] = p;
                    p += move * (1f - shape.CoatDrag);
                    p.y -= Gravity * Step * Step;
                    Vector3 wanted = q * rest[i];
                    p += (h + wanted - p) * (stiffness * (k == 0 ? .22f : k == 1 ? .10f : .07f));
                    p = h + (p - h).normalized * length[i];
                    tip[i] = p;
                    q = Quaternion.FromToRotation(wanted, p - h) * q;
                    h = p;
                }
            }
            int pairs = shape.CoatButtons > 0 ? Chains : Chains - 1;
            for (int pass = 0; pass < Passes; pass++)
            {
                for (int c = 0; c < pairs; c++) Between(c, hips, pass == 0);
                for (int c = 0; c < Chains; c++)
                {
                    Vector3 h = head[c];
                    for (int k = 0; k < Links; k++)
                    {
                        int i = c * Links + k;
                        Vector3 p = tip[i];
                        // the middle of the link, then its end
                        Vector3 free = (h + p) * .5f + hips * room[i * 2 + 1];
                        p += (Outside(free, push[c]) - free) * (k == 0 ? 2f : 1f);
                        free = p + hips * room[i * 2];
                        p += Outside(free, push[c]) - free;
                        if (p.y < ground) p.y = ground;
                        p = h + (p - h).normalized * length[i];
                        Shift(i, p - tip[i]);
                        h = p;
                    }
                }
            }
        }

        /// <summary>The cloth between a chain and the next one: does not stretch and does not let the legs through.</summary>
        void Between(int c, Quaternion hips, bool springs)
        {
            int next = (c + 1) % Chains;
            Vector3 direction = (push[c] + push[next]).normalized;
            for (int k = 0; k < Links; k++)
            {
                int a = c * Links + k, b = next * Links + k;
                // the front of a coat is open below the last button
                bool open = c == Chains - 1 && k >= shape.CoatButtons;
                if (springs)
                {
                    Vector3 d = tip[b] - tip[a];
                    float now = d.magnitude;
                    if (now > .001f)
                    {
                        d *= (now - side[a]) / now * (now > side[a] ? open ? .08f : .30f : .12f);
                        tip[a] += d;
                        tip[b] -= d;
                    }
                }
                if (open)
                {
                    if (shape.CoatButtons == 0) continue;
                    for (int s = 0; s < 4; s++)
                    {
                        int own = s < 2 ? a : b;
                        Vector3 lift = hips * edge[(k * 4 + s) * 2], way = (direction + push[s < 2 ? c : next]).normalized;
                        Vector3 p = tip[own] + lift;
                        Shift(own, Outside(p, way) - p);
                        p = ((k == 0 ? head[s < 2 ? c : next] : tip[own - 1]) + tip[own]) * .5f + hips * edge[(k * 4 + s) * 2 + 1];
                        Lift(own, k, Outside(p, way) - p);
                    }
                    continue;
                }
                for (int s = 0; s < Samples; s++)
                {
                    float t = Share[s], part = 1f / ((1f - t) * (1f - t) + t * t);
                    int n = (a * Samples + s) * 2;
                    Vector3 p = Vector3.Lerp(tip[a], tip[b], t) + hips * bulge[n], move = Outside(p, direction) - p;
                    if (move.sqrMagnitude > 0f)
                    {
                        Shift(a, move * (part * (1f - t)));
                        Shift(b, move * (part * t));
                    }
                    // halfway down the links
                    p = Vector3.Lerp((k == 0 ? head[c] : tip[a - 1]) + tip[a], (k == 0 ? head[next] : tip[b - 1]) + tip[b], t) * .5f + hips * bulge[n + 1];
                    move = Outside(p, direction) - p;
                    if (move.sqrMagnitude > 0f)
                    {
                        Lift(a, k, move * (part * (1f - t)));
                        Lift(b, k, move * (part * t));
                    }
                }
            }
        }

        /// <summary>Moves the middle of a link by moving its ends.</summary>
        void Lift(int i, int k, Vector3 move)
        {
            if (k == 0) Shift(i, move * 2f);
            else
            {
                Shift(i - 1, move);
                Shift(i, move);
            }
        }

        /// <summary>Moves the end of a link; most of the move is a push that leaves no speed behind.</summary>
        void Shift(int i, Vector3 move)
        {
            tip[i] += move;
            old[i] += move * .75f;
        }

        /// <summary>Moves a point of the cloth to the surface of the legs, always to the side it belongs to.</summary>
        Vector3 Outside(Vector3 p, Vector3 direction)
        {
            // trousers are deeper than they are wide
            float across = Vector3.Dot(direction, right);
            across *= across;
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = p - from[i], u = axis[i];
                float along = Mathf.Clamp(Vector3.Dot(d, u), 0f, span[i]), t = along / span[i];
                float r = Mathf.Lerp(Mathf.Lerp(wide[i], narrow[i], t), Mathf.Lerp(wideSide[i], narrowSide[i], t), across);
                d -= u * along;
                float far = d.sqrMagnitude;
                if (far > r * r * 2.5f) continue;
                Vector3 n = direction - u * Vector3.Dot(direction, u);
                float size = n.magnitude;
                if (size < .15f) continue;
                n /= size;
                float depth = Vector3.Dot(d, n), aside = far - depth * depth;
                if (aside >= r * r) continue;
                float need = Mathf.Sqrt(r * r - aside) - depth;
                if (need > 0f) p += n * need;
            }
            return p;
        }

        void Apply(Vector3 origin, Quaternion back, float sit)
        {
            for (int c = 0; c < Chains; c++)
            {
                Vector3 h = Head(c);
                Quaternion q = Base(c, sit);
                for (int k = 0; k < Links; k++)
                {
                    int i = c * Links + k;
                    Vector3 p = back * (tip[i] - origin);
                    q = Quaternion.FromToRotation(q * rest[i], p - h) * q;
                    rig.Joint[First + i] = h;
                    rig.World[First + i] = q;
                    h += q * rest[i];
                }
            }
        }
    }
}
