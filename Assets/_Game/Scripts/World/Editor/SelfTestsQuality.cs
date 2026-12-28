using CityGame.Core.EditorTools;
using CityGame.Settings;
using CityGame.World.Expansion;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Quality-level checks. <see cref="Run"/> works in edit mode (assets and settings); <see cref="RunPlay"/>
    /// needs Play mode (actual swapping on the loaded scenery, light pool, Low combined meshes).
    /// </summary>
    public static class SelfTestsQuality
    {
        public const int Levels = 3;

        public static void Run()
        {
            QualityMaterialLibrary library = AssetDatabase.LoadAssetAtPath<QualityMaterialLibrary>(MaterialLibraryBuilder.LibraryPath);
            SelfTests.Check(library != null && library.Entries.Count > 30, "material library exists with all surfaces");
            if (library == null)
            {
                return;
            }
            LibrarySwaps(library);
            GlassAndWater(library);
            PipelineAssets();
            DetailMasks();
            LowCombinedRules();
            Sky();
        }

        /// <summary>Every variant of every entry resolves to the right material on each level.</summary>
        private static void LibrarySwaps(QualityMaterialLibrary library)
        {
            int wrong = 0;
            string first = null;
            for (int e = 0; e < library.Entries.Count; e++)
            {
                QualityMaterialLibrary.Entry entry = library.Entries[e];
                Material[] variants = { entry.low, entry.medium, entry.high };
                for (int v = 0; v < variants.Length; v++)
                {
                    if (variants[v] == null)
                    {
                        continue;
                    }
                    for (int p = 0; p < Levels; p++)
                    {
                        GraphicsPreset preset = (GraphicsPreset)p;
                        Material expected = entry.For(preset) != null ? entry.For(preset) : variants[v];
                        if (library.Resolve(variants[v], preset) != expected)
                        {
                            wrong++;
                            first = first ?? entry.surface + " " + preset;
                        }
                    }
                }
                if (entry.low == null || SelfTestsMap.IsBroken(entry.low)
                    || (entry.medium != null && SelfTestsMap.IsBroken(entry.medium))
                    || (entry.high != null && SelfTestsMap.IsBroken(entry.high)))
                {
                    wrong++;
                    first = first ?? entry.surface + " missing or broken";
                }
            }
            SelfTests.Check(wrong == 0, "material swap resolves every surface on every level (" + wrong + " wrong" + (first != null ? ", " + first : "") + ")");
        }

        private static void GlassAndWater(QualityMaterialLibrary library)
        {
            QualityMaterialLibrary.Entry glass = Find(library, "ShopGlass");
            SelfTests.Check(glass.high != null && glass.high.renderQueue >= (int)RenderQueue.Transparent, "shop glass is transparent on High");
            QualityMaterialLibrary.Entry water = Find(library, "Water_Canal");
            SelfTests.Check(water.medium != null && water.medium.shader.name == WaterSkyLibrary.WaterShader && !water.medium.IsKeywordEnabled("_WATER_HIGH"),
                "Medium water uses the simple water shader");
            SelfTests.Check(water.high != null && water.high.IsKeywordEnabled("_WATER_HIGH") && water.high.renderQueue >= (int)RenderQueue.Transparent,
                "High water has the full, see-through variant");
        }

        private static QualityMaterialLibrary.Entry Find(QualityMaterialLibrary library, string surface)
        {
            for (int i = 0; i < library.Entries.Count; i++)
            {
                if (library.Entries[i].surface == surface)
                {
                    return library.Entries[i];
                }
            }
            return default;
        }

        /// <summary>Light limits and the depth texture per level.</summary>
        private static void PipelineAssets()
        {
            SelfTests.Check(StreetLightPool.LightCounts.Length == Levels && StreetLightPool.LightCounts[0] == 4
                && StreetLightPool.LightCounts[1] == 8 && StreetLightPool.LightCounts[2] == 16, "street light pool sizes 4 / 8 / 16");
            for (int level = 0; level < Levels && level < QualitySettings.names.Length; level++)
            {
                UniversalRenderPipelineAsset asset = QualitySettings.GetRenderPipelineAssetAt(level) as UniversalRenderPipelineAsset;
                SelfTests.Check(asset != null, "quality level " + level + " has a URP asset");
                if (asset == null)
                {
                    continue;
                }
                bool high = QualityTier.ForLevel(level) >= GraphicsPreset.High;
                SelfTests.Check(asset.supportsCameraDepthTexture == high, "depth texture only on High (level " + level + ")");
                SelfTests.Check(asset.maxAdditionalLightsCount >= StreetLightPool.LightCounts[Mathf.Min(level, 2)] || high,
                    "level " + level + " allows enough additional lights for its pool");
            }
        }

        private static void DetailMasks()
        {
            int detail = 1 << CityLayers.Detail;
            int small = 1 << CityLayers.DetailSmall;
            SelfTests.Check(QualityCulling.DetailMask(GraphicsPreset.Low) == 0, "details hidden on Low");
            SelfTests.Check(QualityCulling.DetailMask(GraphicsPreset.Medium) == detail, "Medium shows only the larger details");
            SelfTests.Check(QualityCulling.DetailMask(GraphicsPreset.High) == (detail | small), "High shows all details");

            GameObject go = new GameObject("SelfTestCamera");
            try
            {
                Camera camera = go.AddComponent<Camera>();
                QualityCulling culling = go.AddComponent<QualityCulling>();
                culling.Apply(camera, GraphicsPreset.Low);
                SelfTests.Check((camera.cullingMask & (detail | small)) == 0 && (camera.cullingMask & 1) != 0, "Low camera mask hides details, keeps Default");
                culling.Apply(camera, GraphicsPreset.High);
                SelfTests.Check((camera.cullingMask & (detail | small)) == (detail | small), "High camera mask shows details");
                SelfTests.Check(LayerMask.LayerToName(CityLayers.DetailSmall) == CityLayers.DetailSmallName, "DetailSmall layer is named");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void LowCombinedRules()
        {
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            CityPalette p = expansion != null ? expansion.Palette : null;
            SelfTests.Check(p != null, "palette available for Low combine rules");
            if (p == null)
            {
                return;
            }
            SelfTests.Check(LowCombined.IsPlainColor(p.Get("Roof_Anthracite")), "plain colours are combined on Low");
            SelfTests.Check(!LowCombined.IsPlainColor(p.Get("Lamp_Emissive")), "emissive lamps are not combined");
            SelfTests.Check(!LowCombined.IsPlainColor(p.Get("Glass_Shop_Low")), "shop glass is not combined");
            Material vertexColor = p.Get(LowCombined.MaterialName);
            SelfTests.Check(vertexColor != null && !SelfTestsMap.IsBroken(vertexColor), "Low combined material compiles");
        }

        private static void Sky()
        {
            SkyController sky = Object.FindAnyObjectByType<SkyController>();
            SelfTests.Check(sky != null, "SkyController in the scene");
            Material simple = AssetDatabase.LoadAssetAtPath<Material>(WaterSkyLibrary.SkySimplePath);
            Material full = AssetDatabase.LoadAssetAtPath<Material>(WaterSkyLibrary.SkyFullPath);
            SelfTests.Check(simple != null && simple.IsKeywordEnabled("_SKY_SIMPLE"), "Low sky is the simple gradient");
            SelfTests.Check(full != null && !full.IsKeywordEnabled("_SKY_SIMPLE") && full.GetTexture("_CloudTex") != null, "full sky has clouds");
        }

        /// <summary>Play-mode checks on the loaded, merged scenery. Restores the quality level afterwards.</summary>
        public static void RunPlay()
        {
            QualityMaterials swapper = Object.FindAnyObjectByType<QualityMaterials>();
            StreetLightPool pool = Object.FindAnyObjectByType<StreetLightPool>();
            SelfTests.Check(swapper != null && swapper.Library != null, "QualityMaterials with a library");
            SelfTests.Check(pool != null, "StreetLightPool in the scene");
            SelfTests.Check(LowCombined.Count > 50, "Low combined meshes were built (" + LowCombined.Count + ")");
            SelfTests.Check(LampRegistry.Positions.Count > 50, "lamps registered (" + LampRegistry.Positions.Count + ")");
            if (swapper == null || pool == null)
            {
                return;
            }

            MeshRenderer brick = FindMerged("Merged_Brick_");
            Material brickLow = brick != null ? brick.sharedMaterial : null;
            int original = QualitySettings.GetQualityLevel();
            for (int level = 0; level < Levels; level++)
            {
                QualitySettings.SetQualityLevel(level, true);
                GraphicsPreset preset = QualityTier.ForLevel(level);
                swapper.Apply(preset);
                if (brick != null)
                {
                    Material expected = StreetLooks.For(swapper.Library.Resolve(brickLow, preset), preset);
                    SelfTests.Check(brick.sharedMaterial == expected && !SelfTestsMap.IsBroken(expected), "brick material swapped on " + preset);
                }
                SelfTests.Check(LowCombined.ShowingCombined == (preset == GraphicsPreset.Low), "Low combined meshes shown only on Low (" + preset + ")");
                int lit = pool.Refresh(Vector3.zero, preset, 1f);
                int expectedLights = Mathf.Min(StreetLightPool.LightCounts[(int)preset], LampRegistry.Positions.Count);
                SelfTests.Check(lit == expectedLights, "night street lights on " + preset + ": " + lit + " of " + expectedLights);
                SelfTests.Check(pool.Refresh(Vector3.zero, preset, 0f) == 0, "no street lights by day on " + preset);
            }
            QualitySettings.SetQualityLevel(original, true);
            swapper.Apply(QualityTier.Current);
        }

        private static MeshRenderer FindMerged(string prefix)
        {
            MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].name.StartsWith(prefix))
                {
                    return renderers[i];
                }
            }
            return null;
        }
    }
}
