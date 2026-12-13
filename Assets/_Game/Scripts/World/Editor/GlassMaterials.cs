using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// The supermarket's see-through shop glass. Low: opaque-queue alpha-test glass (clear with a few
    /// reflection streaks), so there is no transparent overdraw. Medium / High: real URP transparent glass
    /// (premultiplied, so reflections and highlights stay visible). Neither casts shadows.
    /// </summary>
    public static class GlassMaterials
    {
        public const string LowName = "Glass_Shop_Low";
        public const string HighName = "Glass_Shop_High";
        private const string MaterialFolder = "Assets/_Game/Generated/Materials";
        private const string LitShader = "Universal Render Pipeline/Lit";
        private const int StreakSize = 256;

        /// <summary>Low (alpha-tested) glass: what the scene is saved with.</summary>
        public static Material GetLow()
        {
            Material material = LoadOrCreate(LowName);
            Texture2D streaks = BuildStreakTexture();
            material.SetTexture("_BaseMap", streaks);
            material.SetColor("_BaseColor", new Color(0.62f, 0.70f, 0.74f, 1f));
            material.SetFloat("_Smoothness", 0.6f);
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Medium / High transparent glass.</summary>
        public static Material GetHigh()
        {
            Material material = LoadOrCreate(HighName);
            material.SetTexture("_BaseMap", null);
            material.SetColor("_BaseColor", new Color(0.55f, 0.66f, 0.70f, 0.07f));
            material.SetFloat("_Smoothness", 0.82f);
            // Sky reflections would wash the clear glass out by day (the shop is darker than the street).
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 1f); // premultiply: keeps reflections bright on clear glass
            material.SetFloat("_AlphaClip", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.SetShaderPassEnabled("DepthOnly", false);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreate(string name)
        {
            TextureGen.EnsureFolder();
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(LitShader));
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        /// <summary>Clear everywhere except two soft diagonal reflection streaks and a thin frosted band.</summary>
        private static Texture2D BuildStreakTexture()
        {
            Color[] pixels = new Color[StreakSize * StreakSize];
            for (int y = 0; y < StreakSize; y++)
            {
                for (int x = 0; x < StreakSize; x++)
                {
                    float u = (float)x / StreakSize;
                    float v = (float)y / StreakSize;
                    float diagonal = Mathf.Repeat(u + v * 0.6f, 1f);
                    bool streak = Mathf.Abs(diagonal - 0.30f) < 0.005f || Mathf.Abs(diagonal - 0.34f) < 0.0025f;
                    bool band = v > 0.47f && v < 0.48f;
                    float alpha = streak || band ? 1f : 0f;
                    float shade = band ? 0.85f : 1f;
                    pixels[y * StreakSize + x] = new Color(shade, shade, shade, alpha);
                }
            }
            return TextureGen.SaveAlbedo("Glass_Streaks", StreakSize, pixels, true);
        }
    }
}
