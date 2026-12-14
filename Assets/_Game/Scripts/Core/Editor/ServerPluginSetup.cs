using UnityEditor;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// City/Server/Setup Server Plugins: limits the database libraries in Assets/Plugins/Server to the editor and
    /// server builds (define constraint), so a client build can never contain them. Safe to run again.
    /// </summary>
    public static class ServerPluginSetup
    {
        public const string Folder = "Assets/Plugins/Server";
        public const string Constraint = "UNITY_EDITOR || UNITY_SERVER || CITY_SERVER";

        [MenuItem("City/Server/Setup Server Plugins", priority = 220)]
        public static void Setup()
        {
            string[] guids = AssetDatabase.FindAssets(string.Empty, new[] { Folder });
            int count = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                PluginImporter importer = AssetImporter.GetAtPath(path) as PluginImporter;
                if (importer == null)
                {
                    continue;
                }
                importer.SetCompatibleWithAnyPlatform(true);
                importer.DefineConstraints = new[] { Constraint };
                importer.SaveAndReimport();
                count++;
            }
            Debug.Log("Server plugins limited to editor and server builds: " + count + ".");
        }
    }
}
