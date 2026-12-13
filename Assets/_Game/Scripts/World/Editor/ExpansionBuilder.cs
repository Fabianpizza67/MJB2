using System.Collections.Generic;
using CityGame.World.Expansion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Build Expansion: writes the Props/Detail layer names, creates every material the generated scenery
    /// needs (same assets and colours as the other City generators) into Assets/_Game/Generated/CityPalette.asset,
    /// makes sure the scene has the "City_Expansion" object and rebuilds its editor preview.
    /// Safe to re-run: the root object is reused and its generated children are replaced, never duplicated.
    /// </summary>
    public static class ExpansionBuilder
    {
        public const string RootName = "City_Expansion";
        public const string PalettePath = "Assets/_Game/Generated/CityPalette.asset";

        [MenuItem("City/Build Expansion", priority = 3)]
        public static CityExpansion Build()
        {
            EnsureLayers();
            CityPalette palette = BuildPalette();

            Scene scene = SceneManager.GetActiveScene();
            CityExpansion expansion = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == RootName)
                {
                    expansion = root.GetComponent<CityExpansion>();
                    if (expansion == null)
                    {
                        Object.DestroyImmediate(root);
                    }
                }
            }
            if (expansion == null)
            {
                GameObject go = new GameObject(RootName);
                expansion = go.AddComponent<CityExpansion>();
            }
            expansion.SetPalette(palette);
            EditorUtility.SetDirty(expansion);
            expansion.Build(true);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("City expansion built (editor preview; the game builds the same at load).");
            return expansion;
        }

        public static CityPalette BuildPalette()
        {
            TextureGen.EnsureFolder();
            List<CityPalette.Named> list = new List<CityPalette.Named>();
            foreach (MaterialSpec spec in CityMaterialSpecs.All())
            {
                list.Add(new CityPalette.Named { name = spec.name, material = Create(spec) });
            }
            list.Add(new CityPalette.Named { name = LowCombined.MaterialName, material = LowVertexColorMaterial() });
            CityPalette palette = AssetDatabase.LoadAssetAtPath<CityPalette>(PalettePath);
            if (palette == null)
            {
                palette = ScriptableObject.CreateInstance<CityPalette>();
                AssetDatabase.CreateAsset(palette, PalettePath);
            }
            palette.SetMaterials(list);
            EditorUtility.SetDirty(palette);
            AssetDatabase.SaveAssets();
            return palette;
        }

        private static Material Create(MaterialSpec spec)
        {
            switch (spec.kind)
            {
                case MaterialKind.Cheap:
                    return CityMaterials.GetCheap(spec.name, spec.color);
                case MaterialKind.Emissive:
                    return spec.name == "ShellLight" ? ShellLight(spec) : CityMaterials.GetEmissive(spec.name, spec.color);
                case MaterialKind.Glow:
                    return CityMaterials.GetAdditiveGlow(spec.name);
                case MaterialKind.ShopGlass:
                    return GlassMaterials.GetLow();
                default:
                    return CityMaterials.Get(spec.name, spec.color, spec.smoothness);
            }
        }

        /// <summary>Always-on soft ceiling light of the empty shop shells.</summary>
        /// <summary>The one material of the Low combined scenery (colour from the vertices).</summary>
        private static Material LowVertexColorMaterial()
        {
            const string path = SurfaceLibrary.MaterialFolder + "/" + LowCombined.MaterialName + ".mat";
            Shader shader = Shader.Find("CityGame/VertexColorLit");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.enableInstancing = false;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ShellLight(MaterialSpec spec)
        {
            Material material = CityMaterials.GetEmissive(spec.name, spec.color);
            material.SetColor("_EmissionColor", new Color(0.9f, 0.88f, 0.8f));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Names layers 8 to 11 "Props", "Detail", "Labels" and "DetailSmall" in the TagManager.</summary>
        public static void EnsureLayers()
        {
            Object tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            SerializedObject so = new SerializedObject(tagManager);
            SerializedProperty layers = so.FindProperty("layers");
            layers.GetArrayElementAtIndex(CityLayers.Props).stringValue = CityLayers.PropsName;
            layers.GetArrayElementAtIndex(CityLayers.Detail).stringValue = CityLayers.DetailName;
            layers.GetArrayElementAtIndex(CityLayers.Labels).stringValue = CityLayers.LabelsName;
            layers.GetArrayElementAtIndex(CityLayers.DetailSmall).stringValue = CityLayers.DetailSmallName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
