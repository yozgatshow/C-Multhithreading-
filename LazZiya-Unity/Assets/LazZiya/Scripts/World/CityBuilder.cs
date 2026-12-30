using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>
    /// Lays out Karaliman: blocks, buildings, street furniture and the harbour.
    ///
    /// The plan keeps the original's axes: x east, z SOUTH, metres. All numbers can be compared with the original
    /// directly, and the order of random calls must not change or the town changes with it.
    /// Everything that leaves this class goes through the small helpers below, which turn plan z into Unity z = -z
    /// and plan yaw into Unity yaw = PI - yaw.
    /// </summary>
    public sealed partial class CityBuilder
    {
        const double Pitch = 71.2, Block = 51.2, Sidewalk = 4, Road = 12;
        const int Columns = CityLayout.Columns, Rows = CityLayout.Rows;
        const double HalfBlock = Block / 2, HalfWalk = HalfBlock + Sidewalk;

        static double BlockX(int i) => (i - (Columns - 1) / 2.0) * Pitch;
        static double BlockZ(int j) => (j - (Rows - 1) / 2.0) * Pitch;
        static double RoadX(int i) => (i - Columns / 2.0) * Pitch;
        static double RoadZ(int j) => (j - Rows / 2.0) * Pitch;

        static readonly double EdgeX = RoadX(Columns) + Road / 2 + Sidewalk;
        static readonly double NorthZ = RoadZ(0) - Road / 2 - Sidewalk;
        static readonly double QuayZ = RoadZ(Rows) + Road / 2 + 15;

        static readonly double[][] PlotCuts =
        {
            new[] { 25.6, 25.6 }, new[] { 12.8, 25.6, 12.8 }, new[] { 12.8, 12.8, 25.6 }, new[] { 25.6, 12.8, 12.8 }, new[] { 12.8, 12.8, 12.8, 12.8 }
        };
        static readonly double[] ClubCuts = { 12.8, 25.6, 12.8 };
        static readonly string[] Furniture = { "Hydrant", "Trash", "Trash", "Bench", "Phone", "Barrel" };
        static readonly int[] StreetAwnings = { 0x7a2a24, 0x2f4a3c, 0x9a8a68, 0x33415c };
        static readonly int[] SideAwnings = { 0x7a2a24, 0x2f4a3c, 0x9a8a68 };

        readonly City city;
        readonly SeededRandom rng = new SeededRandom(12345);
        readonly Dictionary<string, MeshBatch> batches = new Dictionary<string, MeshBatch>();
        readonly List<string> batchOrder = new List<string>();
        readonly int noReflectLayer;

        public CityBuilder(City city, int noReflectLayer)
        {
            this.city = city;
            this.noReflectLayer = noReflectLayer;
        }

        /* ---------- plan axes -> Unity axes ---------- */

        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        static Vector3 ToUnity(double x, double y, double z) => new Vector3((float)x, (float)y, (float)-z);

        static string Region(double x, double z) => (int)Math.Floor((x + 260) / 110) + "_" + (int)Math.Floor((z + 260) / 110);

        MeshBatch Batch(string material, double x, double z)
        {
            string key = material + "|" + Region(x, z);
            if (batches.TryGetValue(key, out var batch)) return batch;
            batches[key] = batch = new MeshBatch();
            batchOrder.Add(key);
            return batch;
        }

        void Put(string kind, double x, double y, double z, double yaw = 0, double scale = 1, int color = -1) =>
            city.Props.Add(Region(x, z), kind, ToUnity(x, y, z), (float)(Math.PI - yaw), (float)scale, color);

        void AddSolid(double x0, double z0, double x1, double z1, double height = 20, bool low = false, bool lamp = false) =>
            city.Collision.Add((float)x0, (float)-z1, (float)x1, (float)-z0, (float)height, low, lamp);

        static Place PlaceAt(double x, double z, double frontZ = 0) => new Place { Pos = ToUnity(x, 0, z), FrontZ = (float)-frontZ };

        void LampAt(double x, double z)
        {
            Put("Lampost", x, .15, z);
            city.Lamps.Add(new StreetLamp { Pos = ToUnity(x, 4.1, z), Strength = 1f });
            AddSolid(x - .16, z - .16, x + .16, z + .16, 4, true, true);
        }

        /* ---------- build ---------- */

        /// <summary>Builds the town over several frames. The callback gets the progress from 0 to 1.</summary>
        public IEnumerator Build(Action<float> progress, bool allShadows)
        {
            BuildRoads();
            for (int i = 0; i < Columns; i++)
            {
                for (int j = 0; j < Rows; j++) BuildBlock(i, j);
                progress(.05f + .45f * (i + 1) / Columns);
                yield return null;
            }
            BuildSkyline();
            BuildHarbour();
            BuildFronts();
            progress(.6f);
            yield return null;

            int done = 0;
            foreach (string key in batchOrder)
            {
                Flush(key);
                if (++done % 24 != 0) continue;
                progress(.6f + .3f * done / batchOrder.Count);
                yield return null;
            }
            batches.Clear();
            city.Collision.Freeze();
            city.Props.Freeze(allShadows, noReflectLayer);
            progress(1f);
        }

        void Flush(string key)
        {
            string material = key.Substring(0, key.IndexOf('|'));
            var mesh = batches[key].ToMesh(key);
            if (mesh == null) return;
            bool facade = material.StartsWith("Facade", StringComparison.Ordinal);
            bool ground = material == "Slab" || material == "Cobble" || material == "Quay" || material == "Park" || material == "Path" || material == "Water";
            var go = new GameObject(key) { layer = ground ? noReflectLayer : 0 };
            go.transform.SetParent(city.Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ResourceBank.Material(material);
            renderer.receiveShadows = material != "Water";
            renderer.shadowCastingMode = facade || material == "Stone" || material == "ParkStone" || material == "Bronze" ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void BuildRoads()
        {
            double halfWidth = EdgeX + 16, north = NorthZ - 16, middle = (QuayZ + north) / 2, half = (QuayZ - north) / 2;
            Batch("Cobble", 0, 0).Floor(-halfWidth, halfWidth, 0, north, QuayZ,
                new Vector2((float)(-halfWidth / 4.2), (float)(half / 4.2)), new Vector2((float)(halfWidth / 4.2), (float)(-half / 4.2)), Color.white);
            // tram rails in the middle avenue
            var rail = Palette.Rgb(0x4a4d50).linear;
            for (int side = -1; side <= 1; side += 2)
            {
                double x = RoadX(3) + side * .72;
                Batch("Rail", x, middle).Floor(x - .045, x + .045, .012, NorthZ, QuayZ - 30, Vector2.zero, Vector2.one, rail);
            }
        }

        /// <summary>A raised pavement with stone kerbs.</summary>
        void Walk(double x0, double x1, double z0, double z1)
        {
            for (double x = x0; x < x1 - .1; x += 30)
            for (double z = z0; z < z1 - .1; z += 30)
            {
                double xa = Math.Min(x + 30, x1), zb = Math.Min(z + 30, z1);
                Batch("Slab", x + 5, z + 5).Floor(x, xa, .15, z, zb, new Vector2((float)(x / 4), (float)(-zb / 4)), new Vector2((float)(xa / 4), (float)(-z / 4)), Color.white);
            }
            var stone = Batch("Stone", (x0 + x1) / 2, (z0 + z1) / 2);
            var c = new Color(.23f, .215f, .19f);
            const double k = .17, y = .155;
            stone.Box(x0, x1, 0, y, z0, z0 + k, c);
            stone.Box(x0, x1, 0, y, z1 - k, z1, c);
            stone.Box(x0, x0 + k, 0, y, z0, z1, c);
            stone.Box(x1 - k, x1, 0, y, z0, z1, c);
        }

        void BuildBlock(int i, int j)
        {
            double cx = BlockX(i), cz = BlockZ(j);
            Walk(cx - HalfWalk, cx + HalfWalk, cz - HalfWalk, cz + HalfWalk);
            bool yard = j == 4 && (i == 1 || i == 4), park = i == 3 && j == 2, club = i == 2 && j == 2;

            if (park) BuildPark(cx, cz);
            else
            {
                string styles = j == 0 ? "CCAB" : j == 4 ? "DDDA" : j == 3 ? "AABD" : "AABC";
                BuildPlots(i, j, cx, cz, -1, styles, club);
                if (!yard) BuildPlots(i, j, cx, cz, 1, styles, club);
                if (yard) BuildYard(cx, cz, i);
            }

            // street lights
            const double e = HalfWalk - .75;
            foreach (var (a, b) in new[] { (-e, -e), (e, -e), (-e, e), (e, e), (0.0, -e), (0.0, e), (-e, 0.0), (e, 0.0) })
                if (!(club && a == 0 && b == e))
                    LampAt(cx + a, cz + b);

            // hydrants, bins, benches and phone boxes
            for (int k = 0; k < 5; k++)
            {
                double a = rng.Next(-20, 20);
                bool q = rng.Next() < .5;
                int side = rng.Next() < .5 ? -1 : 1;
                const double o = HalfWalk - .8;
                string kind = rng.Pick(Furniture);
                double x = q ? cx + a : cx + side * o, z = q ? cz + side * o : cz + a;
                if (Math.Abs(a) < 2.5 || club && z > cz + 20) continue;
                Put(kind, x, .15, z, q ? (side > 0 ? Math.PI : 0) : side > 0 ? -Math.PI / 2 : Math.PI / 2);
                AddSolid(x - .35, z - .35, x + .35, z + .35, kind == "Phone" ? 2.4 : .8, true);
            }

            // crates in front of the shops
            for (int k = 0; k < 3; k++)
            {
                if (park || yard || !(rng.Next() < .6)) continue;
                double a = rng.Next(-21, 21);
                int side = rng.Next() < .5 ? -1 : 1;
                if (club && side > 0 || i == 3 && j == 1) continue;
                double z = cz + side * (HalfBlock + .75);
                Put("Crate", cx + a, .15, z, rng.Next(-.2, .2));
                if (rng.Next() < .5) Put("Crate", cx + a + .1, .8, z, rng.Next(-.5, .5), .8);
                AddSolid(cx + a - .55, z - .45, cx + a + .55, z + .45, 1, true);
            }
        }

        /// <summary>One row of plots; side -1 faces north, +1 faces south.</summary>
        void BuildPlots(int i, int j, double cx, double cz, int side, string styles, bool club)
        {
            double x = cx - HalfBlock, z0 = side < 0 ? cz - HalfBlock : cz, z1 = side < 0 ? cz : cz + HalfBlock;
            var cuts = club && side == 1 ? ClubCuts : rng.Pick(PlotCuts);
            for (int q = 0; q < cuts.Length; q++)
            {
                double w = cuts[q];
                bool isClub = club && side == 1 && q == 1, isHotel = i == 3 && j == 1 && side == 1 && q == 0;
                char style = isClub ? 'B' : isHotel ? 'C' : styles[Math.Min((int)Math.Floor(rng.Next() * styles.Length), styles.Length - 1)];
                int floors = isClub ? 3 : isHotel ? 6 : style == 'D' ? rng.NextInt(1, 4) : j == 0 ? rng.NextInt(5, 10) : rng.NextInt(3, 6.4);
                Building(style, x, z0, x + w, z1, floors, isClub || isHotel);
                Storefronts(style, floors, x, w, z0, z1, side, cx, isClub, isHotel);
                if (isClub) city.Places.Club = PlaceAt(x + w / 2, z1 + 2.6, z1);
                if (isHotel) city.Places.Hotel = PlaceAt(x + w / 2, z1 + 2.4, z1);
                x += w;
            }
        }

        /// <summary>Signs, awnings and fire escapes on the street sides of a building.</summary>
        void Storefronts(char style, int floors, double x, double w, double z0, double z1, int side, double cx, bool isClub, bool isHotel)
        {
            double front = side < 0 ? z0 : z1, facing = side > 0 ? 0 : Math.PI;
            bool escapes = style == 'A' || style == 'D';
            if (style != 'D' && !isClub && !isHotel)
                for (int u = 0; u < w / 3.2; u++)
                {
                    double sx = x + (u + .5) * 3.2;
                    if (rng.Next() < .36 && u % 2 == 0) ShopSign(rng.NextInt(16), sx, 4.12, front + side * .36, 0, side);
                    if (rng.Next() < .34 && u % 2 == 0) Put("Awning", sx, 2.72, front + side * .2, facing, 1, rng.Pick(StreetAwnings));
                }
            if (escapes && rng.Next() < .75 && !isClub)
            {
                double sx = x + 3.2 * (1 + rng.NextInt(w / 3.2 - 1));
                for (int f = 0; f < floors - 1; f++) Put("FireEscape", sx, GroundFloor + f * Floor + .02, front + side * .05, facing);
            }
            for (int sd = -1; sd <= 1; sd += 2)
            {
                bool corner = sd < 0 ? x == cx - HalfBlock : x + w > cx + HalfBlock - .1;
                if (!corner) continue;
                double wall = sd < 0 ? x : x + w;
                if (style != 'D')
                    for (int u = 0; u < 8; u++)
                    {
                        double sz = z0 + (u + .5) * 3.2;
                        if (rng.Next() < .22) ShopSign(rng.NextInt(16), wall + sd * .36, 4.12, sz, sd, 0);
                        else if (rng.Next() < .16) Put("Awning", wall + sd * .2, 2.72, sz, sd * Math.PI / 2, 1, rng.Pick(SideAwnings));
                    }
                if (escapes && rng.Next() < .6)
                    for (int f = 0; f < floors - 1; f++) Put("FireEscape", wall + sd * .05, GroundFloor + f * Floor + .02, (z0 + z1) / 2, sd * Math.PI / 2);
            }
        }

        /// <summary>The ring of buildings outside the playable streets.</summary>
        void BuildSkyline()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                double z = NorthZ - 16 + 3.2, x0 = s < 0 ? -EdgeX - 12.8 : EdgeX;
                Walk(Math.Min(s * EdgeX, s * (EdgeX - Sidewalk)), Math.Max(s * EdgeX, s * (EdgeX - Sidewalk)), NorthZ, QuayZ - 1);
                while (z < QuayZ - 14)
                {
                    double w = rng.Next() * 2 < 1 ? 12.8 : 25.6;
                    char style = z > RoadZ(4) ? 'D' : "ABC"[Math.Min((int)Math.Floor(rng.Next() * 3), 2)];
                    Building(style, x0, z, x0 + 12.8, z + w, z > RoadZ(4) ? 2 : rng.NextInt(4, 8), false);
                    z += w;
                }
            }
            double x = -EdgeX - 12.8;
            Walk(-EdgeX, EdgeX, NorthZ, NorthZ + Sidewalk);
            while (x < EdgeX + 12)
            {
                double w = rng.Next() * 2 < 1 ? 12.8 : 25.6;
                char style = "ABCC"[Math.Min((int)Math.Floor(rng.Next() * 4), 3)];
                Building(style, x, NorthZ - 12.8, x + w, NorthZ, rng.NextInt(5, 10), false);
                x += w;
            }
        }
    }
}
