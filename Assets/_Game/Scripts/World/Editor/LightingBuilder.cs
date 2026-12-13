using CityGame.World.Expansion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Lighting/Setup Lighting: adds QualityLighting and StreetLightPool to the "City_Quality" object and
    /// (re)creates and bakes the reflection probes in "City_ReflectionProbes". Probes are baked by day with the
    /// expansion preview present and stored as cubemaps next to the scene; they are used on Medium and High.
    /// Safe to re-run: the probe root is replaced and the cubemaps overwritten.
    /// </summary>
    public static class LightingBuilder
    {
        public const string ProbeFolder = "Assets/_Game/Scenes/Neighbourhood";
        public const int ProbeResolution = 128;

        /// <summary>Probe centre and box size: canal streets, the square, the shopping street and the park.</summary>
        public static readonly Vector3[] ProbeCenters =
        {
            new Vector3(-30f, 3f, 12f), new Vector3(30f, 3f, -12f), new Vector3(110f, 3f, 0f), new Vector3(-110f, 3f, 0f),
            new Vector3(-35f, 4f, 70f), new Vector3(30f, 4f, 67f), new Vector3(0f, 4f, -80f), new Vector3(-30f, 3f, 67f)
        };

        public static readonly Vector3[] ProbeSizes =
        {
            new Vector3(100f, 14f, 30f), new Vector3(100f, 14f, 30f), new Vector3(70f, 14f, 30f), new Vector3(70f, 14f, 30f),
            new Vector3(46f, 20f, 22f), new Vector3(70f, 16f, 22f), new Vector3(200f, 14f, 22f), new Vector3(20f, 14f, 22f)
        };

        [MenuItem("City/Lighting/Setup Lighting", priority = 40)]
        public static int Setup()
        {
            QualityMaterialLibrary library = AssetDatabase.LoadAssetAtPath<QualityMaterialLibrary>(MaterialLibraryBuilder.LibraryPath);
            GameObject quality = MaterialLibraryBuilder.EnsureSceneObject(library);
            if (quality.GetComponent<QualityLighting>() == null)
            {
                quality.AddComponent<QualityLighting>();
            }
            if (quality.GetComponent<StreetLightPool>() == null)
            {
                quality.AddComponent<StreetLightPool>();
            }
            int baked = BakeProbes();
            EditorSceneManager.MarkSceneDirty(quality.scene);
            Debug.Log("Lighting set up: " + baked + " reflection probes baked.");
            return baked;
        }

        public static int BakeProbes()
        {
            foreach (CityExpansion expansion in Object.FindObjectsByType<CityExpansion>(FindObjectsSortMode.None))
            {
                if (expansion.Generated == null)
                {
                    expansion.Build(true);
                }
            }

            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == QualityLighting.ProbeRootName)
                {
                    Object.DestroyImmediate(root);
                }
            }
            if (!AssetDatabase.IsValidFolder(ProbeFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Scenes", "Neighbourhood");
            }

            GameObject probeRoot = new GameObject(QualityLighting.ProbeRootName);
            int baked = 0;
            for (int i = 0; i < ProbeCenters.Length; i++)
            {
                GameObject go = new GameObject("ReflectionProbe_" + i);
                go.transform.SetParent(probeRoot.transform, false);
                go.transform.position = ProbeCenters[i];
                ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Baked;
                probe.size = ProbeSizes[i];
                probe.boxProjection = true;
                probe.blendDistance = 4f;
                probe.resolution = ProbeResolution;
                probe.hdr = true;
                probe.shadowDistance = 60f;
                probe.farClipPlane = 300f;
                probe.importance = 1;

                string path = ProbeFolder + "/CityProbe_" + i + ".exr";
                if (Lightmapping.BakeReflectionProbe(probe, path))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    Texture cube = AssetDatabase.LoadAssetAtPath<Texture>(path);
                    probe.mode = ReflectionProbeMode.Custom;
                    probe.customBakedTexture = cube;
                    baked++;
                }
                else
                {
                    Debug.LogWarning("Reflection probe " + i + " could not be baked.");
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            return baked;
        }
    }
}
