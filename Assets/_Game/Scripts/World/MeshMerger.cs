using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// Combines the renderers of generated scenery into one mesh per (grid cell, material, shadow mode), so a
    /// whole street of houses costs a handful of draw calls. Colliders stay on the original objects; objects
    /// that only rendered are removed afterwards. Props are merged in 16 m cells and details in 48 m cells (keeping their layer,
    /// so the quality cull distance and detail mask still apply per cell); labels and text meshes are skipped. Runs once at load, so its allocations do not matter per frame.
    /// </summary>
    public static class MeshMerger
    {
        /// <summary>Props are merged in small cells so the per-layer cull distance still removes far ones.</summary>
        public const float PropCellSize = 16f;
        /// <summary>Details are many small parts in many materials; bigger cells keep their draw calls down.</summary>
        public const float DetailCellSize = 48f;

        private struct Key
        {
            public int cellX;
            public int cellZ;
            public Material material;
            public ShadowCastingMode shadows;
            public bool receive;
            public int layer;
        }

        private sealed class KeyComparer : IEqualityComparer<Key>
        {
            public bool Equals(Key a, Key b)
            {
                return a.cellX == b.cellX && a.cellZ == b.cellZ && a.material == b.material
                       && a.shadows == b.shadows && a.receive == b.receive && a.layer == b.layer;
            }

            public int GetHashCode(Key k)
            {
                unchecked
                {
                    int hash = k.cellX * 73856093 ^ k.cellZ * 19349663;
                    hash = hash * 31 + (k.material != null ? k.material.GetInstanceID() : 0);
                    hash = hash * 31 + (int)k.shadows * 2 + (k.receive ? 1 : 0);
                    return hash * 31 + k.layer;
                }
            }
        }

        /// <summary>Merges everything under <paramref name="root"/> into children of <paramref name="output"/>. Returns the number of merged meshes.</summary>
        public static int Merge(Transform root, Transform output, float cellSize, bool keepReadable)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            Dictionary<Key, List<CombineInstance>> groups = new Dictionary<Key, List<CombineInstance>>(new KeyComparer());
            List<MeshRenderer> merged = new List<MeshRenderer>();
            Matrix4x4 toOutput = output.worldToLocalMatrix;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                if (!CanMerge(renderer, output))
                {
                    continue;
                }
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                Vector3 center = renderer.bounds.center;
                float cell = CellFor(renderer.gameObject.layer, cellSize);
                Key key = new Key
                {
                    cellX = Mathf.FloorToInt(center.x / cell),
                    cellZ = Mathf.FloorToInt(center.z / cell),
                    material = renderer.sharedMaterial,
                    shadows = renderer.shadowCastingMode,
                    receive = renderer.receiveShadows,
                    layer = renderer.gameObject.layer
                };
                if (!groups.TryGetValue(key, out List<CombineInstance> list))
                {
                    list = new List<CombineInstance>();
                    groups.Add(key, list);
                }
                list.Add(new CombineInstance { mesh = filter.sharedMesh, transform = toOutput * renderer.localToWorldMatrix });
                merged.Add(renderer);
            }

            int count = 0;
            foreach (KeyValuePair<Key, List<CombineInstance>> pair in groups)
            {
                Mesh mesh = new Mesh
                {
                    name = "Merged_" + pair.Key.material.name + "_" + pair.Key.cellX + "_" + pair.Key.cellZ,
                    indexFormat = IndexFormat.UInt32
                };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true, false);
                WorldUVs(mesh, output.localToWorldMatrix);
                mesh.RecalculateBounds();
                if (!keepReadable)
                {
                    mesh.UploadMeshData(true);
                }

                GameObject go = new GameObject(mesh.name);
                go.layer = pair.Key.layer;
                go.transform.SetParent(output, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key.material;
                renderer.shadowCastingMode = pair.Key.shadows;
                renderer.receiveShadows = pair.Key.receive;
                count++;
            }

            for (int i = 0; i < merged.Count; i++)
            {
                GameObject source = merged[i].gameObject;
                Object.DestroyImmediate(merged[i]);
                Object.DestroyImmediate(source.GetComponent<MeshFilter>());
            }
            RemoveEmpty(root, output);
            return count;
        }

        /// <summary>
        /// Planar world-space UVs (1 unit = 1 m) chosen per vertex by the dominant normal axis, so textured
        /// materials keep their real-world scale on stretched boxes; walls get v = height (brick rows stay
        /// level) and u running to the viewer's right. Tangents are rebuilt for normal maps.
        /// </summary>
        public static void WorldUVs(Mesh mesh, Matrix4x4 toWorld)
        {
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            if (normals == null || normals.Length != vertices.Length)
            {
                mesh.RecalculateNormals();
                normals = mesh.normals;
            }
            Vector2[] uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = toWorld.MultiplyPoint3x4(vertices[i]);
                Vector3 n = toWorld.MultiplyVector(normals[i]);
                float ax = Mathf.Abs(n.x);
                float ay = Mathf.Abs(n.y);
                float az = Mathf.Abs(n.z);
                if (ay >= ax && ay >= az)
                {
                    uv[i] = new Vector2(p.x, p.z);
                }
                else if (ax >= az)
                {
                    uv[i] = new Vector2(n.x > 0f ? p.z : -p.z, p.y);
                }
                else
                {
                    uv[i] = new Vector2(n.z > 0f ? -p.x : p.x, p.y);
                }
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
        }

        /// <summary>Props and both detail tiers are merged in small cells, so their cull distance still works per cell.</summary>
        public static float CellFor(int layer, float cellSize)
        {
            if (layer == CityLayers.Props)
            {
                return PropCellSize;
            }
            if (layer == CityLayers.Detail || layer == CityLayers.DetailSmall)
            {
                return DetailCellSize;
            }
            return cellSize;
        }

        public static bool IsSmallCellLayer(int layer)
        {
            return layer == CityLayers.Props || layer == CityLayers.Detail || layer == CityLayers.DetailSmall;
        }

        private static bool CanMerge(MeshRenderer renderer, Transform output)
        {
            if (!renderer.enabled || renderer.isPartOfStaticBatch || renderer.transform.IsChildOf(output))
            {
                return false;
            }
            int layer = renderer.gameObject.layer;
            if (layer == CityLayers.Labels)
            {
                return false;
            }
            if (renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null)
            {
                return false;
            }
            if (renderer.GetComponent<TMP_Text>() != null)
            {
                return false;
            }
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null;
        }

        /// <summary>Deletes leaf objects left with nothing but a Transform (deepest first); interior anchors stay.</summary>
        private static void RemoveEmpty(Transform root, Transform output)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = all.Length - 1; i >= 0; i--)
            {
                Transform t = all[i];
                if (t == null || t == root || t == output || t.childCount > 0 || t.name == ProceduralBuilding.InteriorAnchorName)
                {
                    continue;
                }
                if (t.GetComponents<Component>().Length == 1)
                {
                    Object.DestroyImmediate(t.gameObject);
                }
            }
        }
    }
}
