using System.IO;
using UnityEditor;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Procedural texture helpers: tileable value noise, fBm, Voronoi cells, and saving albedo / normal maps as
    /// PNG assets in Assets/_Game/Generated/Textures with sensible import settings (max 1024, repeat, mipmaps).
    /// Everything is deterministic (fixed seeds), so re-running a generator gives identical files.
    /// </summary>
    public static class TextureGen
    {
        public const string Folder = "Assets/_Game/Generated/Textures";
        public const int MaxSize = 1024;

        /// <summary>Integer hash to 0..1.</summary>
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Tileable value noise: u, v in 0..1, period = number of cells across the texture.</summary>
        public static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period;
            float y = v * period;
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int ax = Wrap(x0, period);
            int ay = Wrap(y0, period);
            int bx = Wrap(x0 + 1, period);
            int by = Wrap(y0 + 1, period);
            float a = Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), fx);
            float b = Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>Tileable fractal noise (octaves double the period), result roughly 0..1.</summary>
        public static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(u, v, period << o, seed + o * 31) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
            }
            return sum / total;
        }

        /// <summary>Tileable Voronoi: distance to the nearest and second nearest cell point (in cell units), and the cell id.</summary>
        public static Vector3 Voronoi(float u, float v, int period, int seed)
        {
            float x = u * period;
            float y = v * period;
            int cx = Mathf.FloorToInt(x);
            int cy = Mathf.FloorToInt(y);
            float best = 10f;
            float second = 10f;
            float id = 0f;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    int gx = cx + i;
                    int gy = cy + j;
                    int wx = Wrap(gx, period);
                    int wy = Wrap(gy, period);
                    float px = gx + 0.15f + 0.7f * Hash(wx, wy, seed);
                    float py = gy + 0.15f + 0.7f * Hash(wx, wy, seed + 7);
                    float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    if (d < best)
                    {
                        second = best;
                        best = d;
                        id = Hash(wx, wy, seed + 13);
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }
            }
            return new Vector3(best, second, id);
        }

        /// <summary>Tileable value noise with separate periods across (u) and along (v): stretched grain.</summary>
        public static float NoiseAniso(float u, float v, int periodU, int periodV, int seed)
        {
            float x = u * periodU;
            float y = v * periodV;
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int ax = Wrap(x0, periodU);
            int ay = Wrap(y0, periodV);
            int bx = Wrap(x0 + 1, periodU);
            int by = Wrap(y0 + 1, periodV);
            float a = Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), fx);
            float b = Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>GLSL-style smoothstep.</summary>
        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Halves a square colour image with a 2x2 box filter.</summary>
        public static Color[] Half(Color[] source, int size)
        {
            int half = size / 2;
            Color[] result = new Color[half * half];
            for (int y = 0; y < half; y++)
            {
                for (int x = 0; x < half; x++)
                {
                    int i = y * 2 * size + x * 2;
                    result[y * half + x] = (source[i] + source[i + 1] + source[i + size] + source[i + size + 1]) * 0.25f;
                }
            }
            return result;
        }

        /// <summary>Halves a square height field with a 2x2 box filter.</summary>
        public static float[] Half(float[] source, int size)
        {
            int half = size / 2;
            float[] result = new float[half * half];
            for (int y = 0; y < half; y++)
            {
                for (int x = 0; x < half; x++)
                {
                    int i = y * 2 * size + x * 2;
                    result[y * half + x] = (source[i] + source[i + 1] + source[i + size] + source[i + size + 1]) * 0.25f;
                }
            }
            return result;
        }

        /// <summary>Average of an sRGB image in linear space, per channel (what the shader multiplies with).</summary>
        public static Color MeanLinear(Color[] pixels)
        {
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                r += Mathf.GammaToLinearSpace(pixels[i].r);
                g += Mathf.GammaToLinearSpace(pixels[i].g);
                b += Mathf.GammaToLinearSpace(pixels[i].b);
            }
            float n = pixels.Length;
            return new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
        }

        public static int Wrap(int value, int period)
        {
            int m = value % period;
            return m < 0 ? m + period : m;
        }

        /// <summary>Saves an albedo texture (sRGB) and returns the imported asset.</summary>
        public static Texture2D SaveAlbedo(string name, int size, Color[] pixels, bool alphaIsTransparency = false)
        {
            string path = Write(name, size, pixels);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = alphaIsTransparency ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = alphaIsTransparency;
            Finish(importer, path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Builds a tangent-space normal map from a tileable height field and saves it.</summary>
        public static Texture2D SaveNormal(string name, int size, float[] height, float strength)
        {
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float left = height[y * size + Wrap(x - 1, size)];
                    float right = height[y * size + Wrap(x + 1, size)];
                    float down = height[Wrap(y - 1, size) * size + x];
                    float up = height[Wrap(y + 1, size) * size + x];
                    Vector3 n = new Vector3((left - right) * strength, (down - up) * strength, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            string path = Write(name, size, pixels);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.NormalMap;
            Finish(importer, path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Saves a small non-square texture with alpha (clamped, uncompressed), e.g. a particle sprite.</summary>
        public static Texture2D SaveStrip(string name, int width, int height, Color[] pixels)
        {
            string path = Write(name, width, height, pixels);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static string Write(string name, int size, Color[] pixels)
        {
            return Write(name, size, size, pixels);
        }

        private static string Write(string name, int width, int height, Color[] pixels)
        {
            EnsureFolder();
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            texture.SetPixels(pixels);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            string path = Folder + "/" + name + ".png";
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return path;
        }

        private static void Finish(TextureImporter importer, string path)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = MaxSize;
            importer.anisoLevel = 2;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        public static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Generated"))
            {
                AssetDatabase.CreateFolder("Assets/_Game", "Generated");
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Generated", "Textures");
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Generated/Materials"))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Generated", "Materials");
            }
        }
    }
}
