using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Keeps the streets around the player alive and forgets everything that is far away.</summary>
    public sealed class Population
    {
        const float Interval = .35f;

        static readonly string[] Passers = { HumanTypes.Man, HumanTypes.Man, HumanTypes.Gent, HumanTypes.Woman, HumanTypes.Woman };

        readonly Game game;
        readonly List<ParkingSlot> slots = CityLayout.BuildParkingSlots();
        readonly List<RoadNode> choices = new List<RoadNode>(4);
        float timer;

        public Population(Game game)
        {
            this.game = game;
        }

        public void Update(float dt)
        {
            timer -= dt;
            if (timer > 0f) return;
            timer = Interval;
            var player = game.Player.Human;
            Vector3 center = player.Car != null ? player.Car.Position : player.Pos;
            ForgetPeople(player, center);
            AddPassers(center);
            ForgetCars(player, center);
            AddTraffic(center);
            AddParkedCar(center);
        }

        public RoadNode RandomNode() => new RoadNode((int)MathX.Rand(CityLayout.Columns + 1), (int)MathX.Rand(CityLayout.Rows + 1));

        public bool CarNear(float x, float z, float distance)
        {
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
                if (MathX.Hypot(cars[i].X - x, cars[i].Z - z) < distance) return true;
            return false;
        }

        float Crowd => game.Settings.Profile.Crowd;
        bool IsNight => game.Atmosphere.Night > .9f;

        /* ---------- people ---------- */

        void ForgetPeople(Human player, Vector3 center)
        {
            var humans = game.People.Humans;
            for (int i = humans.Count - 1; i >= 0; i--)
            {
                var h = humans[i];
                if (h == player || h.Car != null) continue;
                float d = MathX.DistXZ(h.Pos, center);
                float far = h.Kind == HumanKind.Civilian ? 95f : h.Kind == HumanKind.Cop ? 110f : 9e9f;
                bool cold = h.Dead && game.Clock > h.RemoveAt;
                if (cold && !game.Camera.InView(h.Pos.x, h.Pos.z) || h.Dead && game.Clock > h.RemoveAt + 20f || d > far && !h.Keep) game.People.Remove(h);
            }
        }

        void AddPassers(Vector3 center)
        {
            if (game.People.CountAlive(HumanKind.Civilian) >= MathX.Round((IsNight ? 9 : 15) * Crowd)) return;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int column = Mathf.Clamp(Mathf.FloorToInt(center.x / CityLayout.Pitch + CityLayout.Columns * .5f + MathX.Rand(-1.4f, 1.4f)), 0, CityLayout.Columns - 1);
                int row = Mathf.Clamp(Mathf.FloorToInt(-center.z / CityLayout.Pitch + CityLayout.Rows * .5f + MathX.Rand(-1.4f, 1.4f)), 0, CityLayout.Rows - 1);
                float s = MathX.Rand(CityLayout.RingLength);
                var spot = CityLayout.Ring(column, row, s);
                float d = MathX.DistXZ(spot.Pos, center);
                if (d < 24f || d > 80f || d < 60f && game.Camera.InView(spot.Pos.x, spot.Pos.z)) continue;
                var h = game.People.Spawn(HumanKind.Civilian, MathX.Pick(Passers), spot.Pos.x, spot.Pos.z, spot.Yaw);
                h.Ring = new RingWalk { Column = column, Row = row, S = s, Direction = MathX.Side(), Speed = MathX.Rand(1.05f, 1.65f) };
                return;
            }
        }

        /* ---------- cars ---------- */

        void ForgetCars(Human player, Vector3 center)
        {
            var cars = game.Fleet.Cars;
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var c = cars[i];
                if (c.Keep || c == player.Car) continue;
                float d = MathX.DistXZ(center, c.X, c.Z);
                if (d > 135f || c.Driver != null && c.Driver.StuckTime > 9f && d > 25f && !game.Camera.InView(c.X, c.Z) || c.Dead && d > 70f) game.Fleet.Remove(c);
            }
        }

        void AddTraffic(Vector3 center)
        {
            var cars = game.Fleet.Cars;
            int count = 0;
            for (int i = 0; i < cars.Count; i++)
                if (cars[i].Driver != null && cars[i].Driver.Traffic) count++;
            if (count >= MathX.Round((IsNight ? 6 : 9) * Crowd)) return;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                var from = RandomNode();
                CityLayout.Neighbours(from, choices);
                var to = MathX.Pick(choices);
                var lane = CityLayout.LaneBetween(from, to);
                float t = MathX.Rand(.1f, .8f), x = MathX.Mix(lane.X0, lane.X1, t), z = MathX.Mix(lane.Z0, lane.Z1, t), d = MathX.DistXZ(center, x, z);
                if (d < 48f || d > 125f || game.Camera.InView(x, z) || CarNear(x, z, 9f)) continue;
                var car = game.Fleet.Create(MathX.Chance(.16f) ? CarKind.Truck : CarKind.TownCar, x, z, lane.Heading);
                car.Driver = new Driver { Traffic = true, Speed = MathX.Rand(7f, 9.5f) };
                LaneDriver.Enter(car.Driver, from, to);
                car.Vx = lane.DirX * 6f;
                car.Vz = lane.DirZ * 6f;
                return;
            }
        }

        /// <summary>Fills the nearest free kerb place that the player is not looking at.</summary>
        void AddParkedCar(Vector3 center)
        {
            var cars = game.Fleet.Cars;
            int count = 0;
            for (int i = 0; i < cars.Count; i++)
                if (cars[i].Parked) count++;
            if (count >= MathX.Round(9 * Crowd)) return;
            ParkingSlot best = null;
            float bestDistance = 1e9f;
            foreach (var slot in slots)
            {
                if (game.Clock < slot.ReservedUntil) continue;
                float d = MathX.DistXZ(slot.Pos, center);
                if (d < 34f || d > 85f || d > bestDistance || IsTaken(slot) || d < 60f && game.Camera.InView(slot.Pos.x, slot.Pos.z)) continue;
                bestDistance = d;
                best = slot;
            }
            if (best == null) return;
            var parked = game.Fleet.Create(best.Index % 7 == 3 ? CarKind.Truck : CarKind.TownCar, best.Pos.x, best.Pos.z, best.Yaw);
            parked.Parked = true;
            parked.ParkingSlot = best.Index;
            best.ReservedUntil = game.Clock + 40f;
        }

        bool IsTaken(ParkingSlot slot)
        {
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
                if (cars[i].ParkingSlot == slot.Index || MathX.Hypot(cars[i].X - slot.Pos.x, cars[i].Z - slot.Pos.z) < 5.5f) return true;
            return false;
        }
    }
}
