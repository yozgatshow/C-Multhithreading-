using System.Collections;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Mission 2: an ambush in the harbour yard, two waves, then away from the police.</summary>
    public sealed class DepodaPusu : Mission
    {
        public DepodaPusu(Game game) : base(game) { }

        public override string Title => "Depoda pusu";
        public override MoodKind Mood => MoodKind.Night;
        public override int Reward => 800;

        public override IEnumerator Run()
        {
            yield return Page("kulup", "Telefon",
                "Kuzgunlar liman deposunda mal indiriyormuş. İhbar fazla temiz, fazla kolay. Ziya yine de şapkasını aldı.\n\nİki adamın seni orada bekliyor. Mermini tam al.",
                "Limana sür");
            game.Player.GiveOwnCar(false);
            var yard = Places.Yard.Pos;
            yield return GoTo(Offset(yard, 0f, -17f), "Liman deposuna git", 9f);
            var men = Allies(2, yard.x, yard.z - 16f);
            yield return GoTo(Offset(yard, 0f, -6f), "Depo avlusuna gir", 5.5f, true);

            yield return Page("pusu", "Pusu",
                "Işıklar bir anda yandı. Avlunun dört yanında namlu parladı.\n\n“Hoş geldin Laz,” dedi biri karanlıktan.",
                "Çatışmaya gir");
            if (Ziya.Weapon == GunKind.None) game.Player.SelectGun(GunKind.Tommy);
            var first = Ambush(Offset(yard, 0f, 10f), GunKind.Revolver, GunKind.Tommy, (-16f, -2f), (-6f, 1f), (6f, -1f), (17f, -3f));
            yield return Defeat(first, "Pusuyu kır");
            Hud.Say("Ziya", "Bitmedi. Arkada daha var.", 3f);
            yield return Wait(1.6f);
            var second = Ambush(Offset(yard, 0f, 11f), GunKind.Tommy, GunKind.Revolver, (-20f, 1f), (-10f, 0f), (0f, 2f), (11f, 0f), (20f, -1f));
            yield return Defeat(second, "İkinci dalga");

            game.Police.Alarm(2f);
            Hud.Say("Adamın", "Patron, siren sesi! Sen git, biz dağılırız.", 4f);
            yield return Wait(2f);
            Dismiss(men);
            yield return LosePolice("Polisten kurtul");
            yield return GoTo(Offset(Places.Club.Pos, 0f, -4f), "Kulübe dön", 8f);
        }
    }
}
