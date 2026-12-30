using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// Helpers for meshes made of camera facing sprites. All four corners of a sprite sit at its centre;
    /// uv0 holds corner x, corner y (-.5 or +.5), size in metres and rotation, and the shader does the rest.
    /// </summary>
    public static class SpriteMesh
    {
        /// <summary>Bounds that are never culled, for meshes whose shader moves the vertices.</summary>
        public static readonly Bounds Everywhere = new Bounds(Vector3.zero, new Vector3(4000f, 4000f, 4000f));

        public static readonly Vector2[] Corners = { new Vector2(-.5f, -.5f), new Vector2(-.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, -.5f) };

        public static void AddIndices(List<int> indices, int first)
        {
            indices.Add(first);
            indices.Add(first + 1);
            indices.Add(first + 2);
            indices.Add(first);
            indices.Add(first + 2);
            indices.Add(first + 3);
        }

        public static void AddQuad(List<Vector3> positions, List<Vector4> corners, List<int> indices, Vector3 center, float size, float rotation)
        {
            int k = positions.Count;
            for (int i = 0; i < 4; i++)
            {
                positions.Add(center);
                corners.Add(new Vector4(Corners[i].x, Corners[i].y, size, rotation));
            }
            AddIndices(indices, k);
        }
    }
}
