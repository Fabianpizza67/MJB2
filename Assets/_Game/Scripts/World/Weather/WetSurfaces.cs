using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Makes roads, bike lanes, pavements and cobbles look wet from the global wetness, without new materials or
    /// draw calls: the shared materials of those surfaces get darker (all levels) and, on High only, glossier
    /// with softer grain so they pick up reflections like a film of water. Low's combined vertex-colour meshes
    /// darken in their shader through the global _CityWetness (wet surfaces are flagged in vertex alpha).
    /// Every value is restored when this component is disabled, so material assets never keep a wet look.
    /// </summary>
    public class WetSurfaces : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        public const float LowDarken = 0.86f;
        public const float MediumDarken = 0.72f;
        public const float HighDarken = 0.66f;
        public const float HighWetSmoothness = 0.5f;
        public const float HighWetBumpKeep = 0.6f;

        /// <summary>Flat (Low) names of the surfaces that get wet; their Medium and High twins follow.</summary>
        public static readonly string[] WettableNames = { "Asphalt", "BikeLane_Red", "Cobble_Square", "Sidewalk_LightGrey", "Paving_Park" };

        public static readonly int CityWetnessId = Shader.PropertyToID("_CityWetness");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");

        private struct Slot
        {
            public Material material;
            public int tier;
            public Color color;
            public float smoothness;
            public float bump;
        }

        private readonly List<Slot> slots = new List<Slot>();
        private float applied = -1f;

        /// <summary>The wetness the materials currently show (-1 before the first update).</summary>
        public float AppliedWetness => applied;

        /// <summary>How many materials this component drives.</summary>
        public int MaterialCount => slots.Count;

        /// <summary>True for a wettable surface material, whatever its level suffix.</summary>
        public static bool IsWettable(string materialName)
        {
            string name = materialName;
            if (name.EndsWith("_High"))
            {
                name = name.Substring(0, name.Length - 5);
            }
            else if (name.EndsWith("_Med"))
            {
                name = name.Substring(0, name.Length - 4);
            }
            for (int i = 0; i < WettableNames.Length; i++)
            {
                if (name == WettableNames[i])
                {
                    return true;
                }
            }
            return false;
        }

        private void Start()
        {
            QualityMaterials swapper = FindAnyObjectByType<QualityMaterials>();
            QualityMaterialLibrary library = swapper != null ? swapper.Library : null;
            if (library == null)
            {
                return;
            }
            for (int i = 0; i < library.Entries.Count; i++)
            {
                QualityMaterialLibrary.Entry entry = library.Entries[i];
                if (entry.low == null || !IsWettable(entry.low.name))
                {
                    continue;
                }
                Add(entry.low, 0);
                Add(StreetLooks.For(entry.medium, Settings.GraphicsPreset.Medium), 1);
                // The streets of High and Ultra get wet in their own shader; only a plain copy still needs help. Never the file itself.
                Material high = StreetLooks.For(entry.high, Settings.GraphicsPreset.High);
                if (high != null && high.shader.name != "CityGame/Street")
                {
                    Add(high, 2);
                }
            }
        }

        private void Add(Material material, int tier)
        {
            if (material == null)
            {
                return;
            }
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].material == material)
                {
                    return;
                }
            }
            slots.Add(new Slot
            {
                material = material,
                tier = tier,
                color = material.GetColor(BaseColorId),
                smoothness = material.HasProperty(SmoothnessId) ? material.GetFloat(SmoothnessId) : 0f,
                bump = material.HasProperty(BumpScaleId) ? material.GetFloat(BumpScaleId) : 1f
            });
        }

        private void Update()
        {
            float wetness = WeatherService.Wetness;
            if (Mathf.Abs(wetness - applied) > 0.003f || (wetness == 0f && applied != 0f))
            {
                Apply(wetness);
            }
        }

        private void OnDisable()
        {
            Restore();
        }

        /// <summary>Shows the materials at the given wetness. Public for tests.</summary>
        public void Apply(float wetness)
        {
            wetness = Mathf.Clamp01(wetness);
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                float darken = s.tier == 2 ? HighDarken : s.tier == 1 ? MediumDarken : LowDarken;
                Color c = s.color;
                float f = Mathf.Lerp(1f, darken, wetness);
                s.material.SetColor(BaseColorId, new Color(c.r * f, c.g * f, c.b * f, c.a));
                if (s.tier == 2)
                {
                    s.material.SetFloat(SmoothnessId, Mathf.Lerp(s.smoothness, HighWetSmoothness, wetness));
                    s.material.SetFloat(BumpScaleId, Mathf.Lerp(s.bump, s.bump * HighWetBumpKeep, wetness));
                }
            }
            Shader.SetGlobalFloat(CityWetnessId, wetness);
            applied = wetness;
        }

        /// <summary>Puts every material back exactly as it was.</summary>
        public void Restore()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                s.material.SetColor(BaseColorId, s.color);
                if (s.material.HasProperty(SmoothnessId))
                {
                    s.material.SetFloat(SmoothnessId, s.smoothness);
                }
                if (s.material.HasProperty(BumpScaleId))
                {
                    s.material.SetFloat(BumpScaleId, s.bump);
                }
            }
            Shader.SetGlobalFloat(CityWetnessId, 0f);
            applied = -1f;
        }
    }
}
