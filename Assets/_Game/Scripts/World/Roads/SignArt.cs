using UnityEngine;

namespace CityGame.World.Roads
{
    /// <summary>The kinds of road sign. The number is the place in the picture sheet.</summary>
    public enum SignKind
    {
        Limit30 = 0,
        Limit50 = 1,
        Limit80 = 2,
        Priority = 3,
        GiveWay = 4,
        NoEntry = 5,
        OneWay = 6,
        Parking = 7,
        NoParking = 8,
        Crossing = 9,
        WarnLights = 10,
        WarnChildren = 11,
        WarnBump = 12,
        DeadEnd = 13
    }

    /// <summary>
    /// Draws every road sign by code into one small sheet (512 x 512, 4 x 4 pictures). They look like Dutch signs from a distance but are
    /// simple shapes of our own. Coordinates in a picture run from -1 to 1, y up.
    /// </summary>
    public static class SignArt
    {
        public const int Columns = 4;
        private const int Cell = 128;
        private const int Size = Columns * Cell;
        public static readonly int Kinds = System.Enum.GetValues(typeof(SignKind)).Length;

        private static readonly Color Red = new Color(0.76f, 0.07f, 0.08f);
        private static readonly Color Blue = new Color(0.03f, 0.2f, 0.56f);
        private static readonly Color White = new Color(0.94f, 0.94f, 0.92f);
        private static readonly Color Black = new Color(0.05f, 0.05f, 0.05f);
        private static readonly Color Yellow = new Color(0.98f, 0.72f, 0.04f);
        private static readonly Color Orange = new Color(0.95f, 0.5f, 0.05f);
        private static readonly Color Green = new Color(0.05f, 0.5f, 0.2f);

        private static Color[] sheet;
        private static int cellX;
        private static int cellY;

        public static Texture2D Make()
        {
            sheet = new Color[Size * Size];
            for (int i = 0; i < Kinds; i++)
            {
                cellX = i % Columns * Cell;
                cellY = i / Columns * Cell;
                Draw((SignKind)i);
            }
            cellX = cellY = (Columns - 1) * Cell;
            Fill(new Color(0.42f, 0.43f, 0.44f));
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGB24, true) { name = "RoadSigns", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            texture.SetPixels(sheet);
            texture.Apply(true, true);
            sheet = null;
            return texture;
        }

        /// <summary>The middle of the last picture, which is plain grey: the back of every sign.</summary>
        public static Vector2 BackUv => Uv((SignKind)(Columns * Columns - 1), Vector2.zero);

        /// <summary>The place of a point of a picture on the sheet.</summary>
        public static Vector2 Uv(SignKind kind, Vector2 at)
        {
            // A little inside the picture, so small mip levels do not mix in the neighbour.
            return new Vector2(((int)kind % Columns + 0.5f + at.x * 0.485f) / Columns, ((int)kind / Columns + 0.5f + at.y * 0.485f) / Columns);
        }

        private static void Draw(SignKind kind)
        {
            switch (kind)
            {
                case SignKind.Limit30:
                    RedRing();
                    Digit(3, -0.27f);
                    Digit(0, 0.27f);
                    break;
                case SignKind.Limit50:
                    RedRing();
                    Digit(5, -0.27f);
                    Digit(0, 0.27f);
                    break;
                case SignKind.Limit80:
                    RedRing();
                    Digit(8, -0.27f);
                    Digit(0, 0.27f);
                    break;
                case SignKind.Priority:
                    Fill(White);
                    Diamond(0.8f, Black);
                    Diamond(0.74f, White);
                    Diamond(0.56f, Orange);
                    break;
                case SignKind.GiveWay:
                    Fill(Red);
                    Triangle(0.56f, false, White);
                    break;
                case SignKind.NoEntry:
                    Fill(Red);
                    Box(-0.66f, -0.17f, 0.66f, 0.17f, White);
                    break;
                case SignKind.OneWay:
                    BlueSquare();
                    Box(-0.13f, -0.7f, 0.13f, 0.2f, White);
                    Arrow(0.72f, White);
                    break;
                case SignKind.Parking:
                    BlueSquare();
                    Line(-0.28f, -0.62f, -0.28f, 0.62f, 0.11f, White);
                    Arc(0.02f, 0.29f, 0.33f, -90f, 90f, 0.11f, White);
                    Line(-0.28f, 0.62f, 0.02f, 0.62f, 0.11f, White);
                    Line(-0.28f, -0.04f, 0.02f, -0.04f, 0.11f, White);
                    break;
                case SignKind.NoParking:
                    Fill(Red);
                    Disc(0f, 0f, 0.76f, Blue);
                    Line(-0.56f, 0.56f, 0.56f, -0.56f, 0.12f, Red);
                    break;
                case SignKind.Crossing:
                    BlueSquare();
                    Triangle(0.86f, true, White);
                    Walker(0.02f, -0.1f, 0.62f, Black);
                    for (int i = 0; i < 4; i++)
                    {
                        Box(-0.5f + i * 0.27f, -0.52f, -0.35f + i * 0.27f, -0.42f, Black);
                    }
                    break;
                case SignKind.WarnLights:
                    Warning();
                    Disc(0f, 0.12f, 0.13f, Red);
                    Disc(0f, -0.14f, 0.13f, Yellow);
                    Disc(0f, -0.4f, 0.13f, Green);
                    break;
                case SignKind.WarnChildren:
                    Warning();
                    Walker(-0.2f, -0.2f, 0.62f, Black);
                    Walker(0.24f, -0.27f, 0.48f, Black);
                    break;
                case SignKind.WarnBump:
                    Warning();
                    Arc(0f, -0.48f, 0.3f, 0f, 180f, 0.09f, Black);
                    Line(-0.55f, -0.46f, 0.55f, -0.46f, 0.07f, Black);
                    break;
                case SignKind.DeadEnd:
                    BlueSquare();
                    Box(-0.14f, -0.7f, 0.14f, 0.35f, White);
                    Box(-0.5f, 0.35f, 0.5f, 0.62f, Red);
                    break;
            }
        }

