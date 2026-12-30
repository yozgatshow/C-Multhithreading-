using UnityEngine;

namespace LazZiya
{
    /// <summary>Kuzguns, policemen on foot and Ziya's own men: find a target, keep a distance, fire in bursts.</summary>
    public sealed class FighterBrain
    {
        readonly Game game;

        public FighterBrain(Game game)
        {
            this.game = game;
        }

        public void Update(Human h, float dt)
        {
            var target = ChooseTarget(h, out float distance);
            if (h.Kind == HumanKind.Ally && (target == null || distance > 32f))
            {
                h.LookTarget = null;
                FollowPlayer(h, dt);
                return;
            }
            if (target == null || h.HoldRange > 0f && !h.Alert && distance > h.HoldRange)
            {
                h.LookTarget = null;
                Idle(h, target, dt);
                return;
            }
            if (!h.Alert && h.HoldRange > 0f) WakeFriends(h);
            Fight(h, target, dt);
        }

        Human ChooseTarget(Human h, out float best)
        {
            best = 1e9f;
            Human chosen = null;
            var player = game.Player.Human;
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
            {
                var foe = humans[i];
                if (foe.Dead || !IsFoe(h, foe, player)) continue;
                float d = foe.Car != null ? MathX.DistXZ(h.Pos, foe.Car.X, foe.Car.Z) : MathX.DistXZ(h.Pos, foe.Pos);
                if (foe == player && h.Kind == HumanKind.Gang) d *= .85f;
                if (d >= best) continue;
                best = d;
                chosen = foe;
            }
            return chosen;
        }

        bool IsFoe(Human h, Human other, Human player)
        {
            switch (h.Kind)
            {
                case HumanKind.Ally: return other.Kind == HumanKind.Gang || other.Kind == HumanKind.Cop && game.Police.Heat >= 1f;
                case HumanKind.Cop: return other == player && game.Police.Heat >= 1f;
                default: return other == player || other.Kind == HumanKind.Ally;
            }
        }

        /// <summary>Ziya's men walk behind him, spread out like a fan.</summary>
        void FollowPlayer(Human h, float dt)
        {
            var player = game.Player.Human;
            h.Aim = MathX.Damp(h.Aim, 0f, 8f, dt);
            float distance = MathX.DistXZ(player.Pos, h.Pos), side = player.Yaw - h.FormationAngle;
            float dx = player.Pos.x - Mathf.Sin(side) * 2.8f - h.Pos.x, dz = player.Pos.z - Mathf.Cos(side) * 2.8f - h.Pos.z, d = MathX.Hypot(dx, dz);
            float speed = d < 1f ? 0f : distance > 9f ? 5.4f : d > 2.5f ? 3.2f : 1.6f;
            if (d == 0f) d = 1f;
            h.Move(dx / d * speed, dz / d * speed, dt);
            if (speed > 0f) h.TurnToVelocity(9f, dt);
        }

        void Idle(Human h, Human target, float dt)
        {
            h.Aim = MathX.Damp(h.Aim, 0f, 6f, dt);
            if (h.Kind != HumanKind.Cop && target != null)
            {
                h.Move(0f, 0f, dt);
                return;
            }
            ref var mind = ref h.Mind;
            mind.DecisionTimer -= dt;
            if (mind.DecisionTimer < 0f)
            {
                mind.DecisionTimer = MathX.Rand(2f, 5f);
                mind.WanderYaw = MathX.Rand(6.3f);
                mind.Wandering = MathX.Chance(.6f);
            }
            h.Move(mind.Wandering ? Mathf.Sin(mind.WanderYaw) * 1.3f : 0f, mind.Wandering ? Mathf.Cos(mind.WanderYaw) * 1.3f : 0f, dt);
            if (mind.Wandering) h.Turn(mind.WanderYaw, 5f, dt);
        }

        void WakeFriends(Human h)
        {
            h.Alert = true;
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
                if (humans[i].Kind == HumanKind.Gang && MathX.DistXZ(humans[i].Pos, h.Pos) < 30f) humans[i].Alert = true;
        }

