using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace CityGame.World.Expansion
{
    /// <summary>
    /// Builds the map expansion (new canals, districts, park, boundary) from code when the scene loads, on
    /// every machine (host, clients and dedicated server alike), so all players get identical scenery without
    /// any networking and the scene file stays small. In the editor the same build runs as an unsaved preview
    /// so it can be seen, baked into the NavMesh and tested; City/Build Expansion rebuilds it.
    /// Runs before everything else (execution order -500) so DayNightCycle and the quality components see it.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-500)]
    public class CityExpansion : MonoBehaviour
    {
        public const string GeneratedName = "Generated";
        public const string MergedName = "Merged";
        public const float MergeCellSize = 160f;

        [SerializeField] private CityPalette palette;

        public CityPalette Palette => palette;

        /// <summary>The root of the generated objects, or null before a build.</summary>
        public Transform Generated => transform.Find(GeneratedName);

        public void SetPalette(CityPalette value)
        {
            palette = value;
        }

        private void Awake()
        {
            if (Application.isPlaying)
            {
                Build(false);
            }
        }

#if UNITY_EDITOR
        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                EditorApplication.delayCall -= BuildPreviewIfMissing;
                EditorApplication.delayCall += BuildPreviewIfMissing;
            }
        }

        private void OnDisable()
        {
            EditorApplication.delayCall -= BuildPreviewIfMissing;
            if (!Application.isPlaying)
            {
                RemoveGenerated();
            }
        }

        private void BuildPreviewIfMissing()
        {
            if (this != null && isActiveAndEnabled && !Application.isPlaying && Generated == null)
            {
                Build(true);
            }
        }
#endif

        /// <summary>Removes any earlier build and generates everything again. Returns the generated root.</summary>
        public Transform Build(bool editorPreview)
        {
            RemoveGenerated();
            if (palette == null)
            {
                Debug.LogError("CityExpansion has no palette. Run City/Build Expansion.", this);
                return null;
            }

            Transform root = PropKit.Group(transform, GeneratedName);
            TerrainPart.Build(root, palette);
            DistrictsPart.Build(root, palette);
            StreetPropsPart.Build(root, palette);
            CivicPart.Build(root, palette);
            ParkPart.Build(root, palette);
            BoundaryPart.Build(root, palette);
            IslandTerrain.Build(root, palette);
            MainlandPart.Build(root, palette);
            Coast.CoastPart.Build(root, palette);
            Island.IslandWorld.Prepare(root, gameObject.scene, Application.isPlaying);
            if (Application.isPlaying && !CityGame.Core.HeadlessMode.Active)
            {
                HarbourShips.Create(root);
                Coast.CoastWorld.Create(root, palette);
                Coast.UnderwaterView.Create(root);
                Coast.WaterEffects.Create(root);
            }
            Roads.TrafficLightsPart.Build(root, palette);
            Roads.RoadCamerasPart.Build(root, palette);
            Roads.RoadSignsPart.Build(root, palette);
            Roads.RoadRampsPart.Build(root, palette);
            if (CityGame.Core.HeadlessMode.Active)
            {
                // No detail has a collider and nothing is drawn, so a server skips details and mesh merging.
                return root;
            }
            Details.DetailsBuilder.BuildHouses(root, palette, false);
            if (Application.isPlaying || Details.DetailsBuilder.CollectingPreview)
            {
                Details.DetailsBuilder.Collect(root);
            }

            if (Application.isPlaying || Details.DetailsBuilder.CollectingPreview)
            {
                LampRegistry.Collect(root);
            }
            Transform merged = PropKit.Group(root, MergedName);
            MeshMerger.Merge(root, merged, MergeCellSize, editorPreview, palette.Get(LowCombined.MaterialName));

            if (Application.isPlaying)
            {
                Roads.TrafficLightsView.Build(root, palette);
                Roads.RoadSignsPart.BuildFaces(root, palette);
            }
            if (editorPreview)
            {
                MarkDontSave(root);
            }
            return root;
        }

        public void RemoveGenerated()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child.name == GeneratedName)
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        /// <summary>Editor preview objects are never written to the scene file.</summary>
        private static void MarkDontSave(Transform root)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].gameObject.hideFlags = HideFlags.DontSave;
                MeshFilter filter = all[i].GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && filter.sharedMesh.name.StartsWith("Merged_"))
                {
                    filter.sharedMesh.hideFlags = HideFlags.DontSave;
                }
            }
        }
    }
}
