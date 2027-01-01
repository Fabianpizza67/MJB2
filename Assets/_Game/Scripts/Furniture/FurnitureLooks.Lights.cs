using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>Lamps and plants.</summary>
    public static partial class FurnitureLooks
    {
        /// <summary>A lampshade: it shines when the lamp is on.</summary>
        private static void Shade(PieceBrush s, float x, float y, float z, float low, float high, float tall, Look look, int sides = 14)
        {
            s.Round(x, y, z, low, high, tall, s.on ? look.Shade(1.05f) : look.Shade(0.82f), sides, false, s.on, true);
            if (s.on)
            {
                s.Ball(x, y + tall * 0.45f, z, Mathf.Min(0.035f, low * 0.5f), PieceBrush.Warm, 6, true);
            }
        }

        private static bool Lights(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            Look bulb = s.on ? PieceBrush.Warm : new Look(206, 204, 196);
            switch (s.d.id)
            {
                case "f_lamp_arc":
                    s.Round(-w + 0.2f, 0f, 0f, 0.19f, 0.18f, 0.05f, Stone, 18);
                    Vector3 last = new Vector3(-w + 0.2f, 0.05f, 0f);
                    for (int i = 1; i <= 10; i++)
                    {
                        float t = i / 10f;
                        Vector3 p = new Vector3(-w + 0.2f + (s.d.width - 0.42f) * (1f - Mathf.Cos(t * Mathf.PI * 0.5f)), 0.05f + (h - 0.05f) * Mathf.Sin(t * Mathf.PI * 0.62f) / Mathf.Sin(Mathf.PI * 0.5f), 0f);
                        s.Bar(last, p, 0.012f, s.metal);
                        last = p;
                    }
                    s.Round(last.x, last.y - 0.2f, 0f, 0.2f, 0.06f, 0.2f, s.main, 16, true, false, true);
                    s.Ball(last.x, last.y - 0.14f, 0f, 0.05f, bulb, 8, s.on);
                    return true;
                case "f_lamp_tripod":
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2.094f + 0.52f;
                        s.Bar(new Vector3(Mathf.Cos(a) * 0.25f, 0f, Mathf.Sin(a) * 0.25f), new Vector3(Mathf.Cos(a) * 0.02f, 1.15f, Mathf.Sin(a) * 0.02f), 0.015f, s.wood);
                    }
                    s.Round(0f, 1.1f, 0f, 0.03f, 0.03f, 0.08f, s.metal, 8);
                    Shade(s, 0f, 1.16f, 0f, 0.24f, 0.19f, h - 1.16f, s.main);
                    return true;
                case "f_lamp_paper":
                    s.Round(0f, 0f, 0f, 0.12f, 0.12f, 0.02f, s.wood, 12);
                    for (int i = 0; i < 6; i++)
                    {
                        float y = 0.05f + i * (h - 0.08f) / 6f;
                        float wide = 0.13f + 0.07f * Mathf.Sin((i + 0.5f) / 6f * Mathf.PI);
                        Look paper = s.on ? s.main : s.main.Shade(0.86f);
                        s.Round(0f, y, 0f, wide - 0.02f, wide, (h - 0.08f) / 12f, paper, 14, false, s.on);
                        s.Round(0f, y + (h - 0.08f) / 12f, 0f, wide, wide - 0.02f, (h - 0.08f) / 12f, paper, 14, i == 5, s.on);
                    }
                    return true;
                case "f_lamp_table":
                    s.Round(0f, 0f, 0f, 0.075f, 0.065f, 0.02f, s.metal, 12);
                    s.Ball(0f, 0.09f, 0f, 0.07f, new Look(s.main.Shade(0.6f).colour, RoomSkin.None), 12);
                    s.Round(0f, 0.15f, 0f, 0.01f, 0.01f, 0.09f, RoomKit.Brass, 6, false);
                    Shade(s, 0f, 0.22f, 0f, w, 0.085f, h - 0.22f, s.main);
                    return true;
                case "f_lamp_desk":
                    s.Round(-0.07f, 0f, 0f, 0.07f, 0.065f, 0.025f, s.main, 14);
                    s.Bar(new Vector3(-0.07f, 0.02f, 0f), new Vector3(-0.13f, 0.27f, 0f), 0.008f, RoomKit.Chrome);
                    s.Bar(new Vector3(-0.13f, 0.27f, 0f), new Vector3(0.06f, h - 0.04f, 0f), 0.008f, RoomKit.Chrome);
                    s.Round(0.08f, h - 0.13f, 0f, 0.075f, 0.03f, 0.1f, s.main, 12, true, false, true);
                    s.Ball(0.08f, h - 0.1f, 0f, 0.03f, bulb, 7, s.on);
                    return true;
                case "f_lamp_lava":
                    s.Round(0f, 0f, 0f, 0.065f, 0.045f, 0.1f, s.metal, 12, false);
                    s.Round(0f, 0.1f, 0f, 0.055f, 0.032f, 0.23f, s.on ? s.main : s.main.Shade(0.55f), 12, false, s.on);
                    s.Ball(0f, 0.17f, 0.03f, 0.03f, s.on ? new Look(255, 214, 110) : s.main.Shade(0.8f), 8, s.on);
                    s.Ball(0.008f, 0.26f, 0.02f, 0.022f, s.on ? new Look(255, 196, 90) : s.main.Shade(0.8f), 8, s.on);
                    s.Round(0f, 0.33f, 0f, 0.034f, 0.02f, h - 0.33f, s.metal, 12);
                    return true;
                case "f_candles":
                    s.Soft(-w, w, 0f, 0.015f, -z, z, 0.008f, s.metal);
                    for (int i = 0; i < 3; i++)
                    {
                        float x = (i - 1) * 0.095f;
                        float high = 0.09f + i % 2 * 0.05f;
                        s.Round(x, 0.015f, 0f, 0.028f, 0.027f, high, s.main, 10);
                        if (s.on)
                        {
                            s.Round(x, 0.02f + high, 0f, 0.009f, 0.002f, 0.045f, new Look(255, 196, 84), 6, false, true);
                        }
                    }
                    return true;
                case "f_pendant":
                    k.Pendant(0f, h, 0f, h - 0.18f, s.main);
                    if (!s.on)
                    {
                        s.Round(0f, 0.005f, 0f, 0.19f, 0.06f, 0.14f, s.dark, 12);
                    }
                    return true;
                case "f_pendant_row":
                    s.Box(-w, w, h - 0.04f, h, -0.04f, 0.04f, s.metal);
                    for (int i = -1; i <= 1; i++)
                    {
                        float x = i * (w - 0.16f);
                        float y = 0.1f * (i == 0 ? 0f : 1f);
                        s.Bar(new Vector3(x, y + 0.2f, 0f), new Vector3(x, h - 0.04f, 0f), 0.004f, RoomKit.Black);
                        s.Round(x, y, 0f, 0.13f, 0.035f, 0.2f, s.main, 14, true, false, true);
                        s.Ball(x, y + 0.05f, 0f, 0.045f, bulb, 8, s.on);
                    }
                    return true;
                case "f_chandelier":
                    s.Round(0f, h - 0.05f, 0f, 0.05f, 0.08f, 0.05f, s.main, 12);
                    s.Round(0f, 0.24f, 0f, 0.012f, 0.012f, h - 0.28f, s.main, 6, false);
                    s.Ball(0f, 0.2f, 0f, 0.06f, s.main, 10);
                    s.Round(0f, 0.05f, 0f, 0.006f, 0.035f, 0.1f, PieceBrush.Glass, 8);
                    for (int ring = 0; ring < 2; ring++)
                    {
                        int arms = ring == 0 ? 8 : 4;
                        float far = ring == 0 ? w - 0.06f : 0.22f;
                        float y = ring == 0 ? 0.2f : 0.4f;
                        for (int i = 0; i < arms; i++)
                        {
                            float a = i * Mathf.PI * 2f / arms;
                            Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            Vector3 end = way * far + Vector3.up * y;
                            s.Bar(Vector3.up * (y + 0.02f), way * far * 0.6f + Vector3.up * (y - 0.07f), 0.008f, s.main);
                            s.Bar(way * far * 0.6f + Vector3.up * (y - 0.07f), end, 0.008f, s.main);
                            s.Round(end.x, end.y, end.z, 0.01f, 0.035f, 0.02f, s.main, 8);
                            s.Round(end.x, end.y + 0.02f, end.z, 0.012f, 0.012f, 0.06f, RoomKit.White, 6, false);
                            s.Round(end.x, end.y + 0.08f, end.z, 0.02f, 0.004f, 0.055f, bulb, 6, false, s.on);
                            s.Round(end.x, end.y - 0.07f, end.z, 0.003f, 0.016f, 0.05f, PieceBrush.Glass, 5);
                        }
                    }
                    return true;
                case "f_ceiling_lamp":
                    s.Round(0f, h - 0.03f, 0f, w, w, 0.03f, s.metal, 20, false);
                    s.Round(0f, 0f, 0f, w * 0.72f, w * 0.95f, h - 0.03f, s.on ? s.main : s.main.Shade(0.84f), 20, false, s.on);
                    Under(s, 0f, 0.001f, 0f, w * 0.72f, s.on ? s.main : s.main.Shade(0.84f));
                    return true;
                case "f_spots":
                    s.Box(-w, w, h - 0.03f, h, -0.03f, 0.03f, s.main);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -w + 0.15f + i * 0.3f;
                        float tip = i % 2 == 0 ? 0.03f : -0.03f;
                        s.Bar(new Vector3(x, h - 0.03f, 0f), new Vector3(x, h - 0.09f, 0f), 0.008f, s.main);
                        s.Round(x + tip, 0.02f, tip, 0.05f, 0.04f, 0.14f, s.main, 10, true, false, true);
                        s.Round(x + tip, 0.03f, tip, 0.03f, 0.03f, 0.02f, bulb, 8, true, s.on);
                        Under(s, x + tip, 0.022f, tip, 0.045f, bulb);
                    }
                    return true;
                case "f_ceiling_fan":
                    s.Round(0f, h - 0.05f, 0f, 0.05f, 0.08f, 0.05f, s.metal, 12);
                    s.Round(0f, 0.18f, 0f, 0.015f, 0.015f, h - 0.2f, s.metal, 6, false);
                    s.Round(0f, 0.12f, 0f, 0.1f, 0.1f, 0.1f, s.metal, 14);
                    for (int i = 0; i < 5; i++)
                    {
                        k.Begin(0f, 0.17f, 0f, i * 72f);
                        s.Box(-0.065f, 0.065f, 0f, 0.012f, 0.14f, w - 0.02f, s.main);
                        s.Box(-0.02f, 0.02f, -0.008f, 0f, 0.08f, 0.2f, s.metal);
                        k.End();
                    }
                    s.Round(0f, 0.01f, 0f, 0.06f, 0.1f, 0.11f, bulb, 14, false, s.on);
                    Under(s, 0f, 0.011f, 0f, 0.06f, bulb);
                    return true;
                case "f_wall_lamp":
                    s.Box(-0.05f, 0.05f, 0.05f, 0.25f, -z, -z + 0.02f, s.metal, Faces.Back);
                    s.Bar(new Vector3(0f, 0.13f, -z + 0.02f), new Vector3(0f, 0.13f, 0.02f), 0.008f, s.metal);
                    s.Round(0f, 0.11f, 0.03f, 0.02f, 0.02f, 0.04f, s.metal, 8);
                    Shade(s, 0f, 0.14f, 0.03f, w, 0.055f, h - 0.14f, s.main);
                    return true;
                case "f_string_lights":
                    for (int half = 0; half < 2; half++)
                    {
                        Vector3 a = new Vector3(half == 0 ? -w : 0f, h - 0.01f, -z + 0.02f);
                        Vector3 before = a;
                        for (int i = 1; i <= 6; i++)
                        {
                            float t = i / 6f;
                            Vector3 p = a + new Vector3(w * t, -0.9f * t * (1f - t), 0f);
                            s.Bar(before, p, 0.003f, RoomKit.Black);
                            if (i < 6)
                            {
                                s.Round(p.x, p.y - 0.06f, p.z, 0.008f, 0.024f, 0.035f, s.on ? s.main : s.main.Shade(0.6f), 6, false, s.on);
                                s.Round(p.x, p.y - 0.025f, p.z, 0.024f, 0.01f, 0.022f, s.on ? s.main : s.main.Shade(0.6f), 6, false, s.on);
                            }
                            before = p;
                        }
                    }
                    return true;
                case "f_neon_heart":
                    Tube(s, new[] { 0f, 0.06f, -0.27f, 0.32f, -0.3f, 0.46f, -0.24f, 0.57f, -0.13f, 0.6f, -0.04f, 0.55f, 0f, 0.47f, 0.04f, 0.55f, 0.13f, 0.6f, 0.24f, 0.57f, 0.3f, 0.46f, 0.27f, 0.32f, 0f, 0.06f });
                    return true;
                case "f_neon_bar":
                    Tube(s, new[] { -0.45f, 0.08f, -0.45f, 0.37f, -0.3f, 0.37f, -0.24f, 0.3f, -0.3f, 0.23f, -0.45f, 0.23f });
                    Tube(s, new[] { -0.3f, 0.23f, -0.21f, 0.15f, -0.29f, 0.08f, -0.45f, 0.08f });
                    Tube(s, new[] { -0.13f, 0.08f, 0f, 0.37f, 0.13f, 0.08f });
                    Tube(s, new[] { -0.07f, 0.19f, 0.07f, 0.19f });
                    Tube(s, new[] { 0.23f, 0.08f, 0.23f, 0.37f, 0.38f, 0.37f, 0.44f, 0.3f, 0.38f, 0.23f, 0.23f, 0.23f });
                    Tube(s, new[] { 0.34f, 0.23f, 0.45f, 0.08f });
                    return true;
                case "f_disco_ball":
                    s.Round(0f, h - 0.03f, 0f, 0.06f, 0.06f, 0.03f, RoomKit.Black, 12);
                    s.Round(0f, 0.4f, 0f, 0.005f, 0.005f, h - 0.42f, RoomKit.Chrome, 5, false);
                    DiscoBall(s, 0.21f, 0.2f);
                    return true;
            }
            return false;
        }

        /// <summary>A round disc that is seen from below.</summary>
        private static void Under(PieceBrush s, float x, float y, float z, float r, Look look)
        {
            CityMesh m = s.k.mesh;
            SurfaceKind before = m.Kind;
            s.k.Use(look);
            if (s.on)
            {
                m.Kind = SurfaceKind.Lit;
            }
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5f;
                float b = a + Mathf.PI / 5f;
                m.Triangle(new Vector3(x, y, z), new Vector3(x + Mathf.Cos(a) * r, y, z + Mathf.Sin(a) * r), new Vector3(x + Mathf.Cos(b) * r, y, z + Mathf.Sin(b) * r), Vector3.down, look.colour);
            }
            m.Kind = before;
        }

        /// <summary>A line of neon on the wall: x and y, one after the other.</summary>
        private static void Tube(PieceBrush s, float[] line)
        {
            CityMesh m = s.k.mesh;
            for (int i = 0; i + 3 < line.Length; i += 2)
            {
                // Who looks at it has +x on the left.
                Vector3 a = new Vector3(-line[i], line[i + 1], -s.z + 0.035f);
                Vector3 b = new Vector3(-line[i + 2], line[i + 3], -s.z + 0.035f);
                Vector3 along = (b - a).normalized;
                Vector3 side = new Vector3(-along.y, along.x, 0f) * 0.013f;
                SurfaceKind before = m.Kind;
                s.k.Use(s.on ? s.main : s.main.Shade(0.4f));
                if (s.on)
                {
                    m.Kind = SurfaceKind.Lit;
                }
                Color32 c = (s.on ? s.main : s.main.Shade(0.4f)).colour;
                Vector3 front = Vector3.forward * 0.013f;
                m.Face(a - side - along * 0.008f, b - side + along * 0.008f, b + front + along * 0.008f, a + front - along * 0.008f, front - side, c);
                m.Face(a + side - along * 0.008f, b + side + along * 0.008f, b + front + along * 0.008f, a + front - along * 0.008f, front + side, c);
                m.Kind = before;
            }
        }

        private static void DiscoBall(PieceBrush s, float y, float r)
        {
            CityMesh m = s.k.mesh;
            const int rings = 9;
            const int sides = 16;
            for (int i = 0; i < rings; i++)
            {
                float a = Mathf.PI * (i / (float)rings - 0.5f);
                float b = Mathf.PI * ((i + 1f) / rings - 0.5f);
                for (int j = 0; j < sides; j++)
                {
                    float c = j * Mathf.PI * 2f / sides;
                    float e = (j + 1) * Mathf.PI * 2f / sides;
                    Vector3 P(float up, float around) => new Vector3(Mathf.Cos(up) * Mathf.Cos(around) * r, y + Mathf.Sin(up) * r, Mathf.Cos(up) * Mathf.Sin(around) * r);
                    int kind = (i * 7 + j * 5) % 9;
                    Color32 colour = kind == 0 ? new Color32(255, 250, 236, 0) : kind == 1 ? new Color32(150, 190, 236, 0) : kind == 2 ? new Color32(240, 150, 200, 0) : s.main.Shade(0.55f + 0.09f * (kind % 5)).colour;
                    SurfaceKind before = m.Kind;
                    s.k.Use(new Look(colour, RoomSkin.Metal));
                    if (s.on && kind < 3)
                    {
                        m.Kind = SurfaceKind.Lit;
                    }
                    Vector3 mid = (P(a, c) + P(b, e)) * 0.5f - Vector3.up * y;
                    m.Face(P(a, c), P(a, e), P(b, e), P(b, c), mid, colour);
                    m.Kind = before;
                }
            }
        }

        // ---------------------------------------------------------------- plants

        private static bool Plants(PieceBrush s)
        {
            RoomKit k = s.k;
            float h = s.h;
            Look leaf = PieceBrush.Leaf;
            Look bark = new Look(112, 84, 58);
            switch (s.d.id)
            {
                case "f_ficus":
                {
                    float top = s.Pot(0.2f, 0.36f, s.main);
                    s.Bar(new Vector3(0f, top, 0f), new Vector3(0.03f, 1.1f, 0.01f), 0.022f, bark);
                    s.Bar(new Vector3(0.02f, 0.8f, 0f), new Vector3(-0.16f, 1.3f, 0.05f), 0.014f, bark);
                    s.Tuft(new Vector3(0.05f, 1.48f, 0.02f), 0.4f, 34, 0.07f, leaf.Shade(0.9f), 1);
                    s.Tuft(new Vector3(-0.16f, 1.28f, 0.06f), 0.24f, 18, 0.06f, leaf, 5);
                    return true;
                }
                case "f_palm":
                {
                    float top = s.Pot(0.21f, 0.34f, s.main);
                    for (int i = 0; i < 5; i++)
                    {
                        s.Round(0.012f * i, top + i * 0.14f, 0f, 0.05f - i * 0.004f, 0.04f - i * 0.004f, 0.15f, bark.Shade(0.9f + i % 2 * 0.15f), 8, false);
                    }
                    for (int i = 0; i < 12; i++)
                    {
                        float around = i * 2.4f;
                        Vector3 way = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
                        Vector3 root = new Vector3(0.05f, top + 0.68f, 0f);
                        float up = 0.62f - 0.035f * i;
                        Vector3 mid = root + way * 0.26f + Vector3.up * up;
                        s.Bar(root, mid, 0.007f, leaf);
                        // Small leaves on both sides of the stem.
                        for (int n = 0; n < 4; n++)
                        {
                            Vector3 at = Vector3.Lerp(root + Vector3.up * up * 0.5f + way * 0.13f, mid, n / 3f);
                            s.Blade(at, around + 0.75f, 0.24f, 0.022f, 0.02f, 0.12f, leaf.Shade(0.85f + n * 0.07f));
                            s.Blade(at, around - 0.75f, 0.24f, 0.022f, 0.02f, 0.12f, leaf.Shade(0.92f + n * 0.05f));
                        }
                        s.Blade(mid, around, 0.24f, 0.03f, -0.01f, 0.14f, leaf);
                    }
                    return true;
                }
                case "f_cactus":
                {
                    float top = s.Pot(0.17f, 0.24f, s.main);
                    Look green = new Look(86, 134, 84);
                    Cactus(s, new Vector3(0f, top, 0f), 0.085f, h - top, green);
                    s.Bar(new Vector3(0.05f, 0.56f, 0f), new Vector3(0.16f, 0.58f, 0f), 0.035f, green.Shade(0.9f));
                    Cactus(s, new Vector3(0.16f, 0.55f, 0f), 0.05f, 0.32f, green);
                    s.Bar(new Vector3(-0.05f, 0.7f, 0f), new Vector3(-0.15f, 0.72f, 0.02f), 0.033f, green.Shade(0.9f));
                    Cactus(s, new Vector3(-0.15f, 0.69f, 0.02f), 0.045f, 0.25f, green);
                    s.Round(0.01f, h - 0.01f, 0.02f, 0.01f, 0.05f, 0.04f, new Look(232, 110, 140), 7);
                    return true;
                }
                case "f_monstera":
                {
                    float top = s.Pot(0.19f, 0.32f, s.main);
                    for (int i = 0; i < 14; i++)
                    {
                        float around = i * 2.4f;
                        Vector3 way = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
                        float up = h - top - 0.12f - i * 0.04f;
                        Vector3 end = new Vector3(0f, top, 0f) + way * (0.1f + 0.012f * i) + Vector3.up * up;
                        s.Bar(new Vector3(0f, top, 0f), end, 0.006f, leaf.Shade(0.9f));
                        s.Blade(end - way * 0.05f, around, 0.3f, 0.12f, 0.05f, 0.16f, leaf.Shade(0.78f + 0.08f * (i % 5)));
                    }
                    return true;
                }
                case "f_bamboo":
                {
                    s.Box(-s.w, s.w, 0f, 0.3f, -s.z, s.z, s.main);
                    s.Box(-s.w + 0.02f, s.w - 0.02f, 0.3f, 0.303f, -s.z + 0.02f, s.z - 0.02f, PieceBrush.Soil, Faces.Bottom);
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -s.w + 0.08f + i * 0.068f;
                        float at = (i * 37 % 10 - 5) * 0.018f;
                        float high = h - 0.3f - (i * 23 % 7) * 0.07f;
                        for (int n = 0; n < 4; n++)
                        {
                            s.Round(x, 0.3f + n * high / 4f, at, 0.014f, 0.012f, high / 4f - 0.006f, new Look(146, 170, 84).Shade(0.9f + i % 3 * 0.08f), 6, n == 3);
                        }
                        for (int n = 0; n < 6; n++)
                        {
                            s.Blade(new Vector3(x, 0.3f + high * (0.45f + n * 0.1f), at), i * 1.7f + n * 2.4f, 0.2f, 0.02f, 0.05f, 0.1f, leaf.Shade(0.95f + n % 3 * 0.08f));
                        }
                    }
                    return true;
                }
                case "f_olive_tree":
                {
                    float top = s.Pot(0.23f, 0.38f, s.main);
                    Look grey = new Look(128, 148, 112);
                    s.Bar(new Vector3(0f, top, 0f), new Vector3(-0.03f, 0.85f, 0.02f), 0.032f, bark);
                    s.Bar(new Vector3(-0.03f, 0.84f, 0.02f), new Vector3(0.14f, 1.3f, 0f), 0.02f, bark);
                    s.Bar(new Vector3(-0.03f, 0.84f, 0.02f), new Vector3(-0.18f, 1.25f, -0.05f), 0.018f, bark);
                    s.Tuft(new Vector3(0.14f, 1.45f, 0f), 0.34f, 34, 0.03f, grey, 2);
                    s.Tuft(new Vector3(-0.18f, 1.38f, -0.05f), 0.28f, 26, 0.03f, grey.Shade(1.08f), 9);
                    return true;
                }
                case "f_fern":
                {
                    float top = s.Pot(0.09f, 0.14f, s.main, 10);
                    for (int i = 0; i < 16; i++)
                    {
                        s.Blade(new Vector3(0f, top, 0f), i * 2.4f, 0.13f + 0.03f * (i % 3), 0.022f, 0.2f - 0.009f * i, 0.13f, leaf.Shade(0.95f + 0.07f * (i % 4)));
                    }
                    return true;
                }
                case "f_orchid":
                {
                    float top = s.Pot(0.055f, 0.1f, s.main, 10);
                    for (int i = 0; i < 4; i++)
                    {
                        s.Blade(new Vector3(0f, top, 0f), i * 1.6f, 0.12f, 0.028f, 0.05f, 0.06f, leaf);
                    }
                    Vector3 last = new Vector3(0f, top, 0f);
                    for (int i = 1; i <= 6; i++)
                    {
                        float t = i / 6f;
                        Vector3 p = new Vector3(0.1f * t * t, top + (h - top - 0.05f) * Mathf.Sin(t * 1.5f), 0.01f);
                        s.Bar(last, p, 0.004f, leaf);
                        if (i > 2)
                        {
                            Look petal = new Look(226, 150, 204);
                            for (int n = 0; n < 5; n++)
                            {
                                s.Blade(p + Vector3.forward * 0.01f, n * 1.257f + i, 0.035f, 0.014f, 0.006f, 0.004f, petal.Shade(1f + n % 2 * 0.08f));
                            }
                            s.Ball(p.x, p.y + 0.006f, p.z + 0.012f, 0.008f, new Look(250, 220, 90), 5);
                        }
                        last = p;
                    }
                    return true;
                }
                case "f_bonsai":
                    s.Soft(-0.15f, 0.15f, 0f, 0.07f, -0.1f, 0.1f, 0.015f, s.main);
                    s.Box(-0.13f, 0.13f, 0.07f, 0.073f, -0.08f, 0.08f, new Look(96, 118, 62), Faces.Bottom);
                    s.Bar(new Vector3(0.03f, 0.07f, 0f), new Vector3(-0.03f, 0.17f, 0f), 0.016f, bark);
                    s.Bar(new Vector3(-0.03f, 0.16f, 0f), new Vector3(0.05f, 0.25f, 0.01f), 0.012f, bark);
                    s.Bar(new Vector3(-0.03f, 0.16f, 0f), new Vector3(-0.1f, 0.2f, 0.01f), 0.008f, bark);
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 at = i == 0 ? new Vector3(0.05f, 0.28f, 0.01f) : i == 1 ? new Vector3(-0.1f, 0.22f, 0.01f) : new Vector3(0.1f, 0.2f, 0.02f);
                        s.Round(at.x, at.y - 0.015f, at.z, 0.05f, 0.075f, 0.02f, leaf.Shade(0.8f), 9, false);
                        s.Round(at.x, at.y + 0.005f, at.z, 0.075f, 0.03f, 0.045f, leaf.Shade(0.95f + i * 0.08f), 9);
                    }
                    return true;
                case "f_hanging_plant":
                    k.HangingPlant(0f, h, 0f, h - 0.46f, 3);
                    return true;
                case "f_plant_wall":
                    s.Box(-s.w, s.w, 0f, h, -s.z, -s.z + 0.05f, s.main);
                    for (int i = 0; i < 54; i++)
                    {
                        float x = -s.w + 0.07f + i % 9 * 0.132f + (i * 31 % 11 - 5) * 0.011f;
                        float y = 0.09f + i / 9 * 0.14f + (i * 17 % 7 - 3) * 0.02f;
                        Look c = (i * 7 % 5) switch { 0 => new Look(104, 158, 70), 1 => new Look(58, 112, 64), 2 => new Look(138, 168, 92), 3 => new Look(150, 84, 92), _ => leaf };
                        for (int n = 0; n < 3; n++)
                        {
                            float a = Mathf.PI * (0.12f + 0.38f * n + (i * 13 % 5) * 0.03f);
                            s.Blade(new Vector3(x, y, -s.z + 0.05f), a, 0.11f + (i + n) % 3 * 0.03f, 0.038f, 0.05f - 0.03f * n, 0.04f + (i * 3 + n) % 4 * 0.035f, c.Shade(0.84f + 0.09f * n));
                        }
                    }
                    return true;
            }
            return false;
        }

        private static void Cactus(PieceBrush s, Vector3 at, float r, float high, Look green)
        {
            s.Round(at.x, at.y, at.z, r * 0.85f, r, high * 0.3f, green, 9, false);
            s.Round(at.x, at.y + high * 0.3f, at.z, r, r * 0.95f, high * 0.5f, green, 9, false);
            s.Round(at.x, at.y + high * 0.8f, at.z, r * 0.95f, r * 0.35f, high * 0.2f, green.Shade(1.06f), 9);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f;
                s.Bar(new Vector3(at.x + Mathf.Cos(a) * r, at.y + 0.02f, at.z + Mathf.Sin(a) * r), new Vector3(at.x + Mathf.Cos(a) * r, at.y + high * 0.82f, at.z + Mathf.Sin(a) * r), 0.006f, green.Shade(1.3f));
            }
        }
    }
}
