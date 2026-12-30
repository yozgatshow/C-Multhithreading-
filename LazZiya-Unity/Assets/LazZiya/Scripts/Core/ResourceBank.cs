using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>One mesh of a model together with its place inside the model.</summary>
    public struct ModelPart
    {
        public string Name;
        public Mesh Mesh;
        public Matrix4x4 Matrix;
    }

    /// <summary>
    /// Everything that comes out of the Resources folder goes through here.
    /// A missing file is reported once and the game keeps running without it.
    /// </summary>
    public static class ResourceBank
    {
        static readonly HashSet<string> Reported = new HashSet<string>();
        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, List<ModelPart>> Models = new Dictionary<string, List<ModelPart>>();
        static readonly List<ModelPart> NoParts = new List<ModelPart>();

        public static int MissingCount => Reported.Count;

        /// <summary>Forgets cached assets; needed when the editor reuses the domain between runs.</summary>
        public static void Reset()
        {
            Reported.Clear();
            Materials.Clear();
            Models.Clear();
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = Resources.Load<T>(path);
            if (asset == null && Reported.Add(path)) Debug.LogError("Eksik kaynak: Resources/" + path);
            return asset;
        }

        /// <summary>Like <see cref="Load{T}"/> but silent, for files that have a built-in replacement.</summary>
        public static T LoadOptional<T>(string path) where T : Object => Resources.Load<T>(path);

        /// <summary>Shared material. Falls back to a plain lit material so a missing file stays visible but harmless.</summary>
        public static Material Material(string name)
        {
            if (Materials.TryGetValue(name, out var found) && found != null) return found;
            var material = Load<Material>("Materials/" + name);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null) material = new Material(shader) { name = name + " (eksik)" };
            }
            Materials[name] = material;
            return material;
        }

        /// <summary>A private copy of a shared material, for code that animates its values.</summary>
        public static Material MaterialCopy(string name)
        {
            var source = Material(name);
            return source == null ? null : new Material(source) { name = name };
        }

        /// <summary>
        /// The meshes of a model with their matrices in model space. The root's own transform is included:
        /// a file with a single object is imported as one node that carries the axis conversion itself.
        /// </summary>
        public static List<ModelPart> Parts(string path)
        {
            if (Models.TryGetValue(path, out var parts)) return parts;
            var prefab = Load<GameObject>(path);
            parts = NoParts;
            if (prefab != null)
            {
                parts = new List<ModelPart>();
                foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null) continue;
                    parts.Add(new ModelPart { Name = PartName(filter, prefab.transform), Mesh = filter.sharedMesh, Matrix = filter.transform.localToWorldMatrix });
                }
            }
            Models[path] = parts;
            return parts;
        }

        /// <summary>Part name of a mesh; the root node is named after the file, so its mesh name counts instead.</summary>
        public static string PartName(MeshFilter filter, Transform root) =>
            filter.transform == root && filter.sharedMesh != null ? filter.sharedMesh.name : filter.name;
    }
}
