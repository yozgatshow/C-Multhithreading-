using UnityEngine;

namespace LazZiya
{
    /// <summary>Fixed data of a weapon.</summary>
    public sealed class GunSpec
    {
        public string Name;
        public float Interval;    // seconds between shots
        public float Damage;
        public float Spread;
        public int Magazine;

        static readonly GunSpec Tommy = new GunSpec { Name = "Tommy Gun", Interval = .1f, Damage = 17f, Spread = .021f, Magazine = 50 };
        static readonly GunSpec Revolver = new GunSpec { Name = "Altıpatlar", Interval = .36f, Damage = 42f, Spread = .007f, Magazine = 6 };

        public static GunSpec Of(GunKind kind) => kind == GunKind.Tommy ? Tommy : Revolver;
    }

    /// <summary>Loaded and spare rounds of one weapon.</summary>
    public sealed class AmmoCount
    {
        public int Loaded, Spare;

        public AmmoCount(int loaded, int spare)
        {
            Loaded = loaded;
            Spare = spare;
        }
    }

    /// <summary>Ziya's ammunition.</summary>
    public sealed class Arsenal
    {
        public readonly AmmoCount Tommy = new AmmoCount(50, 150);
        public readonly AmmoCount Revolver = new AmmoCount(6, 60);

        public AmmoCount Of(GunKind kind) => kind == GunKind.Tommy ? Tommy : Revolver;

        /// <summary>Full magazines and a sensible reserve for a new mission.</summary>
        public void Prepare()
        {
            Tommy.Loaded = GunSpec.Of(GunKind.Tommy).Magazine;
            Revolver.Loaded = GunSpec.Of(GunKind.Revolver).Magazine;
            Tommy.Spare = Mathf.Max(Tommy.Spare, 150);
            Revolver.Spare = Mathf.Max(Revolver.Spare, 36);
        }

        public void Buy()
        {
            Tommy.Spare += 150;
            Revolver.Spare += 36;
        }

        /// <summary>Moves rounds from the pocket into the magazine.</summary>
        public void Refill(GunKind kind)
        {
            var ammo = Of(kind);
            int count = Mathf.Min(GunSpec.Of(kind).Magazine - ammo.Loaded, ammo.Spare);
            ammo.Loaded += count;
            ammo.Spare -= count;
        }
    }
}
