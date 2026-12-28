using UnityEngine;

namespace CityGame.Medical.UI
{
    /// <summary>Two small soft pictures made once: a frame that is empty in the middle, and a round spot. Everything on the screen of a hurt person is drawn with these.</summary>
    public static class SoftShapes
    {
        private const int Size = 96;

        /// <summary>For the pictures of the editor: the size of the picture that is being drawn on by hand, outside OnGUI. Zero in the game.</summary>
        public static Vector2 ByHand { get; set; }

        public static float Wide => ByHand.x > 0f ? ByHand.x : Screen.width;
        public static float High => ByHand.y > 0f ? ByHand.y : Screen.height;

        private static Texture2D frame;
        private static Texture2D spot;

        /// <summary>White, clear in the middle and full at the edges of the screen.</summary>
        public static Texture2D Frame
        {
            get
            {
                if (frame == null)
                {
                    frame = Make((x, y) =>
                    {
                        // Rounder than the screen: the corners fill up first.
                        float far = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 2.6f) + Mathf.Pow(Mathf.Abs(y), 2.6f), 1f / 2.6f);
                        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1.12f, far));
                    });
                }
                return frame;
            }
        }

        /// <summary>White, full in the middle and gone at the edge.</summary>
        public static Texture2D Spot
        {
            get
            {
                if (spot == null)
                {
                    spot = Make((x, y) => Mathf.SmoothStep(0f, 1f, 1f - Mathf.Sqrt(x * x + y * y)));
                }
                return spot;
            }
        }

        private static Texture2D Make(System.Func<float, float, float> alpha)
        {
            Texture2D made = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            Color32[] pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float a = alpha((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            made.SetPixels32(pixels);
            made.Apply(false, true);
            return made;
        }

        /// <summary>Over the whole screen, in pixels.</summary>
        public static void Fill(Texture2D shape, Color colour)
        {
            if (colour.a <= 0.004f)
            {
                return;
            }
            Draw(new Rect(0f, 0f, Wide, High), shape, colour);
        }

        public static void Draw(Rect place, Texture2D shape, Color colour)
        {
            if (ByHand.x > 0f)
            {
                // Half is neutral for this call.
                Graphics.DrawTexture(place, shape, new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, new Color(colour.r * 0.5f, colour.g * 0.5f, colour.b * 0.5f, colour.a * 0.5f));
                return;
            }
            Color before = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(place, shape);
            GUI.color = before;
        }
    }
}
