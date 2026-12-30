using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>How badly Ziya is wanted, and the patrol cars that come for him.</summary>
    public sealed class Police
    {
        public const int MaxStars = 5;
        static readonly int[] CarsPerStar = { 0, 1, 2, 3, 3, 4 };
        static readonly int[] MenPerStar = { 0, 2, 5, 7, 9, 11 };
        static readonly CarOptions PatrolCar = new CarOptions { Hp = 130f, Toughness = .45f };

        readonly Game game;
        readonly List<RoadNode> choices = new List<RoadNode>(4);
        float dispatchTimer;

        public float Heat;
        /// <summary>Seconds since a policeman last saw the player.</summary>
        public float Unseen = 99f;

        public int Stars => Mathf.Min(MaxStars, Mathf.FloorToInt(Heat + .001f));
        public bool LostSight => Unseen > 3f;

        public Police(Game game)
        {
            this.game = game;
        }

        public void Crime(float weight)
        {
            int before = Stars;
            Heat = Mathf.Clamp(Mathf.Max(Heat + weight, 1f), 0f, MaxStars);
            Unseen = 0f;
            if (Stars <= before) return;
            game.Audio.Star();
            game.Hud.Note("Polis peşinde");
        }

        /// <summary>A mission raises the alarm.</summary>
        public void Alarm(float heat)
        {
            Heat = heat;
            Unseen = 0f;
            game.Audio.Star();
        }

        public void Update(float dt)
        {
            int stars = Stars;
            if (stars == 0)
            {
                game.Audio.Siren(-1f);
                if (Heat > 0f) Heat = Mathf.Max(0f, Heat - dt * .05f);
                return;
            }

            bool seen = LookForPlayer(out float nearest);
            game.Audio.Siren(nearest);
            Unseen = seen ? 0f : Unseen + dt;
            if (Unseen > 13f)
            {
                Heat = Mathf.Floor(Heat) - .5f;
                Unseen = 5f;
                if (Heat < 1f)
                {
                    Heat = 0f;
                    game.Hud.Note("İzini kaybettirdin");
                }
            }

            dispatchTimer -= dt;
            if (dispatchTimer > 0f) return;
            dispatchTimer = 1.2f;
            int cars = CountPatrols(), men = game.People.CountAlive(HumanKind.Cop);
            if (cars < CarsPerStar[stars] && cars * 2 + men < MenPerStar[stars] && Unseen < 9f) SendPatrol();
        }

        bool LookForPlayer(out float nearest)
        {
            bool seen = false;
            float best = 1e9f;
            var player = game.Player.Human;
            var humans = game.People.Humans;
            for (int i = 0; i < humans.Count; i++)
            {
                var h = humans[i];
                if (h.Kind == HumanKind.Cop && !h.Dead && h.SeesTarget && MathX.DistXZ(h.Pos, player.Pos) < 55f) seen = true;
            }
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var c = cars[i];
                if (c.Driver == null || !c.Driver.Cop) continue;
                float d = MathX.DistXZ(player.Pos, c.X, c.Z);
                best = Mathf.Min(best, d);
                if (!seen && d < 50f && game.City.Collision.LineOfSight(new Vector3(c.X, 1.6f, c.Z), player.Eye)) seen = true;
            }
            nearest = best < 1e8f ? best : -1f;
            return seen;
        }

        int CountPatrols()
        {
            int count = 0;
            var cars = game.Fleet.Cars;
            for (int i = 0; i < cars.Count; i++)
                if (cars[i].Driver != null && cars[i].Driver.Cop) count++;
            return count;
        }

        /// <summary>A new car starts somewhere out of sight.</summary>
        void SendPatrol()
        {
            var player = game.Player.Human.Pos;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var from = game.Population.RandomNode();
                CityLayout.Neighbours(from, choices);
                var to = MathX.Pick(choices);
                var lane = CityLayout.LaneBetween(from, to);
                float x = (lane.X0 + lane.X1) * .5f, z = (lane.Z0 + lane.Z1) * .5f, d = MathX.DistXZ(player, x, z);
                if (d < 60f || d > 140f || game.Camera.InView(x, z) || game.Population.CarNear(x, z, 8f)) continue;
                var car = game.Fleet.Create(CarKind.Police, x, z, lane.Heading, PatrolCar);
                car.Driver = new Driver { Cop = true, Crew = 2, HasNode = true, Node = to };
                car.Vx = lane.DirX * 8f;
                car.Vz = lane.DirZ * 8f;
                return;
            }
        }

        /* ---------- driving ---------- */

        /// <summary>Chases the player: straight at him when he is in sight, over the junctions otherwise.</summary>
        public void Drive(Car car, float dt)
        {
            var d = car.Driver;
            var player = game.Player.Human;
            var prey = player.Car;
            float px = prey != null ? prey.X : player.Pos.x, pz = prey != null ? prey.Z : player.Pos.z;
            float distance = MathX.Hypot(px - car.X, pz - car.Z);
            car.SirenOn = Heat >= 1f;
            if (Heat < 1f)
            {
                BackToTraffic(car);
                return;
            }

            bool sees = game.City.Collision.LineOfSight(new Vector3(car.X, 1.6f, car.Z), new Vector3(px, 1.6f, pz));
            float targetX, targetZ;
            if (sees && distance < 48f)
            {
                targetX = px + (prey != null ? prey.Vx : player.Vel.x) * .45f;
                targetZ = pz + (prey != null ? prey.Vz : player.Vel.z) * .45f;
                d.HasNode = false;
            }
            else
            {
                if (!d.HasNode) SetNode(d, CityLayout.NearestNode(car.X, car.Z));
                if (MathX.DistXZ(CityLayout.NodePosition(d.Node), car.X, car.Z) < 9f) SetNode(d, NodeTowards(d.Node, px, pz));
                var node = CityLayout.NodePosition(d.Node);
                targetX = node.x;
                targetZ = node.z;
            }

            float steering = LaneDriver.SteerTo(car, targetX, targetZ), v = car.ForwardSpeed;
            bool preyStopped = prey == null || Mathf.Abs(prey.ForwardSpeed) < 3.5f;
            float wanted = prey != null ? Mathf.Min(20.5f, 10f + distance * .35f) : 14f;
            if (Mathf.Abs(steering) > .55f) wanted = Mathf.Min(wanted, 8f);
            if (preyStopped && distance < 17f)
            {
                wanted = 0f;
                if (Mathf.Abs(v) < 2.2f)
                {
                    LetCrewOut(car, dt);
                    return;
                }
            }

            float throttle = Mathf.Clamp((wanted - v) * .5f, -1f, 1f);
            float handbrake = Mathf.Abs(steering) > .8f && v > 9f ? 1f : 0f;
            if (Mathf.Abs(v) < .7f && wanted > 1f)
            {
                d.JamTime += dt;
                if (d.JamTime > 1.1f && FreeFromJam(car, distance)) return;
            }
            else d.JamTime = 0f;
            if (d.BackTime > 0f)
            {
                d.BackTime -= dt;
                throttle = -1f;
                steering = -steering;
            }
            car.SetControls(throttle, steering, handbrake);
        }

        static void SetNode(Driver d, in RoadNode node)
        {
            d.Node = node;
            d.HasNode = true;
        }

        RoadNode NodeTowards(in RoadNode from, float x, float z)
        {
            CityLayout.Neighbours(from, choices);
            var best = choices[0];
            float bestDistance = MathX.DistXZ(CityLayout.NodePosition(best), x, z);
            for (int i = 1; i < choices.Count; i++)
            {
                float d = MathX.DistXZ(CityLayout.NodePosition(choices[i]), x, z);
                if (d <= bestDistance)
                {
                    best = choices[i];
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>The hunt is over, so the car joins the traffic.</summary>
        void BackToTraffic(Car car)
        {
            var d = car.Driver;
            var node = CityLayout.NearestNode(car.X, car.Z);
            CityLayout.Neighbours(node, choices);
            LaneDriver.Enter(d, node, MathX.Pick(choices));
            d.Traffic = true;
            d.Cop = false;
            d.Speed = 8f;
            d.StuckTime = 0f;
        }

        void LetCrewOut(Car car, float dt)
        {
            var d = car.Driver;
            car.SetControls(0f, 0f, 1f);
            if (d.Crew > 0)
            {
                d.CrewTimer += dt;
                if (d.CrewTimer > .5f)
                {
                    d.CrewTimer = 0f;
                    var door = car.Door(d.Crew % 2 == 1 ? 1 : -1);
                    var gun = MathX.Chance(.25f) && Stars > 2 ? GunKind.Tommy : GunKind.Revolver;
                    game.People.Spawn(HumanKind.Cop, HumanTypes.Cop, door.x, door.z, car.Yaw, gun).Hp = 80f;
                    d.Crew--;
                    game.Audio.Door();
                }
            }
            if (d.Crew > 0) return;
            car.Driver = null;
            car.Keep = false;
            car.Lights = true;
            car.SirenOn = true;
        }

        /// <summary>Backs out of a corner; gives the car up when it never gets free. Returns true when nobody drives any more.</summary>
        bool FreeFromJam(Car car, float distance)
        {
            var d = car.Driver;
            d.BackTime = 1.1f;
            d.JamTime = 0f;
            d.JamCount++;
            if (d.JamCount % 3 == 0) SetNode(d, CityLayout.NearestNode(car.X, car.Z));
            if (d.JamCount <= 7 || distance <= 45f || game.Camera.InView(car.X, car.Z)) return false;
            car.Keep = false;
            car.Driver = null;
            car.Parked = true;
            car.SetControls(0f, 0f, 1f);
            return true;
        }
    }
}