        // ---------------------------------------------------------------- larger pieces

        private static void RedRing()
        {
            Fill(Red);
            Disc(0f, 0f, 0.76f, White);
        }

        private static void BlueSquare()
        {
            Fill(White);
            Box(-0.94f, -0.94f, 0.94f, 0.94f, Blue);
        }

        private static void Warning()
        {
            Fill(Red);
            Triangle(0.6f, true, White);
        }

        private static void Digit(int digit, float x)
        {
            const float r = 0.17f;
            const float w = 0.065f;
            switch (digit)
            {
                case 0:
                    Arc(x, 0.2f, r, 0f, 180f, w, Black);
                    Arc(x, -0.2f, r, 180f, 360f, w, Black);
                    Line(x - r, -0.2f, x - r, 0.2f, w, Black);
                    Line(x + r, -0.2f, x + r, 0.2f, w, Black);
                    break;
                case 3:
                    Arc(x, 0.18f, r, -90f, 160f, w, Black);
                    Arc(x, -0.18f, r + 0.02f, -160f, 90f, w, Black);
                    break;
                case 5:
                    Line(x + r, 0.37f, x - r + 0.03f, 0.37f, w, Black);
                    Line(x - r + 0.03f, 0.37f, x - r, 0.04f, w, Black);
                    Arc(x - 0.01f, -0.16f, r + 0.04f, -150f, 135f, w, Black);
                    break;
                default:
                    Arc(x, 0.19f, r - 0.01f, 0f, 360f, w, Black);
                    Arc(x, -0.18f, r + 0.02f, 0f, 360f, w, Black);
                    break;
            }
        }

        private static void Walker(float x, float y, float size, Color colour)
        {
            Disc(x + 0.02f * size, y + 0.5f * size, 0.11f * size, colour);
            Line(x, y + 0.32f * size, x, y - 0.05f * size, 0.09f * size, colour);
            Line(x, y - 0.05f * size, x + 0.24f * size, y - 0.45f * size, 0.06f * size, colour);
            Line(x, y - 0.05f * size, x - 0.22f * size, y - 0.45f * size, 0.06f * size, colour);
            Line(x, y + 0.28f * size, x + 0.26f * size, y + 0.06f * size, 0.045f * size, colour);
            Line(x, y + 0.28f * size, x - 0.24f * size, y + 0.08f * size, 0.045f * size, colour);
        }

        // ---------------------------------------------------------------- shapes

        private delegate float Distance(Vector2 p);

        /// <summary>Colours every point where the distance is negative, with soft edges of about a pixel.</summary>
        private static void Paint(Distance distance, Color colour)
        {
            for (int y = 0; y < Cell; y++)
            {
                for (int x = 0; x < Cell; x++)
                {
                    float d = distance(new Vector2((x + 0.5f) / Cell * 2f - 1f, (y + 0.5f) / Cell * 2f - 1f));
                    float cover = Mathf.Clamp01(0.5f - d * Cell * 0.5f);
                    if (cover > 0f)
                    {
                        int at = (cellY + y) * Size + cellX + x;
                        sheet[at] = Color.Lerp(sheet[at], colour, cover);
                    }
                }
            }
        }

