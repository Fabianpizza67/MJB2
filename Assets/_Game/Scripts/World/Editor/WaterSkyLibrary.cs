using System.Collections.Generic;
using CityGame.Settings;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Water and sky assets, all generated: a tileable wave normal map and a cloud noise texture
    /// (Generated/Textures), the Medium and High canal water materials, the Low and full sky materials.
    /// The canal water gets a quality entry (Low keeps the flat colour material). City/Water and Sky/Build
    /// makes everything, rebuilds the material library and sets up the SkyController.
    /// </summary>
    public static class WaterSkyLibrary
    {
        public const string WaterShader = "CityGame/Water";
        public const string SkyShader = "CityGame/Sky";
        public const string WaterLowPath = SurfaceLibrary.LowFolder + "/Water_Canal.mat";
        public const string WaterMediumPath = SurfaceLibrary.MaterialFolder + "/Water_Canal_Med.mat";
        public const string WaterHighPath = SurfaceLibrary.MaterialFolder + "/Water_Canal_High.mat";
        public const string SkySimplePath = SurfaceLibrary.MaterialFolder + "/Sky_Simple.mat";
        public const string SkyFullPath = SurfaceLibrary.MaterialFolder + "/Sky_Full.mat";
        public const int WaveSize = 512;
        public const int CloudSize = 512;

        [MenuItem("City/Water and Sky/Build Water and Sky", priority = 35)]
        public static void Build()
        {
            MaterialLibraryBuilder.Rebuild();
        }

        /// <summary>Called by the material library rebuild: makes the assets and adds the water entry.</summary>
        public static void AddEntries(List<QualityMaterialLibrary.Entry> entries)
        {
            Texture2D waves = WaveTexture();
            Texture2D clouds = CloudTexture();
            Material low = AssetDatabase.LoadAssetAtPath<Material>(WaterLowPath);
            if (low == null)
            {
                Debug.LogError("Missing " + WaterLowPath + ". Run City/Build Expansion first.");
                return;
            }
            Material medium = WaterMaterial(WaterMediumPath, low.color, waves, false);
            Material high = WaterMaterial(WaterHighPath, low.color, waves, true);
            entries.Add(new QualityMaterialLibrary.Entry { surface = "Water_Canal", low = low, medium = medium, high = high });
            SkyMaterial(SkySimplePath, clouds, true);
            SkyMaterial(SkyFullPath, clouds, false);
        }

        /// <summary>Adds or updates the SkyController on the quality object.</summary>
        public static void EnsureSky(GameObject qualityRoot)
        {
            SkyController sky = qualityRoot.GetComponent<SkyController>();
            if (sky == null)
            {
                sky = qualityRoot.AddComponent<SkyController>();
            }
            Material simple = AssetDatabase.LoadAssetAtPath<Material>(SkySimplePath);
            Material full = AssetDatabase.LoadAssetAtPath<Material>(SkyFullPath);
            sky.SetMaterials(simple, full);
            EditorUtility.SetDirty(sky);
            if (full != null)
            {
                RenderSettings.skybox = full;
            }
        }

        private static Texture2D WaveTexture()
        {
            float[] height = new float[WaveSize * WaveSize];
            for (int y = 0; y < WaveSize; y++)
            {
                for (int x = 0; x < WaveSize; x++)
                {
                    float u = (float)x / WaveSize;
                    float v = (float)y / WaveSize;
                    float ripple = TextureGen.NoiseAniso(u, v, 6, 14, 71) * 0.6f + TextureGen.Fbm(u, v, 8, 4, 73) * 0.4f;
                    height[y * WaveSize + x] = ripple;
                }
            }
            return TextureGen.SaveNormal("Water_Waves_N", WaveSize, height, 3f);
        }

        private static Texture2D CloudTexture()
        {
            Color[] pixels = new Color[CloudSize * CloudSize];
            for (int y = 0; y < CloudSize; y++)
            {
                for (int x = 0; x < CloudSize; x++)
                {
                    float u = (float)x / CloudSize;
                    float v = (float)y / CloudSize;
                    float n = TextureGen.Fbm(u, v, 4, 5, 91);
                    n = Mathf.Clamp01((n - 0.3f) * 2.2f);
                    pixels[y * CloudSize + x] = new Color(n, n, n, 1f);
                }
            }
            return TextureGen.SaveAlbedo("Sky_Clouds", CloudSize, pixels);
        }

        private static Material WaterMaterial(string path, Color color, Texture2D waves, bool high)
        {
            Material material = LoadOrCreate(path, WaterShader);
            material.SetColor("_Color", color);
            material.SetTexture("_NormalMap", waves);
            material.SetFloat("_Bump", high ? 0.22f : 0.16f);
            material.SetFloat("_Reflect", high ? 0.6f : 0.5f);
            material.SetFloat("_Glint", high ? 1.5f : 1f);
            material.SetFloat("_Foam", high ? 0.5f : 0f);
            if (high)
            {
                material.EnableKeyword("_WATER_HIGH");
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.DisableKeyword("_WATER_HIGH");
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_ZWrite", 1f);
                material.SetOverrideTag("RenderType", "Opaque");
                // After the lids in boats (WaterLid), which keep the water out of their insides.
                material.renderQueue = Boats.BoatLid.Queue + 5;
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SkyMaterial(string path, Texture2D clouds, bool simple)
        {
            Material material = LoadOrCreate(path, SkyShader);
            material.SetTexture("_CloudTex", clouds);
            if (simple)
            {
                material.EnableKeyword("_SKY_SIMPLE");
            }
            else
            {
                material.DisableKeyword("_SKY_SIMPLE");
            }
            EditorUtility.SetDirty(material);
        }

        private static Material LoadOrCreate(string path, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            return material;
        }
    }
}
