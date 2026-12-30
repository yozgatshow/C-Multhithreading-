using UnityEngine;

namespace LazZiya
{
    /// <summary>Passers-by stroll around their block and run when guns go off.</summary>
    public sealed class CivilianBrain
    {
        readonly Game game;

        public CivilianBrain(Game game)
        {
            this.game = game;
        }

        public void Update(Human h, float dt)
        {
            var noise = game.People.LastNoise;
            if (game.Clock - noise.Time < .3f && MathX.DistXZ(h.Pos, noise.Pos) < 28f) h.Panic = Mathf.Max(h.Panic, MathX.Rand(3f, 7f));
            // people glance at the man in the black coat
            var player = game.Player.Human;
            bool curious = h.Panic <= 0f && player.Car == null && MathX.DistXZ(h.Pos, player.Pos) < 6f;
            h.LookTarget = curious ? player.Eye : (Vector3?)null;
            var walk = h.Ring;
            if (walk == null)
            {
                RunAway(h, dt);
                return;
            }

            float speed = walk.Speed;
            if (h.Panic > 0f)
            {
                h.Panic -= dt;
                speed = 4.7f;
                if (!h.Ran)
                {
                    h.Ran = true;
                    ChooseEscape(walk, noise.Time > 0f ? noise.Pos : player.Pos);
                }
            }
            else h.Ran = false;

            if (h.Stand > 0f)
            {
                h.Stand -= dt;
                h.Move(0f, 0f, dt);
                return;
            }
            if (MathX.Chance(dt * .02f) && h.Panic <= 0f) h.Stand = MathX.Rand(2f, 6f);

            var target = CityLayout.Ring(walk.Column, walk.Row, walk.S + walk.Direction * 1.6f).Pos;
            float dx = target.x - h.Pos.x, dz = target.z - h.Pos.z, d = MathX.Hypot(dx, dz);
            if (d == 0f) d = 1f;
            if (d < 2.4f) walk.S += walk.Direction * speed * dt * 1.15f;
            h.Move(dx / d * speed, dz / d * speed, dt, 7f);
            h.TurnToVelocity(7f, dt);
        }

        /// <summary>Without a round of their own, like a driver thrown out of his car: straight away from the player.</summary>
        void RunAway(Human h, float dt)
        {
            h.Panic -= dt;
            var player = game.Player.Human.Pos;
            float away = Mathf.Atan2(h.Pos.x - player.x, h.Pos.z - player.z);
            h.Move(Mathf.Sin(away) * 4.4f, Mathf.Cos(away) * 4.4f, dt);
            h.TurnToVelocity(9f, dt);
        }

        static void ChooseEscape(RingWalk walk, Vector3 danger)
        {
            var ahead = CityLayout.Ring(walk.Column, walk.Row, walk.S + 3f).Pos;
            var behind = CityLayout.Ring(walk.Column, walk.Row, walk.S - 3f).Pos;
            walk.Direction = MathX.DistXZ(ahead, danger) > MathX.DistXZ(behind, danger) ? 1 : -1;
        }
    }
}
