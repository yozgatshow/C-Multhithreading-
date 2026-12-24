using System;
using System.Numerics;

namespace Titan.Geometry.Models
{
    /// <summary>
    /// The NUCLEO-F429ZI board that carries the emulated STM32F429ZI, simplified. It lies flat with its front face up; the origin is
    /// the centre of its underside and the ST-LINK end points along +Z.
    /// </summary>
    public static class NucleoBoardModel
    {
        public const float Width = 0.070f;
        public const float Length = 0.1335f;

        /// <summary>User LEDs: LD1 green, LD2 blue, LD3 red. They glow with the state the firmware drives.</summary>
        public static readonly Vector3 LedSize = new Vector3(0.0016f, 0.0008f, 0.0032f);

        /// <summary>Where the wires to the motor driver plug in.</summary>
        public static readonly Vector3 SignalHeader = new Vector3(0.029f, 0.011f, -0.010f);

        private const float Thickness = 0.0016f;

        public static Vector3 LedPosition(int index) => new Vector3(-0.012f + 0.012f * index, Thickness + 0.0004f, 0.0205f);

        /// <summary>One user LED around the origin, to be placed at <see cref="LedPosition"/>.</summary>
        public static Model CreateLed()
        {
            var model = new Model();
            model[Finish.IndicatorLight].AddBox(Vector3.Zero, LedSize);
            return model;
        }

        public static Model Create()
        {
            var model = new Model();
            MeshBuilder board = model[Finish.CircuitBoard];
            board.AddBox(new Vector3(0.0f, 0.5f * Thickness, 0.0f), new Vector3(Width, Thickness, Length), 0.0002f);

            // Microcontroller in its 20 × 20 mm LQFP144 package, turned by 45° as on the real board.
            Matrix4x4 origin = model.Transform;
            model.Transform = Matrix4x4.CreateRotationY(0.25f * (float)Math.PI) * Matrix4x4.CreateTranslation(0.0f, Thickness, -0.018f);
            model[Finish.BlackPolymer].AddBox(new Vector3(0.0f, 0.0009f, 0.0f), new Vector3(0.020f, 0.0014f, 0.020f), 0.0002f);
            MeshBuilder leads = model[Finish.StainlessSteel];
            for (int i = 0; i < 36; i++)
            {
                float offset = (i - 17.5f) * 0.0005f;
                leads.AddBox(new Vector3(offset, 0.0003f, 0.0f), new Vector3(0.00022f, 0.0003f, 0.022f));
                leads.AddBox(new Vector3(0.0f, 0.0003f, offset), new Vector3(0.022f, 0.0003f, 0.00022f));
            }

            model[Finish.WhitePrint].Transform = Matrix4x4.CreateRotationX(0.5f * (float)Math.PI) * model.Transform;
            model[Finish.WhitePrint].AddText("STM32F429ZI", new Vector3(0.0f, 0.0f, -0.0016f), 0.0017f, 0.00025f, 0.00005f, TextAlignment.Centre);
            model.Transform = origin;

            // Pin headers along both edges and the connectors of the ST-LINK and Ethernet sides.
            foreach (int side in new[] { -1, 1 })
            {
                model[Finish.BlackPolymer].AddBox(
                    new Vector3(side * 0.029f, Thickness + 0.0043f, -0.012f), new Vector3(0.0050f, 0.0086f, 0.092f), 0.0002f);
                for (int pin = 0; pin < 36; pin++)
                {
                    float z = -0.012f + (pin - 17.5f) * 0.00254f;
                    model[Finish.GoldContact].AddBox(
                        new Vector3(side * 0.029f, Thickness + 0.0087f, z), new Vector3(0.0034f, 0.0002f, 0.0010f));
                }
            }

            model[Finish.StainlessSteel].AddBox(new Vector3(0.0f, Thickness + 0.0067f, -0.0585f), new Vector3(0.016f, 0.0134f, 0.021f), 0.0003f);
            model[Finish.StainlessSteel].AddBox(new Vector3(0.0f, Thickness + 0.0014f, 0.0640f), new Vector3(0.0076f, 0.0028f, 0.0056f), 0.0003f);
            model[Finish.BlackPolymer].AddBox(new Vector3(0.0f, Thickness + 0.0008f, 0.0420f), new Vector3(0.007f, 0.0014f, 0.007f), 0.0002f);
            model[Finish.SafetyOrange].AddBox(new Vector3(-0.022f, Thickness + 0.0016f, 0.0300f), new Vector3(0.0035f, 0.0012f, 0.0035f), 0.0002f);
            model[Finish.BlackPolymer].AddBox(new Vector3(0.022f, Thickness + 0.0016f, 0.0300f), new Vector3(0.0035f, 0.0012f, 0.0035f), 0.0002f);
            return model;
        }
    }
}
