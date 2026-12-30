using System.Collections;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Mission 3: bring the truck from the quay to the club, against the clock and the police.</summary>
    public sealed class KacakYuk : Mission
    {
        const float TimeLimit = 170f;

        public KacakYuk(Game game) : base(game) { }

        public override string Title => "Kaçak yük";
        public override MoodKind Mood => MoodKind.Day;
        public override int Reward => 1200;

        public override IEnumerator Run()
        {
            yield return Page("kulup", "Gemi geldi",
                "Gemi sabaha karşı yanaştı. Kasalarda zeytinyağı yazıyor, kimse açıp bakmadı.\n\nKamyonu rıhtımdan al, kulübe getir. Polis limanın çıkışını tuttu.",
                "Rıhtıma git");
            game.Player.GiveOwnCar(false);
            var dock = Places.Dock.Pos;
            var truck = game.Fleet.Create(CarKind.Truck, dock.x, dock.z + 2f, MathX.HalfPi, new CarOptions { Hp = 230f, Toughness = .5f });
            truck.Keep = true;
            SpecialCar = truck;

            Hud.SetObjective("Rıhtımdaki kamyona bin");
            var mark = game.Blips.Add(truck);
            game.Missions.Route = mark;
            try
            {
                yield return Until(() =>
                {
                    if (truck.Dead) Fail("Kamyon yandı");
                    return Ziya.Car == truck;
                });
            }
            finally
            {
                game.Blips.Remove(mark);
                game.Missions.Route = null;
            }

            game.Police.Alarm(2f);
            Hud.Say("Kaptan", "Bas gaza Ziya! Kokuyu aldılar!", 3.5f);
            game.Missions.SetTense(true);
            float end = game.Clock + TimeLimit;
            var club = Places.Club;
            var goal = new Vector3(club.Pos.x, 0f, club.FrontZ - 8f);
            mark = game.Blips.Add(goal);
            game.Missions.Route = mark;
            try
            {
                yield return Until(() =>
                {
                    float left = end - game.Clock;
                    bool driving = Ziya.Car == truck;
                    Hud.SetTimer(Mathf.Max(0f, left));
                    Hud.SetObjective(driving ? "Yükü kulübe yetiştir" : "Kamyona geri dön");
                    if (game.Police.Heat < 1.5f) game.Police.Heat = 2f;
                    if (truck.Dead) Fail("Kamyon yandı");
                    if (left < 0f) Fail("Çok geç kaldın");
                    return driving && MathX.DistXZ(goal, truck.X, truck.Z) < 8f && Mathf.Abs(truck.ForwardSpeed) < 9f;
                });
            }
            finally
            {
                game.Blips.Remove(mark);
                game.Missions.Route = null;
                Hud.SetTimer(-1f);
                game.Missions.SetTense(false);
            }
            game.Police.Heat = 0f;
            truck.Keep = false;
            Hud.Say("Kapıcı", "Yük tamam. Arka kapıdan içeri, polis bir şey görmedi.", 4f);
            yield return Wait(1.5f);
        }
    }
}
