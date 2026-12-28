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
        public static int Merge(Transform root, Transform output, float cellSize, bool keepReadable, Material lowCombined = null)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            Dictionary<Key, List<CombineInstance>> groups = new Dictionary<Key, List<CombineInstance>>(new KeyComparer());
            Dictionary<Key, bool> casters = new Dictionary<Key, bool>(new KeyComparer());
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
                Bounds bounds = renderer.bounds;
                Vector3 center = bounds.center;
                float cell = CellFor(renderer.gameObject.layer, cellSize);
                // Cells are centred on the origin, so the middle of the map (spawn, main canal) sits inside one
                // cell instead of on the corner of four, which would draw every material four times there.
                Key key = new Key
                {
                    cellX = Mathf.FloorToInt(center.x / cell + 0.5f),
                    cellZ = Mathf.FloorToInt(center.z / cell + 0.5f),
                    material = renderer.sharedMaterial,
                    shadows = ShadowCastingMode.On,
                    receive = renderer.receiveShadows,
                    layer = renderer.gameObject.layer
                };
                if (!groups.TryGetValue(key, out List<CombineInstance> list))
                {
                    list = new List<CombineInstance>();
                    groups.Add(key, list);
                    casters[key] = false;
                }
                // One draw per material and cell: the merged mesh casts shadows when any part that is not flat
                // ground did (a few small parts that had shadows off then cast them too, which is invisible).
                if (renderer.shadowCastingMode != ShadowCastingMode.Off && !IsFlatGround(bounds))
                {
                    casters[key] = true;
                }
                list.Add(new CombineInstance { mesh = OpenWheel.Fits(renderer) ? OpenWheel.Shape : filter.sharedMesh, transform = toOutput * renderer.localToWorldMatrix });
                merged.Add(renderer);
            }

            int count = 0;
            List<MeshRenderer> created = new List<MeshRenderer>();
            List<Vector2Int> createdCells = new List<Vector2Int>();
            foreach (KeyValuePair<Key, List<CombineInstance>> pair in groups)
            {
                Mesh mesh = new Mesh
                {
                    name = "Merged_" + pair.Key.material.name + "_" + pair.Key.cellX + "_" + pair.Key.cellZ,
                    indexFormat = IndexFormat.UInt32
                };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true, false);
                WorldUVs(mesh, output.localToWorldMatrix);
                if (pair.Key.material.name == WindowPanes.Glass)
                {
                    WindowPanes.Write(mesh, pair.Value, output.localToWorldMatrix);
                }
                mesh.RecalculateBounds();

                GameObject go = new GameObject(mesh.name);
                go.layer = pair.Key.layer;
                go.transform.SetParent(output, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                if (Application.isPlaying)
                {
                    OwnedMesh.Attach(go, mesh);
                }
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key.material;
                renderer.shadowCastingMode = casters[pair.Key] ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = pair.Key.receive;
                created.Add(renderer);
                createdCells.Add(new Vector2Int(pair.Key.cellX, pair.Key.cellZ));
                count++;
            }

            if (lowCombined != null && Application.isPlaying)
            {
                LowCombined.Build(output, created, createdCells, lowCombined, keepReadable);
            }
            if (!keepReadable)
            {
                for (int i = 0; i < created.Count; i++)
                {
                    Mesh mesh = created[i].GetComponent<MeshFilter>().sharedMesh;
                    if (created[i].sharedMaterial.shader.name != LowCombined.VertexColourShader)
                    {
                        mesh.colors32 = null; // only needed while building the Low combined meshes
                    }
                    mesh.UploadMeshData(true);
                }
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

        /// <summary>
        /// Thin surfaces lying on the ground (roads, pavements, grass, water, paint) cast no visible shadow, so
        /// they are merged as receivers only and skip the shadow pass.
        /// </summary>
        public static bool IsFlatGround(Bounds bounds)
        {
            return bounds.size.y < FlatHeight && bounds.max.y < FlatTop;
        }

        public const float FlatHeight = 0.25f;
        public const float FlatTop = 0.6f;

        /// <summary>Props are merged in 16 m cells and details in 48 m cells, so their cull distance still works per cell.</summary>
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
            // Shapes of the island keep a colour and a kind in every corner, and texts their place in the letters: merging would overwrite that.
            if (renderer.sharedMaterial == Island.IslandWorld.Material || renderer.name == "Texts")
            {
                return false;
            }
            // Hidden objects stay out: merging them would make them visible again (e.g. the supermarket's own
            // door leaves, switched off because the sliding door replaces them).
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.isPartOfStaticBatch || renderer.transform.IsChildOf(output))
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
