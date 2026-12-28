using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// Swaps every scene renderer between the Low (flat colour), Medium and High (textured) material sets of
    /// the library whenever the quality level changes. One instance on the "City_Quality" object covers all
    /// buildings, roads and props of the scene. Renderers are collected once; the per-frame cost is one int
    /// compare. Swapping only happens on a change, so it never allocates during normal play.
    /// </summary>
    public class QualityMaterials : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        /// <summary>The cheap light of CityLight.hlsl, on Low only.</summary>
        public const string LightKeyword = "_CITY_LIGHT";

        [SerializeField] private QualityMaterialLibrary library;

        private readonly List<Renderer> renderers = new List<Renderer>();
        private GraphicsPreset applied;
        private bool hasApplied;

        public QualityMaterialLibrary Library => library;

        /// <summary>The preset the scene's materials currently match.</summary>
        public GraphicsPreset AppliedPreset => applied;

        public void SetLibrary(QualityMaterialLibrary value)
        {
            library = value;
        }

        private void Start()
        {
            Collect();
            Apply(QualityTier.Current);
        }

        private void Update()
        {
            GraphicsPreset current = QualityTier.Current;
            if (!hasApplied || current != applied)
            {
                Apply(current);
            }
        }

        /// <summary>Collects all mesh renderers in the loaded scenes (call again after building new scenery).</summary>
        public void Collect()
        {
            renderers.Clear();
            MeshRenderer[] found = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            renderers.AddRange(found);
        }

        /// <summary>Puts the preset's material on every collected renderer. Returns how many slots changed.</summary>
        public int Apply(GraphicsPreset preset)
        {
            applied = preset;
            hasApplied = true;
            LowCombined.Apply(preset);
            Shader.SetKeyword(GlobalKeyword.Create(LightKeyword), preset == GraphicsPreset.Low);
            if (library == null)
            {
                return 0;
            }
            int changed = 0;
            for (int r = 0; r < renderers.Count; r++)
            {
                Renderer renderer = renderers[r];
                if (renderer == null)
                {
                    continue;
                }
                Material[] materials = renderer.sharedMaterials;
                bool dirty = false;
                for (int m = 0; m < materials.Length; m++)
                {
                    Material resolved = StreetLooks.For(library.Resolve(StreetLooks.Original(materials[m]), preset), preset);
                    if (resolved != materials[m])
                    {
                        materials[m] = resolved;
                        dirty = true;
                        changed++;
                    }
                    if (preset == GraphicsPreset.High && StreetLooks.IsLawn(resolved))
                    {
                        Nature.GrassField.Add(renderer, m);
                    }
                }
                if (dirty)
                {
                    renderer.sharedMaterials = materials;
                }
            }
            return changed;
        }
    }
}
