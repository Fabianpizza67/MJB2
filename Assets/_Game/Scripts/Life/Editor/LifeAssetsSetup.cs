using CityGame.Life;
using UnityEditor;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>Puts the daily life parts on the player and the world services object. Can be run again; it changes nothing the second time.</summary>
    public static class LifeAssetsSetup
    {
        [MenuItem("City/Build Life Assets")]
        public static void Run()
        {
            Add<PlayerLife>("Assets/_Game/Prefabs/Player.prefab");
            Add<LifeNet>("Assets/_Game/Resources/Vehicles/VehicleWorld.prefab");
            AssetDatabase.SaveAssets();
            Debug.Log("[Life] The prefabs are ready.");
        }

        private static void Add<T>(string path) where T : Component
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root.GetComponent<T>() == null)
            {
                root.AddComponent<T>();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
