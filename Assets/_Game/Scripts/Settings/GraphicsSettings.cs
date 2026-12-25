using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CityGame.Settings
{
    public enum GraphicsPreset
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// Applies and stores the player's graphics choices: quality preset (URP quality level Low, Medium or High),
    /// resolution scale (URP render scale, 50-100 %) and view distance (camera far plane).
    /// Saved with PlayerPrefs. On the very first start the preset is detected from the GPU.
    /// The camera settings follow whichever camera is Camera.main (menu camera or the local player camera).
    /// </summary>
    public class GraphicsSettings : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        public static readonly float[] ViewDistances = { 150f, 300f, 600f };
        public static readonly string[] PresetNames = { "Low", "Medium", "High" };
        public const float MinRenderScale = 0.5f;
        public const float MaxRenderScale = 1f;

        private const string KeyPreset = "graphics.preset";
        private const string KeyRenderScale = "graphics.renderScale";
        private const string KeyViewDistance = "graphics.viewDistance";
        private const int LowMemoryMegabytes = 2048;

        private GraphicsPreset preset = GraphicsPreset.High;
        private float renderScale = 1f;
        private int viewDistanceIndex = 2;
        private Camera appliedCamera;

#if UNITY_EDITOR
        // Play mode must not leave changed assets or a changed editor quality level behind.
        private float[] editorRenderScales;
        private int editorQualityLevel;
#endif

        public static GraphicsSettings Instance { get; private set; }

        public GraphicsPreset Preset => preset;
        public float RenderScale => renderScale;
        public int ViewDistanceIndex => viewDistanceIndex;
        public float ViewDistance => ViewDistances[viewDistanceIndex];
        public bool WasAutoDetected { get; private set; }

        /// <summary>First-start rule: graphics that are built into the processor or less than 2 GB of graphics memory get Low, the rest High.</summary>
        public static GraphicsPreset DetectPreset(string graphicsDeviceName, int graphicsMemoryMegabytes)
        {
            return BuiltIn(graphicsDeviceName) || graphicsMemoryMegabytes < LowMemoryMegabytes ? GraphicsPreset.Low : GraphicsPreset.High;
        }

        /// <summary>Intel without a number of a card, and AMD that only calls itself "Radeon Graphics" or "Vega 8": they share the memory of the computer, so that says nothing.</summary>
        private static bool BuiltIn(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            string plain = name.ToLowerInvariant().Replace("(tm)", string.Empty).Replace("(r)", string.Empty);
            return plain.Contains("intel") || plain.Contains("radeon graphics") || plain.Contains("radeon vega") && !plain.Contains("frontier") || plain.Contains("microsoft basic");
        }

        /// <summary>Default view distance for a preset: Low 150 m, Medium 300 m, High 600 m.</summary>
        public static int DefaultViewDistanceIndex(GraphicsPreset preset)
        {
            return (int)preset;
        }

        /// <summary>Index of the quality level with the preset's name, or -1 if the project lacks it.</summary>
        public static int QualityLevelIndex(GraphicsPreset preset)
        {
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == PresetNames[(int)preset])
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Switches the quality level and sets the render scale on its URP asset. Returns false if the level is missing.</summary>
        public static bool ApplyQuality(GraphicsPreset preset, float renderScale)
        {
            int level = QualityLevelIndex(preset);
            if (level < 0)
            {
                Debug.LogWarning("Quality level '" + PresetNames[(int)preset] + "' not found. Run City/Setup Graphics.");
                return false;
            }
            QualitySettings.SetQualityLevel(level, true);
            UniversalRenderPipelineAsset urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = Mathf.Clamp(renderScale, MinRenderScale, MaxRenderScale);
            }
            return true;
        }

        private void Awake()
        {
            Instance = this;
#if UNITY_EDITOR
            editorQualityLevel = QualitySettings.GetQualityLevel();
            editorRenderScales = new float[QualitySettings.names.Length];
            for (int i = 0; i < editorRenderScales.Length; i++)
            {
                UniversalRenderPipelineAsset urp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                editorRenderScales[i] = urp != null ? urp.renderScale : 1f;
            }
#endif
            Load();
            Apply();
            gameObject.AddComponent<AutoResolution>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            PlayerPrefs.Save();
#if UNITY_EDITOR
            for (int i = 0; i < editorRenderScales.Length; i++)
            {
                UniversalRenderPipelineAsset urp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                if (urp != null)
                {
                    urp.renderScale = editorRenderScales[i];
                }
            }
            QualitySettings.SetQualityLevel(editorQualityLevel, true);
#endif
        }

        private void Update()
        {
            // Camera.main changes when the local player spawns or leaves; apply camera settings to the new one.
            Camera current = Camera.main;
            if (current != appliedCamera)
            {
                ApplyCamera(current);
            }
        }

        public void SetPreset(GraphicsPreset newPreset)
        {
            preset = newPreset;
            viewDistanceIndex = DefaultViewDistanceIndex(newPreset);
            Apply();
            Save();
        }

        public void SetRenderScale(float scale)
        {
            float rounded = Mathf.Round(Mathf.Clamp(scale, MinRenderScale, MaxRenderScale) * 20f) / 20f;
            if (Mathf.Approximately(rounded, renderScale))
            {
                return;
            }
            renderScale = rounded;
            UniversalRenderPipelineAsset urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = renderScale;
            }
            Save();
        }

        public void SetViewDistance(int index)
        {
            viewDistanceIndex = Mathf.Clamp(index, 0, ViewDistances.Length - 1);
            ApplyCamera(Camera.main);
            Save();
        }

        private void Apply()
        {
            ApplyQuality(preset, renderScale);
            ApplyCamera(Camera.main);
        }

        private void ApplyCamera(Camera camera)
        {
            appliedCamera = camera;
            if (camera == null)
            {
                return;
            }
            camera.farClipPlane = ViewDistance;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = preset == GraphicsPreset.High;
                data.antialiasing = AntialiasingMode.None;
            }
        }

        private void Load()
        {
            if (!PlayerPrefs.HasKey(KeyPreset))
            {
                preset = DetectPreset(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize);
                renderScale = MaxRenderScale;
                viewDistanceIndex = DefaultViewDistanceIndex(preset);
                WasAutoDetected = true;
                Debug.Log("Graphics auto-detected: " + PresetNames[(int)preset] + " (" + SystemInfo.graphicsDeviceName +
                          ", " + SystemInfo.graphicsMemorySize + " MB)");
                Save();
                return;
            }

            preset = (GraphicsPreset)Mathf.Clamp(PlayerPrefs.GetInt(KeyPreset), 0, 2);
            renderScale = Mathf.Clamp(PlayerPrefs.GetFloat(KeyRenderScale, MaxRenderScale), MinRenderScale, MaxRenderScale);
            viewDistanceIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyViewDistance, DefaultViewDistanceIndex(preset)), 0, ViewDistances.Length - 1);
        }

        private void Save()
        {
            PlayerPrefs.SetInt(KeyPreset, (int)preset);
            PlayerPrefs.SetFloat(KeyRenderScale, renderScale);
            PlayerPrefs.SetInt(KeyViewDistance, viewDistanceIndex);
        }
    }
}
