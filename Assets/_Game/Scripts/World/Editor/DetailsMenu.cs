using CityGame.World.Details;
using CityGame.World.Expansion;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Details menus. In Play mode and builds the detail pass runs by itself at load; these menus show
    /// the same result in the editor as an unsaved preview, clear it, and select the detail layers.
    /// </summary>
    public static class DetailsMenu
    {
        [MenuItem("City/Details/Preview Details", priority = 20)]
        public static void Preview()
        {
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            if (expansion == null || expansion.Palette == null)
            {
                Debug.LogError("No CityExpansion with a palette in the scene. Run City/Build Expansion first.");
                return;
            }
            Scene scene = expansion.gameObject.scene;
            DetailsBuilder.Clear();
            LampRegistry.Clear();
            DetailsBuilder.CollectingPreview = true;
            try
            {
                expansion.Build(true);
                GameObject[] roots = scene.GetRootGameObjects();
                SceneryMerger.BuildBaseDetails(roots, expansion.Palette, true);
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i].name == "City_Base" || roots[i].name == "City_Buildings" || roots[i].name == "Furniture")
                    {
                        LampRegistry.Collect(roots[i].transform);
                    }
                }
                DetailsBuilder.BuildStreets(scene, expansion.Palette, true);
            }
            finally
            {
                DetailsBuilder.CollectingPreview = false;
            }
            Debug.Log("Details preview: " + DetailsBuilder.Last);
        }

        [MenuItem("City/Details/Clear Details Preview", priority = 21)]
        public static void ClearPreview()
        {
            Scene scene = SceneManager.GetActiveScene();
            DetailsBuilder.Remove(scene);
            GameObject[] roots = scene.GetRootGameObjects();
            int removed = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == "City_Buildings")
                {
                    removed += DetailsBuilder.RemoveHouseDetails(roots[i].transform);
                }
            }
            DetailsBuilder.Clear();
            LampRegistry.Clear();
            Debug.Log("Details preview cleared (" + removed + " original houses). Expansion houses keep their details.");
        }

        [MenuItem("City/Details/Show Detail Layers In Scene View", priority = 40)]
        public static void ShowAll()
        {
            Tools.visibleLayers |= (1 << CityLayers.Detail) | (1 << CityLayers.DetailSmall);
            SceneView.RepaintAll();
        }

        [MenuItem("City/Details/Hide Detail Layers In Scene View", priority = 41)]
        public static void HideAll()
        {
            Tools.visibleLayers &= ~((1 << CityLayers.Detail) | (1 << CityLayers.DetailSmall));
            SceneView.RepaintAll();
        }
    }
}
