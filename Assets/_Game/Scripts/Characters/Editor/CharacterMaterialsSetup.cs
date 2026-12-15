using UnityEditor;
using UnityEngine;

namespace CityGame.Characters.EditorTools
{
    /// <summary>
    /// City/Setup Character Materials: makes the two shared character materials in Resources (lit by the world, and the
    /// fixed studio light for the creator and ID portraits). Safe to run again.
    /// </summary>
    public static class CharacterMaterialsSetup
    {
        private const string Folder = "Assets/_Game/Resources";

        [MenuItem("City/Setup Character Materials", priority = 22)]
        public static void Setup()
        {
            Shader shader = Shader.Find("CityGame/Character");
            if (shader == null)
            {
                Debug.LogError("Shader CityGame/Character not found.");
                return;
            }
            Make("CharacterWorld", shader, 0f);
            Make("CharacterStudio", shader, 1f);
            AssetDatabase.SaveAssets();
            Debug.Log("Character materials set up.");
        }

        private static void Make(string name, Shader shader, float studio)
        {
            string path = Folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetFloat("_Studio", studio);
            material.enableInstancing = false;
            EditorUtility.SetDirty(material);
        }
    }
}
