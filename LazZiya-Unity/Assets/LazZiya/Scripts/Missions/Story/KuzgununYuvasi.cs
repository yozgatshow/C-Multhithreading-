using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Mission 5: through the park to the hotel, down with Kuzgun Remzi.</summary>
    public sealed class KuzgununYuvasi : Mission
    {
        public KuzgununYuvasi(Game game) : base(game) { }

        public override string Title => "Kuzgun’un yuvası";
        public override MoodKind Mood => MoodKind.Night;
        public override int Reward => 5000;

        public override IEnumerator Run()
        {
            yield return Page("pusu", "Son hesap",
                "Kuzgun Remzi otelin üst katında, parkın tam karşısında. Bütün adamlarını kapıya yığmış.\n\nZiya deftere son satırı kendi eliyle yazdı: “Tahsil edilecek.”",
                "Parka git");
            game.Player.GiveOwnCar(false);
            Vector3 park = Places.Park.Pos, hotel = Places.Hotel.Pos;
            yield return GoTo(Offset(park, 0f, -27f), "Parkın güney kapısına git", 9f);
            Allies(3, park.x, park.z - 24f);
            Hud.Say("Adamın", "Hazırız patron. Ağaçların arasından gideriz.", 3.5f);

            var guards = Ambush(park, GunKind.Revolver, GunKind.Tommy, (-9f, 6f), (9f, 6f), (-4f, 14f), (5f, 14f), (0f, 20f));
            foreach (var h in guards)
            {
                h.Alert = false;
                h.HoldRange = 24f;
            }
            yield return GoTo(Offset(park, 0f, -15f), "Parka gir", 7f, true);
            if (Ziya.Weapon == GunKind.None) game.Player.SelectGun(GunKind.Tommy);
            yield return Defeat(guards, "Parkı temizle");

            Hud.Say("Remzi", "Laz! Buraya kadar geldin, geri dönüş yok!", 4f);
            var last = Ambush(hotel, GunKind.Tommy, GunKind.Revolver, (-9f, 0f), (-4f, -1f), (5f, -1f), (10f, 0f));
            var remzi = game.People.Spawn(HumanKind.Gang, HumanTypes.Boss, hotel.x, hotel.z, MathX.Pi, GunKind.Tommy);
            remzi.Hp = 420f;
            remzi.Alert = true;
            remzi.IsBoss = true;
            Cast.Add(remzi);
            last.Insert(0, remzi);
            yield return Defeat(last, "Kuzgun Remzi’yi indir");
            yield return Wait(1.6f);

            yield return Page("don", "Don Zöboslai",
                "Kuzgunların tabelası sabah indi. Esnaf dükkânını erken açtı, kimse kapısını kilitlemedi.\n\nSicilya’dan ambarda gelen çocuk koltuğuna oturdu, kedisini kucağına aldı. Şehir artık onun.",
                "Şehre dön");
            Hud.Note("Hikâye bitti. Karaliman artık senin.", 6f);
        }
    }
}
