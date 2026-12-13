using UnityEngine;
using static CityGame.World.EditorTools.TextureGen;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// The procedural surface patterns. Each sampler returns a neutral (near-white) albedo, tinted later by the
    /// material's base colour so one texture serves every colour of a surface, and a height value (0..1) for
    /// the normal map. All patterns tile seamlessly; u and v run 0..1 over one texture repeat.
    /// </summary>
    public static class SurfaceTextures
    {
        public delegate void Sampler(float u, float v, out Color albedo, out float height);

        /// <summary>Real-world size of one texture repeat in metres (mesh UVs are in metres).</summary>
        public struct Surface
        {
            public string id;
            public float tileMeters;
            public float bump;
            public Sampler sampler;
        }

        public static readonly Surface[] All =
        {
            new Surface { id = "Brick", tileMeters = 2f, bump = 6f, sampler = Brick },
            new Surface { id = "RoofTiles", tileMeters = 2f, bump = 5f, sampler = RoofTiles },
            new Surface { id = "Asphalt", tileMeters = 4f, bump = 2.5f, sampler = Asphalt },
            new Surface { id = "Cobbles", tileMeters = 2f, bump = 7f, sampler = Cobbles },
            new Surface { id = "Paving", tileMeters = 2.4f, bump = 4f, sampler = Paving },
            new Surface { id = "WoodPlanks", tileMeters = 1f, bump = 3f, sampler = WoodPlanks },
            new Surface { id = "Plaster", tileMeters = 3f, bump = 1.5f, sampler = Plaster },
            new Surface { id = "Grass", tileMeters = 3f, bump = 2f, sampler = Grass },
            new Surface { id = "QuayStone", tileMeters = 3f, bump = 5f, sampler = QuayStone }
        };

        private static Color Grey(float value)
        {
            value = Mathf.Clamp01(value);
            return new Color(value, value, value, 1f);
        }

        private static Color Tone(float value, float r, float g, float b)
        {
            return new Color(Mathf.Clamp01(value * r), Mathf.Clamp01(value * g), Mathf.Clamp01(value * b), 1f);
        }

        /// <summary>Running-bond brickwork: 26 courses and 9 bricks across 2 m, light mortar, per-brick tone.</summary>
        public static void Brick(float u, float v, out Color albedo, out float height)
        {
            const int rows = 26;
            const int cols = 9;
            const float courseHeight = 2f / rows;
            const float brickWidth = 2f / cols;
            float y = v * rows;
            int row = Mathf.FloorToInt(y);
            float fy = y - row;
            float x = u * cols + (row % 2) * 0.5f;
            int colRaw = Mathf.FloorToInt(x);
            float fx = x - colRaw;
            int col = Wrap(colRaw, cols);
            float edge = Mathf.Min(Mathf.Min(fx, 1f - fx) * brickWidth, Mathf.Min(fy, 1f - fy) * courseHeight);
            float grain = Fbm(u, v, 64, 3, 11);
            float bevel = SmoothStep(0.004f, 0.011f, edge);
            float h1 = Hash(col, row, 3);
            float tone = 0.74f + 0.2f * h1;
            if (Hash(col, row, 5) < 0.06f)
            {
                tone *= 0.72f;
            }
            Color brick = Tone(tone * (0.9f + 0.2f * grain), 1f + 0.06f * (Hash(col, row, 7) - 0.5f), 1f + 0.05f * (Hash(col, row, 9) - 0.5f), 1f);
            Color mortar = Grey(0.97f - 0.08f * Fbm(u, v, 32, 2, 21));
            albedo = Color.Lerp(mortar, brick, bevel);
            height = bevel * (0.85f + 0.15f * grain);
        }

        /// <summary>Overlapping clay roof tiles: 8 rows of 25 cm, 10 tiles across 2 m, shadow under each row.</summary>
        public static void RoofTiles(float u, float v, out Color albedo, out float height)
        {
            const int rows = 8;
            const int cols = 10;
            float y = v * rows;
            int row = Mathf.FloorToInt(y);
            float fy = y - row;
            float x = u * cols + (row % 2) * 0.5f;
            int colRaw = Mathf.FloorToInt(x);
            float fx = x - colRaw;
            int col = Wrap(colRaw, cols);
            float gap = SmoothStep(0.01f, 0.05f, Mathf.Min(fx, 1f - fx));
            float rounded = Mathf.Sin(fx * Mathf.PI);
            float tone = 0.82f + 0.15f * Hash(col, row, 31);
            float moss = SmoothStep(0.6f, 0.8f, Fbm(u, v, 8, 4, 33)) * 0.15f;
            float shadow = Mathf.Lerp(0.6f, 1f, SmoothStep(0f, 0.12f, fy));
            float value = tone * shadow * gap * (0.94f + 0.06f * Noise(u, v, 128, 35));
            albedo = Tone(value, 1f - moss * 0.4f, 1f, 1f - moss);
            height = (0.25f + 0.75f * fy) * (0.6f + 0.4f * rounded) * gap;
        }

        /// <summary>Asphalt: fine aggregate, large tone variation, tar patches and a few thin cracks.</summary>
        public static void Asphalt(float u, float v, out Color albedo, out float height)
        {
            float large = Fbm(u, v, 8, 4, 41);
            float aggregate = Noise(u, v, 512, 43);
            float value = 0.86f + 0.12f * (large - 0.5f);
            if (aggregate > 0.78f)
            {
                value += 0.1f * (aggregate - 0.78f) / 0.22f;
            }
            else if (aggregate < 0.2f)
            {
                value -= 0.08f * (0.2f - aggregate) / 0.2f;
            }

            float tar = SmoothStep(0.66f, 0.7f, Fbm(u, v, 3, 3, 45));
            value = Mathf.Lerp(value, 0.62f, tar * 0.8f);

            float wu = u + 0.012f * (Fbm(u, v, 16, 2, 47) - 0.5f);
            float wv = v + 0.012f * (Fbm(u, v, 16, 2, 49) - 0.5f);
            Vector3 cell = Voronoi(wu, wv, 6, 51);
            float crackZone = SmoothStep(0.64f, 0.7f, Fbm(u, v, 4, 3, 53));
            float crack = (1f - SmoothStep(0.006f, 0.018f, cell.y - cell.x)) * crackZone;
            value = Mathf.Lerp(value, 0.5f, crack);

            albedo = Grey(value);
            height = (0.5f + 0.35f * aggregate) * (1f - 0.6f * crack) * (1f - 0.3f * tar);
        }

        /// <summary>Rounded cobblestones (about 10 cm) with dark sandy joints and per-stone tone.</summary>
        public static void Cobbles(float u, float v, out Color albedo, out float height)
        {
            float wu = u + 0.006f * (Fbm(u, v, 32, 2, 61) - 0.5f);
            float wv = v + 0.006f * (Fbm(u, v, 32, 2, 63) - 0.5f);
            Vector3 cell = Voronoi(wu, wv, 20, 65);
            float edge = cell.y - cell.x;
            float stone = SmoothStep(0.05f, 0.3f, edge);
            float tone = 0.68f + 0.28f * cell.z;
            float grain = 0.9f + 0.1f * Noise(u, v, 256, 67);
            Color rock = Tone(tone * grain, 1f, 0.99f, 0.96f + 0.06f * Hash((int)(cell.z * 1000f), 0, 69));
            Color joint = Grey(0.42f + 0.08f * Noise(u, v, 128, 71));
            albedo = Color.Lerp(joint, rock, SmoothStep(0.03f, 0.1f, edge));
            height = stone * (0.8f + 0.2f * grain);
        }

        /// <summary>Square 30 cm pavement tiles with thin joints and per-tile tone.</summary>
        public static void Paving(float u, float v, out Color albedo, out float height)
        {
            const int tiles = 8;
            float x = u * tiles;
            float y = v * tiles;
            int tx = Wrap(Mathf.FloorToInt(x), tiles);
            int ty = Wrap(Mathf.FloorToInt(y), tiles);
            float fx = x - Mathf.Floor(x);
            float fy = y - Mathf.Floor(y);
            float edge = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy)) * 0.3f;
            float bevel = SmoothStep(0.002f, 0.008f, edge);
            float speckle = Noise(u, v, 384, 81);
            float tone = 0.86f + 0.1f * Hash(tx, ty, 83) + 0.05f * (speckle - 0.5f);
            float stain = SmoothStep(0.62f, 0.75f, Fbm(u, v, 6, 3, 85)) * 0.08f;
            albedo = Color.Lerp(Grey(0.6f), Grey(tone - stain), bevel);
            height = bevel * (0.9f + 0.1f * speckle);
        }

        /// <summary>Wooden planks 10 cm wide along u, staggered ends, stretched grain.</summary>
        public static void WoodPlanks(float u, float v, out Color albedo, out float height)
        {
            const int planks = 10;
            float y = v * planks;
            int row = Wrap(Mathf.FloorToInt(y), planks);
            float fy = y - Mathf.Floor(y);
            float x = u * 2f + Hash(row, 0, 91);
            int board = Mathf.FloorToInt(x);
            float fx = x - board;
            float gapSide = SmoothStep(0.02f, 0.08f, Mathf.Min(fy, 1f - fy));
            float gapEnd = SmoothStep(0.004f, 0.012f, Mathf.Min(fx, 1f - fx));
            float grain = NoiseAniso(u, v, 6, 240, 93 + row);
            float rings = Mathf.Abs(Mathf.Sin((grain * 6f + fy * 2f) * Mathf.PI));
            float tone = 0.72f + 0.14f * Hash(Wrap(board, 2), row, 95) + 0.12f * rings;
            albedo = Tone(tone * gapSide * gapEnd, 1f, 0.97f, 0.93f);
            height = gapSide * gapEnd * (0.85f + 0.15f * rings);
        }

        /// <summary>Smooth render/plaster: soft blotches and a fine trowel grain.</summary>
        public static void Plaster(float u, float v, out Color albedo, out float height)
        {
            float blotch = Fbm(u, v, 4, 4, 101);
            float fine = Fbm(u, v, 96, 3, 103);
            float value = 0.93f + 0.1f * (blotch - 0.5f) + 0.05f * (fine - 0.5f);
            albedo = Grey(value);
            height = fine;
        }

        /// <summary>Short grass: fine blade noise, darker clumps and a few dry yellow patches.</summary>
        public static void Grass(float u, float v, out Color albedo, out float height)
        {
            float blades = Noise(u, v, 384, 111);
            float clumps = Fbm(u, v, 12, 3, 113);
            float dry = SmoothStep(0.62f, 0.75f, Fbm(u, v, 5, 3, 115));
            float value = 0.78f + 0.16f * (blades - 0.5f) + 0.18f * (clumps - 0.5f);
            albedo = Tone(value, 1f + 0.25f * dry, 1f + 0.08f * dry, 1f - 0.3f * dry);
            height = blades * 0.7f + clumps * 0.3f;
        }

        /// <summary>Quay wall blocks (60 x 50 cm), weathered, with wide joints.</summary>
        public static void QuayStone(float u, float v, out Color albedo, out float height)
        {
            const int rows = 6;
            const int cols = 5;
            float y = v * rows;
            int row = Mathf.FloorToInt(y);
            float fy = y - row;
            float x = u * cols + (row % 2) * 0.5f;
            int colRaw = Mathf.FloorToInt(x);
            float fx = x - colRaw;
            int col = Wrap(colRaw, cols);
            float edge = Mathf.Min(Mathf.Min(fx, 1f - fx) * 0.6f, Mathf.Min(fy, 1f - fy) * 0.5f);
            float bevel = SmoothStep(0.006f, 0.02f, edge);
            float weather = Fbm(u, v, 12, 4, 121);
            float tone = 0.78f + 0.16f * Hash(col, Wrap(row, rows), 123) - 0.12f * SmoothStep(0.55f, 0.75f, weather);
            albedo = Color.Lerp(Grey(0.5f), Grey(tone * (0.92f + 0.08f * Noise(u, v, 192, 125))), bevel);
            height = bevel * (0.8f + 0.2f * weather);
        }

        /// <summary>Detail map for High: very soft large-scale light/dark variation around neutral grey (x2 multiply).</summary>
        public static Color[] DetailVariation(int size)
        {
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    float value = 0.5f + 0.09f * (Fbm(u, v, 3, 5, 131) - 0.5f) * 2f;
                    pixels[y * size + x] = Grey(value);
                }
            }
            return pixels;
        }
    }
}
