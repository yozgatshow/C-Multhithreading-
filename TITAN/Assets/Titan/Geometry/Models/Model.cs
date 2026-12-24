using System.Collections.Generic;
using System.Numerics;

namespace Titan.Geometry.Models
{
    /// <summary>One rigid object: a mesh per surface finish, all in the same coordinate frame.</summary>
    public sealed class Model
    {
        private readonly SortedDictionary<Finish, MeshBuilder> _builders = new SortedDictionary<Finish, MeshBuilder>();
        private Matrix4x4 _transform = Matrix4x4.Identity;

        public IEnumerable<KeyValuePair<Finish, MeshData>> Parts
        {
            get
            {
                foreach (KeyValuePair<Finish, MeshBuilder> entry in _builders)
                {
                    yield return new KeyValuePair<Finish, MeshData>(entry.Key, entry.Value.Mesh);
                }
            }
        }

        /// <summary>Placement of the shapes added from now on.</summary>
        public Matrix4x4 Transform
        {
            get => _transform;
            set
            {
                _transform = value;
                foreach (MeshBuilder builder in _builders.Values)
                {
                    builder.Transform = value;
                }
            }
        }

        public MeshBuilder this[Finish finish]
        {
            get
            {
                if (!_builders.TryGetValue(finish, out MeshBuilder builder))
                {
                    builder = new MeshBuilder { Transform = _transform };
                    _builders.Add(finish, builder);
                }

                return builder;
            }
        }
    }
}
