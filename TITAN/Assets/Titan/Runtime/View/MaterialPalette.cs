using System;
using System.Collections.Generic;
using Titan.Geometry.Models;
using UnityEngine;

namespace Titan.Runtime
{
    /// <summary>The material for every surface finish the models use. Edit the materials in the Inspector to change the look.</summary>
    [CreateAssetMenu(menuName = "TITAN/Material Palette")]
    public sealed class MaterialPalette : ScriptableObject
    {
        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

        public Material this[Finish finish]
        {
            get
            {
                foreach (Entry entry in _entries)
                {
                    if (entry.Finish == finish && entry.Material != null)
                    {
                        return entry.Material;
                    }
                }

                throw new KeyNotFoundException($"The palette \"{name}\" has no material for {finish}.");
            }
        }

        [Serializable]
        private struct Entry
        {
            public Finish Finish;
            public Material Material;
        }
    }
}
