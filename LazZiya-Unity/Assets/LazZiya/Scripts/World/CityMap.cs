using UnityEngine;

namespace LazZiya
{
    /// <summary>The printed map of the town, north up, used by the minimap and the big map.</summary>
    public static class CityMap
    {
        /// <summary>Side of the mapped square in metres; the town centre is in the middle.</summary>
        public const float WorldSize = 480f;
        const int Pixels = 1024;

        public static Texture2D Draw(City city)
        {
            var canvas = new Canvas(Pixels, Pixels / WorldSize);
            canvas.Fill(-WorldSize, -WorldSize, WorldSize, WorldSize, 0x0d1a20);
            canvas.Fill(-CityLayout.EdgeX, CityLayout.QuayEdge, CityLayout.EdgeX, CityLayout.NorthEdge, 0x8d8676);
            const float half = CityLayout.Block * .5f + CityLayout.Sidewalk, block = CityLayout.Block * .5f;
            for (int i = 0; i < CityLayout.Columns; i++)
            for (int j = 0; j < CityLayout.Rows; j++)
            {
                float x = CityLayout.BlockX(i), z = CityLayout.BlockZ(j);
                canvas.Fill(x - half, z - half, x + half, z + half, 0x4b463d);
            }
            float px = CityLayout.BlockX(3), pz = CityLayout.BlockZ(2);
            canvas.Fill(px - block, pz - block, px + block, pz + block, 0x3a4a35);
            foreach (var s in city.Collision.Solids)
                if (s.Height > 4f && !s.Lamp)
                    canvas.Fill(s.X0, s.Z0, s.X1, s.Z1, 0x26221d);

            var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, true) { name = "Harita", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(canvas.Texels);
            texture.Apply(true, true);
            return texture;
        }

        sealed class Canvas
        {
            public readonly Color32[] Texels;
            readonly int size;
            readonly float scale;

            public Canvas(int size, float scale)
            {
                this.size = size;
                this.scale = scale;
                Texels = new Color32[size * size];
            }

            int Pixel(float v) => Mathf.Clamp(Mathf.RoundToInt(size * .5f + v * scale), 0, size);

            /// <summary>Fills a world rectangle; texture rows run south to north like world z.</summary>
            public void Fill(float x0, float z0, float x1, float z1, int hex)
            {
                var color = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
                int a = Pixel(x0), b = Pixel(x1), c = Pixel(z0), d = Pixel(z1);
                for (int y = c; y < d; y++)
                for (int x = a; x < b; x++)
                    Texels[y * size + x] = color;
            }
        }
    }
}
