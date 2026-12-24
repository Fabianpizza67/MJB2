using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Nature
{
    /// <summary>
    /// Plants of the old city as objects: trees, flowers, tufts of grass and the bumpy top of a hedge. All of them use one
    /// vertex-coloured material, so a merged piece of the city needs a single draw for its green, on every quality level.
    /// </summary>
    public static class Greenery
    {
        private static readonly Mesh[] trees = new Mesh[TreeShape.Kinds * TreeShape.Variants];
        private static readonly Dictionary<string, Mesh> plants = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            for (int i = 0; i < trees.Length; i++)
            {
                BuildingKit.DestroyObject(trees[i]);
                trees[i] = null;
            }
            foreach (KeyValuePair<string, Mesh> pair in plants)
            {
                BuildingKit.DestroyObject(pair.Value);
            }
            plants.Clear();
        }

        private static GameObject Piece(Transform parent, string name, Mesh mesh, Material material, Vector3 at, float yaw, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>
        /// What you see of a tree; the trunk you can bump into is made by the caller. In the game <see cref="TreeField"/> draws it; the editor's
        /// preview gets an object with the leaves of summer.
        /// </summary>
        public static void Tree(Transform parent, TreeKind kind, int seed, float scale, CityPalette palette)
        {
            float yaw = (seed >> 3 & 0xffff) % 360;
            Vector3 size = TreeField.SizeOf(scale * (0.90f + (seed & 0xff) / 255f * 0.20f), seed);
            if (Application.isPlaying)
            {
                if (!Core.HeadlessMode.Active)
                {
                    TreeField.Plant(parent, kind, seed, yaw, size);
                }
                return;
            }
            int index = (int)kind * TreeShape.Variants + (seed & 0x7fffffff) % TreeShape.Variants;
            if (trees[index] == null)
            {
                TreeShape s = TreeShape.Get(kind, index % TreeShape.Variants, 0);
                Color leaf = TreeSeasons.Of(kind, 190).a / TreeShape.LeafTone;
                Color32[] colours = new Color32[s.colours.Length];
                for (int i = 0; i < colours.Length; i++)
                {
                    Color c = s.colours[i];
                    c = s.colours[i].a > 0 ? new Color(c.r * leaf.r, c.g * leaf.g, c.b * leaf.b) : c;
                    c.a = 0f;
                    colours[i] = c;
                }
                List<int> triangles = new List<int>(s.wood);
                triangles.AddRange(s.leaves);
                trees[index] = LeafMesh.ToMesh("Tree_" + kind + "_" + index % TreeShape.Variants, s.positions, s.normals, colours, triangles);
            }
            Piece(parent, "Shape", trees[index], palette.Get(LowCombined.MaterialName), Vector3.zero, yaw, size);
        }

        /// <summary>A number that is always the same for a place, to pick a shape with.</summary>
        public static int SeedOf(Vector3 place)
        {
            unchecked
            {
                return (Mathf.RoundToInt(place.x * 10f) * 73856093 ^ Mathf.RoundToInt(place.z * 10f) * 19349663) & 0x7fffffff;
            }
        }

        /// <summary>A flowering plant: green below with five flowers in the colour of the material.</summary>
        public static void Flower(Transform parent, Vector3 at, float height, Material flower, int seed, CityPalette palette)
        {
            int variant = (seed & 0x7fffffff) % 3;
            string key = flower.name + variant;
            if (!plants.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = FlowerMesh(key, flower.GetColor("_BaseColor"), variant);
                plants[key] = mesh;
            }
            Piece(parent, "Flower", mesh, palette.Get(LowCombined.MaterialName), at, (seed & 0x7fffffff) % 360, new Vector3(1f, height / 0.25f, 1f));
        }

        private static Mesh FlowerMesh(string name, Color colour, int variant)
        {
            LeafMesh m = new LeafMesh();
            System.Random random = new System.Random(700 + variant);
            m.Lump(new Vector3(0f, 0.07f, 0f), new Vector3(0.24f, 0.13f, 0.24f), new Color(0.24f, 0.38f, 0.16f), Vector3.down, 0f, 0.3f, random, 0.25f, 0);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.4f;
                float r = i == 0 ? 0f : 0.17f + (float)random.NextDouble() * 0.05f;
                Vector3 at = new Vector3(Mathf.Cos(a) * r, 0.19f + (float)random.NextDouble() * 0.08f, Mathf.Sin(a) * r);
                // A blossom: five petals in a flat cup.
                int first = m.positions.Count;
                Color dark = Color.Lerp(colour, new Color(0.35f, 0.22f, 0.05f), 0.45f);
                Corner(m, at, Vector3.up, dark);
                for (int p = 0; p < 5; p++)
                {
                    float turn = p * 2f * Mathf.PI / 5f + i;
                    Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                    Corner(m, at + way * 0.075f + Vector3.up * 0.03f, (Vector3.up + way * 0.5f).normalized, colour);
                }
                for (int p = 0; p < 5; p++)
                {
                    m.Triangle(first, first + 1 + p, first + 1 + (p + 1) % 5, Vector3.up);
                }
            }
            return m.ToMesh(name);
        }

        private static void Corner(LeafMesh m, Vector3 at, Vector3 normal, Color c)
        {
            m.positions.Add(at);
            m.normals.Add(normal);
            m.colours.Add(new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 0));
        }

        /// <summary>A tuft of long grass; both sides of the blades are there.</summary>
        public static void Tuft(Transform parent, Vector3 at, float size, int seed, CityPalette palette)
        {
            string key = "Tuft" + (seed & 0x7fffffff) % 3;
            if (!plants.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                LeafMesh m = new LeafMesh();
                System.Random random = new System.Random(seed % 3 + 40);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.4f + (float)random.NextDouble();
                    Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 side = new Vector3(-way.z, 0f, way.x) * 0.022f;
                    Vector3 foot = way * (float)random.NextDouble() * 0.09f;
                    Vector3 tip = foot + way * (0.06f + (float)random.NextDouble() * 0.1f) + Vector3.up * (0.16f + (float)random.NextDouble() * 0.14f);
                    int first = m.positions.Count;
                    Corner(m, foot - side, Vector3.up, new Color(0.16f, 0.25f, 0.10f));
                    Corner(m, foot + side, Vector3.up, new Color(0.16f, 0.25f, 0.10f));
                    Corner(m, tip, Vector3.up, new Color(0.40f, 0.50f, 0.22f));
                    m.Triangle(first, first + 1, first + 2, way + Vector3.up * 0.1f);
                    m.Triangle(first, first + 1, first + 2, -way - Vector3.up * 0.1f);
                }
                mesh = m.ToMesh(key);
                plants[key] = mesh;
            }
            GameObject go = Piece(parent, "Tuft", mesh, palette.Get(LowCombined.MaterialName), at, seed % 360, Vector3.one * size);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.layer = CityLayers.DetailSmall;
        }

        /// <summary>
        /// Leaves on top of a straight hedge, so its edge is not a ruler line (Medium and High only). The hedge runs along X or
        /// Z between the two corners.
        /// </summary>
        public static void HedgeTop(Transform parent, float x0, float x1, float z0, float z1, float top, CityPalette palette)
        {
            if (!plants.TryGetValue("Hedge", out Mesh mesh) || mesh == null)
            {
                LeafMesh m = new LeafMesh();
                System.Random random = new System.Random(91);
                Color green = new Color(0.20f, 0.32f, 0.14f);
                for (int i = 0; i < 5; i++)
                {
                    float x = -1.6f + i * 0.8f;
                    Vector3 at = new Vector3(x, -0.06f, ((float)random.NextDouble() - 0.5f) * 0.2f);
                    m.Lump(at, new Vector3(0.62f, 0.2f, 0.56f), green, new Vector3(x, -1f, 0f), -0.5f, 0.2f, random, 0.22f, 0);
                }
                mesh = m.ToMesh("Hedge");
                plants["Hedge"] = mesh;
            }
            bool alongX = x1 - x0 > z1 - z0;
            float length = alongX ? x1 - x0 : z1 - z0;
            float width = alongX ? z1 - z0 : x1 - x0;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 4f));
            float step = length / count;
            for (int i = 0; i < count; i++)
            {
                float along = (i + 0.5f) * step;
                Vector3 at = alongX ? new Vector3(x0 + along, top, (z0 + z1) * 0.5f) : new Vector3((x0 + x1) * 0.5f, top, z0 + along);
                float yaw = (alongX ? 0f : 90f) + (i % 2 == 0 ? 0f : 180f);
                GameObject go = Piece(parent, "Leaves", mesh, palette.Get(LowCombined.MaterialName), at, yaw, new Vector3(step / 4f, 1f, width / 0.9f));
                go.layer = CityLayers.Detail;
            }
        }

        /// <summary>
        /// Gives the trees that are saved in the scene (made by City/Build Furniture from balls) the same shapes as all others.
        /// Their trunks keep their colliders.
        /// </summary>
        public static int DressSceneTrees(GameObject[] roots, CityPalette palette)
        {
            int count = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                Transform group = roots[i].name == "Furniture" ? roots[i].transform.Find("Trees") : null;
                for (int t = 0; group != null && t < group.childCount; t++)
                {
                    Transform tree = group.GetChild(t);
                    if (tree.Find("Shape") != null)
                    {
                        continue;
                    }
                    MeshRenderer[] old = tree.GetComponentsInChildren<MeshRenderer>(true);
                    for (int r = 0; r < old.Length; r++)
                    {
                        old[r].enabled = false;
                    }
                    int seed = SeedOf(tree.position);
                    Tree(tree, TreeChoice.InStreet(tree.position.x, tree.position.z, seed), seed, 1f, palette);
                    count++;
                }
            }
            return count;
        }
    }
}
