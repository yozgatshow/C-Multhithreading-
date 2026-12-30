using System;
using UnityEngine;

namespace LazZiya
{
    /// <summary>Single buildings, shop signs and the big name boards.</summary>
    public sealed partial class CityBuilder
    {
        const double GroundFloor = 4.4, Floor = 3.3, TileWidth = 12.8;

        /// <summary>The five name boards share one texture; each row is the uv rectangle of a board.</summary>
        enum Board
        {
            Zoboslai,
            Kuzgun,
            Silahci,
            Lokanta,
            Garaj
        }

        static readonly Rect[] BoardRects =
        {
            Rect.MinMaxRect(0, .80f, 1, 1f), Rect.MinMaxRect(0, .64f, 1, .80f), Rect.MinMaxRect(0, .45f, 1, .64f),
            Rect.MinMaxRect(0, .26f, 1, .45f), Rect.MinMaxRect(0, .07f, 1, .26f)
        };
        static readonly Vector2 BoardSide = new Vector2(.5f, .03f);

        static Color Cornice(char style)
        {
            switch (style)
            {
                case 'A': return new Color(.36f, .31f, .24f);
                case 'B': return new Color(.27f, .23f, .17f);
                case 'C': return new Color(.46f, .40f, .31f);
                default: return new Color(.26f, .13f, .10f);
            }
        }

        static Color Scale(Color c, double k) => new Color((float)(c.r * k), (float)(c.g * k), (float)(c.b * k));

        /// <summary>
        /// One building: four textured walls, roof, cornice, parapet and roof clutter.
        /// The facade textures hold the ground floor in the lowest quarter and four storeys above it.
        /// </summary>
        void Building(char style, double x0, double z0, double x1, double z1, int floors, bool alignedFront)
        {
            var facade = Batch("Facade_" + style, (x0 + x1) / 2, (z0 + z1) / 2);
            var stone = Batch("Stone", (x0 + x1) / 2, (z0 + z1) / 2);
            double t = rng.Next(.72, 1.1);
            double red = t * rng.Next(.96, 1.05), blue = t * rng.Next(.94, 1.04);
            var tint = new Color((float)red, (float)t, (float)blue);
            double height = GroundFloor + floors * Floor;

            Wall(facade, x0, z1, x1, z1, 0, 1, floors, alignedFront, tint);
            Wall(facade, x1, z1, x1, z0, 1, 0, floors, alignedFront, tint);
            Wall(facade, x1, z0, x0, z0, 0, -1, floors, alignedFront, tint);
            Wall(facade, x0, z0, x0, z1, -1, 0, floors, alignedFront, tint);
            facade.Quad(V(x0, height, z1), V(x1, height, z1), V(x1, height, z0), V(x0, height, z0), Vector3.up, new Vector2(.02f, .3f), new Vector2(.022f, .302f), new Color(.35f, .35f, .35f));

            var c = Scale(Cornice(style), t * .62);
            double e = style == 'D' ? .12 : .42, h = style == 'D' ? .5 : .62;
            CorniceSide(stone, x0 - e, x1 + e, z1 - .1, z1 + e);
            CorniceSide(stone, x0 - e, x1 + e, z0 - e, z0 + .1);
            CorniceSide(stone, x0 - e, x0 + .1, z0, z1);
            CorniceSide(stone, x1 - .1, x1 + e, z0, z1);
            var parapet = Scale(c, .7);
            stone.Box(x0, x1, height, height + .8, z1 - .25, z1, parapet);
            stone.Box(x0, x1, height, height + .8, z0, z0 + .25, parapet);
            stone.Box(x0, x0 + .25, height, height + .8, z0, z1, parapet);
            stone.Box(x1 - .25, x1, height, height + .8, z0, z1, parapet);

            if (style != 'D' && rng.Next() < .45)
            {
                double tx = Mix(x0, x1, rng.Next(.3, .7)), tz = Mix(z0, z1, rng.Next(.3, .7)), yaw = rng.Next(6);
                Put("WaterTower", tx, height, tz, yaw, rng.Next(.75, 1));
            }
            for (int i = 0; i < 2; i++)
            {
                if (!(rng.Next() < .7)) continue;
                double a = Mix(x0 + 1.5, x1 - 2.5, rng.Next()), q = Mix(z0 + 1.5, z1 - 2.5, rng.Next()), w = rng.Next(1, 2.2), top = rng.Next(1.2, 2.6);
                stone.Box(a, a + w, height, height + top, q, q + w, new Color(.10f, .055f, .042f));
            }
            AddSolid(x0, z0, x1, z1, height);

            void CorniceSide(MeshBatch batch, double a, double b, double q, double d)
            {
                double s = e * .45;
                batch.Box(a, b, height - h * .45, height + h * .2, q, d, c);
                batch.Box(a + (a < x0 ? s : 0), b - (b > x1 ? s : 0), height - h * 1.1, height - h * .45, q + (q < z0 ? s : 0), d - (d > z1 ? s : 0), Scale(c, .8));
            }
        }

        static double Mix(double a, double b, double t) => a + (b - a) * t;

