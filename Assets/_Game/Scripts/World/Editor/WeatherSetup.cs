using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Weather/Build Weather: the "Weather" object (synced WeatherState, WetSurfaces, RainEffect) and the
    /// generated rain streak texture and material. City/Weather/Toggle Rain: debug toggle in Play mode (host only).
    /// </summary>
    public static class WeatherSetup
    {
        public const string RootName = "Weather";
        public const string DropMaterialPath = SurfaceLibrary.MaterialFolder + "/Rain_Drop.mat";
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";
        private const int StreakWidth = 8;
        private const int StreakHeight = 64;

        [MenuItem("City/Weather/Build Weather", priority = 60)]
        public static void Build()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("Leave Play mode before building the weather.");
                return;
            }
            Material drop = EnsureDropMaterial();
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
            }
            Ensure<NetworkObject>(root);
            WeatherState state = Ensure<WeatherState>(root);
            Ensure<WetSurfaces>(root);
            RainEffect rain = Ensure<RainEffect>(root);

            SerializedObject stateSo = new SerializedObject(state);
            stateSo.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            stateSo.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject rainSo = new SerializedObject(rain);
            rainSo.FindProperty("dropMaterial").objectReferenceValue = drop;
            rainSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Weather built: synced state, wet surfaces and rain (F8 or City/Weather/Toggle Rain in Play mode).");
        }

        [MenuItem("City/Weather/Toggle Rain", priority = 61)]
        public static void ToggleRain()
        {
            IWeatherService weather = WeatherService.Current;
            if (!Application.isPlaying || weather == null)
            {
                Debug.LogWarning("Toggle Rain works in Play mode with the Weather object in the scene.");
                return;
            }
            if (!weather.SetRaining(!weather.IsRaining))
            {
                Debug.LogWarning("Only the host can change the weather.");
                return;
            }
            Debug.Log(weather.IsRaining ? "Rain started." : "Rain stopped; surfaces dry over about 3 minutes.");
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        /// <summary>A soft vertical streak (white, alpha fades to the ends and sides) in a transparent particle material.</summary>
        public static Material EnsureDropMaterial()
        {
            Color[] pixels = new Color[StreakWidth * StreakHeight];
            for (int y = 0; y < StreakHeight; y++)
            {
                float v = (y + 0.5f) / StreakHeight;
                float along = Mathf.Sin(v * Mathf.PI);
                for (int x = 0; x < StreakWidth; x++)
                {
                    float u = (x + 0.5f) / StreakWidth;
                    float across = 1f - Mathf.Abs(u * 2f - 1f);
                    pixels[y * StreakWidth + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(along * across * across * 1.4f));
                }
            }
            Texture2D streak = TextureGen.SaveStrip("Rain_Streak", StreakWidth, StreakHeight, pixels);

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(DropMaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, DropMaterialPath);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", streak);
            material.SetColor("_BaseColor", new Color(0.78f, 0.84f, 0.92f, 0.32f));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
