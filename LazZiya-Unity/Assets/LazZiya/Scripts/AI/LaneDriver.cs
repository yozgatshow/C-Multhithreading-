using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Drives a car along the lanes from junction to junction: ordinary traffic and the fleeing accountant.</summary>
    public sealed class LaneDriver
    {
        readonly Game game;
        readonly List<RoadNode> choices = new List<RoadNode>(4);

        public LaneDriver(Game game)
        {
            this.game = game;
        }

        /// <summary>Steering towards a point, right positive.</summary>
        public static float SteerTo(Car car, float x, float z)
        {
            var local = car.ToLocal(x, z);
            return Mathf.Clamp(Mathf.Atan2(local.x, local.y) * 1.7f, -1f, 1f);
        }

        public static void Enter(Driver driver, in RoadNode from, in RoadNode to)
        {
            driver.From = from;
            driver.To = to;
            driver.Lane = CityLayout.LaneBetween(from, to);
            driver.HasLane = true;
            driver.HasNext = false;
        }

        /// <summary>A random way on from a junction, not back where we came from.</summary>
        void PlanNext(Driver driver)
        {
            CityLayout.Neighbours(driver.To, choices);
            for (int i = choices.Count - 1; i >= 0; i--)
                if (choices[i].Same(driver.From)) choices.RemoveAt(i);
            driver.Next = driver.Flees ? AwayFromPlayer() : MathX.Pick(choices);
            driver.NextLane = CityLayout.LaneBetween(driver.To, driver.Next);
            driver.HasNext = true;
        }

        RoadNode AwayFromPlayer()
        {
            var player = game.Player.Human.Pos;
            var best = choices[0];
            for (int i = 1; i < choices.Count; i++)
            {
                var other = choices[i];
                float a = MathX.DistXZ(CityLayout.NodePosition(best), player) + MathX.Rand(20f);
                float b = MathX.DistXZ(CityLayout.NodePosition(other), player) + MathX.Rand(20f);
                if (!(a > b)) best = other;
            }
            return best;
        }

        public void Drive(Car car, float dt)
        {
            var d = car.Driver;
            if (!d.HasNext) PlanNext(d);
            float progress = d.Lane.Progress(car.X, car.Z), length = d.Lane.Length;
            bool turning = !d.NextLane.SameDirection(d.Lane);
            float toNextX = car.X - d.NextLane.X0, toNextZ = car.Z - d.NextLane.Z0;
            var next = d.NextLane;
            if (progress > length - 1.5f && toNextX * toNextX + toNextZ * toNextZ < 30f || progress > length + 16f)
            {
                d.From = d.To;
                d.To = d.Next;
                d.Lane = d.NextLane;
                d.HasNext = false;
                progress = d.Lane.Progress(car.X, car.Z);
                length = 1000f;
                turning = false;
            }

            float v = car.ForwardSpeed, targetX, targetZ;
            if (progress < length - 1f)
            {
                float ahead = Mathf.Min(progress + 6f + Mathf.Abs(v) * .35f, length + 2f);
                targetX = d.Lane.X0 + d.Lane.DirX * ahead;
                targetZ = d.Lane.Z0 + d.Lane.DirZ * ahead;
            }
            else
            {
                targetX = next.X0 + next.DirX * 1.5f;
                targetZ = next.Z0 + next.DirZ * 1.5f;
            }

            float wanted = d.Speed;
            if (turning && progress > length - 14f) wanted = Mathf.Min(wanted, d.Fast ? 8.5f : 4.6f);
            bool blocked = IsBlocked(car, v, d.Fast);
            if (d.PanicTime > 0f)
            {
                d.PanicTime -= dt;
                wanted = 14f;
            }
            if (d.Fast && blocked) blocked = MathX.Chance(.2f);

            float steering = SteerTo(car, targetX, targetZ);
            float throttle = blocked ? (v > .4f ? -1f : 0f) : Mathf.Clamp((wanted - v) * .45f, -1f, 1f);
            if (blocked && v < 1f)
            {
                d.StuckTime += dt;
                if (d.StuckTime > 3.5f && !d.Honked && MathX.DistXZ(game.Player.Human.Pos, car.X, car.Z) < 30f)
                {
                    d.Honked = true;
                    game.Audio.Horn(car.Position);
                }
            }
            else
            {
                d.StuckTime = Mathf.Max(0f, d.StuckTime - dt);
                d.Honked = false;
            }

            // against a wall: back up a little with the wheel turned the other way
            if (Mathf.Abs(v) < .6f && !blocked)
            {
                d.JamTime += dt;
                if (d.JamTime > 2.2f) d.BackTime = 1.2f;
            }
            else d.JamTime = 0f;
            if (d.BackTime > 0f)
            {
                d.BackTime -= dt;
                throttle = -.8f;
                steering = -steering;
            }
            car.SetControls(throttle, steering, 0f);
        }

        /// <summary>Something stands on the next few metres of road.</summary>
        bool IsBlocked(Car car, float v, bool fast)
        {
            float reach = 3.6f + Mathf.Max(0f, v) * (fast ? .35f : .95f);
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var other = cars[i];
                if (other == car) continue;
                var local = car.ToLocal(other.X, other.Z);
                if (local.y <= 1f || local.y >= reach + 3.4f || Mathf.Abs(local.x) >= 1.75f) continue;
                if (Mathf.Cos(other.Yaw - car.Yaw) < -.5f && Mathf.Abs(local.x) > 1.2f) continue; // oncoming, passes by
                return true;
            }
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
            {
                var h = humans[i];
                if (h.Dead || h.Car != null) continue;
                var local = car.ToLocal(h.Pos.x, h.Pos.z);
                if (local.y > 1f && local.y < reach + 2f && Mathf.Abs(local.x) < 1.35f) return true;
            }
            return false;
        }
    }
}
