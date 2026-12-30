using System.Collections;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Mission 4: stop the fleeing accountant and bring the ledger home.</summary>
    public sealed class Muhasebeci : Mission
    {
        public Muhasebeci(Game game) : base(game) { }

        public override string Title => "Muhasebeci";
        public override MoodKind Mood => MoodKind.Dusk;
        public override int Reward => 1500;

        public override IEnumerator Run()
        {
            yield return Page("kulup", "Kayıp defter",
                "Kulübün muhasebecisi bu sabah işe gelmedi. Defter de gelmedi.\n\nKuzgunların arabasıyla şehirden çıkmaya çalışıyor. Defter geri gelecek.",
                "Peşine düş");
            game.Player.GiveOwnCar(false);
            var club = Places.Club.Pos;
            var from = CityLayout.NearestNode(club.x + 71f, club.z);
            var to = new RoadNode(Mathf.Min(CityLayout.Columns, from.X + 1), from.Row);
            var lane = CityLayout.LaneBetween(from, to);
            var car = game.Fleet.Create(CarKind.TownCar, lane.X0 + 6f, lane.Z0, lane.Heading,
                new CarOptions { Hp = 170f, GangPaint = true, Toughness = .35f, TopSpeed = 19f, Softness = 1.25f });
            car.Keep = true;
            car.Lights = true;
            SpecialCar = car;

            Hud.SetObjective("Arabana bin");
            var mark = game.Blips.Add(car, Blips.Amber);
            game.Missions.Route = mark;
            game.Missions.Quarry = car;
            try
            {
                yield return Until(() => Ziya.Car != null);
                var driver = new Driver { Fast = true, Flees = true, Speed = 14.5f };
                LaneDriver.Enter(driver, from, to);
                car.Driver = driver;
                Hud.Note(Touch ? "Arabadayken de ATEŞ edebilirsin" : "Arabadan da sol tıkla ateş edebilirsin", 4f);
                game.Missions.SetTense(true);
                Hud.SetObjective("Muhasebecinin arabasını durdur");
                float tooFar = 0f, last = game.Clock;
                yield return Until(() =>
                {
                    float d = MathX.DistXZ(Ziya.Pos, car.X, car.Z), dt = game.Clock - last;
                    last = game.Clock;
                    if (car.Driver != null) car.Driver.Speed = d > 55f ? 10.5f : d > 30f ? 13f : 15.5f;
                    tooFar = d > 165f ? tooFar + dt : 0f;
                    if (tooFar > 8f) Fail("Muhasebeci kaçtı");
                    return car.Hp < 45f || car.Dead;
                });
            }
            finally
            {
                game.Blips.Remove(mark);
                game.Missions.Route = null;
                game.Missions.Quarry = null;
                game.Missions.SetTense(false);
            }

            car.Driver = null;
            car.SetControls(0f, 0f, 1f);
            yield return Until(() => Mathf.Abs(car.ForwardSpeed) < .6f || car.Dead);
            car.Hp = Mathf.Max(car.Hp, 1f);
            var spot = car.Door();
            bool alive = !car.Dead;
            if (alive) Bystander(HumanTypes.Gent, spot.x, spot.z, car.Yaw, true);
            game.City.Collision.PushOut(ref spot, .5f);
            var bag = PlaceBag(spot.x + .6f, spot.z - .6f);
            yield return GoTo(spot, "Arabadan in, defteri al", 2.6f, true);
            Collect(bag);
            Hud.Say("Muhasebeci", alive ? "Beni zorladılar Ziya Bey! Remzi’nin yeri otelde, bütün adamları orada!" : "...", 5f);
            yield return Wait(1f);
            yield return GoTo(Offset(club, 0f, -4f), "Defteri kulübe götür", 8f);
            car.Keep = false;
        }
    }
}
