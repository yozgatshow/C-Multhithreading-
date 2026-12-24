using System;
using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry.Models
{
    /// <summary>
    /// Room and furniture in world coordinates: Y up, floor at 0, the joint axis of the rig along Z at X = 0. The arm swings in the
    /// plane Z = 0 in front of the bench, so nothing may stand closer to the viewer than the bench edge.
    /// </summary>
    public static class LaboratoryModel
    {
        public const float BenchHeight = 0.90f;

        public const float RoomLeft = -4.0f;
        public const float RoomRight = 4.6f;
        public const float RoomFront = -5.5f;
        public const float RoomBack = 1.9f;
        public const float RoomHeight = 3.2f;

        /// <summary>Size of one ceiling luminaire, m.</summary>
        public static readonly Vector2 LuminaireSize = new Vector2(1.5f, 0.24f);

        private const float BenchFront = 0.055f;
        private const float BenchBack = 0.855f;
        private const float BenchLeft = -0.75f;
        private const float BenchRight = 1.35f;
        private const float TopThickness = 0.036f;
        private const float ProfileSize = 0.045f;

        /// <summary>Joint axis in the plane of the arm.</summary>
        public static Vector3 JointPosition => new Vector3(0.0f, BenchHeight + TestStandModel.JointHeight, 0.0f);

        /// <summary>Centre of the underside of the NUCLEO board.</summary>
        public static Vector3 BoardPosition => new Vector3(0.44f, BenchHeight + 0.0135f, 0.28f);

        /// <summary>Corners of the box in which a viewer has a clear view, away from walls, floor and lamps.</summary>
        public static Vector3 ViewerLowerCorner => new Vector3(RoomLeft + 0.3f, 0.1f, RoomFront + 0.3f);

        public static Vector3 ViewerUpperCorner => new Vector3(RoomRight - 0.3f, RoomHeight - 0.6f, RoomBack - 0.2f);

        /// <summary>Centres of the luminous surfaces, facing down.</summary>
        public static IReadOnlyList<Vector3> LuminairePositions { get; } = new[]
        {
            new Vector3(-0.95f, 2.70f, -0.55f), new Vector3(1.25f, 2.70f, -0.55f),
            new Vector3(-0.95f, 2.70f, -2.60f), new Vector3(1.25f, 2.70f, -2.60f),
        };

        public static Model CreateRoom()
        {
            var model = new Model();
            float width = RoomRight - RoomLeft;
            float depth = RoomBack - RoomFront;
            float middleX = 0.5f * (RoomLeft + RoomRight);
            float middleZ = 0.5f * (RoomFront + RoomBack);
            const float Wall = 0.1f;

            model[Finish.EpoxyFloor].AddBox(
                new Vector3(middleX, -0.5f * Wall, middleZ), new Vector3(width + 2.0f * Wall, Wall, depth + 2.0f * Wall));
            model[Finish.PowderCoatGraphite].AddBox(
                new Vector3(middleX, RoomHeight + 0.5f * Wall, middleZ), new Vector3(width + 2.0f * Wall, Wall, depth + 2.0f * Wall));
            model[Finish.WallPaint].AddBox(
                new Vector3(middleX, 0.5f * RoomHeight, RoomFront - 0.5f * Wall), new Vector3(width + 2.0f * Wall, RoomHeight, Wall));

            // Back and side walls carry panels with open joints in front of a dark substructure.
            AddPanelWall(model, width, Matrix4x4.CreateTranslation(middleX, 0.0f, RoomBack));
            float quarterTurn = 0.5f * (float)Math.PI;
            AddPanelWall(model, depth, Matrix4x4.CreateRotationY(-quarterTurn) * Matrix4x4.CreateTranslation(RoomLeft, 0.0f, middleZ));
            AddPanelWall(model, depth, Matrix4x4.CreateRotationY(quarterTurn) * Matrix4x4.CreateTranslation(RoomRight, 0.0f, middleZ));

            AddFloorMarking(model);
            AddCeilingEquipment(model);
            return model;
        }

        public static Model CreateFurniture()
        {
            var model = new Model();
            AddBench(model);
            AddBenchEquipment(model);
            AddToolCabinet(model, new Vector3(-1.95f, 0.0f, 1.50f));
            AddShelf(model, new Vector3(2.55f, 0.0f, 1.55f));
            return model;
        }

        private static void AddPanelWall(Model model, float width, Matrix4x4 placement)
        {
            const float Joint = 0.010f;
            const float PanelThickness = 0.018f;
            const float SkirtingHeight = 0.12f;
            model.Transform = placement;
            model[Finish.PowderCoatGraphite].AddBox(
                new Vector3(0.0f, 0.5f * RoomHeight, 0.05f), new Vector3(width + 0.2f, RoomHeight, 0.1f));
            model[Finish.PowderCoatGunmetal].AddBox(
                new Vector3(0.0f, 0.5f * SkirtingHeight, -0.5f * PanelThickness), new Vector3(width, SkirtingHeight, PanelThickness), 0.002f);

            int columns = (int)Math.Round(width / 1.2f);
            float pitch = width / columns;
            float[] rows = { SkirtingHeight, 1.30f, 2.45f, RoomHeight };
            for (int column = 0; column < columns; column++)
            {
                float x = -0.5f * width + (column + 0.5f) * pitch;
                for (int row = 0; row + 1 < rows.Length; row++)
                {
                    float height = rows[row + 1] - rows[row];
                    model[Finish.WallPaint].AddBox(
                        new Vector3(x, rows[row] + 0.5f * height, -0.5f * PanelThickness),
                        new Vector3(pitch - Joint, height - Joint, PanelThickness),
                        0.003f);
                }
            }

            model.Transform = Matrix4x4.Identity;
        }

        private static void AddFloorMarking(Model model)
        {
            // The marked area is the reach of the longest arm plus the largest payload, with a margin.
            const float Line = 0.05f;
            const float Left = -1.35f;
            const float Right = 1.65f;
            const float Front = -0.75f;
            const float Back = BenchBack;
            const float Height = 0.0008f;
            MeshBuilder paint = model[Finish.SafetyOrange];
            paint.AddBox(new Vector3(0.5f * (Left + Right), 0.5f * Height, Front), new Vector3(Right - Left + Line, Height, Line));
            foreach (float x in new[] { Left, Right })
            {
                paint.AddBox(
                    new Vector3(x, 0.5f * Height, 0.5f * (Front + 0.5f * Line + Back)),
                    new Vector3(Line, Height, Back - Front - 0.5f * Line));
            }
        }

        private static void AddCeilingEquipment(Model model)
        {
            foreach (Vector3 position in LuminairePositions)
            {
                model[Finish.PowderCoatWhite].AddBox(
                    position + new Vector3(0.0f, 0.032f, 0.0f), new Vector3(LuminaireSize.X + 0.04f, 0.060f, LuminaireSize.Y + 0.04f), 0.004f);
                model[Finish.LightPanel].AddBox(position, new Vector3(LuminaireSize.X, 0.006f, LuminaireSize.Y), 0.001f);
                foreach (int side in new[] { -1, 1 })
                {
                    model[Finish.StainlessSteel].AddTube(
                        new[]
                        {
                            position + new Vector3(side * 0.6f, 0.06f, 0.0f),
                            new Vector3(position.X + side * 0.6f, RoomHeight, position.Z),
                        },
                        0.003f,
                        8,
                        1);
                }
            }

            // Ventilation duct with flanged joints.
            const float DuctRadius = 0.16f;
            const float DuctHeight = 2.92f;
            const float DuctZ = 1.45f;
            Matrix4x4 along = Matrix4x4.CreateRotationY(0.5f * (float)Math.PI) * Matrix4x4.CreateTranslation(RoomLeft, DuctHeight, DuctZ);
            model.Transform = along;
            model[Finish.StainlessSteel].AddCylinder(DuctRadius, 0.0f, RoomRight - RoomLeft, 0.0f, 64);
            for (float x = 0.7f; x < RoomRight - RoomLeft; x += 1.2f)
            {
                model[Finish.StainlessSteel].AddCylinder(DuctRadius + 0.018f, x, x + 0.012f, 0.002f, 64);
            }

            model.Transform = Matrix4x4.Identity;

            // Cable tray with the supply of the bench.
            const float TrayHeight = 2.50f;
            const float TrayZ = RoomBack - 0.16f;
            MeshBuilder tray = model[Finish.PowderCoatGunmetal];
            float width = RoomRight - RoomLeft;
            float middle = 0.5f * (RoomLeft + RoomRight);
            tray.AddBox(new Vector3(middle, TrayHeight, TrayZ), new Vector3(width, 0.003f, 0.20f));
            foreach (int side in new[] { -1, 1 })
            {
                tray.AddBox(new Vector3(middle, TrayHeight + 0.030f, TrayZ + side * 0.10f), new Vector3(width, 0.060f, 0.003f));
            }

            for (int i = 0; i < 4; i++)
            {
                float z = TrayZ - 0.06f + 0.035f * i;
                Finish finish = i == 1 ? Finish.SafetyOrange : Finish.BlackPolymer;
                model[finish].AddTube(
                    new[]
                    {
                        new Vector3(RoomLeft, TrayHeight + 0.014f, z), new Vector3(middle, TrayHeight + 0.012f, z + 0.01f),
                        new Vector3(RoomRight, TrayHeight + 0.014f, z),
                    },
                    0.008f + 0.002f * (i % 2),
                    10,
                    16);
            }
        }

        private static void AddBench(Model model)
        {
            float width = BenchRight - BenchLeft;
            float depth = BenchBack - BenchFront;
            float middleX = 0.5f * (BenchLeft + BenchRight);
            float middleZ = 0.5f * (BenchFront + BenchBack);
            model[Finish.PowderCoatGunmetal].AddBox(
                new Vector3(middleX, BenchHeight - 0.5f * TopThickness - 0.003f, middleZ), new Vector3(width, TopThickness, depth), 0.003f);
            model[Finish.Rubber].AddBox(
                new Vector3(middleX, BenchHeight - 0.0015f, middleZ), new Vector3(width - 0.01f, 0.003f, depth - 0.01f), 0.001f);

            float under = BenchHeight - TopThickness - 0.003f;
            float x0 = BenchLeft + 0.10f;
            float x1 = BenchRight - 0.10f;
            float z0 = BenchFront + 0.08f;
            float z1 = BenchBack - 0.06f;
            foreach (float x in new[] { x0, x1 })
            {
                foreach (float z in new[] { z0, z1 })
                {
                    AddProfile(model, new Vector3(x, 0.045f, z), new Vector3(x, under, z));
                    model[Finish.BlackPolymer].AddBox(new Vector3(x, 0.036f, z), new Vector3(0.045f, 0.018f, 0.045f), 0.002f);
                    model.Transform = Matrix4x4.CreateRotationX(-0.5f * (float)Math.PI) * Matrix4x4.CreateTranslation(x, 0.0f, z);
                    model[Finish.Rubber].AddCylinder(0.032f, 0.0f, 0.012f, 0.003f, 32);
                    model[Finish.StainlessSteel].AddCylinder(0.007f, 0.012f, 0.030f, 0.0f, 16);
                    model.Transform = Matrix4x4.Identity;
                }

                AddProfile(model, new Vector3(x, 0.20f, z0 + 0.5f * ProfileSize), new Vector3(x, 0.20f, z1 - 0.5f * ProfileSize));
                AddProfile(
                    model, new Vector3(x, under - 0.5f * ProfileSize, z0 + 0.5f * ProfileSize), new Vector3(x, under - 0.5f * ProfileSize, z1 - 0.5f * ProfileSize));
            }

            foreach (float z in new[] { z0, z1 })
            {
                AddProfile(
                    model, new Vector3(x0 + 0.5f * ProfileSize, under - 0.5f * ProfileSize, z), new Vector3(x1 - 0.5f * ProfileSize, under - 0.5f * ProfileSize, z));
            }

            AddProfile(model, new Vector3(x0 + 0.5f * ProfileSize, 0.20f, z1), new Vector3(x1 - 0.5f * ProfileSize, 0.20f, z1));
            model[Finish.PowderCoatGraphite].AddBox(
                new Vector3(0.5f * (x0 + x1), 0.235f, 0.5f * (z0 + z1)), new Vector3(x1 - x0 + 0.02f, 0.018f, z1 - z0), 0.003f);
        }

        private static void AddBenchEquipment(Model model)
        {
            // Tray under the NUCLEO board.
            Vector3 board = BoardPosition;
            model[Finish.BlackPolymer].AddBox(
                new Vector3(board.X, BenchHeight + 0.003f, board.Z), new Vector3(NucleoBoardModel.Width + 0.024f, 0.006f, NucleoBoardModel.Length + 0.024f), 0.002f);
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    model.Transform = Matrix4x4.CreateRotationX(-0.5f * (float)Math.PI)
                        * Matrix4x4.CreateTranslation(board.X + 0.022f * x, BenchHeight + 0.006f, board.Z + 0.058f * z);
                    model[Finish.StainlessSteel].AddCylinder(0.0025f, 0.0f, board.Y - BenchHeight - 0.006f, 0.0f, 6);
                    model.Transform = Matrix4x4.Identity;
                }
            }

            // Motor driver: finned heat sink on a base plate.
            var driver = new Vector3(0.66f, BenchHeight, 0.30f);
            model[Finish.PowderCoatGunmetal].AddBox(driver + new Vector3(0.0f, 0.010f, 0.0f), new Vector3(0.12f, 0.020f, 0.16f), 0.002f);
            for (int i = 0; i < 11; i++)
            {
                model[Finish.AnodisedBlack].AddBox(
                    driver + new Vector3((i - 5) * 0.0105f, 0.036f, 0.0f), new Vector3(0.0035f, 0.032f, 0.150f), 0.0006f);
            }

            // Laboratory supply for the 24 V rail.
            var supply = new Vector3(0.98f, BenchHeight, 0.50f);
            model[Finish.PowderCoatGraphite].AddBox(supply + new Vector3(0.0f, 0.085f, 0.0f), new Vector3(0.24f, 0.150f, 0.30f), 0.004f);
            model[Finish.PowderCoatWhite].AddBox(supply + new Vector3(0.0f, 0.085f, -0.151f), new Vector3(0.225f, 0.135f, 0.006f), 0.002f);
            model[Finish.Display].AddBox(supply + new Vector3(-0.045f, 0.112f, -0.1545f), new Vector3(0.105f, 0.045f, 0.002f), 0.0005f);
            foreach (float x in new[] { 0.045f, 0.082f })
            {
                AddKnob(model, supply + new Vector3(x, 0.112f, -0.154f), 0.013f);
            }

            foreach (float x in new[] { -0.07f, -0.02f })
            {
                AddTerminal(model, supply + new Vector3(x, 0.048f, -0.154f), x < -0.05f ? Finish.SafetyOrange : Finish.BlackPolymer);
            }

            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    model[Finish.Rubber].AddBox(supply + new Vector3(0.095f * x, 0.005f, 0.125f * z), new Vector3(0.02f, 0.010f, 0.02f), 0.002f);
                }
            }

            AddCables(model, driver, supply);

            // Spare weights.
            model.Transform = Matrix4x4.CreateRotationX(-0.5f * (float)Math.PI) * Matrix4x4.CreateTranslation(-0.45f, BenchHeight, 0.34f);
            float stack = 0.0f;
            foreach (float radius in new[] { 0.075f, 0.060f, 0.045f })
            {
                model[Finish.StainlessSteel].AddCylinder(radius, stack, stack + 0.03f, 0.002f, 72);
                stack += 0.03f;
            }

            model.Transform = Matrix4x4.Identity;
            foreach (int i in new[] { 0, 1, 2 })
            {
                AddBin(model, new Vector3(-0.56f + 0.125f * i, BenchHeight, 0.72f), new Vector3(0.115f, 0.075f, 0.18f), i == 1 ? Finish.SafetyOrange : Finish.PowderCoatGunmetal);
            }
        }

        private static void AddCables(Model model, Vector3 driver, Vector3 supply)
        {
            Vector3 motor = JointPosition + TestStandModel.MotorConnector;
            model[Finish.BlackPolymer].AddTube(
                new[]
                {
                    motor, motor + new Vector3(0.03f, 0.05f, 0.02f), motor + new Vector3(0.10f, -0.02f, 0.05f),
                    new Vector3(0.17f, BenchHeight + 0.12f, 0.37f), new Vector3(0.23f, BenchHeight + 0.022f, 0.42f),
                    new Vector3(0.33f, BenchHeight + 0.0080f, 0.46f), new Vector3(0.52f, BenchHeight + 0.0065f, 0.48f),
                    driver + new Vector3(-0.02f, 0.012f, 0.12f), driver + new Vector3(-0.02f, 0.012f, 0.075f),
                },
                0.0055f);
            Vector3 header = BoardPosition + NucleoBoardModel.SignalHeader;
            for (int i = 0; i < 4; i++)
            {
                float offset = 0.0040f * i;
                Finish finish = i == 0 ? Finish.SafetyOrange : i == 1 ? Finish.PowderCoatWhite : Finish.BlackPolymer;
                model[finish].AddTube(
                    new[]
                    {
                        header + new Vector3(0.0f, 0.0f, offset), header + new Vector3(0.005f, 0.022f, offset),
                        header + new Vector3(0.060f, 0.020f + offset, offset), driver + new Vector3(-0.075f, 0.030f, -0.02f + offset),
                        driver + new Vector3(-0.056f, 0.012f, -0.02f + offset),
                    },
                    0.0009f,
                    8);
            }

            foreach (float x in new[] { -0.07f, -0.02f })
            {
                model[x < -0.05f ? Finish.SafetyOrange : Finish.BlackPolymer].AddTube(
                    new[]
                    {
                        supply + new Vector3(x, 0.048f, -0.175f), supply + new Vector3(x, 0.035f, -0.215f),
                        supply + new Vector3(x - 0.10f, 0.006f, -0.23f), driver + new Vector3(0.10f, 0.012f, 0.03f + 0.4f * x),
                        driver + new Vector3(0.058f, 0.012f, 0.03f + 0.4f * x),
                    },
                    0.0022f,
                    10);
            }
        }

        private static void AddToolCabinet(Model model, Vector3 position)
        {
            const float Width = 0.75f;
            const float Depth = 0.50f;
            const float Height = 0.98f;
            float[] drawers = { 0.10f, 0.10f, 0.10f, 0.16f, 0.16f, 0.22f };
            model[Finish.PowderCoatGraphite].AddBox(
                position + new Vector3(0.0f, 0.5f * Height + 0.05f, 0.0f), new Vector3(Width, Height - 0.10f, Depth), 0.004f);
            model[Finish.Rubber].AddBox(
                position + new Vector3(0.0f, Height + 0.006f, 0.0f), new Vector3(Width - 0.02f, 0.012f, Depth - 0.02f), 0.004f);
            float top = Height - 0.015f;
            foreach (float drawer in drawers)
            {
                float middle = top - 0.5f * drawer;
                model[Finish.SafetyOrange].AddBox(
                    position + new Vector3(0.0f, middle, -0.5f * Depth - 0.008f), new Vector3(Width - 0.04f, drawer - 0.006f, 0.016f), 0.003f);
                model[Finish.BrushedAluminium].AddBox(
                    position + new Vector3(0.0f, top - 0.020f, -0.5f * Depth - 0.021f), new Vector3(Width - 0.10f, 0.014f, 0.012f), 0.003f);
                top -= drawer;
            }

            model.Transform = Matrix4x4.CreateRotationY(0.5f * (float)Math.PI);
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    // After the quarter turn the cylinder axis points along X.
                    Vector3 wheel = position + new Vector3(0.30f * x, 0.05f, 0.18f * z);
                    model.Transform = Matrix4x4.CreateRotationY(0.5f * (float)Math.PI) * Matrix4x4.CreateTranslation(wheel);
                    model[Finish.Rubber].AddCylinder(0.05f, -0.016f, 0.016f, 0.005f, 32);
                }
            }

            model.Transform = Matrix4x4.Identity;
        }

        private static void AddShelf(Model model, Vector3 position)
        {
            const float Width = 1.30f;
            const float Depth = 0.45f;
            const float Height = 2.0f;
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    Vector3 foot = position + new Vector3(0.5f * Width * x, 0.0f, (0.5f * Depth - 0.0225f) * z);
                    AddProfile(model, foot, foot + new Vector3(0.0f, Height, 0.0f));
                }
            }

            float[] levels = { 0.12f, 0.62f, 1.12f, 1.62f };
            for (int level = 0; level < levels.Length; level++)
            {
                model[Finish.PowderCoatGunmetal].AddBox(
                    position + new Vector3(0.0f, levels[level], 0.0f), new Vector3(Width - 0.05f, 0.025f, Depth), 0.003f);
                for (int i = 0; i < 4; i++)
                {
                    bool large = level % 2 == 0;
                    if (level == 3 && i == 2)
                    {
                        continue;
                    }

                    var size = new Vector3(0.27f, large ? 0.24f : 0.17f, 0.36f);
                    Finish finish = (level * 3 + i) % 5 == 0 ? Finish.SafetyOrange : (level + i) % 2 == 0 ? Finish.PowderCoatGraphite : Finish.PowderCoatWhite;
                    AddBin(model, position + new Vector3((i - 1.5f) * 0.30f, levels[level] + 0.0125f, 0.0f), size, finish);
                }
            }
        }

        /// <summary>Open storage bin standing on the given point.</summary>
        private static void AddBin(Model model, Vector3 position, Vector3 size, Finish finish)
        {
            const float Wall = 0.004f;
            MeshBuilder builder = model[finish];
            float middle = 0.5f * size.Y;
            builder.AddBox(position + new Vector3(0.0f, 0.5f * Wall, 0.0f), new Vector3(size.X, Wall, size.Z), 0.001f);
            foreach (int side in new[] { -1, 1 })
            {
                builder.AddBox(position + new Vector3(side * 0.5f * (size.X - Wall), middle, 0.0f), new Vector3(Wall, size.Y, size.Z), 0.001f);
            }

            builder.AddBox(position + new Vector3(0.0f, middle, 0.5f * (size.Z - Wall)), new Vector3(size.X, size.Y, Wall), 0.001f);
            builder.AddBox(
                position + new Vector3(0.0f, 0.35f * size.Y, -0.5f * (size.Z - Wall)), new Vector3(size.X, 0.7f * size.Y, Wall), 0.001f);
            model[Finish.WhitePrint].AddBox(
                position + new Vector3(0.0f, 0.38f * size.Y, -0.5f * size.Z - 0.0005f), new Vector3(0.45f * size.X, 0.26f * size.Y, 0.001f));
        }

        private static void AddKnob(Model model, Vector3 position, float radius)
        {
            model.Transform = Matrix4x4.CreateRotationY((float)Math.PI) * Matrix4x4.CreateTranslation(position);
            model[Finish.BlackPolymer].AddCylinder(radius, 0.0f, 0.016f, 0.002f, 32);
            model[Finish.WhitePrint].AddBox(new Vector3(0.0f, 0.6f * radius, 0.0163f), new Vector3(0.0012f, 0.6f * radius, 0.0006f));
            model.Transform = Matrix4x4.Identity;
        }

        private static void AddTerminal(Model model, Vector3 position, Finish finish)
        {
            model.Transform = Matrix4x4.CreateRotationY((float)Math.PI) * Matrix4x4.CreateTranslation(position);
            model[finish].AddCylinder(0.0075f, 0.0f, 0.018f, 0.001f, 24);
            model[Finish.GoldContact].AddCylinder(0.0035f, 0.018f, 0.021f, 0.0005f, 16);
            model.Transform = Matrix4x4.Identity;
        }

        /// <summary>Aluminium building profile between two points on a line parallel to an axis.</summary>
        private static void AddProfile(Model model, Vector3 from, Vector3 to)
        {
            Vector3 direction = Vector3.Normalize(to - from);
            Matrix4x4 rotation = Math.Abs(direction.X) > 0.5f
                ? Matrix4x4.CreateRotationY(0.5f * (float)Math.PI * Math.Sign(direction.X))
                : Math.Abs(direction.Y) > 0.5f
                    ? Matrix4x4.CreateRotationX(-0.5f * (float)Math.PI * Math.Sign(direction.Y))
                    : Matrix4x4.Identity;
            model.Transform = rotation * Matrix4x4.CreateTranslation(from);
            model[Finish.BrushedAluminium].AddExtrusion(Polygon.SlotProfile(ProfileSize), 0.0f, Vector3.Distance(from, to));
            model.Transform = Matrix4x4.Identity;
        }
    }
}
