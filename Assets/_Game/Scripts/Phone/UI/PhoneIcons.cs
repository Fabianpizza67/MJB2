using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// Simple flat pictures, drawn by code the first time they are needed: white shapes of 64 x 64 that get their colour while drawing.
    /// About 0.3 MB in all. Coordinates run from 0 to 64 with y up.
    /// </summary>
    public static partial class PhoneIcons
    {
        private const int Size = 64;

        private static readonly Dictionary<string, Texture2D> Made = new Dictionary<string, Texture2D>();
        private static float[] cover;

        public static Texture2D Get(string icon)
        {
            if (!Made.TryGetValue(icon, out Texture2D texture) || texture == null)
            {
                texture = Make(icon);
                Made[icon] = texture;
            }
            return texture;
        }

        private static Texture2D Make(string icon)
        {
            cover = new float[Size * Size];
            Draw(icon);
            Color32[] pixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover[i] * 255f));
            }
            cover = null;
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "PhoneIcon_" + icon, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void Draw(string icon)
        {
            switch (icon)
            {
                case "phone":
                    Line(19, 45, 19, 36, 6);
                    Line(19, 36, 36, 19, 4.5f);
                    Line(36, 19, 45, 19, 6);
                    break;
                case "messages":
                    Box(11, 23, 53, 50, 8);
                    Triangle(18, 27, 31, 27, 18, 12);
                    Cut(22, 37, 3.2f);
                    Cut(32, 37, 3.2f);
                    Cut(42, 37, 3.2f);
                    break;
                case "contacts":
                    Disc(32, 43, 10);
                    Box(14, 11, 50, 29, 12);
                    break;
                case "bank":
                    Triangle(9, 40, 55, 40, 32, 55);
                    Box(14, 20, 20, 38, 0);
                    Box(29, 20, 35, 38, 0);
                    Box(44, 20, 50, 38, 0);
                    Box(10, 12, 54, 18, 0);
                    break;
                case "maps":
                    Disc(32, 41, 14);
                    Triangle(19.6f, 34.5f, 44.4f, 34.5f, 32, 9);
                    Cut(32, 41, 5.5f);
                    break;
                case "radio":
                    Box(10, 14, 54, 42, 6);
                    Line(20, 42, 46, 54, 2);
                    Cut(23, 28, 8);
                    Disc(23, 28, 4);
                    Cut(42, 34, 3);
                    Cut(42, 22, 3);
                    break;
                case "notes":
                    Box(14, 10, 50, 54, 4);
                    CutLine(21, 43, 43, 43, 2);
                    CutLine(21, 33, 43, 33, 2);
                    CutLine(21, 23, 35, 23, 2);
                    break;
                case "store":
                    Box(13, 11, 51, 41, 5);
                    Ring(32, 41, 11, 2.6f);
                    CutLine(32, 33, 32, 19, 2.2f);
                    CutLine(25, 26, 39, 26, 2.2f);
                    break;
                case "settings":
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Line(32, 32, 32 + Mathf.Cos(a) * 19, 32 + Mathf.Sin(a) * 19, 4);
                    }
                    Disc(32, 32, 15);
                    Cut(32, 32, 6.5f);
                    break;
                case "car":
                    Box(8, 20, 56, 34, 5);
                    Box(18, 30, 46, 46, 7);
                    Cut(19, 19, 7);
                    Cut(45, 19, 7);
                    Disc(19, 19, 5);
                    Disc(45, 19, 5);
                    break;
                case "bus":
                    Box(8, 14, 56, 52, 6);
                    Cut(20, 14, 7);
                    Cut(44, 14, 7);
                    Disc(20, 14, 5);
                    Disc(44, 14, 5);
                    Cut(20, 38, 6);
                    Cut(32, 38, 6);
                    Cut(44, 38, 6);
                    break;
                case "races":
                    // A chequered flag on a stick.
                    Box(12, 6, 16, 58, 1);
                    Box(16, 30, 54, 58, 0);
                    CutBox(16, 48, 26, 58);
                    CutBox(36, 48, 46, 58);
                    CutBox(26, 39, 36, 48);
                    CutBox(46, 39, 54, 48);
                    CutBox(16, 30, 26, 39);
                    CutBox(36, 30, 46, 39);
                    break;
                case "ride":
                    // A car from the side with somebody who gets in.
                    Box(8, 16, 56, 32, 5);
                    Triangle(16, 31, 48, 31, 40, 46);
                    Triangle(16, 31, 40, 46, 24, 46);
                    Disc(19, 16, 7);
                    Disc(45, 16, 7);
                    Cut(19, 16, 3);
                    Cut(45, 16, 3);
                    CutBox(26, 32, 37, 41);
                    break;
                case "emergency":
                    // A cross between two arcs of a siren.
                    Box(27, 16, 37, 48, 1);
                    Box(16, 27, 48, 37, 1);
                    Line(8, 22, 5, 32, 2.4f);
                    Line(5, 32, 8, 42, 2.4f);
                    Line(56, 22, 59, 32, 2.4f);
                    Line(59, 32, 56, 42, 2.4f);
                    break;
                case "tow":
                    // A hook on a cable above waves.
                    Box(29, 40, 35, 60, 0);
                    Disc(32, 32, 12);
                    Cut(32, 32, 6);
                    CutBox(18, 32, 30, 46);
                    Line(6, 12, 17, 17, 2.5f);
                    Line(17, 17, 28, 12, 2.5f);
                    Line(28, 12, 39, 17, 2.5f);
                    Line(39, 17, 50, 12, 2.5f);
                    Line(50, 12, 58, 16, 2.5f);
                    break;
                case "carmarket":
                    Box(6, 14, 46, 26, 4);
                    Box(14, 24, 38, 37, 6);
                    Cut(15, 13, 6);
                    Cut(37, 13, 6);
                    Disc(15, 13, 4);
                    Disc(37, 13, 4);
                    Disc(46, 46, 11);
                    CutLine(41, 46, 51, 46, 1.8f);
                    CutLine(46, 41, 46, 51, 1.8f);
                    break;
                case "swatch":
                    Box(8, 8, 56, 56, 8);
                    break;
                case "lamp":
                    Disc(24, 32, 13);
                    CutBox(8, 18, 24, 46);
                    Line(41, 42, 54, 42, 2.5f);
                    Line(41, 32, 54, 32, 2.5f);
                    Line(41, 22, 54, 22, 2.5f);
                    break;
                case "hazard":
                    Triangle(7, 12, 57, 12, 32, 56);
                    CutTriangle(20, 19, 44, 19, 32, 41);
                    break;
                case "key":
                    Disc(20, 32, 11);
                    Cut(20, 32, 5);
                    Line(30, 32, 54, 32, 3);
                    Line(52, 32, 52, 22, 3);
                    Line(43, 32, 43, 24, 3);
                    break;
                case "next":
                    Triangle(12, 12, 12, 52, 42, 32);
                    Box(43, 12, 51, 52, 1);
                    break;
                case "previous":
                    Triangle(52, 12, 52, 52, 22, 32);
                    Box(13, 12, 21, 52, 1);
                    break;
                case "stop":
                    Box(15, 15, 49, 49, 4);
                    break;
                case "left":
                    Line(46, 10, 46, 38, 4.5f);
                    Line(46, 38, 24, 38, 4.5f);
                    Triangle(26, 24, 26, 52, 7, 38);
                    break;
                case "right":
                    Line(18, 10, 18, 38, 4.5f);
                    Line(18, 38, 40, 38, 4.5f);
                    Triangle(38, 24, 38, 52, 57, 38);
                    break;
                case "straight":
                    Line(32, 10, 32, 38, 4.5f);
                    Triangle(18, 36, 46, 36, 32, 56);
                    break;
                case "around":
                    Line(44, 10, 44, 44, 4.5f);
                    Line(44, 44, 22, 44, 4.5f);
                    Line(22, 44, 22, 28, 4.5f);
                    Triangle(8, 30, 36, 30, 22, 11);
                    break;
                case "flag":
                    Line(18, 8, 18, 56, 3);
                    Triangle(21, 56, 21, 30, 53, 43);
                    break;
                case "home":
                    Triangle(8, 32, 56, 32, 32, 55);
                    Box(16, 10, 48, 34, 1);
                    CutBox(27, 10, 37, 25);
                    break;
                case "hangup":
                    Line(14, 28, 14, 33, 5);
                    Line(14, 36, 50, 36, 5);
                    Line(50, 28, 50, 33, 5);
                    break;
                case "back":
                    Line(38, 48, 24, 32, 3.5f);
                    Line(24, 32, 38, 16, 3.5f);
                    break;
                case "silent":
                    Box(10, 25, 22, 39, 1);
                    Triangle(16, 32, 34, 50, 34, 14);
                    Line(42, 39, 54, 25, 2.5f);
                    Line(42, 25, 54, 39, 2.5f);
                    break;
                case "arrow":
                    Triangle(16, 14, 32, 52, 32, 22);
                    Triangle(48, 14, 32, 52, 32, 22);
                    break;
                case "lock":
                    Box(16, 11, 48, 35, 4);
                    Ring(32, 38, 10, 3);
                    break;
                case "parking":
                    Ring(32, 32, 24, 4);
                    Box(24, 20, 29, 44, 1);
                    Box(29, 38, 41, 44, 1);
                    Box(36, 26, 42, 44, 3);
                    Box(29, 26, 38, 32, 1);
                    break;
                case "abs":
                    // A wheel between its two brake shoes, with a mark in the middle.
                    Ring(32, 32, 17, 4);
                    Line(32, 30, 32, 40, 2.5f);
                    Disc(32, 23, 3);
                    Line(9, 18, 5, 32, 2.5f);
                    Line(5, 32, 9, 46, 2.5f);
                    Line(55, 18, 59, 32, 2.5f);
                    Line(59, 32, 55, 46, 2.5f);
                    break;
                case "tyre":
                    // A tyre from the front with its grooves, and a mark.
                    Box(12, 8, 34, 56, 7);
                    CutLine(19, 12, 19, 52, 2);
                    CutLine(27, 12, 27, 52, 2);
                    Line(48, 30, 48, 52, 3.5f);
                    Disc(48, 16, 4);
                    break;
                case "traction":
                    // A car from behind with the marks it leaves when it slides.
                    Box(18, 34, 46, 44, 3);
                    Box(23, 42, 41, 54, 3);
                    Box(19, 28, 25, 36, 1);
                    Box(39, 28, 45, 36, 1);
                    Line(16, 24, 24, 17, 2.5f);
                    Line(24, 17, 16, 9, 2.5f);
                    Line(40, 24, 48, 17, 2.5f);
                    Line(48, 17, 40, 9, 2.5f);
                    break;
                case "belt":
                    Disc(32, 50, 7);
                    Box(19, 10, 45, 40, 8);
                    CutLine(20, 42, 44, 12, 3f);
                    break;
                case "engine":
                    Box(16, 16, 46, 42, 3);
                    Box(24, 42, 40, 50, 1);
                    Box(7, 22, 16, 36, 2);
                    Box(46, 20, 56, 34, 2);
                    Cut(31, 29, 6);
                    break;
                case "fuel":
                    Box(12, 10, 38, 54, 3);
                    CutBox(17, 34, 33, 48);
                    Line(42, 44, 50, 36, 2.5f);
                    Line(50, 36, 50, 18, 2.5f);
                    Line(50, 18, 42, 18, 2.5f);
                    break;
                case "damage":
                    Line(16, 12, 42, 38, 5);
                    Disc(46, 44, 12);
                    Cut(51, 50, 7);
                    break;
                case "cruise":
                    Ring(32, 30, 20, 3);
                    Line(32, 30, 43, 41, 3);
                    Disc(32, 30, 5);
                    break;
                case "erase":
                    Box(24, 18, 56, 46, 3);
                    Triangle(8, 32, 26, 46, 26, 18);
                    CutLine(34, 38, 46, 26, 2);
                    CutLine(34, 26, 46, 38, 2);
                    break;
                default:
                    if (DrawItem(icon) || DrawClothes(icon))
                    {
                        break;
                    }
                    Disc(32, 32, 18);
                    break;
            }
        }

        // ---------------------------------------------------------------- shapes: the distance to the edge gives soft edges

        private static void Put(int x, int y, float distance, bool cut)
        {
            float part = Mathf.Clamp01(0.5f - distance);
            int i = y * Size + x;
            cover[i] = cut ? Mathf.Min(cover[i], 1f - part) : Mathf.Max(cover[i], part);
        }

        private static void Disc(float cx, float cy, float r)
        {
            Segment(new Vector2(cx, cy), new Vector2(cx, cy), r, false);
        }

        private static void Cut(float cx, float cy, float r)
        {
            Segment(new Vector2(cx, cy), new Vector2(cx, cy), r, true);
        }

        private static void Line(float x0, float y0, float x1, float y1, float half)
        {
            Segment(new Vector2(x0, y0), new Vector2(x1, y1), half, false);
        }

        private static void CutLine(float x0, float y0, float x1, float y1, float half)
        {
            Segment(new Vector2(x0, y0), new Vector2(x1, y1), half, true);
        }

        private static void Segment(Vector2 a, Vector2 b, float half, bool cut)
        {
            Vector2 ab = b - a;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                    Put(x, y, (p - (a + ab * t)).magnitude - half, cut);
                }
            }
        }

        private static void Ring(float cx, float cy, float r, float half)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Put(x, y, Mathf.Abs(new Vector2(x + 0.5f - cx, y + 0.5f - cy).magnitude - r) - half, false);
                }
            }
        }

        private static void CutBox(float x0, float y0, float x1, float y1)
        {
            Box(x0, y0, x1, y1, 0f, true);
        }

        private static void CutTriangle(float ax, float ay, float bx, float by, float cx, float cy)
        {
            Triangle(ax, ay, bx, by, cx, cy, true);
        }

        private static void Box(float x0, float y0, float x1, float y1, float r, bool cut = false)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = Mathf.Max(x0 + r - (x + 0.5f), x + 0.5f - (x1 - r));
                    float dy = Mathf.Max(y0 + r - (y + 0.5f), y + 0.5f - (y1 - r));
                    float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
                    Put(x, y, outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - r, cut);
                }
            }
        }

        private static void Triangle(float ax, float ay, float bx, float by, float cx, float cy, bool cut = false)
        {
            Vector2 a = new Vector2(ax, ay);
            Vector2 b = new Vector2(bx, by);
            Vector2 c = new Vector2(cx, cy);
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0f)
            {
                Vector2 swap = b;
                b = c;
                c = swap;
            }
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    Put(x, y, Mathf.Max(Edge(a, b, p), Mathf.Max(Edge(b, c, p), Edge(c, a, p))), cut);
                }
            }
        }

        /// <summary>Distance to a line, positive on its right side.</summary>
        private static float Edge(Vector2 from, Vector2 to, Vector2 p)
        {
            Vector2 d = (to - from).normalized;
            return d.y * (p.x - from.x) - d.x * (p.y - from.y);
        }
    }
}
