using System;
using UnityEngine;

namespace LazZiya
{
    /// <summary>The park, the walled depot yards and the harbour front.</summary>
    public sealed partial class CityBuilder
    {
        void BuildPark(double cx, double cz)
        {
            const double lawn = (Block - 4) / 2;
            Batch("Park", cx, cz).Floor(cx - lawn, cx + lawn, .17, cz - lawn, cz + lawn, Vector2.zero, Vector2.one, Color.white);
            var path = Batch("Path", cx, cz);
            path.Floor(cx - 2.5, cx + 2.5, .18, cz - HalfBlock, cz + HalfBlock, Vector2.zero, Vector2.one, Color.white);
            path.Floor(cx - HalfBlock, cx + HalfBlock, .183, cz - 2.5, cz + 2.5, Vector2.zero, Vector2.one, Color.white);
            path.Disc(V(cx, .186, cz), 8, 32, Color.white);

            // fountain with an obelisk
            var stone = Batch("ParkStone", cx, cz);
            stone.Cylinder(V(cx, .45, cz), 3.3f, 3.5f, .6f, 28, Color.white);
            stone.Cylinder(V(cx, 1.8, cz), 1.1f, 1.4f, 2.2f, 8, Color.white, false);
            stone.Cylinder(V(cx, 5.5, cz), .42f, .72f, 5.4f, 4, Color.white, false);
            Batch("Bronze", cx, cz).Cylinder(V(cx, 8.5, cz), 0f, .42f, .6f, 4, Color.white, false);
            Batch("Water", cx, cz).Disc(V(cx, .78, cz), 3f, 28, Color.white);
            AddSolid(cx - 3, cz - 3, cx + 3, cz + 3, 3);

            for (int k = 0; k < 16; k++)
            {
                double x = cx + rng.Next(7, 23) * (rng.Next() < .5 ? -1 : 1), z = cz + rng.Next(6, 23) * (rng.Next() < .5 ? -1 : 1);
                double yaw = rng.Next(6);
                Put("Tree", x, .1, z, yaw, rng.Next(.85, 1.3));
                AddSolid(x - .2, z - .2, x + .2, z + .2, 5, true);
            }
            foreach (var (x, z, yaw) in new[]
                     {
                         (-6.0, 3.5, Math.PI / 2), (-6.0, -3.5, Math.PI / 2), (6.0, 3.5, -Math.PI / 2),
                         (6.0, -3.5, -Math.PI / 2), (3.6, 14.0, Math.PI), (-3.6, -14.0, 0.0)
                     })
            {
                Put("Bench", cx + x, .18, cz + z, yaw);
                AddSolid(cx + x - .6, cz + z - .6, cx + x + .6, cz + z + .6, .9, true);
            }
            foreach (var (x, z) in new[] { (-4.0, -17.0), (4.0, -17.0), (-9.0, -9.0), (9.0, -9.0) })
            {
                Put("Sandbag", cx + x, .18, cz + z);
                AddSolid(cx + x - 1.4, cz + z - .25, cx + x + 1.4, cz + z + .25, .95, true);
            }
            LampAt(cx - 4, cz + 8);
            LampAt(cx + 4, cz - 8);
            city.Places.Park = PlaceAt(cx, cz);
        }

