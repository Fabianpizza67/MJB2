using CityGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CityGame.Settings.EditorTools
{
    /// <summary>
    /// City/Setup Graphics: creates the lean URP renderer (Low, Medium), the High renderer (Forward+ with light
    /// SSAO), the Low/Medium/High/Ultra URP assets and quality levels, the light post-processing profile (tone
    /// mapping, subtle bloom, vignette, colour grading driven by QualityLighting), and the scene objects
    /// "PostProcessing" and "Settings".
    /// Safe to run again: assets are updated in place, scene objects are deleted and recreated.
    /// </summary>
    public static class GraphicsSetup
    {
        private const string Folder = "Assets/_Game/Settings/URP";
        private const string TemplateRenderer = "Assets/Settings/PC_Renderer.asset";
        private const string TemplateAsset = "Assets/Settings/PC_RPAsset.asset";
        private const string RendererPath = Folder + "/URP_Renderer.asset";
        private const string HighRendererPath = Folder + "/URP_Renderer_High.asset";
        private const string UltraRendererPath = Folder + "/URP_Renderer_Ultra.asset";
        private const string ProfilePath = Folder + "/PostProcess_Light.asset";
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";

        private struct PresetSpec
        {
            public float shadowDistance;
            public int cascades;
            public int shadowResolution;
            public bool softShadows;
            public int msaa;
            public bool hdr;
            public int lightsPerObject;
            public bool highRenderer;
            public bool ultraRenderer;
        }

        private static readonly PresetSpec[] Specs =
        {
            new PresetSpec { shadowDistance = 20f, cascades = 1, shadowResolution = 1024, softShadows = false, msaa = 1, hdr = false, lightsPerObject = 4 },
            new PresetSpec { shadowDistance = 40f, cascades = 2, shadowResolution = 2048, softShadows = false, msaa = 2, hdr = false, lightsPerObject = 8 },
            new PresetSpec { shadowDistance = 80f, cascades = 4, shadowResolution = 2048, softShadows = true, msaa = 4, hdr = true, lightsPerObject = 8, highRenderer = true },
            new PresetSpec { shadowDistance = 140f, cascades = 4, shadowResolution = 4096, softShadows = true, msaa = 4, hdr = true, lightsPerObject = 8, highRenderer = true, ultraRenderer = true },
        };

        [MenuItem("City/Setup Graphics", priority = 20)]
        public static void Setup()
        {
            VolumeProfile profile = SetupLevels();
            SetupScene(profile);
            TagPlayerCamera();

            AssetDatabase.SaveAssets();
            Debug.Log("Graphics setup done: quality levels " + string.Join(", ", QualitySettings.names));
        }

        /// <summary>Only the assets and quality levels; the scene and the player stay as they are. Also for a hidden Unity.</summary>
        [MenuItem("City/Setup Graphics Levels Only", priority = 21)]
        public static void SetupLevelsOnly()
        {
            SetupLevels();
            AssetDatabase.SaveAssets();
            Debug.Log("Graphics levels done: " + string.Join(", ", QualitySettings.names));
        }

        private static VolumeProfile SetupLevels()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Settings", "URP");
            }

            UniversalRendererData renderer = CreateRenderer();
            UniversalRendererData highRenderer = HighRendererSetup.Create(RendererPath, HighRendererPath, false);
            UniversalRendererData ultraRenderer = HighRendererSetup.Create(RendererPath, UltraRendererPath, true);
            UniversalRenderPipelineAsset[] assets = new UniversalRenderPipelineAsset[Specs.Length];
            for (int i = 0; i < Specs.Length; i++)
            {
                assets[i] = CreatePipelineAsset(GraphicsSettings.PresetNames[i], Specs[i], Specs[i].ultraRenderer ? ultraRenderer : Specs[i].highRenderer ? highRenderer : renderer);
            }
            SetupQualityLevels(assets);
            UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = assets[(int)GraphicsPreset.High];

            return CreateProfile();
        }

        /// <summary>Copy of the template renderer in plain Forward mode with no renderer features (no SSAO).</summary>
        private static UniversalRendererData CreateRenderer()
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath) == null)
            {
                AssetDatabase.CopyAsset(TemplateRenderer, RendererPath);
            }
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(RendererPath))
            {
                if (sub is ScriptableRendererFeature)
                {
                    AssetDatabase.RemoveObjectFromAsset(sub);
                    Object.DestroyImmediate(sub, true);
                }
            }

            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            SerializedObject so = new SerializedObject(renderer);
            so.FindProperty("m_RendererFeatures").ClearArray();
            so.FindProperty("m_RendererFeatureMap").ClearArray();
            so.FindProperty("m_RenderingMode").intValue = 0; // Forward: cheapest with a single light
            so.FindProperty("m_DepthPrimingMode").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            return renderer;
        }

        private static UniversalRenderPipelineAsset CreatePipelineAsset(string name, PresetSpec spec, UniversalRendererData renderer)
        {
            string path = Folder + "/URP_" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path) == null)
            {
                AssetDatabase.CopyAsset(TemplateAsset, path);
            }
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);

            SerializedObject so = new SerializedObject(asset);
            SerializedProperty renderers = so.FindProperty("m_RendererDataList");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            so.FindProperty("m_DefaultRendererIndex").intValue = 0;
            // High only: the water shader reads scene depth for its darker, more see-through edges.
            so.FindProperty("m_RequireDepthTexture").boolValue = spec.highRenderer;
            so.FindProperty("m_RequireOpaqueTexture").boolValue = false;
            so.FindProperty("m_SupportsTerrainHoles").boolValue = false;
            so.FindProperty("m_EnableLODCrossFade").boolValue = false;
            so.FindProperty("m_UseAdaptivePerformance").boolValue = false;
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            // Shadowless point lights only (shop lights and the StreetLightPool): per-pixel on every level, so a
            // lamp's light pool also shows on large merged meshes with few vertices.
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = spec.lightsPerObject;
            so.FindProperty("m_RenderScale").floatValue = 1f;
            so.FindProperty("m_SupportsHDR").boolValue = spec.hdr;
            so.FindProperty("m_MSAA").intValue = spec.msaa;
            so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = spec.shadowResolution;
            so.FindProperty("m_ShadowDistance").floatValue = spec.shadowDistance;
            so.FindProperty("m_ShadowCascadeCount").intValue = spec.cascades;
            so.FindProperty("m_Cascade2Split").floatValue = 0.3f;
            so.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.08f, 0.22f, 0.5f);
            so.FindProperty("m_SoftShadowsSupported").boolValue = spec.softShadows;
            so.FindProperty("m_SoftShadowQuality").intValue = spec.ultraRenderer ? 3 : 2; // high or medium, only used when soft shadows are on
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>Replaces the template's Mobile/PC levels with Low, Medium and High for every platform.</summary>
        private static void SetupQualityLevels(UniversalRenderPipelineAsset[] assets)
        {
            Object qualityAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            SerializedObject so = new SerializedObject(qualityAsset);
            SerializedProperty levels = so.FindProperty("m_QualitySettings");
            while (levels.arraySize < assets.Length)
            {
                levels.InsertArrayElementAtIndex(levels.arraySize - 1);
            }
            while (levels.arraySize > assets.Length)
            {
                levels.DeleteArrayElementAtIndex(levels.arraySize - 1);
            }

            for (int i = 0; i < assets.Length; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = GraphicsSettings.PresetNames[i];
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                level.FindPropertyRelative("vSyncCount").intValue = 1;
                level.FindPropertyRelative("antiAliasing").intValue = 0;
                level.FindPropertyRelative("shadowDistance").floatValue = Specs[i].shadowDistance;
                level.FindPropertyRelative("lodBias").floatValue = 1f;
                level.FindPropertyRelative("realtimeReflectionProbes").boolValue = false;
                level.FindPropertyRelative("excludedTargetPlatforms").ClearArray();
            }

            SerializedProperty defaults = so.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i++)
            {
                SerializedProperty entry = defaults.GetArrayElementAtIndex(i);
                bool server = entry.FindPropertyRelative("first").stringValue == "Server";
                entry.FindPropertyRelative("second").intValue = server ? (int)GraphicsPreset.Low : (int)GraphicsPreset.High;
            }
            so.FindProperty("m_CurrentQuality").intValue = (int)GraphicsPreset.High;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static VolumeProfile CreateProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(profile.components[i], true);
            }
            profile.components.Clear();

            Tonemapping tonemapping = AddComponent<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.Neutral);
            Bloom bloom = AddComponent<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.2f);
            bloom.scatter.Override(0.6f);
            // Neutral here; QualityLighting blends day, dusk and night values in at runtime.
            ColorAdjustments color = AddComponent<ColorAdjustments>(profile);
            color.postExposure.Override(0f);
            color.contrast.Override(0f);
            color.saturation.Override(0f);
            WhiteBalance whiteBalance = AddComponent<WhiteBalance>(profile);
            whiteBalance.temperature.Override(0f);
            whiteBalance.tint.Override(0f);
            Vignette vignette = AddComponent<Vignette>(profile);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.4f);
            // Off here; QualityLighting turns it on for who wants it (MotionBlurSetting). In the profile so that its shader goes into the build.
            MotionBlur blur = AddComponent<MotionBlur>(profile);
            blur.mode.Override(MotionBlurMode.CameraOnly);
            blur.quality.Override(MotionBlurQuality.Medium);
            blur.intensity.Override(0f);
            blur.clamp.Override(0.04f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T AddComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void SetupScene(VolumeProfile profile)
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "PostProcessing" || root.name == "Settings")
                {
                    Object.DestroyImmediate(root);
                }
            }

            GameObject post = new GameObject("PostProcessing");
            Volume volume = post.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            GameObject settings = new GameObject("Settings");
            settings.AddComponent<GraphicsSettings>();
            AssignControls(settings.AddComponent<SettingsWindow>(), controls);
            AssignControls(settings.AddComponent<FpsCounter>(), controls);

            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void AssignControls(Object component, InputActionAsset controls)
        {
            SerializedObject so = new SerializedObject(component);
            so.FindProperty("controls").objectReferenceValue = controls;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The local player camera becomes Camera.main once enabled, so GraphicsSettings can find it.</summary>
        private static void TagPlayerCamera()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            Camera camera = contents.GetComponentInChildren<Camera>(true);
            if (camera != null && !camera.CompareTag("MainCamera"))
            {
                camera.tag = "MainCamera";
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            }
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
