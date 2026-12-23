using CityGame.World.Expansion;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// At load (play mode and builds only) merges the static scenery of the original neighbourhood
    /// (City_Base, City_Buildings, Furniture and the fixed fittings of the supermarket interior) into one mesh
    /// per 160 m cell and material, like the expansion. The saved scene is untouched; colliders, lights, text,
    /// shelf slots and doors stay as they are. Runs before DayNightCycle and the quality components so they
    /// see the merged renderers.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    public class SceneryMerger : MonoBehaviour
    {
        /// <summary>Root object name, optionally followed by "/child path" to merge only that part.</summary>
        public static readonly string[] Targets = { "City_Base", "City_Buildings", "Furniture", "Supermarket_Interior/Static", Details.DetailsBuilder.RootName };
        /// <summary>Roots whose small, collider-free renderers (text, labels, products) get the Props cull distance.</summary>
        public static readonly string[] SmallPropRoots = { "City_Base", "City_Buildings", "Furniture", "Supermarket_Interior", "City_Expansion" };
        public const string MergedName = "Merged";
        public const float CellSize = 160f;
        public const float SmallSize = 1.2f;
        public const float LabelSize = 0.5f;

        private void Awake()
        {
            if (CityGame.Core.HeadlessMode.Active)
            {
                // Nothing is drawn: the server only needs the colliders, which are never merged.
                return;
            }
            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            CityExpansion expansion = FindAnyObjectByType<CityExpansion>();
            CityPalette palette = expansion != null ? expansion.Palette : null;
            if (palette != null)
            {
                BuildBaseDetails(roots, palette, false);
            }
            if (palette != null)
            {
                Nature.Greenery.DressSceneTrees(roots, palette);
            }
            MarkSmallProps(roots);
            for (int i = 0; i < roots.Length; i++)
            {
                if (System.Array.IndexOf(SmallPropRoots, roots[i].name) >= 0)
                {
                    LampRegistry.Collect(roots[i].transform);
                }
            }
            if (palette != null)
            {
                Details.DetailsBuilder.BuildStreets(gameObject.scene, palette, false);
                roots = gameObject.scene.GetRootGameObjects();
            }
            for (int t = 0; t < Targets.Length; t++)
            {
                string target = Targets[t];
                int slash = target.IndexOf('/');
                string rootName = slash < 0 ? target : target.Substring(0, slash);
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i].name != rootName)
                    {
                        continue;
                    }
                    Transform part = slash < 0 ? roots[i].transform : roots[i].transform.Find(target.Substring(slash + 1));
                    if (part == null || part.Find(MergedName) != null)
                    {
                        continue;
                    }
                    Transform merged = new GameObject(MergedName).transform;
                    merged.SetParent(part, false);
                    MeshMerger.Merge(part, merged, CellSize, false, palette != null ? palette.Get(LowCombined.MaterialName) : null);
                }
            }
        }

        /// <summary>House details on the original houses, and registration of the original streets for the detail pass.</summary>
        public static void BuildBaseDetails(GameObject[] roots, CityPalette palette, bool dontSave)
        {
            for (int i = 0; i < roots.Length; i++)
            {
                string n = roots[i].name;
                if (n == "City_Buildings")
                {
                    Details.DetailsBuilder.BuildHouses(roots[i].transform, palette, dontSave);
                }
                if (n == "City_Base" || n == "City_Buildings" || n == "Furniture")
                {
                    Details.DetailsBuilder.Collect(roots[i].transform);
                }
            }
        }

        /// <summary>
        /// True when the object is part of scenery that is mesh-merged at load (it then must not be marked for
        /// static batching: a build would pre-combine its mesh and the runtime merge could not read it).
        /// </summary>
        public static bool IsMergedAtRuntime(Transform t)
        {
            Transform root = t.root;
            for (int i = 0; i < Targets.Length; i++)
            {
                string target = Targets[i];
                int slash = target.IndexOf('/');
                if (slash < 0)
                {
                    if (root.name == target)
                    {
                        return true;
                    }
                    continue;
                }
                if (root.name != target.Substring(0, slash))
                {
                    continue;
                }
                Transform part = root.Find(target.Substring(slash + 1));
                if (part != null && (t == part || t.IsChildOf(part)))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Moves small Default-layer renderers without a collider onto the Props layer, so on Low they are
        /// culled beyond 40 m like the other small props; labels and text (under 0.5 m) go on the Labels layer
        /// with its short cull distance.
        /// </summary>
        public static int MarkSmallProps(GameObject[] roots)
        {
            int count = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                if (System.Array.IndexOf(SmallPropRoots, roots[i].name) < 0)
                {
                    continue;
                }
                MeshRenderer[] renderers = roots[i].GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    GameObject go = renderers[r].gameObject;
                    if (go.layer != 0 || go.GetComponent<Collider>() != null || IsLamp(go.transform))
                    {
                        continue;
                    }
                    Vector3 size = renderers[r].bounds.size;
                    float largest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                    if (largest < SmallSize)
                    {
                        bool label = largest < LabelSize || go.GetComponent<TMPro.TMP_Text>() != null;
                        go.layer = label ? CityLayers.Labels : CityLayers.Props;
                        count++;
                    }
                }
            }
            return count;
        }

        /// <summary>Lamp heads and glows stay with their poles (Default layer, no short cull).</summary>
        private static bool IsLamp(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.name.StartsWith("Streetlight") || p.name == "ParkLamp")
                {
                    return true;
                }
            }
            return false;
        }
    }
}
