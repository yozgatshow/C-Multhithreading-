using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Mission 1: drive to the restaurant, then save the street of Yusuf Usta.</summary>
    public sealed class VeresiyeDefteri : Mission
    {
        public VeresiyeDefteri(Game game) : base(game) { }

        public override string Title => "Veresiye defteri";
        public override MoodKind Mood => MoodKind.Dusk;
        public override int Reward => 400;

        public override IEnumerator Run()
        {
            yield return Page("kulup", "Karaliman, 1934",
                "Sicilya’da doğdu, çocuk yaşta bir takanın ambarında bu limana geldi. Karadenizli tayfa ona “Laz Ziya” dedi, ad öyle kaldı. Zöboslai soyadını ise kimse iki kere sormadı.\n\nBu gece mahalleden haber var: Kuzgunlar esnaftan haraç topluyor.",
                "Sokağa çık");

            Hud.SetObjective("Arabana bin");
            var mark = game.Blips.Add(game.Player.GiveOwnCar(false));
            try
            {
                yield return Until(() => Ziya.Car != null);
            }
            finally
            {
                game.Blips.Remove(mark);
            }
            Hud.Note(Touch ? "Sol başparmak direksiyon, sağda gaz ve fren" : "W A S D sürüş, Boşluk el freni, E inip binmek", 5f);

            var restaurant = Places.Restaurant.Pos;
            yield return GoTo(Offset(restaurant, 0f, 3.5f), "Lokantacıyla konuş", 7f);
            Bystander(HumanTypes.Man, restaurant.x, restaurant.z - .6f, 0f);
            Hud.Say("Lokantacı", "Ziya Bey, kasayı boşalttılar. Yusuf Usta’nın sokağına gittiler!", 5f);
            yield return Wait(2.5f);

            var street = new Vector3(CityLayout.BlockX(4) - 8f, 0f, CityLayout.BlockZ(3) - CityLayout.Block * .5f - 2.4f);
            var gang = new List<Human>
            {
                Gangster(street.x - 3f, street.z - .4f, GunKind.Revolver),
                Gangster(street.x + 3f, street.z, GunKind.Revolver),
                Gangster(street.x + 7f, street.z + .4f, GunKind.Tommy)
            };
            foreach (var h in gang) h.HoldRange = 17f;
            var woman = Bystander(HumanTypes.Woman, street.x - .4f, street.z + 1.2f, MathX.Pi, true);
            var yusuf = Bystander(HumanTypes.Man, street.x + .8f, street.z + 1.3f, MathX.Pi, true);

            yield return GoTo(street, "Yusuf Usta’nın sokağına yetiş", 26f);
            Hud.Say("Kuzgun", "Bak hele, Laz Ziya gelmiş!", 3f);
            if (Ziya.Weapon == GunKind.None) game.Player.SelectGun(GunKind.Tommy);
            Hud.Note(Touch ? "ATEŞ’e basılı tut, hedefi kendisi bulur" : "Sol tık ateş, sağ tık nişan, R şarjör", 5f);
            yield return Defeat(gang, "Kuzgunları temizle");
            woman.Pose = yusuf.Pose = HumanPoseKind.Normal;

            var bag = PlaceBag(street.x + 5f, street.z);
            yield return GoTo(Offset(street, 5f, 0f), "Para kesesini al", 1.8f, true);
            Collect(bag);
            game.Audio.Cash();
            yield return Wait(.6f);

            yield return Page("mahalle", "Paranın yeri belli",
                "Ziya keseyi açtı, sokağın ortasında saydı. Kuruşu kuruşuna. Sonra hepsini Yusuf Usta’nın avucuna bıraktı.\n\n“Bu mahallede bir tek ben veresiye yazarım,” dedi. “Onu da sormam.”",
                "Devam");
            Hud.Say("Yusuf Usta", "Allah senden razı olsun Ziya Bey.", 4f);
        }
    }
}