        private static void Fill(Color colour)
        {
            Paint(p => -1f, colour);
        }

        private static void Disc(float x, float y, float radius, Color colour)
        {
            Paint(p => (p - new Vector2(x, y)).magnitude - radius, colour);
        }

        private static void Diamond(float radius, Color colour)
        {
            Paint(p => (Mathf.Abs(p.x) + Mathf.Abs(p.y) - radius) * 0.7071f, colour);
        }

        private static void Box(float x0, float y0, float x1, float y1, Color colour)
        {
            Paint(p => Mathf.Max(Mathf.Max(x0 - p.x, p.x - x1), Mathf.Max(y0 - p.y, p.y - y1)), colour);
        }

        private static void Line(float x0, float y0, float x1, float y1, float half, Color colour)
        {
            Vector2 a = new Vector2(x0, y0);
            Vector2 ab = new Vector2(x1, y1) - a;
            Paint(p => (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude - half, colour);
        }

        /// <summary>Part of a ring, from one angle to a larger one in degrees (0 = right, 90 = up).</summary>
        private static void Arc(float x, float y, float radius, float from, float to, float half, Color colour)
        {
            Vector2 centre = new Vector2(x, y);
            Vector2 start = centre + Way(from) * radius;
            Vector2 end = centre + Way(to) * radius;
            Paint(p =>
            {
                Vector2 d = p - centre;
                float angle = from + Mathf.Repeat(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - from, 360f);
                return (angle <= to ? Mathf.Abs(d.magnitude - radius) : Mathf.Min((p - start).magnitude, (p - end).magnitude)) - half;
            }, colour);
        }

        private static Vector2 Way(float degrees)
        {
            return new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        }

        private static void Arrow(float top, Color colour)
        {
            Paint(p => Mathf.Max(top - 0.62f - p.y, (Mathf.Abs(p.x) + (p.y - top) * 0.75f) * 0.8f), colour);
        }

        /// <summary>A triangle with equal sides around the middle of the sign, smaller than the sign itself by <paramref name="scale"/>.</summary>
        private static void Triangle(float scale, bool up, Color colour)
        {
            float flip = up ? 1f : -1f;
            float inside = SignShapes.TriangleInner * scale;
            float middle = SignShapes.TriangleMiddle;
            Paint(p =>
            {
                Vector2 q = new Vector2(Mathf.Abs(p.x), (p.y * flip) - middle);
                return Mathf.Max(-q.y - inside, q.x * 0.8660254f + q.y * 0.5f - inside);
            }, colour);
        }
    }

    /// <summary>The outlines of the signs, in the same coordinates as the pictures.</summary>
    public static class SignShapes
    {
        private const int RoundSides = 20;
        /// <summary>A triangle of side 2: from its centre to a side, and where its centre is (so it fits between -1 and 1).</summary>
        public const float TriangleInner = 0.57735f;
        public const float TriangleMiddle = -0.2887f;

        public static Vector2[] Outline(SignKind kind)
        {
            switch (kind)
            {
                case SignKind.Priority:
                    return new[] { new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(-1f, 0f) };
                case SignKind.GiveWay:
                    return new[] { new Vector2(-1f, 0.866f), new Vector2(1f, 0.866f), new Vector2(0f, -0.866f) };
                case SignKind.WarnLights:
                case SignKind.WarnChildren:
                case SignKind.WarnBump:
                    return new[] { new Vector2(0f, 0.866f), new Vector2(1f, -0.866f), new Vector2(-1f, -0.866f) };
                case SignKind.OneWay:
                case SignKind.Parking:
                case SignKind.Crossing:
                case SignKind.DeadEnd:
                    return new[] { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
                default:
                    Vector2[] round = new Vector2[RoundSides];
                    for (int i = 0; i < RoundSides; i++)
                    {
                        float angle = i * 2f * Mathf.PI / RoundSides;
                        round[i] = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    }
                    return round;
            }
        }

        /// <summary>Half the size of a sign in metres.</summary>
        public static float HalfSize(SignKind kind)
        {
            switch (kind)
            {
                case SignKind.GiveWay:
                case SignKind.WarnLights:
                case SignKind.WarnChildren:
                case SignKind.WarnBump: return 0.4f;
                case SignKind.Priority: return 0.38f;
                default: return 0.3f;
            }
        }
    }
}
