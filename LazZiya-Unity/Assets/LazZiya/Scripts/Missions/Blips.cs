using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>A marked spot, person or car. Shown on the maps and, for destinations, as a light column in the street.</summary>
    public sealed class Blip
    {
        public Vector3 Spot;
        public Human Human;
        public Car Car;
        public Color Color;
        public bool Hidden;
        public GameObject Beacon;

        public bool IsDestination => Beacon != null;
        public Vector3 Position => Human != null ? Human.Pos : Car != null ? Car.Position : Spot;
    }

    /// <summary>All current markers.</summary>
    public sealed class Blips
    {
        public static readonly Color Red = Palette.Rgb(0xd23a3f), Amber = Palette.Rgb(0xe0a43a), Steel = Palette.Rgb(0x9fb4c4);
        public static readonly Color Green = Palette.Rgb(0x7fae86), Brass = Palette.Rgb(0xc9a562), Dust = Palette.Rgb(0x8a7a5a);

        public readonly List<Blip> All = new List<Blip>();
        readonly BeaconPool beacons;

        public Blips(BeaconPool beacons)
        {
            this.beacons = beacons;
        }

        public Blip Add(Vector3 spot) => Add(new Blip { Spot = spot, Color = Red }, true);
        public Blip Add(Vector3 spot, Color color) => Add(new Blip { Spot = spot, Color = color }, false);
        public Blip Add(Car car) => Add(new Blip { Car = car, Color = Red }, true);
        public Blip Add(Car car, Color color) => Add(new Blip { Car = car, Color = color }, false);
        public Blip Add(Human human, Color color) => Add(new Blip { Human = human, Color = color }, false);

        Blip Add(Blip blip, bool beacon)
        {
            if (beacon) blip.Beacon = beacons.Take(blip.Car != null ? new Vector3(.45f, .55f, .45f) : Vector3.one);
            All.Add(blip);
            Place(blip);
            return blip;
        }

        public void Remove(Blip blip)
        {
            if (blip == null) return;
            All.Remove(blip);
            beacons.Return(blip.Beacon);
            blip.Beacon = null;
        }

        public void Clear()
        {
            for (int i = All.Count - 1; i >= 0; i--) Remove(All[i]);
        }

        static void Place(Blip blip)
        {
            var p = blip.Position;
            blip.Beacon?.transform.SetPositionAndRotation(new Vector3(p.x, blip.Car != null ? 2.75f : 1.45f, p.z), Quaternion.identity);
        }

        /// <summary>Beacons follow their target; they fade when the player reaches them or the camera gets close.</summary>
        public void Update(Vector3 player, Vector3 camera)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var blip = All[i];
                if (blip.Beacon == null) continue;
                Place(blip);
                var at = blip.Position;
                float reached = MathX.SStep(2.2f, 2.8f, MathX.DistXZ(at, player));
                beacons.Shine(blip.Beacon, reached * BeaconPool.SeenFrom(MathX.DistXZ(at, camera), blip.Beacon.transform.localScale.x));
            }
        }
    }
}
