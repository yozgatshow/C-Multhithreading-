using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry
{
    /// <summary>
    /// Indexed triangle mesh in metres. A triangle a-b-c faces the side that (b − a) × (c − a) points to,
    /// which is the front side in Unity.
    /// </summary>
    public sealed class MeshData
    {
        private readonly List<Vector3> _positions = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _indices = new List<int>();

        public IReadOnlyList<Vector3> Positions => _positions;

        public IReadOnlyList<Vector3> Normals => _normals;

        /// <summary>Texture coordinates in metres, so a texture has the same size on every part.</summary>
        public IReadOnlyList<Vector2> Uvs => _uvs;

        public IReadOnlyList<int> Indices => _indices;

        public int VertexCount => _positions.Count;

        public int TriangleCount => _indices.Count / 3;

        internal int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _positions.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            return _positions.Count - 1;
        }

        internal void AddTriangle(int a, int b, int c)
        {
            _indices.Add(a);
            _indices.Add(b);
            _indices.Add(c);
        }
    }
}