        void Fight(Human h, Human target, float dt)
        {
            ref var mind = ref h.Mind;
            var car = target.Car;
            Vector3 goal = car != null ? car.Position : target.Pos;
            float dx = goal.x - h.Pos.x, dz = goal.z - h.Pos.z, d = MathX.Hypot(dx, dz);
            if (d == 0f) d = 1f;
            mind.SightTimer -= dt;
            if (mind.SightTimer < 0f)
            {
                mind.SightTimer = .22f;
                h.SeesTarget = d < 46f && game.City.Collision.LineOfSight(h.Eye, new Vector3(goal.x, goal.y + 1.35f, goal.z));
            }
            mind.DecisionTimer -= dt;
            if (mind.DecisionTimer < 0f)
            {
                mind.DecisionTimer = MathX.Rand(.9f, 2.6f);
                mind.Strafe = MathX.Chance(.4f) ? 0 : MathX.Side();
                mind.PreferredRange = MathX.Rand(8f, 17f);
            }

            Approach(h, ref mind, dx / d, dz / d, d, dt);
            if (h.SeesTarget && d < 38f)
            {
                h.Turn(Mathf.Atan2(dx, dz), 10f, dt);
                h.LookTarget = new Vector3(goal.x, goal.y + 1.4f, goal.z);
                h.Aim = MathX.Damp(h.Aim, 1f, 8f, dt);
                h.Pitch = Mathf.Atan2(goal.y + (car != null ? 1.1f : 1.25f) - (h.Pos.y + 1.35f), d);
                Shoot(h, ref mind, target, goal, d, dt);
                return;
            }
            h.LookTarget = null;
            h.Aim = MathX.Damp(h.Aim, 0f, 5f, dt);
            if (h.Vel.magnitude > .4f) h.TurnToVelocity(8f, dt);
        }

        /// <summary>Runs up while the target is hidden, then circles at the preferred range.</summary>
        static void Approach(Human h, ref HumanMind mind, float nx, float nz, float distance, float dt)
        {
            float wantX, wantZ;
            if (!h.SeesTarget || distance > 28f)
            {
                const float run = 4.3f;
                if (mind.DetourTime > 0f)
                {
                    mind.DetourTime -= dt;
                    wantX = (-nz * mind.DetourSide + nx * .25f) * run;
                    wantZ = (nx * mind.DetourSide + nz * .25f) * run;
                }
                else
                {
                    wantX = nx * run;
                    wantZ = nz * run;
                }
            }
            else
            {
                float ahead = distance > mind.PreferredRange + 3f ? 1.3f : distance < mind.PreferredRange - 4f ? -.8f : 0f;
                wantX = (nx * ahead - nz * mind.Strafe) * 1.7f;
                wantZ = (nz * ahead + nx * mind.Strafe) * 1.7f;
            }
            bool blocked = h.Move(wantX, wantZ, dt, 8f);
            if (!blocked || h.SeesTarget || mind.DetourTime > 0f) return;
            mind.DetourTime = MathX.Rand(.8f, 2f);
            mind.DetourSide = MathX.Side();
        }

        void Shoot(Human h, ref HumanMind mind, Human target, Vector3 goal, float distance, float dt)
        {
            mind.Cooldown -= dt;
            if (mind.Cooldown >= 0f || h.Aim <= .85f) return;
            bool tommy = h.Weapon == GunKind.Tommy;
            if (mind.Burst <= 0) mind.Burst = tommy ? (int)MathX.Rand(3f, 8f) : 1;
            mind.Burst--;
            mind.Cooldown = mind.Burst > 0 ? .115f : tommy ? MathX.Rand(1f, 2.2f) : MathX.Rand(.7f, 1.7f);

            Vector3 muzzle = h.Visual.Muzzle;
            float moving = target.Car != null ? Mathf.Abs(target.Car.ForwardSpeed) * .0016f : target.Speed * .006f;
            float spread = (h.Kind == HumanKind.Ally ? .026f : .038f) + moving + (distance > 20f ? .012f : 0f) + (game.Input.Touch ? .012f : 0f);
            Vector3 dir = (new Vector3(goal.x, goal.y + (target.Car != null ? 1.05f : 1.2f), goal.z) - muzzle).normalized;
            dir.x += MathX.Rand(-spread, spread);
            dir.y += MathX.Rand(-spread, spread) * .7f;
            dir.z += MathX.Rand(-spread, spread);
            dir.Normalize();
            h.Recoil = 1f;
            game.Fx.Guns.Flash(muzzle, .8f);
            game.Audio.Shot(h.Weapon, h.Pos);
            float damage = h.Kind == HumanKind.Ally ? GunSpec.Of(h.Weapon).Damage * .8f : (tommy ? 3.2f : 5.5f) * (h.IsBoss ? 1.4f : 1f);
            game.Combat.Fire(h, muzzle, dir, damage);
        }
    }
}
