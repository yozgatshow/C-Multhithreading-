using System;
using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry.Models
{
    /// <summary>
    /// The usual centre-of-mass symbol, a disc with alternating quarters, and an arrow for the direction of the weight.
    /// Frame: centre of mass at the origin, the viewer looks along +Z.
    /// </summary>
    public static class CentreOfMassMarkerModel
    {
        private const float Radius = 0.0125f;
        private const float Thickness = 0.0012f;
        private const float ArrowLength = 0.13f;
        private const float ArrowHeadLength = 0.018f;
        private const float ArrowHeadRadius = 0.005f;
        private const float ShaftRadius = 0.0009f;

        public static Model Create()
        {
            var model = new Model();
            for (int quarter = 0; quarter < 4; quarter++)
            {
                Finish finish = quarter % 2 == 0 ? Finish.Marker : Finish.WhitePrint;
                model[finish].AddExtrusion(Quarter(quarter), -0.5f * Thickness, 0.5f * Thickness);
            }

            model[Finish.Marker].AddTube(Circle(Radius + 0.0008f), 0.0008f, 8, 1);

            // A lathe profile runs along Z; turn it so that it points down.
            model.Transform = Matrix4x4.CreateRotationX(0.5f * (float)Math.PI);
            const float Tip = ArrowLength;
            model[Finish.Marker].AddLathe(
                new[]
                {
                    new Vector2(0f, Radius), new Vector2(ShaftRadius, Radius),
                    new Vector2(ShaftRadius, Tip - ArrowHeadLength), new Vector2(ArrowHeadRadius, Tip - ArrowHeadLength),
                    new Vector2(0f, Tip),
                },
                24);
            model.Transform = Matrix4x4.Identity;
            return model;
        }

        private static List<Vector2> Quarter(int index)
        {
            const int Segments = 12;
            var points = new List<Vector2> { Vector2.Zero };
            for (int i = 0; i <= Segments; i++)
            {
                double angle = 0.5 * Math.PI * (index + (double)i / Segments);
                points.Add(new Vector2(Radius * (float)Math.Cos(angle), Radius * (float)Math.Sin(angle)));
            }

            return points;
        }

        private static List<Vector3> Circle(float radius)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= 48; i++)
            {
                double angle = 2.0 * Math.PI * i / 48;
                points.Add(new Vector3(radius * (float)Math.Cos(angle), radius * (float)Math.Sin(angle), 0f));
            }

            return points;
        }
    }
}
