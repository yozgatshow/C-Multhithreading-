using System;
using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry.Models
{
    /// <summary>
    /// The fixed half of the rig in the frame of the joint: angle dial, bracket, gearbox and motor. It stands on a surface
    /// <see cref="JointHeight"/> below the joint and keeps clear of the plane in which the arm swings.
    /// </summary>
    public static class TestStandModel
    {
        /// <summary>Joint axis above the bench top, m.</summary>
        public const float JointHeight = 0.32f;

        /// <summary>Front of the base plate, measured from the plane of the arm, m.</summary>
        public const float BaseFront = 0.060f;

        /// <summary>Where the motor cable leaves the motor.</summary>
        public static readonly Vector3 MotorConnector = new Vector3(0.0f, 0.066f, 0.262f);

        private const float DialFront = 0.036f;
        private const float DialRadius = 0.150f;
        private const float PlateFront = 0.060f;
        private const float PlateBack = 0.072f;
        private const float GearboxBack = 0.142f;
        private const float MotorBack = 0.285f;

        public static Model Create()
        {
            var model = new Model();
            AddDial(model);
            AddBracket(model);
            AddDrive(model);
            return model;
        }

        private static void AddDial(Model model)
        {
            var holes = new List<IReadOnlyList<Vector2>> { Polygon.Regular(48, 0.034f) };
            model[Finish.PowderCoatGraphite].AddExtrusion(Polygon.Regular(128, DialRadius), DialFront, DialFront + 0.003f, holes);
            for (int degrees = 0; degrees < 360; degrees += 5)
            {
                bool major = degrees % 30 == 0;
                float inner = major ? DialRadius - 0.020f : degrees % 15 == 0 ? DialRadius - 0.014f : DialRadius - 0.009f;
                Finish finish = degrees == 0 ? Finish.SafetyOrange : Finish.WhitePrint;
                double angle = degrees * Math.PI / 180.0;
                var direction = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
                model[finish].AddExtrusion(
                    Polygon.Capsule(inner * direction, (DialRadius - 0.003f) * direction, major ? 0.0009f : 0.0005f, 3),
                    DialFront - 0.0003f,
                    DialFront);

                // Numbers only where the arm normally works, in the ±90° range of the target.
                if (major && direction.X > -0.001f)
                {
                    int shown = degrees > 180 ? degrees - 360 : degrees;
                    const float Height = 0.0085f;
                    Vector2 centre = (DialRadius - 0.032f) * direction;
                    model[Finish.WhitePrint].AddText(
                        shown.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        new Vector3(centre.X, centre.Y - 0.5f * Height, DialFront),
                        Height,
                        0.0012f,
                        0.0003f,
                        TextAlignment.Centre);
                }
            }

            // Bearing housing between dial and bracket.
            model[Finish.AnodisedBlack].AddLathe(
                new[] { new Vector2(0.056f, DialFront + 0.003f), new Vector2(0.056f, PlateFront) }, 72);
            foreach (Vector2 position in Polygon.CirclePositions(4, 0.045f, 0.25 * Math.PI))
            {
                ArmModel.AddFrontScrew(model, model[Finish.BlackOxideSteel], position, DialFront, 0.005f);
            }
        }

        private static void AddBracket(Model model)
        {
            const float BasePlate = 0.012f;
            const float Width = 0.170f;
            float bottom = -JointHeight;
            var outline = new List<Vector2>
            {
                new Vector2(-0.5f * Width, bottom + BasePlate), new Vector2(0.5f * Width, bottom + BasePlate),
                new Vector2(0.5f * Width, -0.14f),
            };
            for (int i = 0; i <= 24; i++)
            {
                double angle = Math.PI * (-0.12 + 1.24 * i / 24.0);
                outline.Add(0.076f * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)));
            }

            outline.Add(new Vector2(-0.5f * Width, -0.14f));
            List<IReadOnlyList<Vector2>> holes = Polygon.BoltCircle(8, 0.062f, 0.0033f);
            holes.Add(Polygon.Regular(64, 0.040f));
            holes.Add(Polygon.RoundedRectangle(new Vector2(0.0f, -0.205f), new Vector2(0.085f, 0.110f), 0.012f));
            model[Finish.BrushedAluminium].AddExtrusion(outline, PlateFront, PlateBack, holes);

            MeshBuilder aluminium = model[Finish.BrushedAluminium];
            const float BaseDepth = 0.250f;
            aluminium.AddBox(
                new Vector3(0.0f, bottom + 0.5f * BasePlate, BaseFront + 0.5f * BaseDepth),
                new Vector3(Width + 0.06f, BasePlate, BaseDepth),
                0.0015f);
            foreach (int side in new[] { -1, 1 })
            {
                AddGusset(model, side * (0.5f * Width - 0.005f), bottom + BasePlate);
                foreach (float z in new[] { BaseFront + 0.022f, BaseFront + BaseDepth - 0.022f })
                {
                    AddTopScrew(model, new Vector3(side * (0.5f * Width + 0.015f), bottom + BasePlate, z), 0.010f);
                }
            }
        }

        private static void AddGusset(Model model, float x, float bottom)
        {
            // A triangular rib in the YZ plane; the outline's X becomes −Z after the rotation.
            var rib = new List<Vector2>
            {
                new Vector2(0.0f, 0.0f), new Vector2(0.0f, 0.150f), new Vector2(-0.012f, 0.150f), new Vector2(-0.150f, 0.014f),
                new Vector2(-0.150f, 0.0f),
            };
            Matrix4x4 previous = model.Transform;
            model.Transform = Matrix4x4.CreateRotationY(0.5f * (float)Math.PI) * Matrix4x4.CreateTranslation(x, bottom, PlateBack) * previous;
            model[Finish.BrushedAluminium].AddExtrusion(rib, -0.005f, 0.005f);
            model.Transform = previous;
        }

        private static void AddDrive(Model model)
        {
            foreach (Vector2 position in Polygon.CirclePositions(8, 0.062f))
            {
                ArmModel.AddFrontScrew(model, model[Finish.BlackOxideSteel], position, PlateFront, 0.006f);
            }

            // Planetary gearbox with a ring gear section that stands out slightly.
            model[Finish.PowderCoatGunmetal].AddLathe(
                new[]
                {
                    new Vector2(0.0f, PlateFront + 0.002f), new Vector2(0.0395f, PlateFront + 0.002f), new Vector2(0.0395f, PlateBack),
                    new Vector2(0.071f, PlateBack), new Vector2(0.071f, PlateBack + 0.010f), new Vector2(0.050f, PlateBack + 0.012f),
                    new Vector2(0.050f, PlateBack + 0.024f), new Vector2(0.053f, PlateBack + 0.026f),
                    new Vector2(0.053f, GearboxBack - 0.012f), new Vector2(0.050f, GearboxBack - 0.010f),
                    new Vector2(0.050f, GearboxBack), new Vector2(0.0f, GearboxBack),
                },
                72);
            model[Finish.SafetyOrange].AddLathe(
                new[] { new Vector2(0.0f, GearboxBack), new Vector2(0.0505f, GearboxBack), new Vector2(0.0505f, GearboxBack + 0.004f), new Vector2(0.0f, GearboxBack + 0.004f) },
                72);

            // Motor housing with cooling fins.
            var housing = new List<Vector2> { new Vector2(0.0f, GearboxBack + 0.004f), new Vector2(0.050f, GearboxBack + 0.004f) };
            float z = GearboxBack + 0.016f;
            housing.Add(new Vector2(0.050f, z));
            while (z + 0.008f < MotorBack - 0.030f)
            {
                housing.Add(new Vector2(0.045f, z + 0.0005f));
                housing.Add(new Vector2(0.045f, z + 0.0035f));
                housing.Add(new Vector2(0.050f, z + 0.0040f));
                housing.Add(new Vector2(0.050f, z + 0.0080f));
                z += 0.008f;
            }

            housing.Add(new Vector2(0.050f, MotorBack - 0.004f));
            housing.Add(new Vector2(0.046f, MotorBack));
            housing.Add(new Vector2(0.0f, MotorBack));
            model[Finish.AnodisedBlack].AddLathe(housing, 72);
            model[Finish.BlackPolymer].AddCylinder(0.030f, MotorBack, MotorBack + 0.022f, 0.003f);

            // Cable gland on top.
            model[Finish.BlackPolymer].AddBox(new Vector3(0.0f, 0.054f, MotorConnector.Z), new Vector3(0.026f, 0.020f, 0.028f), 0.002f);
        }

        private static void AddTopScrew(Model model, Vector3 position, float size)
        {
            Matrix4x4 previous = model.Transform;
            model.Transform = Matrix4x4.CreateRotationX(-0.5f * (float)Math.PI) * Matrix4x4.CreateTranslation(position) * previous;
            model[Finish.BlackOxideSteel].AddSocketScrew(Vector3.Zero, size);
            model.Transform = previous;
        }
    }
}
