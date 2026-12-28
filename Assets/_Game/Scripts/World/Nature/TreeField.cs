using System.Collections.Generic;
using CityGame.Settings;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CityGame.World.Nature
{
    /// <summary>
    /// Draws every tree of the old city and the island: same kind, shape and level of detail in one instanced call. Trees outside the view are left
    /// out, trees further away get simpler shapes, and mirrors get their own short list. The trunks you bump into are made elsewhere, on the server too.
    /// No allocations per frame.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public sealed class TreeField : MonoBehaviour
    {
        private const int Shapes = TreeShape.Kinds * TreeShape.Variants;
        private const float SeasonCheckSeconds = 60f;
        /// <summary>How far the close and the middle shapes go, for Low, Medium and High.</summary>
        private static readonly float[] CloseUntil = { 0f, 24f, 38f };
        private static readonly float[] MiddleUntil = { 34f, 70f, 105f };
        private static readonly int LeafA = Shader.PropertyToID("_LeafA");
        private static readonly int LeafB = Shader.PropertyToID("_LeafB");
        private static readonly int Fullness = Shader.PropertyToID("_Fullness");
        private static readonly int WindId = Shader.PropertyToID("_CityTreeWind");
        private static readonly int NoiseId = Shader.PropertyToID("_CityLeafNoise");

        private struct Tree
        {
            public Matrix4x4 matrix;
            public Vector3 middle;
            public float reach;
            public int shape;
        }

        private struct Planted
        {
            public Transform at;
            public Vector3 place;
            public float yaw;
            public Vector3 size;
            public int shape;
        }

        /// <summary>The trees of one shape and level that are drawn this frame.</summary>
        private sealed class Batch
        {
            public Matrix4x4[] matrices = new Matrix4x4[16];
            public int count;

            public void Add(in Matrix4x4 m)
            {
                if (count == matrices.Length)
                {
                    System.Array.Resize(ref matrices, count * 2);
                }
                matrices[count++] = m;
            }
        }

        private static TreeField instance;
        private static Material source;

        private readonly List<Planted> planted = new List<Planted>();
        private readonly Plane[] planes = new Plane[6];
        private readonly Batch[] seen = new Batch[Shapes * TreeShape.Levels];
        private readonly Batch[] shadows = new Batch[Shapes];
        private readonly Batch[] mirrored = new Batch[Shapes * TreeShape.Levels];
        private readonly Mesh[] meshes = new Mesh[Shapes * TreeShape.Levels];
        private readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[TreeShape.Kinds];
        private Tree[] trees = new Tree[0];
        private Camera[] cameras = new Camera[8];
        private Material plain;
        private Material cut;
        private Texture2D noise;
        private float nextSeason;
        private int shownDay = -1;
        private float wind = 0.05f;

        public static TreeField Instance => instance;

        /// <summary>For the hidden picture tool of the editor.</summary>
        public static bool ForEveryCamera { get; set; }

        public int Count => trees.Length;
        /// <summary>For measuring: trees and calls of the last frame.</summary>
        public int LastTrees { get; private set; }
        public int LastCalls { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            ForEveryCamera = false;
            source = null;
            TreeSeasons.ForcedDay = 0;
        }

        /// <summary>Plants a tree where an object of the scene stands (its place is read on the first frame).</summary>
        public static void Plant(Transform at, TreeKind kind, int seed, float yaw, Vector3 size)
        {
            In(at.gameObject.scene).planted.Add(new Planted { at = at, yaw = yaw, size = size, shape = ShapeOf(kind, seed) });
        }

        private static TreeField In(Scene scene)
        {
            if (instance == null)
            {
                GameObject go = new GameObject("TreeField");
                SceneManager.MoveGameObjectToScene(go, scene);
                instance = go.AddComponent<TreeField>();
            }
            return instance;
        }

        private static int ShapeOf(TreeKind kind, int seed)
        {
            return (int)kind * TreeShape.Variants + (seed / 3 & 0x7fffffff) % TreeShape.Variants;
        }

        /// <summary>All trees of the island; the old city plants its own.</summary>
        public static void PlantIsland(Scene scene)
        {
            TreeField field = In(scene);
            float[] t = IslandData.Current.trees;
            for (int i = 0; i + 3 <= t.Length; i += 3)
            {
                Vector3 at = new Vector3(t[i], 0.1f, t[i + 1]);
                int seed = Greenery.SeedOf(at);
                bool open = HasRoom(at.x, at.z);
                TreeKind kind = open ? TreeChoice.InTheOpen(seed) : TreeChoice.InStreet(at.x, at.z, seed);
                field.planted.Add(new Planted { place = at, yaw = seed * 47 % 360, size = SizeOf(t[i + 2] * 0.88f * TreeChoice.Size(seed, open), seed), shape = ShapeOf(kind, seed) });
            }
        }

        /// <summary>True when no street and no building is near, so that a tree may have low branches.</summary>
        private static bool HasRoom(float x, float z)
        {
            StreetLine[] streets = IslandData.Current.streets;
            for (int i = 0; i < streets.Length; i++)
            {
                if (streets[i].DistanceTo(x, z) < streets[i].width * 0.5f + 4.5f)
                {
                    return false;
                }
            }
            IslandBuilding[] buildings = IslandData.Current.buildings;
            for (int i = 0; i < buildings.Length; i++)
            {
                Vector3 local = buildings[i].Local(new Vector3(x, 0f, z));
                if (Mathf.Abs(local.x) < buildings[i].width * 0.5f + 4f && local.z < 5f && local.z > -buildings[i].depth - 4f)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>One tree is slimmer or higher than the next.</summary>
        public static Vector3 SizeOf(float scale, int seed)
        {
            float slim = 0.92f + (seed >> 5 & 0xff) / 255f * 0.16f;
            return new Vector3(scale * slim, scale * (2f - slim), scale * slim);
        }

        private void Start()
        {
            if (source == null)
            {
                source = Resources.Load<Material>("World/Tree");
            }
            plain = new Material(source) { hideFlags = HideFlags.DontSave };
            cut = new Material(source) { hideFlags = HideFlags.DontSave };
            cut.EnableKeyword("_CUT_LEAVES");
            noise = MakeNoise();
            Shader.SetGlobalTexture(NoiseId, noise);
            for (int i = 0; i < seen.Length; i++)
            {
                seen[i] = new Batch();
                mirrored[i] = new Batch();
            }
            for (int i = 0; i < Shapes; i++)
            {
                shadows[i] = new Batch();
            }
            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i] = new MaterialPropertyBlock();
            }
            trees = new Tree[planted.Count];
            for (int i = 0; i < trees.Length; i++)
            {
                Planted p = planted[i];
                Vector3 place = p.at != null ? p.at.position : p.place;
                Vector2 bounds = TreeShape.Bounds((TreeKind)(p.shape / TreeShape.Variants));
                float high = bounds.y * p.size.y;
                trees[i] = new Tree
                {
                    matrix = Matrix4x4.TRS(place, Quaternion.Euler(0f, p.yaw, 0f), p.size),
                    middle = place + Vector3.up * (high * 0.5f),
                    reach = Mathf.Sqrt(high * high * 0.25f + bounds.x * bounds.x * p.size.x * p.size.x) + 0.4f,
                    shape = p.shape
                };
            }
            planted.Clear();
            Season();
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
            for (int i = 0; i < meshes.Length; i++)
            {
                BuildingKit.DestroyObject(meshes[i]);
            }
            BuildingKit.DestroyObject(plain);
            BuildingKit.DestroyObject(cut);
            BuildingKit.DestroyObject(noise);
        }

        /// <summary>Soft spots about as big as a bunch of leaves, that repeat without a seam.</summary>
        private static Texture2D MakeNoise()
        {
            const int size = 64;
            Texture2D t = new Texture2D(size, size, TextureFormat.R8, true, true) { name = "Leaf noise", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
            System.Random random = new System.Random(5);
            float[] fine = new float[size * size];
            float[] rough = new float[16 * 16];
            for (int i = 0; i < fine.Length; i++)
            {
                fine[i] = (float)random.NextDouble();
            }
            for (int i = 0; i < rough.Length; i++)
            {
                rough[i] = (float)random.NextDouble();
            }
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sum = (fine[y * size + x] + fine[y * size + (x + 1) % size] + fine[(y + 1) % size * size + x]) / 3f;
                    int rx = x / 4;
                    int ry = y / 4;
                    float a = Mathf.Lerp(rough[ry * 16 + rx], rough[ry * 16 + (rx + 1) % 16], x % 4 / 4f);
                    float b = Mathf.Lerp(rough[(ry + 1) % 16 * 16 + rx], rough[(ry + 1) % 16 * 16 + (rx + 1) % 16], x % 4 / 4f);
                    byte v = (byte)(Mathf.Clamp01((sum * 0.55f + Mathf.Lerp(a, b, y % 4 / 4f) * 0.45f - 0.5f) * 1.7f + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(v, v, v, 255);
                }
            }
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        /// <summary>The colours of today. A mesh leaves out what cannot be seen: twigs under full leaves, and leaves that have fallen.</summary>
        private void Season()
        {
            nextSeason = Time.unscaledTime + SeasonCheckSeconds;
            int day = TreeSeasons.Today;
            if (day == shownDay)
            {
                return;
            }
            shownDay = day;
            for (int k = 0; k < TreeShape.Kinds; k++)
            {
                LeafLook look = TreeSeasons.Of((TreeKind)k, day);
                blocks[k].SetVector(LeafA, look.a);
                blocks[k].SetVector(LeafB, look.b);
                blocks[k].SetFloat(Fullness, look.fullness);
                for (int v = 0; v < TreeShape.Variants; v++)
                {
                    for (int l = 0; l < TreeShape.Levels; l++)
                    {
                        int index = (k * TreeShape.Variants + v) * TreeShape.Levels + l;
                        TreeShape s = TreeShape.Get((TreeKind)k, v, l);
                        BuildingKit.DestroyObject(meshes[index]);
                        meshes[index] = MeshOf(s, look.fullness > 0f, look.fullness < 1f, "Tree_" + (TreeKind)k + "_" + v + "_" + l);
                    }
                }
            }
        }

        private static Mesh MeshOf(TreeShape s, bool leaves, bool twigs, string name)
        {
            List<int> triangles = new List<int>(s.wood);
            if (twigs)
            {
                triangles.AddRange(s.twigs);
            }
            if (leaves)
            {
                triangles.AddRange(s.leaves);
            }
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(s.positions);
            mesh.SetNormals(s.normals);
            mesh.SetColors(s.colours);
            mesh.SetUVs(0, s.anchors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            // Drops the corners that no triangle uses.
            mesh.OptimizeIndexBuffers();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextSeason || TreeSeasons.ForcedDay > 0 && TreeSeasons.ForcedDay != shownDay)
            {
                Season();
            }
            Blow();
            LastTrees = 0;
            LastCalls = 0;
            Camera main = Camera.main;
            int tier = (int)QualityTier.Current;
            if (main != null && main.isActiveAndEnabled)
            {
                View(main, tier);
            }
            if (Camera.allCamerasCount > cameras.Length)
            {
                cameras = new Camera[Camera.allCamerasCount + 4];
            }
            int count = Camera.GetAllCameras(cameras);
            for (int i = 0; i < count; i++)
            {
                Camera c = cameras[i];
                cameras[i] = null;
                if (c != main && c.targetTexture != null && (c.cullingMask & 1 << CityLayers.Props) != 0)
                {
                    Mirror(c, tier);
                }
            }
        }

        private void Blow()
        {
            float wanted = 0.05f;
            if (WeatherService.Current != null)
            {
                wanted = Mathf.Lerp(WeatherService.IsRaining ? 0.11f : 0.05f, 0.42f, WeatherService.StormBlend);
            }
            wind = Mathf.MoveTowards(wind, wanted, Time.deltaTime * 0.04f);
            // The wind comes from the west, as it mostly does.
            Shader.SetGlobalVector(WindId, new Vector4(wind * 0.94f, 0f, wind * 0.34f, Time.time % 3600f));
        }

        private bool InView(in Tree t)
        {
            for (int p = 0; p < 6; p++)
            {
                if (planes[p].GetDistanceToPoint(t.middle) < -t.reach)
                {
                    return false;
                }
            }
            return true;
        }

        private void View(Camera eye, int tier)
        {
            GeometryUtility.CalculateFrustumPlanes(eye, planes);
            Vector3 from = eye.transform.position;
            float far = Mathf.Min(eye.farClipPlane, IslandWorld.Farthest);
            float shade = ShadowReach();
            float close = CloseUntil[tier];
            float middle = MiddleUntil[tier];
            for (int i = 0; i < trees.Length; i++)
            {
                ref Tree t = ref trees[i];
                float dx = t.middle.x - from.x;
                float dz = t.middle.z - from.z;
                float square = dx * dx + dz * dz;
                if (square > far * far)
                {
                    continue;
                }
                if (square < shade * shade)
                {
                    shadows[t.shape].Add(t.matrix);
                }
                if (InView(t))
                {
                    int level = square < close * close ? 0 : square < middle * middle ? 1 : 2;
                    seen[t.shape * TreeShape.Levels + level].Add(t.matrix);
                }
            }
            for (int i = 0; i < seen.Length; i++)
            {
                Draw(seen[i], i, eye, far, i % TreeShape.Levels == 0 && tier == 2 ? cut : plain, ShadowCastingMode.Off);
            }
            for (int i = 0; i < shadows.Length; i++)
            {
                Draw(shadows[i], i * TreeShape.Levels + 1, eye, shade + 10f, plain, ShadowCastingMode.ShadowsOnly);
            }
        }

        /// <summary>How far trees throw a shadow with the quality of now; 0 without shadows.</summary>
        private static float ShadowReach()
        {
            UniversalRenderPipelineAsset urp = UniversalRenderPipeline.asset;
            return urp != null && urp.supportsMainLightShadows ? urp.shadowDistance + 6f : 0f;
        }

        private void Mirror(Camera eye, int tier)
        {
            GeometryUtility.CalculateFrustumPlanes(eye, planes);
            Vector3 from = eye.transform.position;
            float far = eye.farClipPlane;
            for (int i = 0; i < trees.Length; i++)
            {
                ref Tree t = ref trees[i];
                float square = (t.middle - from).sqrMagnitude;
                if (square < far * far && InView(t))
                {
                    mirrored[t.shape * TreeShape.Levels + (tier == 2 && square < 900f ? 1 : 2)].Add(t.matrix);
                }
            }
            for (int i = 0; i < mirrored.Length; i++)
            {
                Draw(mirrored[i], i, eye, far, plain, ShadowCastingMode.Off);
            }
        }

        private void Draw(Batch batch, int mesh, Camera eye, float reach, Material material, ShadowCastingMode casts)
        {
            if (batch.count == 0)
            {
                return;
            }
            RenderParams p = new RenderParams(material)
            {
                camera = ForEveryCamera ? null : eye,
                layer = CityLayers.Props,
                matProps = blocks[mesh / (TreeShape.Variants * TreeShape.Levels)],
                shadowCastingMode = casts,
                receiveShadows = true,
                worldBounds = new Bounds(eye.transform.position, new Vector3(reach * 2f, 80f, reach * 2f))
            };
            Graphics.RenderMeshInstanced(p, meshes[mesh], 0, batch.matrices, batch.count);
            LastCalls++;
            LastTrees += casts == ShadowCastingMode.Off ? batch.count : 0;
            batch.count = 0;
        }
    }
}