        void BuildYard(double cx, double cz, int column)
        {
            if (column == 1) city.Places.Yard = PlaceAt(cx, cz + 14);
            var brick = new Color(.10f, .055f, .042f);
            var coping = new Color(.2f, .18f, .15f);
            var stone = Batch("Stone", cx, cz);
            foreach (var (x0, x1, z0, z1) in new[]
                     {
                         (cx - 25.6, cx - 25.2, cz, cz + 25.6), (cx + 25.2, cx + 25.6, cz, cz + 25.6),
                         (cx - 25.6, cx - 5, cz + 25.2, cz + 25.6), (cx + 5, cx + 25.6, cz + 25.2, cz + 25.6)
                     })
            {
                stone.Box(x0, x1, .1, 2.7, z0, z1, brick);
                stone.Box(x0 - .08, x1 + .08, 2.7, 2.85, z0 - .08, z1 + .08, coping);
                AddSolid(x0, z0, x1, z1, 2.8);
            }

            Pile(-14, 8, 3);
            Pile(-3, 5, 3);
            Pile(9, 9, 4);
            Pile(-18, 17, 2);
            Pile(3, 14, 2);
            Pile(-8, 19, 2);
            Pile(14, 18, 3);
            for (int k = 0; k < 12; k++)
            {
                double x = cx + rng.Next(-22, 22), z = cz + rng.Next(3, 6) * (k % 3 != 0 ? 1 : 3.2);
                Put("Barrel", x, .15, z, rng.Next(6));
                AddSolid(x - .3, z - .3, x + .3, z + .3, .9, true);
            }
            foreach (var (a, b) in new[] { (-23.5, 12.0), (23.5, 12.0), (-7.0, 1.2), (7.0, 1.2), (-12.0, 22.0), (12.0, 22.0) }) LampAt(cx + a, cz + b);

            void Pile(double x, double z, int n)
            {
                for (int a = 0; a < n; a++)
                for (int l = 0; l < 2 - a % 2; l++)
                    Put("Crate", cx + x + a * 1.12, .15 + l * .72, cz + z, rng.Next(-.07, .07), 1.1);
                AddSolid(cx + x - .6, cz + z - .45, cx + x + (n - 1) * 1.12 + .6, cz + z + .45, 1.3, true);
            }
        }

        void BuildHarbour()
        {
            double road = RoadZ(Rows) + Road / 2, half = (QuayZ - road) / 2;
            Batch("Quay", 0, QuayZ).Floor(-EdgeX, EdgeX, .15, road, QuayZ,
                new Vector2((float)(-EdgeX / 5), (float)(half / 5)), new Vector2((float)(EdgeX / 5), (float)(-half / 5)), Color.white);
            for (double x = -EdgeX; x < EdgeX; x += 40)
            {
                Batch("Stone", x, QuayZ).Box(x, x + 40, -3, .45, QuayZ - .5, QuayZ, new Color(.2f, .18f, .16f));
                Batch("Stone", x, road).Box(x, x + 40, 0, .155, road, road + .2, new Color(.23f, .215f, .19f));
            }
            Batch("Water", 0, QuayZ + 209).Floor(-450, 450, -1.6, QuayZ - 1, QuayZ + 419, new Vector2(0, 0), new Vector2(60, 30), Color.white);

            double[] cranes = { -150, -20, 120 };
            foreach (double x in cranes)
            {
                Put("Crane", x, .15, QuayZ - 5.6, Math.PI);
                for (int a = -2; a <= 2; a += 4)
                for (int c = -2; c <= 2; c += 4)
                    AddSolid(x + a - .3, QuayZ - 5.6 + c - .3, x + a + .3, QuayZ - 5.6 + c + .3, 9);
            }
            Put("Ship", -85, -1.7, QuayZ + 8);
            Put("Ship", 72, -1.7, QuayZ + 9, Math.PI);

            for (int k = 0; k < 22; k++)
            {
                double x = rng.Next(-EdgeX + 10, EdgeX - 10), z = road + rng.Next(6, 11);
                if (Math.Abs(x + 150) < 5 || Math.Abs(x + 20) < 5 || Math.Abs(x - 120) < 5 || Math.Abs(x - 40) < 10) continue;
                int n = 1 + rng.NextInt(3);
                for (int a = 0; a < n; a++)
                {
                    string kind = rng.Next() < .7 ? "Crate" : "Barrel";
                    Put(kind, x + a * 1.1, .15, z, rng.Next(-.1, .1));
                    if (rng.Next() < .5) Put("Crate", x + a * 1.1, .8, z, rng.Next(-.3, .3), .9);
                }
                AddSolid(x - .6, z - .5, x + (n - 1) * 1.1 + .6, z + .5, 1.3, true);
            }
            for (double x = -EdgeX + 14; x < EdgeX; x += 26) LampAt(x, road + 1.2);
            city.Places.Dock = PlaceAt(40, road + 7);
        }
    }
}
