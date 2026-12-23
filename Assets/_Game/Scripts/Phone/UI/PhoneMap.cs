using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Settings;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The one map of the whole island, used by the phone and by every screen in a car. It is cut into small square pictures of three sizes, painted on
    /// another thread the first time they are looked at, so moving and zooming never waits. Until a sharp piece is ready the coarse one shows.
    /// </summary>
    public static class PhoneMap
    {
        public const int TilePixels = 256;

        /// <summary>Pixels per metre of the three sizes.</summary>
        public static readonly float[] Levels = { 0.5f, 1.5f, 4.5f };

        /// <summary>Where the middle of the map can go: the island with a strip of sea, and the car test area in the north.</summary>
        public static readonly Rect Bounds = Rect.MinMaxRect(-560f, -730f, 1240f, 720f);

        private const float OriginX = -2560f;
        private const float OriginZ = -2560f;
        private const int Painters = 2;
        private const int UploadsPerFrame = 2;

        private sealed class Tile
        {
            public Texture2D picture;
            public ushort[] painted;
            public Task work;
            public int seen;
        }

        private static readonly Dictionary<int, Tile> Tiles = new Dictionary<int, Tile>();
        private static readonly List<int> Waiting = new List<int>(64);
        private static readonly List<int> Working = new List<int>(Painters);

        /// <summary>Pieces kept in memory (128 KB each); the ones not seen for the longest time go first.</summary>
        private static int Most => QualityTier.Current == GraphicsPreset.Low ? 72 : 128;

        public static int Ready { get; private set; }

        public static bool Busy => Waiting.Count > 0 || Working.Count > 0;

        /// <summary>The car test area is a place of its own: no street leads there.</summary>
        public static bool InTestArea(float z)
        {
            return z > VehicleTestAreaLayout.Centre.z - VehicleTestAreaLayout.GroundHalfZ - 60f;
        }

        public static float TileMetres(int level)
        {
            return TilePixels / Levels[level];
        }

        /// <summary>The size of the pictures that is sharp enough for so many pixels per metre.</summary>
        public static int LevelFor(float pixelsPerMetre)
        {
            int level = 0;
            while (level < Levels.Length - 1 && Levels[level] < pixelsPerMetre * 0.7f)
            {
                level++;
            }
            return level;
        }

        private static int Key(bool warm, int level, int x, int z)
        {
            return (warm ? 1 << 20 : 0) | level << 16 | x << 8 | z;
        }

        private static Rect Covers(int key)
        {
            float size = TileMetres(key >> 16 & 15);
            return new Rect(OriginX + (key >> 8 & 255) * size, OriginZ + (key & 255) * size, size, size);
        }

        /// <summary>
        /// Draws the map into a view (in the coordinates of the current group): <paramref name="middle"/> is where <paramref name="centre"/> comes.
        /// Only in a repaint.
        /// </summary>
        public static void Draw(PhoneUi ui, Vector2 size, Vector2 middle, Vector2 centre, float unitsPerMetre, bool warm, Color tint)
        {
            int level = LevelFor(unitsPerMetre * GUI.matrix.m00);
            if (!DrawLevel(ui, size, middle, centre, unitsPerMetre, warm, tint, level, false) && level > 0)
            {
                DrawLevel(ui, size, middle, centre, unitsPerMetre, warm, tint, 0, true);
                DrawLevel(ui, size, middle, centre, unitsPerMetre, warm, tint, level, true);
            }
            else
            {
                DrawLevel(ui, size, middle, centre, unitsPerMetre, warm, tint, level, true);
            }
        }

        /// <summary>One size of the pictures. True when every piece in view is there.</summary>
        private static bool DrawLevel(PhoneUi ui, Vector2 size, Vector2 middle, Vector2 centre, float unitsPerMetre, bool warm, Color tint, int level, bool paint)
        {
            float metres = TileMetres(level);
            Vector2 low = new Vector2(centre.x - middle.x / unitsPerMetre, centre.y - (size.y - middle.y) / unitsPerMetre);
            Vector2 high = new Vector2(centre.x + (size.x - middle.x) / unitsPerMetre, centre.y + middle.y / unitsPerMetre);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((low.x - OriginX) / metres));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((low.y - OriginZ) / metres));
            int x1 = Mathf.Min(255, Mathf.FloorToInt((high.x - OriginX) / metres));
            int z1 = Mathf.Min(255, Mathf.FloorToInt((high.y - OriginZ) / metres));
            float pixel = Mathf.Max(0.1f, GUI.matrix.m00);
            bool all = true;
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Texture2D picture = Piece(Key(warm, level, x, z));
                    all &= picture != null;
                    if (paint && picture != null)
                    {
                        float left = middle.x + (OriginX + x * metres - centre.x) * unitsPerMetre;
                        float top = middle.y + (centre.y - OriginZ - (z + 1) * metres) * unitsPerMetre;
                        float right = middle.x + (OriginX + (x + 1) * metres - centre.x) * unitsPerMetre;
                        float bottom = middle.y + (centre.y - OriginZ - z * metres) * unitsPerMetre;
                        // Hard edges on whole pixels, the same for both neighbours: otherwise a thin line shows between two pieces.
                        Rect at = Rect.MinMaxRect(Mathf.Round(left * pixel) / pixel, Mathf.Round(top * pixel) / pixel, Mathf.Round(right * pixel) / pixel, Mathf.Round(bottom * pixel) / pixel);
                        ui.Tile(at, picture, tint);
                    }
                }
            }
            return all;
        }

        /// <summary>The picture of one piece, or null while it is being painted.</summary>
        private static Texture2D Piece(int key)
        {
            if (!Tiles.TryGetValue(key, out Tile tile))
            {
                tile = new Tile();
                Tiles.Add(key, tile);
                Waiting.Add(key);
            }
            tile.seen = Time.frameCount;
            return tile.picture;
        }

        /// <summary>Every frame, outside of OnGUI: gives work to the painters, takes over what is ready and forgets what is not looked at.</summary>
        public static void Pump()
        {
            if (Waiting.Count == 0 && Working.Count == 0)
            {
                return;
            }
            int uploads = 0;
            for (int i = Working.Count - 1; i >= 0 && uploads < UploadsPerFrame; i--)
            {
                Tile tile = Tiles[Working[i]];
                if (!tile.work.IsCompleted)
                {
                    continue;
                }
                if (tile.work.IsFaulted)
                {
                    Debug.LogException(tile.work.Exception);
                    tile.painted = new ushort[TilePixels * TilePixels];
                }
                Upload(tile);
                Working.RemoveAt(i);
                uploads++;
            }
            while (Working.Count < Painters && Waiting.Count > 0)
            {
                // The newest wish first: that is what is looked at now.
                int key = Waiting[Waiting.Count - 1];
                Waiting.RemoveAt(Waiting.Count - 1);
                Tile tile = Tiles[key];
                if (Time.frameCount - tile.seen > 240)
                {
                    Tiles.Remove(key);
                    continue;
                }
                IslandPlan.Ready();
                tile.work = Task.Run(() => tile.painted = Paint(key));
                Working.Add(key);
            }
            Forget();
        }

        /// <summary>Paints one piece. Safe on any thread after <see cref="IslandPlan.Ready"/>.</summary>
        private static ushort[] Paint(int key)
        {
            Color32[] pixels = new Color32[TilePixels * TilePixels];
            IslandPlan.Paint(pixels, TilePixels, TilePixels, Covers(key), key >> 20 != 0 ? MapColours.Warm : MapColours.Classic);
            ushort[] packed = new ushort[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                packed[i] = (ushort)(p.r >> 3 << 11 | p.g >> 2 << 5 | p.b >> 3);
            }
            return packed;
        }

        private static void Upload(Tile tile)
        {
            tile.picture = new Texture2D(TilePixels, TilePixels, TextureFormat.RGB565, false)
            {
                name = "MapPiece", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            tile.picture.SetPixelData(tile.painted, 0);
            tile.picture.Apply(false, true);
            tile.painted = null;
            tile.work = null;
            Ready++;
        }

        private static void Forget()
        {
            while (Tiles.Count > Most)
            {
                int oldest = -1;
                int seen = Time.frameCount - 60;
                foreach (KeyValuePair<int, Tile> pair in Tiles)
                {
                    if (pair.Value.picture != null && pair.Value.seen < seen)
                    {
                        seen = pair.Value.seen;
                        oldest = pair.Key;
                    }
                }
                if (oldest < 0)
                {
                    return;
                }
                Object.Destroy(Tiles[oldest].picture);
                Tiles.Remove(oldest);
            }
        }
    }
}
