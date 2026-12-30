using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// World positions of every streetlight head, recorded before the scenery is mesh-merged (after merging the
    /// individual lamp renderers no longer exist). StreetLightPool places its few real point lights at the
    /// lamps nearest to the camera. Filled at load by CityExpansion and SceneryMerger, and by the car test area.
    /// </summary>
    public static class LampRegistry
    {
        public const string LampMaterialName = "Lamp_Emissive";
        /// <summary>The light sits a little below the lamp head, where the glass is.</summary>
        public const float LightOffset = 0.35f;

        private static readonly List<Vector3> positions = new List<Vector3>();

        public static IReadOnlyList<Vector3> Positions => positions;

        /// <summary>A broken lamp is not on the list until it is repaired.</summary>
        public static void SetBroken(Vector3 position, bool broken)
        {
            if (!broken)
            {
                Add(position);
                return;
            }
            for (int i = positions.Count - 1; i >= 0; i--)
            {
                if ((positions[i] - position).sqrMagnitude < 0.04f)
                {
                    positions.RemoveAt(i);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            positions.Clear();
        }

        /// <summary>Adds the lamp heads under <paramref name="root"/>. Returns how many were added.</summary>
        public static int Collect(Transform root)
        {
            int added = 0;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material material = renderers[i].sharedMaterial;
                if (material == null || !material.name.StartsWith(LampMaterialName))
                {
                    continue;
                }
                Vector3 position = renderers[i].bounds.center + Vector3.down * LightOffset;
                if (!Contains(position))
                {
                    positions.Add(position);
                    added++;
                }
            }
            return added;
        }

        /// <summary>Adds one lamp position (where its light should sit), for lamps built from code without the lamp material.</summary>
        public static void Add(Vector3 position)
        {
            if (!Contains(position))
            {
                positions.Add(position);
            }
        }

        public static void Clear()
        {
            positions.Clear();
        }

        private static bool Contains(Vector3 position)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if ((positions[i] - position).sqrMagnitude < 0.01f)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
