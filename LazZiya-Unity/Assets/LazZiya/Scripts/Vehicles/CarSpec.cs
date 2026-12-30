using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    public enum CarKind
    {
        Sedan,      // Ziya's own car, detailed, with see-through glass
        TownCar,
        Police,
        Truck
    }

    /// <summary>Optional differences of a single car.</summary>
    public sealed class CarOptions
    {
        public float Hp = 100f;
        /// <summary>Share of crash damage that gets through.</summary>
        public float Toughness = 1f;
        /// <summary>Multiplier for bullets.</summary>
        public float Softness = 1f;
        public float TopSpeed;
        public bool GangPaint;

        public static readonly CarOptions Default = new CarOptions();
    }

    /// <summary>Who sits behind the wheel. The player shares one instance; everybody else drives by plan.</summary>
    public sealed class Driver
    {
        public static readonly Driver Player = new Driver();

        // ordinary traffic and the fleeing accountant follow lanes
        public bool Traffic;
        public bool Fast;
        public bool HasLane;
        public RoadNode From, To, Next;
        public bool HasNext;
        public Lane Lane, NextLane;
        public float Speed;
        public float StuckTime, JamTime, BackTime, PanicTime;
        public bool Honked;
        /// <summary>Chooses the junction that leads away from the player.</summary>
        public bool Flees;

        // police
        public bool Cop;
        public int Crew;
        public float CrewTimer;
        public bool HasNode;
        public RoadNode Node;
        public int JamCount;
    }

    /// <summary>Paint and light materials, shared by all cars.</summary>
    public sealed class CarMaterials
    {
        static readonly int[] TownColors = { 0x0a0b0d, 0x0a0b0d, 0x3a0d10, 0x12241c, 0x141d30, 0x3a3024, 0x2a2c30, 0x4a4436 };

        public readonly Material Player, Police, Gang, Truck, Burnt;
        public readonly Material Trim, Glass, GlassDark, LightFront, LightFrontOn, LightRear, LightRearOn;
        readonly Material[] town;

        public CarMaterials()
        {
            town = new Material[TownColors.Length];
            for (int i = 0; i < town.Length; i++) town[i] = Paint(TownColors[i]);
            Player = Paint(0x060708);
            Police = Paint(0x0b1020);
            Gang = Paint(0x1d1712);
            Truck = Paint(0x26382f);
            Burnt = ResourceBank.Material("PaintBurnt");
            Trim = ResourceBank.Material("Trim");
            Glass = ResourceBank.Material("Glass");
            GlassDark = ResourceBank.Material("GlassDark");
            LightFront = ResourceBank.Material("LightF");
            LightFrontOn = ResourceBank.Material("LightFOn");
            LightRear = ResourceBank.Material("LightR");
            LightRearOn = ResourceBank.Material("LightROn");
        }

        static Material Paint(int color)
        {
            var paint = ResourceBank.MaterialCopy("Paint");
            if (paint != null) paint.SetColor(ShaderIds.BaseColor, Palette.Rgb(color));
            return paint;
        }

        public Material PaintFor(CarKind kind, CarOptions options)
        {
            switch (kind)
            {
                case CarKind.Sedan: return Player;
                case CarKind.Police: return Police;
                case CarKind.Truck: return Truck;
                default: return options.GangPaint ? Gang : MathX.Pick(town);
            }
        }
    }
}
