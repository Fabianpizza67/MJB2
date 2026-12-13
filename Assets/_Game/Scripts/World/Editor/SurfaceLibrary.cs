using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Builds the textured surface materials for the quality library. For every surface pattern it generates
    /// an albedo and a normal map at 1024 (High) and 512 (Medium) plus one shared detail map, then makes a
    /// High and a Medium twin of each flat Low material that belongs to the surface (every brick colour, every
    /// facade colour, asphalt, cobbles ...). Twins use the same neutral texture, tinted so their average colour
    /// matches the flat material. High adds a large-scale detail map (7.3 m) against visible tiling.
    /// </summary>
    public static class SurfaceLibrary
    {
        public const string MaterialFolder = "Assets/_Game/Generated/Materials";
        public const string LowFolder = "Assets/_Game/Materials";
        public const int HighSize = 1024;
        public const int MediumSize = 512;
        public const int DetailSize = 256;
        public const float DetailMeters = 7.3f;

        private struct SurfaceTextureSet
        {
            public Texture2D highAlbedo;
            public Texture2D highNormal;
            public Texture2D mediumAlbedo;
            public Texture2D mediumNormal;
            public Color meanLinear;
        }

        /// <summary>Which surface pattern a flat material uses, or null when it stays flat on every level.</summary>
        public static string SurfaceFor(string lowName)
        {
            if (lowName.StartsWith("Brick_"))
            {
                return "Brick";
            }
            if (lowName.StartsWith("Facade_"))
            {
                return "Plaster";
            }
            switch (lowName)
            {
                case "Roof_Anthracite":
                    return "RoofTiles";
                case "Asphalt":
                case "BikeLane_Red":
                    return "Asphalt";
                case "Cobble_Square":
                    return "Cobbles";
                case "Sidewalk_LightGrey":
                case "Paving_Park":
                    return "Paving";
                case "Wood_Bench":
                case "Boat_Wood":
                    return "WoodPlanks";
                case "Stone_Light":
                    return "Plaster";
                case "Ground_GreyGreen":
                    return "Grass";
                case "Stone_Quay":
                    return "QuayStone";
                default:
                    return null;
            }
        }

        public static void AddEntries(List<QualityMaterialLibrary.Entry> entries)
        {
            Texture2D detail = TextureGen.SaveAlbedo("Surf_Detail", DetailSize, SurfaceTextures.DetailVariation(DetailSize));
            Dictionary<string, SurfaceTextureSet> sets = new Dictionary<string, SurfaceTextureSet>();
            Dictionary<string, SurfaceTextures.Surface> surfaces = new Dictionary<string, SurfaceTextures.Surface>();
            for (int i = 0; i < SurfaceTextures.All.Length; i++)
            {
                surfaces.Add(SurfaceTextures.All[i].id, SurfaceTextures.All[i]);
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { LowFolder });
            List<string> paths = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
            paths.Sort(System.StringComparer.Ordinal);

            for (int i = 0; i < paths.Count; i++)
            {
                Material low = AssetDatabase.LoadAssetAtPath<Material>(paths[i]);
                string id = low != null ? SurfaceFor(low.name) : null;
                if (id == null)
                {
                    continue;
                }
                SurfaceTextures.Surface surface = surfaces[id];
                if (!sets.TryGetValue(id, out SurfaceTextureSet set))
                {
                    set = Generate(surface);
                    sets.Add(id, set);
                }
                Color tint = Tint(BaseColor(low), set.meanLinear);
                float smoothness = low.HasProperty("_Smoothness") ? low.GetFloat("_Smoothness") : 0.2f;
                Material high = Lit(low.name + "_High", set.highAlbedo, set.highNormal, surface, tint, smoothness, detail, 1f);
                Material medium = Lit(low.name + "_Med", set.mediumAlbedo, set.mediumNormal, surface, tint, smoothness, null, 0.8f);
                entries.Add(new QualityMaterialLibrary.Entry { surface = id + ":" + low.name, low = low, medium = medium, high = high });
            }
            AssetDatabase.SaveAssets();
        }

        private static SurfaceTextureSet Generate(SurfaceTextures.Surface surface)
        {
            int size = HighSize;
            Color[] albedo = new Color[size * size];
            float[] height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    surface.sampler(u, v, out Color c, out float h);
                    albedo[y * size + x] = c;
                    height[y * size + x] = h;
                }
            }
            string name = "Surf_" + surface.id;
            SurfaceTextureSet set = new SurfaceTextureSet
            {
                meanLinear = TextureGen.MeanLinear(albedo),
                highAlbedo = TextureGen.SaveAlbedo(name + "_" + size, size, albedo),
                highNormal = TextureGen.SaveNormal(name + "_N_" + size, size, height, surface.bump)
            };
            Color[] halfAlbedo = TextureGen.Half(albedo, size);
            float[] halfHeight = TextureGen.Half(height, size);
            set.mediumAlbedo = TextureGen.SaveAlbedo(name + "_" + MediumSize, MediumSize, halfAlbedo);
            set.mediumNormal = TextureGen.SaveNormal(name + "_N_" + MediumSize, MediumSize, halfHeight, surface.bump * 0.5f);
            return set;
        }

        private static Color BaseColor(Material material)
        {
            if (material.HasProperty("_BaseColor"))
            {
                return material.GetColor("_BaseColor");
            }
            return material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
        }

        /// <summary>Base colour that, multiplied with the texture, averages to the flat colour (in linear space).</summary>
        private static Color Tint(Color flat, Color meanLinear)
        {
            float r = Mathf.Clamp01(Mathf.GammaToLinearSpace(flat.r) / Mathf.Max(0.05f, meanLinear.r));
            float g = Mathf.Clamp01(Mathf.GammaToLinearSpace(flat.g) / Mathf.Max(0.05f, meanLinear.g));
            float b = Mathf.Clamp01(Mathf.GammaToLinearSpace(flat.b) / Mathf.Max(0.05f, meanLinear.b));
            return new Color(Mathf.LinearToGammaSpace(r), Mathf.LinearToGammaSpace(g), Mathf.LinearToGammaSpace(b), 1f);
        }

        private static Material Lit(string name, Texture2D albedo, Texture2D normal, SurfaceTextures.Surface surface, Color tint,
            float smoothness, Texture2D detail, float bumpScale)
        {
            TextureGen.EnsureFolder();
            string path = MaterialFolder + "/" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            Vector2 scale = Vector2.one / surface.tileMeters;
            material.SetTexture("_BaseMap", albedo);
            material.SetTextureScale("_BaseMap", scale);
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", bumpScale);
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);

            if (detail != null)
            {
                // URP applies the detail tiling on top of the base UV, so this gives one detail repeat per 7.3 m.
                material.SetTexture("_DetailAlbedoMap", detail);
                material.SetTextureScale("_DetailAlbedoMap", Vector2.one * (surface.tileMeters / DetailMeters));
                material.SetFloat("_DetailAlbedoMapScale", 1f);
                material.EnableKeyword("_DETAIL_MULX2");
            }
            else
            {
                material.SetTexture("_DetailAlbedoMap", null);
                material.DisableKeyword("_DETAIL_MULX2");
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
