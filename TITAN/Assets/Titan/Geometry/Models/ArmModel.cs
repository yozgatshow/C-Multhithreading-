using System;
using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry.Models
{
    /// <summary>
    /// The moving half of the rig. Frame: joint axis along Z through the origin, arm along +X, the viewer looks along +Z.
    /// </summary>
    public static class ArmModel
    {
        public const float HubRadius = 0.046f;

        /// <summary>Beam with hub. The slots are spread evenly, so the uniform beam of the physics model stays a fair description.</summary>
        public static Model CreateBeam(float length, float height, float depth)
        {
            var model = new Model();
            float front = -0.5f * depth;
            float back = 0.5f * depth;

            MeshBuilder aluminium = model[Finish.BrushedAluminium];
            aluminium.AddExtrusion(
                Polygon.RoundedRectangle(new Vector2(0.5f * length, 0.0f), new Vector2(length, height), 0.004f),
                front,
                back,
                Slots(length, height));

            // Hub, screwed onto the flange of the gearbox.
            aluminium.AddLathe(Bevelled(HubRadius, front - 0.003f, back + 0.003f, 0.0015f), 72);
            MeshBuilder screws = model[Finish.BlackOxideSteel];
            foreach (Vector2 position in Polygon.CirclePositions(6, 0.034f, Math.PI / 6.0))
            {
                AddFrontScrew(model, screws, position, front - 0.003f, 0.006f);
            }

            model[Finish.SafetyOrange].AddLathe(Bevelled(0.018f, front - 0.006f, front - 0.002f, 0.001f), 48);
            model[Finish.StainlessSteel].AddLathe(Bevelled(0.030f, back + 0.003f, back + 0.019f, 0.001f), 48);
            return model;
        }

        /// <summary>Steel disc clamped around the end of the beam, centred on the origin of its own frame.</summary>
        public static Model CreatePayload(float radius, float thickness, string label)
        {
            var model = new Model();
            float half = 0.5f * thickness;
            float bevel = Math.Min(0.002f, 0.2f * radius);
            model[Finish.StainlessSteel].AddLathe(Bevelled(radius, -half, half, bevel), 96);
            if (radius < 0.02f)
            {
                return model;
            }

            float centre = 0.28f * radius;
            model[Finish.AnodisedBlack].AddLathe(Bevelled(centre, -half - 0.004f, -half + 0.001f, 0.001f), 48);
            AddFrontScrew(model, model[Finish.BlackOxideSteel], Vector2.Zero, -half - 0.004f, Math.Min(0.010f, centre));

            float textHeight = 0.2f * radius;
            model[Finish.BlackPrint].AddText(
                label, new Vector3(0.0f, -0.72f * radius, -half), textHeight, 0.14f * textHeight, 0.0003f, TextAlignment.Centre);
            return model;
        }

        /// <summary>Closed turned part with bevelled rims, as (radius, z) profile.</summary>
        internal static Vector2[] Bevelled(float radius, float z0, float z1, float bevel) => new[]
        {
            new Vector2(0.0f, z0), new Vector2(radius - bevel, z0), new Vector2(radius, z0 + bevel),
            new Vector2(radius, z1 - bevel), new Vector2(radius - bevel, z1), new Vector2(0.0f, z1),
        };

        /// <summary>Screw whose head points at the viewer (−Z).</summary>
        internal static void AddFrontScrew(Model model, MeshBuilder builder, Vector2 position, float surface, float size)
        {
            Matrix4x4 previous = builder.Transform;
            builder.Transform = Matrix4x4.CreateRotationY((float)Math.PI)
                * Matrix4x4.CreateTranslation(position.X, position.Y, surface) * model.Transform;
            builder.AddSocketScrew(Vector3.Zero, size);
            builder.Transform = previous;
        }

        private static List<IReadOnlyList<Vector2>> Slots(float length, float height)
        {
            const float Pitch = 0.075f;
            const float Web = 0.018f;
            float first = HubRadius + 0.012f;
            float last = length - 0.02f;
            var slots = new List<IReadOnlyList<Vector2>>();
            int count = (int)((last - first) / Pitch);
            if (count < 1)
            {
                return slots;
            }

            float pitch = (last - first) / count;
            float radius = 0.2f * height;
            for (int i = 0; i < count; i++)
            {
                float start = first + i * pitch + 0.5f * Web + radius;
                float end = first + (i + 1) * pitch - 0.5f * Web - radius;
                slots.Add(Polygon.Capsule(new Vector2(start, 0.0f), new Vector2(end, 0.0f), radius));
            }

            return slots;
        }
    }
}
