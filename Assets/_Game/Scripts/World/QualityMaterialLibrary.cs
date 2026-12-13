using System;
using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Pairs of materials per surface: a flat Low material (what the scene is saved with), an optional
    /// Medium one and a detailed High one. Created by City/Materials/Rebuild Material Library.
    /// </summary>
    [CreateAssetMenu(menuName = "City/Quality Material Library")]
    public class QualityMaterialLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string surface;
            public Material low;
            public Material medium;
            public Material high;

            public Material For(GraphicsPreset preset)
            {
                switch (preset)
                {
                    case GraphicsPreset.Low:
                        return low;
                    case GraphicsPreset.Medium:
                        return medium != null ? medium : high;
                    default:
                        return high;
                }
            }
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        [NonSerialized] private Dictionary<Material, int> lookup;

        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>Editor: replaces all entries.</summary>
        public void SetEntries(List<Entry> newEntries)
        {
            entries = newEntries;
            lookup = null;
        }

        /// <summary>The material to use at a preset for any variant of an entry, or the input when it is unknown.</summary>
        public Material Resolve(Material material, GraphicsPreset preset)
        {
            if (material == null)
            {
                return null;
            }
            if (lookup == null)
            {
                BuildLookup();
            }
            if (!lookup.TryGetValue(material, out int index))
            {
                return material;
            }
            Material result = entries[index].For(preset);
            return result != null ? result : material;
        }

        private void BuildLookup()
        {
            lookup = new Dictionary<Material, int>();
            for (int i = 0; i < entries.Count; i++)
            {
                Add(entries[i].low, i);
                Add(entries[i].medium, i);
                Add(entries[i].high, i);
            }
        }

        private void Add(Material material, int index)
        {
            if (material != null && !lookup.ContainsKey(material))
            {
                lookup.Add(material, index);
            }
        }
    }
}
