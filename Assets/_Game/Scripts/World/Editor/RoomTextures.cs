using CityGame.World.Interiors;
using UnityEditor;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Works out the textures of the rooms (plaster, planks, tiles, wallpaper...) and saves them as one small, compressed texture array. Every
    /// texture is a change around middle grey, so one texture serves all colours; its height is in the alpha channel.
    /// </summary>
    public static partial class RoomTextures
    {
        public const string Path = "Assets/_Game/Resources/World/RoomTextures.asset";
        private const int Size = 256;
        private const int Count = 24;

        private struct Dot
        {
            public float r;
            public float g;
            public float b;
            public float height;

            public Dot(float tone, float height)
            {
                r = g = b = tone;
                this.height = height;
            }
        }

        [MenuItem("City/Make Room Textures")]
        public static void Make()
        {
            Texture2DArray array = new Texture2DArray(Size, Size, Count, TextureFormat.BC7, true, true)
            {
                name = "RoomTextures", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            for (int i = 0; i < Count; i++)
            {
                Texture2D one = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true);
                Color[] pixels = new Color[Size * Size];
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        Dot d = At((RoomSkin)(i + 1), (x + 0.5f) / Size, (y + 0.5f) / Size);
                        pixels[y * Size + x] = new Color(Mathf.Clamp01(d.r * 0.5f), Mathf.Clamp01(d.g * 0.5f), Mathf.Clamp01(d.b * 0.5f), Mathf.Clamp01(d.height));
                    }
                }
                one.SetPixels(pixels);
                one.Apply(true);
                EditorUtility.CompressTexture(one, TextureFormat.BC7, TextureCompressionQuality.Normal);
                for (int mip = 0; mip < one.mipmapCount; mip++)
                {
                    array.SetPixelData(one.GetPixelData<byte>(mip), mip, i);
                }
                Object.DestroyImmediate(one);
            }
            array.Apply(false, false);
            AssetDatabase.DeleteAsset(Path);
            AssetDatabase.CreateAsset(array, Path);
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Resources/World/Island.mat");
            material.SetTexture("_Skins", array);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log("[Rooms] Made " + Count + " textures.");
        }

        // ---------------------------------------------------------------- noise that repeats at the edges

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        private static float Noise(float u, float v, int across, int up, int seed)
        {
            float x = u * across;
            float y = v * up;
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = Mathf.SmoothStep(0f, 1f, x - xi);
            float fy = Mathf.SmoothStep(0f, 1f, y - yi);
            int x0 = (xi % across + across) % across;
            int y0 = (yi % up + up) % up;
            int x1 = (x0 + 1) % across;
            int y1 = (y0 + 1) % up;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }

        private static float Cloud(float u, float v, int cells, int seed)
        {
            return Noise(u, v, cells, cells, seed) * 0.5f + Noise(u, v, cells * 2, cells * 2, seed + 1) * 0.27f + Noise(u, v, cells * 4, cells * 4, seed + 2) * 0.15f + Noise(u, v, cells * 8, cells * 8, seed + 3) * 0.08f;
        }

        /// <summary>Long streaks along u.</summary>
        private static float Grain(float u, float v, int seed)
        {
            float bend = (Noise(u, v, 4, 4, seed + 5) - 0.5f) * 0.03f;
            return Noise(u, v + bend, 4, 64, seed) * 0.6f + Noise(u, v + bend, 8, 128, seed + 1) * 0.4f;
        }

        // ---------------------------------------------------------------- the skins

        private static Dot At(RoomSkin skin, float u, float v)
        {
            switch (skin)
            {
                case RoomSkin.Plaster:
                {
                    float c = Cloud(u, v, 6, 11);
                    float fine = Hash((int)(u * Size), (int)(v * Size), 3);
                    return new Dot(0.955f + 0.09f * c + 0.02f * fine, 0.4f + 0.35f * c + 0.15f * fine);
                }
                case RoomSkin.Planks: return Planks(u, v, 0f);
                case RoomSkin.OldFloor: return Planks(u, v, 1f);
                case RoomSkin.Parquet: return Parquet(u, v);
                case RoomSkin.Tiles: return Tiles(u, v, 4, 0.05f, 1.12f, 0.03f);
                case RoomSkin.FloorTiles: return Tiles(u, v, 2, 0.018f, 0.62f, 0.14f);
                case RoomSkin.Carpet:
                {
                    float loop = Hash((int)(u * 128f), (int)(v * 128f), 21);
                    return new Dot(0.82f + 0.3f * loop + 0.08f * Cloud(u, v, 4, 22), loop);
                }
                case RoomSkin.Brick: return Brick(u, v);
                case RoomSkin.Stripes:
                {
                    float s = Mathf.Repeat(u * 6f, 1f);
                    float wide = s < 0.5f ? 1.05f : 0.93f;
                    float line = Mathf.Abs(s - 0.25f) < 0.02f || Mathf.Abs(s - 0.75f) < 0.02f ? 0.09f : 0f;
                    return new Dot(wide - line + 0.02f * Hash((int)(u * Size), (int)(v * Size), 5), 0.5f - line);
                }
                case RoomSkin.Flowers: return Flowers(u, v);
                case RoomSkin.Concrete:
                {
                    float c = Cloud(u, v, 5, 31);
                    float pore = Noise(u, v, 90, 90, 33) > 0.93f ? 0.2f : 0f;
                    return new Dot(0.82f + 0.34f * c - pore, 0.5f + 0.3f * c - pore * 2f);
                }
                case RoomSkin.WoodGrain:
                {
                    float g = Grain(u, v, 41);
                    float ring = Mathf.Abs(Mathf.Sin((v * 9f + 0.5f * Noise(u, v, 2, 5, 44)) * Mathf.PI * 2f));
                    return new Dot(0.8f + 0.28f * g + 0.1f * ring, 0.4f + 0.4f * g);
                }
                case RoomSkin.Metal:
                {
                    float brush = Noise(u, v, 6, 128, 51);
                    return new Dot(0.92f + 0.14f * brush, 0.6f + 0.2f * brush);
                }
                case RoomSkin.Fabric:
                {
                    int x = (int)(u * 64f);
                    int y = (int)(v * 64f);
                    bool over = (x + y) % 2 == 0;
                    float t = over ? 1.06f : 0.9f;
                    return new Dot(t + 0.1f * (Hash(x, y, 61) - 0.5f) + 0.06f * Cloud(u, v, 4, 62), over ? 0.8f : 0.3f);
                }
                case RoomSkin.OldPaper: return OldPaper(u, v);
                case RoomSkin.Marble:
                case RoomSkin.Herringbone:
                case RoomSkin.HexTiles:
                case RoomSkin.Leather:
                case RoomSkin.Linoleum:
                case RoomSkin.Boards:
                case RoomSkin.CeilingTiles:
                case RoomSkin.Damask: return More(skin, u, v);
                default:
                {
                    // Terrazzo: small chips in a light base.
                    float chip = Noise(u, v, 60, 60, 71);
                    float big = Noise(u, v, 26, 26, 72);
                    float tone = chip > 0.78f ? 0.72f : chip < 0.2f ? 1.12f : 0.98f;
                    return new Dot(big > 0.84f ? tone * 0.8f : tone, 0.75f);
                }
            }
        }

        private static Dot Planks(float u, float v, float worn)
        {
            const int rows = 8;
            float y = v * rows;
            int row = Mathf.FloorToInt(y);
            float along = Mathf.Repeat(u + Hash(row, 0, 81), 1f);
            float half = along * 2f;
            int board = Mathf.FloorToInt(half);
            float fy = y - row;
            float fx = half - board;
            float gap = fy < 0.05f || fx < 0.008f ? 1f : 0f;
            float tone = 0.88f + 0.22f * Hash(row, board, 82) + 0.2f * (Grain(u, v, 83 + row) - 0.5f);
            Dot d = new Dot(tone * (1f - 0.55f * gap), gap > 0f ? 0.05f : 0.7f);
            if (worn > 0f)
            {
                float bare = Mathf.InverseLerp(0.52f, 0.66f, Cloud(u, v, 3, 87));
                float dirt = Mathf.InverseLerp(0.55f, 0.75f, Cloud(u, v, 4, 88));
                float scratch = Noise(u * 1f, v, 3, 200, 89) > 0.94f ? 0.12f : 0f;
                float t = Mathf.Lerp(d.r, 1.18f * (1f - 0.6f * gap), bare * 0.7f) * (1f - 0.35f * dirt) + scratch;
                d = new Dot(t, d.height * (1f - 0.5f * bare));
                d.b *= 1f - 0.08f * dirt;
            }
            return d;
        }

        private static Dot Parquet(float u, float v)
        {
            const int cells = 8;
            const int length = 4;
            float x = u * cells;
            float y = v * cells;
            int i = Mathf.FloorToInt(x);
            int j = Mathf.FloorToInt(y);
            int k = ((i - j) % cells + cells) % cells;
            bool flat = k < length;
            // The place in the block: along 0 to 4, across 0 to 1.
            float along = flat ? k + (x - i) : (cells - 1 - k) + (y - j);
            float across = flat ? y - j : x - i;
            int id = flat ? ((i - k + cells) % cells) * 31 + j : 500 + i * 31 + ((j - (cells - 1 - k) + cells) % cells);
            bool gap = across < 0.045f || along < 0.045f;
            float grain = flat ? Grain(u, v, 91) : Grain(v, u, 92);
            float tone = 0.86f + 0.24f * Hash(id, 7, 93) + 0.18f * (grain - 0.5f);
            return new Dot(gap ? tone * 0.55f : tone, gap ? 0.1f : 0.85f);
        }

        private static Dot Tiles(float u, float v, int count, float joint, float jointTone, float marble)
        {
            float x = u * count;
            float y = v * count;
            int i = Mathf.FloorToInt(x);
            int j = Mathf.FloorToInt(y);
            float edge = Mathf.Min(Mathf.Min(x - i, i + 1 - x), Mathf.Min(y - j, j + 1 - y));
            if (edge < joint)
            {
                return new Dot(jointTone > 1f ? 0.8f : jointTone, 0.1f);
            }
            float vein = Mathf.Abs(Cloud(u, v, 5, 101) - 0.5f);
            float tone = 0.96f + 0.08f * Hash(i, j, 102) + marble * (0.5f - Mathf.InverseLerp(0f, 0.08f, vein) * -0.4f - 0.4f);
            return new Dot(tone, edge < joint * 2.2f ? 0.6f : 0.95f);
        }

        private static Dot Brick(float u, float v)
        {
            float y = v * 12f;
            int row = Mathf.FloorToInt(y);
            float x = u * 4f + (row % 2) * 0.5f;
            int i = Mathf.FloorToInt(x) % 4;
            float fx = x - Mathf.Floor(x);
            float fy = y - row;
            if (fx < 0.05f || fy < 0.15f)
            {
                Dot joint = new Dot(1.2f + 0.1f * Hash((int)(u * Size), (int)(v * Size), 112), 0.15f);
                joint.b = 1.3f;
                joint.g = 1.25f;
                return joint;
            }
            float c = Cloud(u, v, 16, 113);
            return new Dot(0.72f + 0.35f * Hash(i, row, 114) + 0.2f * c, 0.6f + 0.35f * c);
        }

        private static Dot Flowers(float u, float v)
        {
            float x = u * 3f;
            float y = v * 3f;
            int row = Mathf.FloorToInt(y);
            // Two figures in turn: a flower with six leaves and a small dot between them.
            float cx = Mathf.Repeat(x, 1f) - 0.5f;
            float cy = Mathf.Repeat(y, 1f) - 0.5f;
            float r = Mathf.Sqrt(cx * cx + cy * cy);
            float turn = Mathf.Atan2(cy, cx) + row * 0.5f;
            float leaf = 0.2f + 0.11f * Mathf.Cos(turn * 6f);
            Dot d = new Dot(0.99f + 0.03f * Cloud(u, v, 8, 121), 0.4f);
            if (r < 0.06f)
            {
                d.r = 1.25f; d.g = 1.1f; d.b = 0.8f; d.height = 0.7f;
            }
            else if (r < leaf)
            {
                d.r = 0.86f; d.g = 0.92f; d.b = 0.95f; d.height = 0.65f;
            }
            float ex = 0.5f - Mathf.Abs(cx);
            float ey = 0.5f - Mathf.Abs(cy);
            if (ex * ex + ey * ey < 0.006f)
            {
                d.r = 0.8f; d.g = 0.95f; d.b = 0.82f; d.height = 0.65f;
            }
            return d;
        }

        private static Dot OldPaper(float u, float v)
        {
            float s = Mathf.Repeat(u * 14f, 1f);
            float paper = s < 0.5f ? 1.0f : 0.9f;
            float dirt = Mathf.InverseLerp(0.5f, 0.78f, Cloud(u, v, 3, 131));
            Dot d = new Dot(paper * (1f - 0.24f * dirt), 0.5f);
            d.b = d.b * (1f - 0.2f * dirt);
            // Torn away: the grey plaster behind the paper, with a light edge where it curls.
            float torn = Cloud(u, v, 4, 135);
            if (torn > 0.66f)
            {
                float p = Cloud(u, v, 12, 139);
                d = new Dot(0.74f + 0.2f * p, 0.1f + 0.2f * p);
                d.b = d.r * 1.12f;
            }
            else if (torn > 0.64f)
            {
                d = new Dot(1.22f, 0.95f);
            }
            // Rings of old leaks.
            float ring = Mathf.Abs(Cloud(u, v, 2, 145) - 0.6f);
            if (ring < 0.012f)
            {
                d.r *= 0.85f; d.g *= 0.78f; d.b *= 0.62f;
            }
            return d;
        }
    }
}
