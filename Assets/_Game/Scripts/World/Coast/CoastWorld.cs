using System.Collections.Generic;
using CityGame.Core;
using CityGame.Settings;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Coast
{
    /// <summary>
    /// Draws the beaches and the sea around the camera in squares of 80 m and throws them away when they are far. One square is made per frame, so walking
    /// or sailing along the coast does not hitch. Grass, roads and everything solid are made once by <see cref="CoastPart"/>.
    /// </summary>
    public sealed class CoastWorld : MonoBehaviour
    {
        public const float Size = 80f;
        private const int Quads = 16;
        private const float CheckSeconds = 0.25f;

        /// <summary>The water of the canals starts here; the sea stops exactly at it.</summary>
        private static readonly Rect Canals = Rect.MinMaxRect(-161.2f, -104f, 372.4f, 104f);
        private static readonly Color32 Beach = new Color32(222, 203, 156, 0);
        private static readonly Color32 WetBeach = new Color32(150, 134, 100, 0);
        private static readonly Color32 Bed = new Color32(112, 110, 84, 0);

        private sealed class Square
        {
            public GameObject sand;
            public GameObject sea;
        }

        private readonly Dictionary<Vector2Int, Square> squares = new Dictionary<Vector2Int, Square>();
        private readonly List<Vector2Int> gone = new List<Vector2Int>();
        private readonly List<Vector2Int> missing = new List<Vector2Int>();
        private readonly List<MeshRenderer> water = new List<MeshRenderer>();
        private Color32 green;
        private Material low;
        private Material medium;
        private Material high;
        private Material applied;
        private Vector3 eyeAt;
        private float nextCheck;

        public static CoastWorld Instance { get; private set; }

        public int ShownSquares => squares.Count;

        public static void Create(Transform root, CityPalette palette)
        {
            CoastWorld world = new GameObject("CoastWorld").AddComponent<CoastWorld>();
            world.transform.SetParent(root, false);
            Color grass = palette.Get("Ground_GreyGreen").color;
            world.green = grass;
            world.low = Resources.Load<Material>("World/Sea_Low");
            world.medium = Resources.Load<Material>("World/Sea_Med");
            world.high = Resources.Load<Material>("World/Sea_High");
            Instance = world;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            foreach (Square s in squares.Values)
            {
                Free(s);
            }
        }

        private static void Free(Square s)
        {
            if (s.sand != null)
            {
                IslandWorld.Free(s.sand);
            }
            if (s.sea != null)
            {
                IslandWorld.Free(s.sea);
            }
        }

        private Material Water
        {
            get
            {
                GraphicsPreset preset = QualityTier.Current;
                return preset == GraphicsPreset.Low ? low : preset == GraphicsPreset.Medium ? medium : high;
            }
        }

        private void Update()
        {
            Material wanted = Water;
            if (wanted != applied)
            {
                applied = wanted;
                for (int i = 0; i < water.Count; i++)
                {
                    if (water[i] != null)
                    {
                        water[i].sharedMaterial = wanted;
                    }
                }
            }
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckSeconds;
                Camera eye = Camera.main;
                if (eye != null)
                {
                    eyeAt = eye.transform.position;
                    Decide(Mathf.Min(eye.farClipPlane + IslandWorld.Margin, IslandWorld.Farthest));
                }
            }
            if (missing.Count > 0)
            {
                Vector2Int next = missing[missing.Count - 1];
                missing.RemoveAt(missing.Count - 1);
                squares[next] = Make(next);
            }
        }

        private static float Distance(Vector2Int square, Vector3 eye)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(eye.x - (square.x + 0.5f) * Size) - Size * 0.5f);
            float dz = Mathf.Max(0f, Mathf.Abs(eye.z - (square.y + 0.5f) * Size) - Size * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void Decide(float far)
        {
            gone.Clear();
            foreach (KeyValuePair<Vector2Int, Square> pair in squares)
            {
                if (Distance(pair.Key, eyeAt) > far + IslandWorld.Slack)
                {
                    gone.Add(pair.Key);
                }
            }
            for (int i = 0; i < gone.Count; i++)
            {
                Free(squares[gone[i]]);
                squares.Remove(gone[i]);
            }
            missing.Clear();
            int reach = Mathf.CeilToInt(far / Size);
            Vector2Int here = new Vector2Int(Mathf.FloorToInt(eyeAt.x / Size), Mathf.FloorToInt(eyeAt.z / Size));
            // From far to near, so the nearest is taken first from the end of the list.
            for (int ring = reach; ring >= 0; ring--)
            {
                for (int x = -ring; x <= ring; x++)
                {
                    for (int z = -ring; z <= ring; z++)
                    {
                        Vector2Int key = new Vector2Int(here.x + x, here.y + z);
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) == ring && !squares.ContainsKey(key) && Distance(key, eyeAt) < far && (key.y + 1) * Size < MapLayout.FarShoreZ + Size)
                        {
                            missing.Add(key);
                        }
                    }
                }
            }
            for (int i = water.Count - 1; i >= 0; i--)
            {
                if (water[i] == null)
                {
                    water.RemoveAt(i);
                }
            }
        }

        private Square Make(Vector2Int key)
        {
            Square s = new Square();
            Mesh sand = Sand(key);
            if (sand != null)
            {
                s.sand = IslandWorld.MeshObject(transform, "Beach", sand, IslandWorld.Material, false);
                Nature.GrassField.AddShore(s.sand.GetComponent<MeshRenderer>(), sand);
            }
            Mesh sea = Sea(key);
            if (sea != null)
            {
                s.sea = IslandWorld.MeshObject(transform, "Sea", sea, Water, false);
                MeshRenderer r = s.sea.GetComponent<MeshRenderer>();
                r.receiveShadows = false;
                water.Add(r);
            }
            return s;
        }

        private static int From(float[] line, float v)
        {
            int i = System.Array.BinarySearch(line, v);
            return i >= 0 ? i : ~i;
        }

        /// <summary>The colour of sand, wet sand and the sea bed, or grass where the beach ends.</summary>
        private Color32 Colour(CoastData d, int i, int k)
        {
            float h = d.Height(i, k);
            if (h < MapLayout.WaterLevel - 0.1f)
            {
                return Color32.Lerp(WetBeach, Bed, Mathf.Clamp01((MapLayout.WaterLevel - 0.1f - h) / 1.5f));
            }
            Color32 c = Color32.Lerp(green, Beach, Mathf.Clamp01((d.Sand(i, k) - CoastPart.Grass * 0.5f) * 1.6f));
            c = Color32.Lerp(WetBeach, c, Mathf.Clamp01((h - MapLayout.WaterLevel) / 0.16f));
            // Light and dark patches, so a wide beach is not one flat colour.
            float patch = Mathf.PerlinNoise(d.xs[i] * 0.07f + 300f, d.zs[k] * 0.07f + 300f) * 0.6f + Mathf.PerlinNoise(d.xs[i] * 0.31f + 900f, d.zs[k] * 0.31f + 900f) * 0.4f;
            c = Color32.Lerp(new Color32((byte)(c.r * 0.86f), (byte)(c.g * 0.85f), (byte)(c.b * 0.82f), 0), c, Mathf.Clamp01(patch * 1.5f));
            c.a = 0;
            return c;
        }

        /// <summary>The squares of the height map whose low corner lies in this square and that are not grass.</summary>
        private Mesh Sand(Vector2Int key)
        {
            CoastData d = CoastData.Current;
            int i0 = From(d.xs, key.x * Size);
            int i1 = Mathf.Min(d.Columns - 1, From(d.xs, (key.x + 1) * Size));
            int k0 = From(d.zs, key.y * Size);
            int k1 = Mathf.Min(d.Rows - 1, From(d.zs, (key.y + 1) * Size));
            if (i1 <= i0 || k1 <= k0)
            {
                return null;
            }
            int wide = i1 - i0 + 1;
            List<int> t = new List<int>();
            for (int k = k0; k < k1; k++)
            {
                for (int i = i0; i < i1; i++)
                {
                    if (CoastPart.Skips(d, i, k) || CoastPart.IsGrass(d, i, k) || Mathf.Max(d.Height(i, k), d.Height(i + 1, k + 1)) < -4.5f)
                    {
                        continue;
                    }
                    int a = (k - k0) * wide + i - i0;
                    t.Add(a); t.Add(a + wide + 1); t.Add(a + 1);
                    t.Add(a); t.Add(a + wide); t.Add(a + wide + 1);
                }
            }
            if (t.Count == 0)
            {
                return null;
            }
            int count = wide * (k1 - k0 + 1);
            Vector3[] v = new Vector3[count];
            Vector3[] n = new Vector3[count];
            Color32[] c = new Color32[count];
            Vector2[] uv = new Vector2[count];
            for (int k = k0; k <= k1; k++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    int a = (k - k0) * wide + i - i0;
                    v[a] = new Vector3(d.xs[i], d.Height(i, k), d.zs[k]);
                    n[a] = CoastPart.NormalAt(d, i, k);
                    c[a] = Colour(d, i, k);
                    uv[a] = new Vector2((float)SurfaceKind.Shore, d.Height(i, k) < MapLayout.WaterLevel + 0.1f ? 1f : Mathf.Clamp01((d.Sand(i, k) - CoastPart.Grass) * 1.6f));
                }
            }
            return Finish("Beach", v, n, c, uv, t);
        }

        /// <summary>Lines of the sea bend a little, so that they lie exactly on the edges of the canals.</summary>
        private static float Snap(float v, float a, float b)
        {
            return Mathf.Abs(v - a) < 2.5f ? a : Mathf.Abs(v - b) < 2.5f ? b : v;
        }

        private static Mesh Sea(Vector2Int key)
        {
            const float step = Size / Quads;
            const int wide = Quads + 1;
            Vector3[] v = new Vector3[wide * wide];
            Vector3[] n = new Vector3[v.Length];
            Color32[] c = new Color32[v.Length];
            Vector2[] uv = new Vector2[v.Length];
            for (int k = 0; k < wide; k++)
            {
                for (int i = 0; i < wide; i++)
                {
                    int a = k * wide + i;
                    float x = Snap(key.x * Size + i * step, Canals.xMin, Canals.xMax);
                    float z = Snap(key.y * Size + k * step, Canals.yMin, Canals.yMax);
                    v[a] = new Vector3(x, MapLayout.WaterLevel, z);
                    n[a] = Vector3.up;
                    c[a] = new Color32(255, 255, 255, 255);
                    // How deep it is (negative on the beach) and how free the waves are here.
                    uv[a] = new Vector2(CoastData.IsOld(x, z) ? 2f : MapLayout.WaterLevel - CoastData.Current.HeightAt(x, z), SeaWaves.Room(x, z));
                }
            }
            List<int> t = new List<int>();
            for (int k = 0; k < Quads; k++)
            {
                for (int i = 0; i < Quads; i++)
                {
                    int a = k * wide + i;
                    Vector3 middle = (v[a] + v[a + wide + 1]) * 0.5f;
                    bool dry = Mathf.Max(Mathf.Max(uv[a].x, uv[a + 1].x), Mathf.Max(uv[a + wide].x, uv[a + wide + 1].x)) < -0.35f;
                    if (dry || Canals.Contains(new Vector2(middle.x, middle.z)) || CoastData.IsOld(v[a].x, v[a].z) && CoastData.IsOld(v[a + wide + 1].x, v[a + wide + 1].z)
                        && CoastData.IsOld(v[a + 1].x, v[a + 1].z) && CoastData.IsOld(v[a + wide].x, v[a + wide].z))
                    {
                        continue;
                    }
                    t.Add(a); t.Add(a + wide + 1); t.Add(a + 1);
                    t.Add(a); t.Add(a + wide); t.Add(a + wide + 1);
                }
            }
            return t.Count == 0 ? null : Finish("Sea", v, n, c, uv, t);
        }

        private static Mesh Finish(string name, Vector3[] v, Vector3[] n, Color32[] c, Vector2[] uv, List<int> t)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.vertices = v;
            mesh.normals = n;
            mesh.colors32 = c;
            mesh.uv = uv;
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            // Room for the waves, which only the shader knows about.
            Bounds b = mesh.bounds;
            b.Expand(new Vector3(0f, 3f, 0f));
            mesh.bounds = b;
            return mesh;
        }
    }
}
