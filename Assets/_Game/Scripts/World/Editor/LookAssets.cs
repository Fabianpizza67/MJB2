using UnityEditor;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Makes the files behind the look of High and Ultra: the shapes of the clouds, and the materials that the game copies at run time. They are in
    /// Resources, so that their shaders are in every build. Nothing is downloaded; all of it is worked out here.
    /// </summary>
    public static partial class LookAssets
    {
        private const string Folder = "Assets/_Game/Resources/World/";
        private const int CloudSize = 64;

        [MenuItem("City/Make Look Assets", priority = 41)]
        public static void Make()
        {
            Clouds();
            MaterialFor("Street", "CityGame/Street").enableInstancing = true;
            Walls();
            Rooms();
            MaterialFor("Lawn", "CityGame/Lawn").enableInstancing = true;
            MaterialFor("Skyline", "CityGame/Skyline");
            MaterialFor("KeepPicture", "Hidden/CityGame/KeepPicture");
            AssetDatabase.SaveAssets();
            Debug.Log("[Look] Made the look assets.");
        }

        [MenuItem("City/Make Cloud Shapes", priority = 42)]
        public static void Clouds()
        {
            int n = CloudSize;
            Color32[] voxels = new Color32[n * n * n];
            float[] soft = new float[voxels.Length];
            float[] small = new float[voxels.Length];
            System.Threading.Tasks.Parallel.For(0, n, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, z =>
            {
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        Vector3 p = new Vector3(x, y, z) / n;
                        float waves = Waves(p, 4, 1) * 0.55f + Waves(p, 8, 2) * 0.3f + Waves(p, 16, 3) * 0.15f;
                        float balls = Balls(p, 4, 11) * 0.6f + Balls(p, 8, 12) * 0.28f + Balls(p, 16, 13) * 0.12f;
                        // Soft waves that swell into round heads.
                        soft[z * n * n + y * n + x] = Mathf.InverseLerp(balls * 0.55f - 0.32f, 1f, waves);
                        small[z * n * n + y * n + x] = Balls(p, 6, 21) * 0.6f + Balls(p, 12, 22) * 0.28f + Balls(p, 24, 23) * 0.12f;
                    }
                }
            });
            Spread(soft);
            Spread(small);
            for (int i = 0; i < voxels.Length; i++)
            {
                voxels[i] = new Color32((byte)(soft[i] * 255f), (byte)(small[i] * 255f), 0, 255);
            }
            Texture3D made = new Texture3D(n, n, n, TextureFormat.RG16, false) { name = "CloudShapes", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            made.SetPixels32(voxels);
            made.Apply(false, true);
            Texture3D saved = Keep(made, Folder + "CloudShapes.asset");
            Material material = MaterialFor("Clouds", "Hidden/CityGame/Clouds");
            material.SetTexture("_Noise", saved);
            EditorUtility.SetDirty(material);
        }

        /// <summary>Saves an asset under the same guid as before, so that materials keep their link.</summary>
        private static T Keep<T>(T made, string path) where T : Object
        {
            T old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(made, path);
                return made;
            }
            EditorUtility.CopySerialized(made, old);
            EditorUtility.SetDirty(old);
            return old;
        }

        private static Material MaterialFor(string name, string shader)
        {
            string path = Folder + name + ".mat";
            Shader wanted = Shader.Find(shader);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(wanted) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = wanted;
            return material;
        }

        /// <summary>Stretches the numbers so that they use all of 0 to 1 (without the few outermost).</summary>
        private static void Spread(float[] values)
        {
            float[] sorted = (float[])values.Clone();
            System.Array.Sort(sorted);
            float low = sorted[(int)(sorted.Length * 0.004f)];
            float high = sorted[(int)(sorted.Length * 0.996f)];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = Mathf.InverseLerp(low, high, values[i]);
            }
        }

        private static uint Mix(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return h ^ (h >> 13);
            }
        }

        private static float Slope(int x, int y, int z, int cells, int seed, float dx, float dy, float dz)
        {
            uint h = Mix((x % cells + cells) % cells, (y % cells + cells) % cells, (z % cells + cells) % cells, seed);
            float a = (h & 1023) / 511.5f - 1f;
            float b = (h >> 10 & 1023) / 511.5f - 1f;
            float c = (h >> 20 & 1023) / 511.5f - 1f;
            return a * dx + b * dy + c * dz;
        }

        /// <summary>Smooth noise that repeats, about 0 to 1.</summary>
        private static float Waves(Vector3 p, int cells, int seed)
        {
            p *= cells;
            int x = Mathf.FloorToInt(p.x);
            int y = Mathf.FloorToInt(p.y);
            int z = Mathf.FloorToInt(p.z);
            float fx = p.x - x;
            float fy = p.y - y;
            float fz = p.z - z;
            float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            float v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float w = fz * fz * fz * (fz * (fz * 6f - 15f) + 10f);
            float a = Mathf.Lerp(Slope(x, y, z, cells, seed, fx, fy, fz), Slope(x + 1, y, z, cells, seed, fx - 1f, fy, fz), u);
            float b = Mathf.Lerp(Slope(x, y + 1, z, cells, seed, fx, fy - 1f, fz), Slope(x + 1, y + 1, z, cells, seed, fx - 1f, fy - 1f, fz), u);
            float c = Mathf.Lerp(Slope(x, y, z + 1, cells, seed, fx, fy, fz - 1f), Slope(x + 1, y, z + 1, cells, seed, fx - 1f, fy, fz - 1f), u);
            float d = Mathf.Lerp(Slope(x, y + 1, z + 1, cells, seed, fx, fy - 1f, fz - 1f), Slope(x + 1, y + 1, z + 1, cells, seed, fx - 1f, fy - 1f, fz - 1f), u);
            return Mathf.Lerp(Mathf.Lerp(a, b, v), Mathf.Lerp(c, d, v), w) * 0.6f + 0.5f;
        }

        /// <summary>Round blobs that repeat: 1 in the middle of one, 0 between them.</summary>
        private static float Balls(Vector3 p, int cells, int seed)
        {
            p *= cells;
            int x = Mathf.FloorToInt(p.x);
            int y = Mathf.FloorToInt(p.y);
            int z = Mathf.FloorToInt(p.z);
            float near = 9f;
            for (int k = z - 1; k <= z + 1; k++)
            {
                for (int j = y - 1; j <= y + 1; j++)
                {
                    for (int i = x - 1; i <= x + 1; i++)
                    {
                        uint h = Mix((i % cells + cells) % cells, (j % cells + cells) % cells, (k % cells + cells) % cells, seed);
                        float dx = i + (h & 1023) / 1023f - p.x;
                        float dy = j + (h >> 10 & 1023) / 1023f - p.y;
                        float dz = k + (h >> 20 & 1023) / 1023f - p.z;
                        near = Mathf.Min(near, dx * dx + dy * dy + dz * dz);
                    }
                }
            }
            return Mathf.Clamp01(1f - Mathf.Sqrt(near));
        }
    }
}
