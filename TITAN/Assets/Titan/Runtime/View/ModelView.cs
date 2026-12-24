using System.Collections.Generic;
using Titan.Geometry;
using Titan.Geometry.Models;
using UnityEngine;

namespace Titan.Runtime
{
    /// <summary>Shows a model with one renderer per surface finish. It has no part in the physics.</summary>
    internal sealed class ModelView : MonoBehaviour
    {
        private readonly Dictionary<Finish, MeshRenderer> _parts = new Dictionary<Finish, MeshRenderer>();
        private MaterialPalette _palette;

        public static ModelView Create(string name, Transform parent, MaterialPalette palette, Model model)
        {
            var view = new GameObject(name).AddComponent<ModelView>();
            view.transform.SetParent(parent, false);
            view._palette = palette;
            view.Show(model);
            return view;
        }

        public MeshRenderer this[Finish finish] => _parts[finish];

        /// <summary>Replaces the shown model and reuses the meshes of the previous one.</summary>
        public void Show(Model model)
        {
            foreach (MeshRenderer part in _parts.Values)
            {
                part.enabled = false;
            }

            foreach (KeyValuePair<Finish, MeshData> part in model.Parts)
            {
                MeshRenderer view = GetPart(part.Key);
                MeshConversion.Fill(view.GetComponent<MeshFilter>().sharedMesh, part.Value);
                view.enabled = true;
            }
        }

        private MeshRenderer GetPart(Finish finish)
        {
            if (_parts.TryGetValue(finish, out MeshRenderer existing))
            {
                return existing;
            }

            var part = new GameObject(finish.ToString());
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = $"{name} {finish}" };
            MeshRenderer view = part.AddComponent<MeshRenderer>();
            view.sharedMaterial = _palette[finish];
            _parts.Add(finish, view);
            return view;
        }

        private void OnDestroy()
        {
            // Meshes made at runtime stay in memory until somebody destroys them.
            foreach (MeshRenderer part in _parts.Values)
            {
                if (part != null)
                {
                    Destroy(part.GetComponent<MeshFilter>().sharedMesh);
                }
            }
        }
    }
}