        /// <summary>A wall from one corner to the next, storeys stacked in strips of up to four.</summary>
        void Wall(MeshBatch batch, double ax, double az, double bx, double bz, double nx, double nz, int floors, bool aligned, Color tint)
        {
            double length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            double u0 = aligned ? 0 : rng.NextInt(4) / 4.0, u1 = u0 + length / TileWidth;
            int storey = rng.NextInt(4);
            Strip(0, GroundFloor, 0, .25);
            double y = GroundFloor;
            for (int left = floors; left > 0;)
            {
                int m = Math.Min(left, 4 - storey);
                Strip(y, y + m * Floor, .25 + storey * .1875, .25 + (storey + m) * .1875);
                y += m * Floor;
                left -= m;
                storey = 0;
            }

            void Strip(double y0, double y1, double v0, double v1) => batch.Quad(V(ax, y0, az), V(bx, y0, bz), V(bx, y1, bz), V(ax, y1, az), V(nx, 0, nz),
                new Vector2((float)u0, (float)v0), new Vector2((float)u1, (float)v1), tint);
        }

        /// <summary>A small shop sign from the atlas (two columns, eight rows) on a dark board.</summary>
        void ShopSign(int index, double x, double y, double z, double nx, double nz)
        {
            const double w = 2.9, h = .72, d = .09;
            float u = index % 2 * .5f, v = 1f - ((index >> 1) + 1) * .125f;
            double tx = nz, tz = -nx;
            double ax = x - tx * w / 2 + nx * d, az = z - tz * w / 2 + nz * d, bx = x + tx * w / 2 + nx * d, bz = z + tz * w / 2 + nz * d;
            Batch("SignAtlas", x, z).Quad(V(ax, y - h / 2, az), V(bx, y - h / 2, bz), V(bx, y + h / 2, bz), V(ax, y + h / 2, az), V(nx, 0, nz),
                new Vector2(u, v), new Vector2(u + .5f, v + .125f), Color.white);
            double hx = nz != 0 ? w / 2 + .05 : .02, hz = nx != 0 ? w / 2 + .05 : .02;
            Batch("Stone", x, z).Box(x - hx, x + hx, y - h / 2 - .05, y + h / 2 + .05, z - hz, z + hz, new Color(.03f, .028f, .026f));
        }

        /// <summary>A name board facing south (side +1) or north (-1).</summary>
        void BigSign(Board board, double x, double y, double z, double w, double h, int side)
        {
            const double d = .07;
            var batch = Batch("SignBoard", 0, 0);
            var r = BoardRects[(int)board];
            double left = x - side * w / 2, right = x + side * w / 2, front = z + side * d, back = z - side * d, y0 = y - h / 2, y1 = y + h / 2;
            batch.Quad(V(left, y0, front), V(right, y0, front), V(right, y1, front), V(left, y1, front), V(0, 0, side), r.min, r.max, Color.white);
            batch.Quad(V(right, y0, back), V(left, y0, back), V(left, y1, back), V(right, y1, back), V(0, 0, -side), BoardSide, BoardSide, Color.white);
            batch.Quad(V(right, y0, front), V(right, y0, back), V(right, y1, back), V(right, y1, front), V(side, 0, 0), BoardSide, BoardSide, Color.white);
            batch.Quad(V(left, y0, back), V(left, y0, front), V(left, y1, front), V(left, y1, back), V(-side, 0, 0), BoardSide, BoardSide, Color.white);
            batch.Quad(V(left, y1, front), V(right, y1, front), V(right, y1, back), V(left, y1, back), Vector3.up, BoardSide, BoardSide, Color.white);
            batch.Quad(V(left, y0, back), V(right, y0, back), V(right, y0, front), V(left, y0, front), Vector3.down, BoardSide, BoardSide, Color.white);
        }

        /// <summary>The club entrance, the hotel and the three shops the player can use.</summary>
        void BuildFronts()
        {
            var club = city.Places.Club;
            double x = club.Pos.x, front = -club.FrontZ;
            BigSign(Board.Zoboslai, x, 5.0, front + .45, 7.4, 1.45, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                double lx = x + side * 2.1;
                Put(PropField.LanternOnly, lx, -.75, front + .45, 0, .9);
                city.Lamps.Add(new StreetLamp { Pos = ToUnity(lx, 2.9, front + .9), Strength = .8f });
            }
            for (int side = -1; side <= 1; side += 2) LampAt(x + side * 8, front + 3.3);

            var hotel = city.Places.Hotel;
            BigSign(Board.Kuzgun, hotel.Pos.x, 5.1, -hotel.FrontZ + .5, 8.2, 1.3, 1);
            city.Places.Gunsmith = ShopFront(BlockX(1), BlockZ(3), -1, Board.Silahci);
            city.Places.Restaurant = ShopFront(BlockX(3), BlockZ(3), -1, Board.Lokanta);
            city.Places.Garage = ShopFront(BlockX(1), BlockZ(1), 1, Board.Garaj);
        }

        Place ShopFront(double cx, double cz, int side, Board board)
        {
            double z = cz + side * HalfBlock;
            BigSign(board, cx, 4.15, z + side * .42, 4.6, .86, side);
            return PlaceAt(cx, z + side * 2.6, z);
        }
    }
}
