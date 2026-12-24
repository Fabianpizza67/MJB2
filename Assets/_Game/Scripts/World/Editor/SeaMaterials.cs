using CityGame.Core.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.EditorTools
{
    /// <summary>City/Water and Sky/Build Sea Materials: the three materials of the open sea in Resources/World, made from the ones of the canals.</summary>
    public static class SeaMaterials
    {
        private const string Folder = "Assets/_Game/Resources/World/";

        [MenuItem("City/Water and Sky/Build Sea Materials", priority = 36)]
        public static void Build()
        {
            Material low = Copy(WaterSkyLibrary.WaterMediumPath, "Sea_Low");
            Sea(low, 1f);
            low.EnableKeyword("_WATER_LOW");
            low.SetColor("_Color", new Color(0.09f, 0.24f, 0.30f));
            low.SetFloat("_Cull", (float)CullMode.Back);
            EditorUtility.SetDirty(low);
            Foam(low.GetTexture("_NormalMap"));
            Sea(Copy(WaterSkyLibrary.WaterMediumPath, "Sea_Med"), 0.75f);
            Material high = Copy(WaterSkyLibrary.WaterHighPath, "Sea_High");
            Sea(high, 1f);
            high.SetFloat("_Reflect", 0.85f);
            high.SetFloat("_Alpha", 0.93f);
            Material canal = AssetDatabase.LoadAssetAtPath<Material>(WaterSkyLibrary.WaterHighPath);
            canal.SetFloat("_Foam", 0.5f);
            EditorUtility.SetDirty(canal);
            AssetDatabase.SaveAssetIfDirty(canal);
            foreach (string name in new[] { "Sea_Low", "Sea_Med", "Sea_High" })
            {
                AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat"));
            }
            Debug.Log("Sea materials built.");
        }

        /// <summary>The material of wakes, splashes and the lights of lamps (<see cref="Coast.WaterEffects"/>).</summary>
        private static void Foam(Texture waves)
        {
            const string path = Folder + "WaterFoam.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("CityGame/WaterFoam"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_NormalMap", waves);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssetIfDirty(m);
        }

        private static void Sea(Material m, float foam)
        {
            m.EnableKeyword("_SEA");
            m.SetFloat("_Foam", foam);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetColor("_Color", new Color(0.05f, 0.17f, 0.21f));
            m.SetFloat("_Bump", 0.55f);
            m.SetFloat("_Scale1", 0.11f);
            m.SetFloat("_Scale2", 0.045f);
            EditorUtility.SetDirty(m);
        }

        private static Material Copy(string from, string name)
        {
            string path = Folder + name + ".mat";
            Material source = AssetDatabase.LoadAssetAtPath<Material>(from);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(source);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = source.shader;
                m.CopyPropertiesFromMaterial(source);
            }
            m.name = name;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
