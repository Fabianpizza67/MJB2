using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// Low-quality draw-call saver. Merging already gives one mesh per material and cell; on Low every material
    /// is a plain colour, so all plain-colour meshes of a cell (same layer and shadow settings) are combined
    /// once more into a single vertex-coloured mesh with one shared material. On Low the combined renderer is
    /// drawn and its sources are switched off; on Medium and High it is the other way round, because those
    /// levels need the separate textured materials. Built only in play mode, at load.
    /// </summary>
    public static class LowCombined
    {
        public const string MaterialName = "Low_VertexColor";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        /// <summary>Plants have their own colours per corner and are drawn with this shader on every level.</summary>
        public const string VertexColourShader = "CityGame/VertexColorLit";
        private const int MinimumParts = 2;

        private struct Pair
        {
            public MeshRenderer[] combined;
            public MeshRenderer[] sources;
        }

        private struct GroupKey
        {
            public int cellX;
            public int cellZ;
            public int layer;
            public bool casts;
            public bool receives;
        }

        private static readonly List<Pair> pairs = new List<Pair>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");

        public static int Count => pairs.Count;

        /// <summary>True while the combined meshes are the ones drawn (Low).</summary>
        public static bool ShowingCombined { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pairs.Clear();
            ShowingCombined = false;
        }

        /// <summary>A material that is only a colour: URP Lit, opaque, no texture, no emission.</summary>
        public static bool IsPlainColor(Material material)
        {
            return material != null && material.shader != null && material.shader.name == LitShaderName
                && material.renderQueue < (int)RenderQueue.GeometryLast
                && !material.IsKeywordEnabled("_EMISSION")
                && (!material.HasProperty(BaseMapId) || material.GetTexture(BaseMapId) == null)
                && (!material.HasProperty(SurfaceId) || material.GetFloat(SurfaceId) < 0.5f);
        }

        /// <summary>
        /// Combines the plain-colour merged meshes (still readable, in the output's space) per cell into vertex
        /// coloured meshes under <paramref name="output"/>. Returns how many combined meshes were made.
        /// </summary>
        public static int Build(Transform output, List<MeshRenderer> renderers, List<Vector2Int> cells, Material material, bool keepReadable)
        {
            if (material == null)
            {
                return 0;
            }
            Dictionary<GroupKey, List<int>> groups = new Dictionary<GroupKey, List<int>>();
            for (int i = 0; i < renderers.Count; i++)
            {
                MeshRenderer r = renderers[i];
                if (!IsPlainColor(r.sharedMaterial) && r.sharedMaterial != material)
                {
                    continue;
                }
                GroupKey key = new GroupKey
                {
                    cellX = cells[i].x,
                    cellZ = cells[i].y,
                    layer = r.gameObject.layer,
                    casts = r.shadowCastingMode != ShadowCastingMode.Off,
                    receives = r.receiveShadows
                };
                if (!groups.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>();
                    groups.Add(key, list);
                }
                list.Add(i);
            }

            int made = 0;
            foreach (KeyValuePair<GroupKey, List<int>> group in groups)
            {
                List<int> members = group.Value;
                if (members.Count < MinimumParts)
                {
                    continue;
                }
                CombineInstance[] parts = new CombineInstance[members.Count];
                MeshRenderer[] sources = new MeshRenderer[members.Count];
                for (int m = 0; m < members.Count; m++)
                {
                    MeshRenderer source = renderers[members[m]];
                    Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;
                    sources[m] = source;
                    parts[m] = new CombineInstance { mesh = mesh, transform = Matrix4x4.identity };
                    if (source.sharedMaterial == material)
                    {
                        continue; // has its own colours
                    }
                    Color32 color = source.sharedMaterial.GetColor(BaseColorId);
                    // Alpha flags surfaces that darken when wet (the shader reads _CityWetness).
                    color.a = WetSurfaces.IsWettable(source.sharedMaterial.name) ? (byte)255 : (byte)0;
                    Color32[] colors = new Color32[mesh.vertexCount];
                    for (int c = 0; c < colors.Length; c++)
                    {
                        colors[c] = color;
                    }
                    mesh.colors32 = colors;
                }
                Mesh combined = new Mesh
                {
                    name = "LowCombined_" + group.Key.cellX + "_" + group.Key.cellZ + "_L" + group.Key.layer,
                    indexFormat = IndexFormat.UInt32
                };
                combined.CombineMeshes(parts, true, false, false);
                // The vertex-colour shader needs only positions, normals and colours.
                combined.tangents = null;
                combined.uv = null;
                List<Mesh> tiles = LowTiles.Cut(combined);
                MeshRenderer[] drawn = new MeshRenderer[tiles.Count];
                for (int t = 0; t < tiles.Count; t++)
                {
                    if (!keepReadable)
                    {
                        tiles[t].UploadMeshData(true);
                    }
                    GameObject go = new GameObject(tiles[t].name);
                    go.layer = group.Key.layer;
                    go.transform.SetParent(output, false);
                    go.AddComponent<MeshFilter>().sharedMesh = tiles[t];
                    OwnedMesh.Attach(go, tiles[t]);
                    MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = group.Key.casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    renderer.receiveShadows = group.Key.receives;
                    drawn[t] = renderer;
                }
                pairs.Add(new Pair { combined = drawn, sources = sources });
                made++;
            }
            Apply(QualityTier.Current);
            return made;
        }

        /// <summary>Shows the combined meshes on Low and the separate ones on Medium and High.</summary>
        public static void Apply(GraphicsPreset preset)
        {
            bool low = preset == GraphicsPreset.Low;
            ShowingCombined = low;
            for (int i = 0; i < pairs.Count; i++)
            {
                Pair pair = pairs[i];
                if (pair.combined.Length == 0 || pair.combined[0] == null)
                {
                    continue;
                }
                for (int t = 0; t < pair.combined.Length; t++)
                {
                    pair.combined[t].enabled = low;
                }
                for (int s = 0; s < pair.sources.Length; s++)
                {
                    if (pair.sources[s] != null)
                    {
                        pair.sources[s].enabled = !low;
                    }
                }
            }
        }
    }
}
