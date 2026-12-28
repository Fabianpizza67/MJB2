using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CityGame.Settings.EditorTools
{
    /// <summary>
    /// The High preset's renderer: a copy of the lean renderer in Forward+ (no per-object light limit, so all
    /// 16 pooled street lights show) with one renderer feature, light Screen Space Ambient Occlusion
    /// (half resolution; Ultra uses the full size). Low and Medium keep the plain Forward renderer without features.
    /// </summary>
    public static class HighRendererSetup
    {
        private const string SsaoTypeName = "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion";

        public static UniversalRendererData Create(string basePath, string path, bool ultra)
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path) == null)
            {
                AssetDatabase.CopyAsset(basePath, path);
            }
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (sub is ScriptableRendererFeature)
                {
                    AssetDatabase.RemoveObjectFromAsset(sub);
                    Object.DestroyImmediate(sub, true);
                }
            }

            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            SerializedObject so = new SerializedObject(renderer);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            features.ClearArray();
            map.ClearArray();
            so.FindProperty("m_RenderingMode").intValue = 2; // Forward+
            so.FindProperty("m_DepthPrimingMode").intValue = 0;

            ScriptableRendererFeature ssao = CreateSsao(ultra);
            if (ssao != null)
            {
                AssetDatabase.AddObjectToAsset(ssao, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId);
                Append(features, map, ssao, localId);
            }
            World.CityReflections mirror = ScriptableObject.CreateInstance<World.CityReflections>();
            mirror.name = "CityReflections";
            AssetDatabase.AddObjectToAsset(mirror, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mirror, out string _, out long mirrorId);
            Append(features, map, mirror, mirrorId);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
            return renderer;
        }

        private static void Append(SerializedProperty features, SerializedProperty map, ScriptableRendererFeature feature, long id)
        {
            int at = features.arraySize;
            features.arraySize = at + 1;
            features.GetArrayElementAtIndex(at).objectReferenceValue = feature;
            map.arraySize = at + 1;
            map.GetArrayElementAtIndex(at).longValue = id;
        }

        private static ScriptableRendererFeature CreateSsao(bool ultra)
        {
            Type type = typeof(UniversalRendererData).Assembly.GetType(SsaoTypeName);
            if (type == null)
            {
                Debug.LogWarning("SSAO renderer feature not found in this URP version; High runs without AO.");
                return null;
            }
            ScriptableRendererFeature feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = "LightSSAO";
            SerializedObject so = new SerializedObject(feature);
            SetFloat(so, "m_Settings.Intensity", ultra ? 1.1f : 0.9f);
            SetFloat(so, "m_Settings.DirectLightingStrength", 0.2f);
            SetFloat(so, "m_Settings.Radius", ultra ? 0.45f : 0.35f);
            SetFloat(so, "m_Settings.Falloff", 60f);
            // Normals from the depth: the shaders of the game write no normals of their own, and would be left out otherwise.
            SerializedProperty source = so.FindProperty("m_Settings.Source");
            if (source != null)
            {
                source.intValue = 0;
            }
            SetBool(so, "m_Settings.Downsample", !ultra);
            SetBool(so, "m_Settings.AfterOpaque", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            return feature;
        }

        private static void SetFloat(SerializedObject so, string path, float value)
        {
            SerializedProperty property = so.FindProperty(path);
            if (property != null)
            {
                property.floatValue = value;
            }
        }

        private static void SetBool(SerializedObject so, string path, bool value)
        {
            SerializedProperty property = so.FindProperty(path);
            if (property != null)
            {
                property.boolValue = value;
            }
        }
    }
}
