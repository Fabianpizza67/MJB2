using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Core
{
    /// <summary>The few small pictures the warm look is made of, drawn in code with smooth edges: rounded cards, a tick box, a slider.</summary>
    public static class UiThemeTextures
    {
        public const int TickSize = 20;

        private static readonly List<Texture2D> Made = new List<Texture2D>();

        public static void Release()
        {
            foreach (Texture2D texture in Made)
            {
                UnityEngine.Object.Destroy(texture);
            }
            Made.Clear();
        }

        /// <summary>A rounded square that styles stretch in the middle (their border must be at least the radius).</summary>
        public static Texture2D Rounded(int radius, Color fill, Color line, float lineWidth)
        {
            int size = 2 * radius + 8;
            return Draw(size, size, (x, y) =>
            {
                float inside = InRounded(x, y, 0f, 0f, size, size, radius);
                return Edge(fill, line, lineWidth, inside);
            });
        }

        public static Texture2D Disc(int size, Color fill, Color line)
        {
            float r = size * 0.5f;
            return Draw(size, size, (x, y) => Edge(fill, line, 2f, r - 0.5f - Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r))));
        }

        /// <summary>A thin line in the middle of a strip of this height.</summary>
        public static Texture2D Groove(int height, int thick, Color colour)
        {
            const int width = 16;
            float low = (height - thick) * 0.5f;
            return Draw(width, height, (x, y) => Edge(colour, colour, 0f, InRounded(x, y, 0f, low, width, thick, thick * 0.5f)));
        }

        /// <summary>A tick box in the top left corner, with an empty line right of it and below it that can stretch.</summary>
        public static Texture2D Tick(Color fill, Color line, Color mark)
        {
            const int size = TickSize + 2;
            return Draw(size, size, (x, y) =>
            {
                // Pictures start at the bottom; the box hangs from the top.
                float down = size - y;
                Color c = Edge(fill, line, 1.8f, InRounded(x, down, 1f, 1f, TickSize - 3f, TickSize - 3f, 5f));
                if (mark.a > 0f)
                {
                    float d = Mathf.Min(ToLine(x, down, 5.2f, 9.8f, 8.3f, 13f), ToLine(x, down, 8.3f, 13f, 14f, 6.3f));
                    c = Color.Lerp(c, mark, Mathf.Clamp01(1.7f - d));
                }
                return c;
            });
        }

        /// <summary>How far a point is inside a rounded rectangle, in pixels (negative outside).</summary>
        private static float InRounded(float x, float y, float left, float low, float width, float height, float radius)
        {
            float qx = Mathf.Abs(x - left - width * 0.5f) - width * 0.5f + radius;
            float qy = Mathf.Abs(y - low - height * 0.5f) - height * 0.5f + radius;
            float ox = Mathf.Max(qx, 0f);
            float oy = Mathf.Max(qy, 0f);
            return radius - Mathf.Sqrt(ox * ox + oy * oy) - Mathf.Min(Mathf.Max(qx, qy), 0f);
        }

        private static float ToLine(float x, float y, float ax, float ay, float bx, float by)
        {
            float t = Mathf.Clamp01(((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / ((bx - ax) * (bx - ax) + (by - ay) * (by - ay)));
            float dx = x - ax - t * (bx - ax);
            float dy = y - ay - t * (by - ay);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static Color Edge(Color fill, Color line, float width, float inside)
        {
            Color c = width > 0f ? Color.Lerp(line, fill, Mathf.Clamp01(inside - width + 0.5f)) : fill;
            c.a *= Mathf.Clamp01(inside + 0.5f);
            return c;
        }

        private static Texture2D Draw(int width, int height, Func<float, float, Color> colour)
        {
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = colour(x + 0.5f, y + 0.5f);
                }
            }
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "UiTheme", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Made.Add(texture);
            return texture;
        }
    }
}
