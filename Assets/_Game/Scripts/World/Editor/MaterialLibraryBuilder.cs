using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Materials/Rebuild Material Library: generates the procedural textures, creates one material per
    /// surface type plus its flat Low twin, writes Assets/_Game/Generated/MaterialLibrary.asset and makes sure
    /// the scene has the "City_Quality" object whose QualityMaterials swaps the sets at runtime.
    /// Safe to re-run: textures and materials are overwritten in place, the scene object is reused.
    /// </summary>
    public static class MaterialLibraryBuilder
    {
        public const string LibraryPath = "Assets/_Game/Generated/MaterialLibrary.asset";
        public const string QualityRootName = "City_Quality";

        [MenuItem("City/Materials/Rebuild Material Library", priority = 30)]
        public static QualityMaterialLibrary Rebuild()
        {
            TextureGen.EnsureFolder();
            List<QualityMaterialLibrary.Entry> entries = new List<QualityMaterialLibrary.Entry>();
            entries.Add(new QualityMaterialLibrary.Entry
            {
                surface = "ShopGlass",
                low = GlassMaterials.GetLow(),
                high = GlassMaterials.GetHigh()
            });
            SurfaceLibrary.AddEntries(entries);
            WaterSkyLibrary.AddEntries(entries);

            QualityMaterialLibrary library = AssetDatabase.LoadAssetAtPath<QualityMaterialLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<QualityMaterialLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.SetEntries(entries);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            EnsureSceneObject(library);
            Debug.Log("Material library rebuilt: " + entries.Count + " surfaces.");
            return library;
        }

        /// <summary>Scenery merged at load must not be static-batched by a build (see SceneryMerger).</summary>
        public static int ClearStaticBatchingOnMergedScenery(Scene scene)
        {
            int cleared = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    if ((flags & StaticEditorFlags.BatchingStatic) != 0 && SceneryMerger.IsMergedAtRuntime(t))
                    {
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                        cleared++;
                    }
                }
            }
            return cleared;
        }

        /// <summary>The scene object that carries the runtime quality components.</summary>
        public static GameObject EnsureSceneObject(QualityMaterialLibrary library)
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject root = null;
            foreach (GameObject candidate in scene.GetRootGameObjects())
            {
                if (candidate.name == QualityRootName)
                {
                    root = candidate;
                }
            }
            if (root == null)
            {
                root = new GameObject(QualityRootName);
            }
            QualityMaterials swapper = root.GetComponent<QualityMaterials>();
            if (swapper == null)
            {
                swapper = root.AddComponent<QualityMaterials>();
            }
            swapper.SetLibrary(library);
            EditorUtility.SetDirty(swapper);
            if (root.GetComponent<QualityCulling>() == null)
            {
                root.AddComponent<QualityCulling>();
            }
            if (root.GetComponent<SceneryMerger>() == null)
            {
                root.AddComponent<SceneryMerger>();
            }
            WaterSkyLibrary.EnsureSky(root);
            if (root.GetComponent<QualityLighting>() == null)
            {
                root.AddComponent<QualityLighting>();
            }
            if (root.GetComponent<StreetLightPool>() == null)
            {
                root.AddComponent<StreetLightPool>();
            }
            ClearStaticBatchingOnMergedScenery(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            return root;
        }
    }
}
