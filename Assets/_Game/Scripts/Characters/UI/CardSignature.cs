using UnityEngine;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// A handwritten-looking signature made from the name: a pen line that loops once per letter, with heights and
    /// slant taken from the letters, so the same name always signs the same way and different names look different.
    /// </summary>
    public static class CardSignature
    {
        private static readonly Color32 Ink = new Color32(26, 42, 104, 255);
        private static readonly Color32 Paper = new Color32(0, 0, 0, 0);

        public static Texture2D Make(string firstName, string lastName, int width, int height)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Signature", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Paper;
            }
            string initial = string.IsNullOrEmpty(firstName) ? string.Empty : firstName.Substring(0, 1);
            string text = initial + (lastName ?? string.Empty);
            int seed = 17;
            for (int i = 0; i < text.Length; i++)
            {
                seed = seed * 31 + text[i];
            }
            System.Random random = new System.Random(seed);
            int letters = Mathf.Clamp(text.Length, 3, 14);
            float step = (width * 0.78f) / (letters + 1);
            float x = width * 0.08f;
            float baseline = height * 0.42f;
            float slant = 0.25f + (float)random.NextDouble() * 0.25f;
            Vector2 previous = new Vector2(x, baseline);
            // A bigger first loop (the capital), then one smaller loop per letter.
            for (int letter = 0; letter < letters; letter++)
            {
                char c = letter < text.Length ? text[letter] : 'e';
                float tall = letter == 0 ? 0.48f : (char.IsUpper(c) || "bdfhklt".IndexOf(char.ToLowerInvariant(c)) >= 0 ? 0.36f : 0.18f);
                tall *= height * (0.85f + (float)random.NextDouble() * 0.3f);
                float width1 = step * (letter == 0 ? 1.6f : 0.9f + (float)random.NextDouble() * 0.3f);
                int samples = 18;
                for (int s = 1; s <= samples; s++)
                {
                    float t = s / (float)samples;
                    float angle = t * Mathf.PI * 2f;
                    float px = x + width1 * t + Mathf.Sin(angle) * width1 * 0.25f;
                    float py = baseline + Mathf.Sin(angle * 0.5f) * tall - Mathf.Max(0f, Mathf.Sin(angle)) * tall * 0.15f;
                    px += (py - baseline) * slant;
                    Vector2 point = new Vector2(px, py);
                    Line(pixels, width, height, previous, point, letter == 0 ? 2.2f : 1.7f);
                    previous = point;
                }
                x += width1;
            }
            // Closing flourish under the name.
            Vector2 end = new Vector2(width * 0.92f, baseline - height * 0.22f);
            Vector2 mid = new Vector2((previous.x + width * 0.1f) * 0.5f, baseline - height * 0.3f);
            Curve(pixels, width, height, previous, mid, end, 1.6f);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>A signature that somebody drew (see Papers.Strokes). Null when there is none.</summary>
        public static Texture2D FromStrokes(string strokes, int width, int height)
        {
            if (!Papers.Strokes.TryRead(strokes, out System.Collections.Generic.List<Vector2[]> lines))
            {
                return null;
            }
            Color32[] pixels = new Color32[width * height];
            for (int i = 0; i < lines.Count; i++)
            {
                Smooth(pixels, width, height, lines[i], height / 75f);
            }
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Signature", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>A line through all points (0 to 1 across the picture), without corners between them.</summary>
        internal static void Smooth(Color32[] pixels, int width, int height, Vector2[] line, float radius)
        {
            Vector2 size = new Vector2(width - 1, height - 1);
            Vector2 previous = Vector2.Scale(line[0], size);
            for (int i = 1; i < line.Length; i++)
            {
                Vector2 a = Vector2.Scale(line[Mathf.Max(0, i - 2)], size);
                Vector2 b = Vector2.Scale(line[i - 1], size);
                Vector2 c = Vector2.Scale(line[i], size);
                Vector2 d = Vector2.Scale(line[Mathf.Min(line.Length - 1, i + 1)], size);
                // How the line leaves b and comes into c, no stronger than the piece between them is long: a sharp turn does not swing out.
                float length = (c - b).magnitude;
                Vector2 leaves = Vector2.ClampMagnitude((c - a) * 0.5f, length);
                Vector2 comes = Vector2.ClampMagnitude((d - b) * 0.5f, length);
                int steps = Mathf.Clamp(Mathf.CeilToInt(length / 4f), 1, 16);
                for (int s = 1; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float tt = t * t;
                    float ttt = tt * t;
                    Vector2 point = (2f * ttt - 3f * tt + 1f) * b + (ttt - 2f * tt + t) * leaves + (3f * tt - 2f * ttt) * c + (ttt - tt) * comes;
                    Line(pixels, width, height, previous, point, radius);
                    previous = point;
                }
            }
        }

        private static void Curve(Color32[] pixels, int width, int height, Vector2 a, Vector2 b, Vector2 c, float radius)
        {
            Vector2 previous = a;
            for (int i = 1; i <= 24; i++)
            {
                float t = i / 24f;
                Vector2 point = (1f - t) * (1f - t) * a + 2f * (1f - t) * t * b + t * t * c;
                Line(pixels, width, height, previous, point, radius * (1f - t * 0.6f));
                previous = point;
            }
        }

        internal static void Line(Color32[] pixels, int width, int height, Vector2 a, Vector2 b, float radius)
        {
            float length = Vector2.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / 0.7f));
            for (int i = 0; i <= steps; i++)
            {
                Dot(pixels, width, height, Vector2.Lerp(a, b, i / (float)steps), radius);
            }
        }

        private static void Dot(Color32[] pixels, int width, int height, Vector2 p, float radius)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - radius - 1f));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(p.x + radius + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - radius - 1f));
            int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(p.y + radius + 1f));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), p);
                    float cover = Mathf.Clamp01(radius + 0.5f - d);
                    if (cover <= 0f)
                    {
                        continue;
                    }
                    int index = y * width + x;
                    byte alpha = (byte)Mathf.Max(pixels[index].a, cover * 255f);
                    pixels[index] = new Color32(Ink.r, Ink.g, Ink.b, alpha);
                }
            }
        }
    }
}
