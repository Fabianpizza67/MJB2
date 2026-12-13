using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Creates and reuses the shared URP Lit materials in Assets/_Game/Materials.
    /// One asset per name; colours are written every time so the code stays the source of truth.
    /// </summary>
    public static class CityMaterials
    {
        private const string Folder = "Assets/_Game/Materials";
        private const string LitShader = "Universal Render Pipeline/Lit";

        public static Material Get(string name, Color color, float smoothness = 0.1f)
        {
            return GetOrCreate(name, color, smoothness, false);
        }

        /// <summary>Cheapest Lit variant: no specular highlights, no environment reflections, no received shadows.</summary>
        public static Material GetCheap(string name, Color color)
        {
            return GetOrCreate(name, color, 0f, true);
        }

        public static Material Trim => Get("Trim_White", new Color(0.9f, 0.9f, 0.88f), 0.2f);

        /// <summary>
        /// Lit material with emission enabled but practically off. DayNightCycle drives the emission colour
        /// at runtime on a copy, so the asset itself never changes while playing. The stored colour is a tiny
        /// non-black value: URP strips the _EMISSION keyword from materials whose emission is pure black,
        /// and without the keyword the emissive shader variant could be stripped from builds.
        /// </summary>
        public static Material GetEmissive(string name, Color color)
        {
            Material material = Get(name, color, 0.5f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f));
            // URP keeps _EMISSION only when the GI flags mark the material emissive. Realtime GI is off in
            // this project, so the flag costs nothing; it just keeps the keyword.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Cheapest possible glow: URP Unlit, transparent, additive, no depth write.
        /// Black means invisible; DayNightCycle raises the colour at night.
        /// </summary>
        public static Material GetAdditiveGlow(string name)
        {
            string path = Folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            }

            material.SetColor("_BaseColor", Color.black);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.enableInstancing = true;

            if (isNew)
            {
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                EditorUtility.SetDirty(material);
            }
            return material;
        }

        public static void AssignTo(ProceduralBuilding building)
        {
            building.Materials = new BuildingMaterialSet
            {
                wall = Get(building.WallMaterialPrefix + "_" + ColorUtility.ToHtmlStringRGB(building.WallColor), building.WallColor, 0.05f),
                trim = Trim,
                glass = Get("Glass_Dark", new Color(0.06f, 0.08f, 0.09f), 0.85f),
                door = Get("Door_DarkGreen", new Color(0.09f, 0.19f, 0.14f), 0.35f),
                roof = Get("Roof_Anthracite", new Color(0.17f, 0.17f, 0.19f), 0.2f),
                slab = Get("Slab_Concrete", new Color(0.5f, 0.5f, 0.48f)),
                stone = Get("Stone_Light", new Color(0.78f, 0.76f, 0.71f), 0.15f),
                accent = Get("Accent_" + ColorUtility.ToHtmlStringRGB(building.AccentColor), building.AccentColor, 0.3f),
                shopGlass = building is PublicBuilding shop && shop.GlassFront ? GlassMaterials.GetLow() : null
            };
            EditorUtility.SetDirty(building);
        }

        /// <summary>Assigns materials, rebuilds, marks the result static and the scene dirty.</summary>
        public static void RebuildBuilding(ProceduralBuilding building)
        {
            AssignTo(building);
            building.Rebuild();
            MarkStatic(building.gameObject);
            EditorSceneManager.MarkSceneDirty(building.gameObject.scene);
        }

        /// <summary>
        /// Marks a hierarchy for static batching. Text meshes are skipped because TextMeshPro rebuilds its mesh,
        /// and so is scenery that SceneryMerger combines at load (the merge replaces static batching there).
        /// </summary>
        public static void MarkStatic(GameObject root)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                GameObject go = all[i].gameObject;
                bool skip = go.GetComponent<TMP_Text>() != null || SceneryMerger.IsMergedAtRuntime(go.transform);
                StaticEditorFlags flags = skip ? 0 : StaticEditorFlags.BatchingStatic;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
            }
        }

        private static Material GetOrCreate(string name, Color color, float smoothness, bool cheap)
        {
            string path = Folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew)
            {
                material = new Material(Shader.Find(LitShader));
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            SetToggle(material, "_SpecularHighlights", "_SPECULARHIGHLIGHTS_OFF", !cheap);
            SetToggle(material, "_EnvironmentReflections", "_ENVIRONMENTREFLECTIONS_OFF", !cheap);
            SetToggle(material, "_ReceiveShadows", "_RECEIVE_SHADOWS_OFF", !cheap);

            if (isNew)
            {
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                EditorUtility.SetDirty(material);
            }
            return material;
        }

        /// <summary>URP Lit uses "on" floats with matching "_OFF" keywords.</summary>
        private static void SetToggle(Material material, string property, string offKeyword, bool on)
        {
            material.SetFloat(property, on ? 1f : 0f);
            if (on)
            {
                material.DisableKeyword(offKeyword);
            }
            else
            {
                material.EnableKeyword(offKeyword);
            }
        }
    }
}
