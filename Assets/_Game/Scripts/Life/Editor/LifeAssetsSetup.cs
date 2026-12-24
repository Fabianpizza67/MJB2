using CityGame.Life;
using UnityEditor;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>Puts the daily life parts on the player and the world services object, and writes the example config from the built-in numbers. Can be run again; it changes nothing the second time.</summary>
    public static class LifeAssetsSetup
    {
        [MenuItem("City/Build Life Assets")]
        public static void Run()
        {
            Add<PlayerLife>("Assets/_Game/Prefabs/Player.prefab");
            Add<LifeNet>("Assets/_Game/Resources/Vehicles/VehicleWorld.prefab");
            AssetDatabase.SaveAssets();
            WriteExample();
            Debug.Log("[Life] The prefabs are ready.");
        }

        /// <summary>Only the example config, for after new numbers were added. Also from the command line.</summary>
        public static void WriteExample()
        {
            System.IO.File.WriteAllText("server/life.config.example.json", JsonUtility.ToJson(new LifeConfig(), true).Replace("\r\n", "\n") + "\n");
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
