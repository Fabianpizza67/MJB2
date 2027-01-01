using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>Living room and bedroom.</summary>
    public static partial class FurnitureLooks
    {
        private static bool Living(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_sofa3":
                case "f_sofa_small":
                    k.Sofa(0f, 0f, -z, 0f, s.d.width, s.main, s.second);
                    return true;
                case "f_sofa_leather": Chesterfield(s); return true;
                case "f_sofa_corner":
                    Seat(s, -w, w, -z, -z + 0.95f, 3, true, true, false);
                    Seat(s, w - 0.95f, w, -z + 0.9f, z, 1, false, false, true);
                    s.Soft(-w + 0.25f, -w + 0.62f, 0.45f, 0.78f, -z + 0.34f, -z + 0.46f, 0.06f, s.second);
                    return true;
                case "f_daybed":
                    s.Legs(0.07f, 0.2f, s.wood);
                    s.Box(-w, w, 0.2f, 0.28f, -z, z, s.wood);
                    s.Soft(-w + 0.03f, w - 0.03f, 0.28f, 0.45f, -z + 0.03f, z - 0.02f, 0.05f, s.main);
                    for (int i = 0; i < 3; i++)
                    {
                        s.Soft(-w + 0.08f + i * 0.64f, -w + 0.64f + i * 0.64f, 0.44f, h, -z + 0.02f, -z + 0.2f, 0.07f, i == 1 ? s.second : s.dark);
                    }
                    return true;
                case "f_lounge": Lounge(s); return true;
                case "f_egg": Egg(s); return true;
                case "f_recliner":
                    s.Box(-w + 0.06f, w - 0.06f, 0.03f, 0.24f, -z + 0.15f, 0.25f, RoomKit.Black);
                    s.Soft(-w + 0.14f, w - 0.14f, 0.24f, 0.46f, -z + 0.28f, 0.28f, 0.07f, s.main);
                    s.Soft(-w + 0.14f, w - 0.14f, 0.4f, h, -z, -z + 0.3f, 0.1f, s.main.Shade(1.05f));
                    s.Soft(-w + 0.2f, w - 0.2f, h - 0.3f, h - 0.04f, -z + 0.26f, -z + 0.36f, 0.05f, s.main.Shade(1.1f));
                    s.Soft(-w + 0.14f, w - 0.14f, 0.3f, 0.42f, 0.3f, z, 0.05f, s.main.Shade(0.96f));
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Soft(i * (w - 0.08f) - 0.08f, i * (w - 0.08f) + 0.08f, 0.14f, 0.64f, -z + 0.2f, 0.26f, 0.06f, s.dark);
                        s.Bar(new Vector3(i * 0.2f, 0.18f, 0.2f), new Vector3(i * 0.2f, 0.32f, z - 0.15f), 0.012f, RoomKit.Chrome);
                    }
                    return true;
                case "f_rocking": Rocking(s); return true;
                case "f_pouf":
                    k.Shadow(-0.16f, 0.16f, -0.16f, 0.16f, 0.16f);
                    s.Round(0f, 0.01f, 0f, w * 0.8f, w, 0.1f, s.main, 14, false);
                    s.Round(0f, 0.11f, 0f, w, w, h - 0.22f, s.main, 14, false);
                    s.Round(0f, h - 0.11f, 0f, w, w * 0.72f, 0.11f, s.main.Shade(1.06f), 14);
                    s.Round(0f, h - 0.005f, 0f, 0.035f, 0.02f, 0.02f, s.second, 8);
                    return true;
                case "f_footstool":
                    s.Legs(0.06f, 0.2f, s.wood);
                    s.Soft(-w, w, 0.2f, h, -z, z, 0.07f, s.main);
                    return true;
                case "f_beanbag":
                    k.Shadow(-0.3f, 0.3f, -0.3f, 0.3f, 0.18f);
                    // A seat that gives way, and a fat back that leans.
                    s.Round(0f, 0.01f, 0.03f, w * 0.8f, w, 0.12f, s.main, 14, false);
                    s.Round(0f, 0.13f, 0.03f, w, w * 0.9f, 0.14f, s.main.Shade(1.03f), 14, false);
                    s.Round(0f, 0.27f, 0.03f, w * 0.9f, w * 0.5f, 0.07f, s.main.Shade(1.06f), 14);
                    for (int i = 0; i < 4; i++)
                    {
                        float wide = w * (i == 0 ? 0.92f : i == 1 ? 0.86f : i == 2 ? 0.72f : 0.5f);
                        float y = 0.16f + i * (h - 0.16f) / 4f;
                        s.Soft(-wide, wide, y, y + (h - 0.16f) / 4f + 0.05f, -w + 0.02f + i * 0.015f, -w + 0.34f - i * 0.045f, 0.08f, s.main.Shade(0.98f + i * 0.03f));
                    }
                    return true;
                case "f_round_coffee":
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2.094f;
                        s.Bar(new Vector3(Mathf.Cos(a) * 0.36f, 0f, Mathf.Sin(a) * 0.36f), new Vector3(Mathf.Cos(a) * 0.2f, h - 0.04f, Mathf.Sin(a) * 0.2f), 0.02f, s.dark);
                    }
                    s.Round(0f, h - 0.045f, 0f, w - 0.03f, w, 0.02f, s.dark, 20, false);
                    s.Round(0f, h - 0.025f, 0f, w, w - 0.006f, 0.025f, s.main, 20);
                    return true;
                case "f_glass_coffee":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.08f) - 0.015f, i * (w - 0.08f) + 0.015f, 0f, h - 0.02f, -z + 0.05f, -z + 0.08f, s.metal);
                        s.Box(i * (w - 0.08f) - 0.015f, i * (w - 0.08f) + 0.015f, 0f, h - 0.02f, z - 0.08f, z - 0.05f, s.metal);
                        s.Box(i * (w - 0.08f) - 0.015f, i * (w - 0.08f) + 0.015f, h - 0.05f, h - 0.02f, -z + 0.08f, z - 0.08f, s.metal);
                    }
                    s.Soft(-w, w, h - 0.02f, h, -z, z, 0.008f, new Look(s.main.colour, RoomSkin.Metal));
                    s.Box(-w + 0.1f, w - 0.1f, 0.14f, 0.155f, -z + 0.08f, z - 0.08f, s.wood);
                    return true;
                case "f_side_table":
                    s.Legs(0.05f, h - 0.03f, s.dark, 0.018f);
                    s.Soft(-w, w, h - 0.03f, h, -z, z, 0.012f, s.main);
                    s.Box(-w + 0.05f, w - 0.05f, 0.16f, 0.18f, -z + 0.05f, z - 0.05f, s.main);
                    return true;
                case "f_tv_unit":
                    Cupboard(s, 0.1f, h, 3, 1, true);
                    return true;
                case "f_sideboard":
                    Cupboard(s, 0.18f, h, 4, 1, true);
                    return true;
                case "f_low_bookcase":
                    Shelves(s, 2, 3, 41);
                    return true;
                case "f_display":
                    Cupboard(s, 0.06f, 0.62f, 2, 1, true);
                    Shelves(s, 3, 1, 0, 0.62f);
                    for (int i = 0; i < 6; i++)
                    {
                        float y = 0.64f + i / 2 * (h - 0.66f) / 3f;
                        if (i % 3 == 0) k.Vase(i % 2 == 0 ? -0.2f : 0.2f, y, 0f, new Look(92, 134, 166), new Look(226, 120, 90));
                        else k.Plate(i % 2 == 0 ? -0.2f : 0.2f, y, 0.02f, PieceBrush.Ceramic);
                    }
                    for (int i = -1; i <= 1; i++)
                    {
                        s.Box(i * (w - 0.015f) - 0.015f, i * (w - 0.015f) + 0.015f, 0.62f, h, z - 0.03f, z - 0.005f, s.main);
                    }
                    return true;
                case "f_ladder_shelf":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Bar(new Vector3(i * (w - 0.02f), 0f, z - 0.03f), new Vector3(i * (w - 0.02f), h, -z + 0.05f), 0.016f, s.dark);
                        s.Bar(new Vector3(i * (w - 0.02f), 0f, -z + 0.02f), new Vector3(i * (w - 0.02f), h, -z + 0.02f), 0.014f, s.dark);
                    }
                    for (int i = 0; i < s.d.levels.Length; i++)
                    {
                        s.Box(-w + 0.02f, w - 0.02f, s.d.levels[i] - 0.025f, s.d.levels[i], -z, z - 0.03f - s.d.levels[i] / h * (z * 2f - 0.14f), s.main);
                    }
                    return true;
                case "f_fireplace": Fireplace(s); return true;
                case "f_stove_wood":
                    s.Legs(0.06f, 0.14f, s.dark, 0.03f);
                    s.Soft(-w, w, 0.14f, 0.82f, -z, z - 0.03f, 0.04f, s.main);
                    s.Box(-w - 0.02f, w + 0.02f, 0.82f, 0.86f, -z, z, s.dark);
                    s.Box(-w + 0.08f, w - 0.08f, 0.32f, 0.7f, z - 0.03f, z - 0.01f, s.on ? new Look(70, 30, 18) : new Look(20, 20, 22), Faces.Back);
                    Flames(s, 0f, 0.34f, z - 0.01f, w - 0.14f, 0.3f);
                    s.Box(w - 0.07f, w - 0.045f, 0.42f, 0.6f, z - 0.03f, z + 0.005f, RoomKit.Brass, Faces.Back);
                    s.Round(0f, 0.86f, -0.05f, 0.07f, 0.07f, h - 0.86f, s.dark, 10, false);
                    return true;
                case "f_rug":
                case "f_rug_big":
                    k.Rug(0f, 0f, 0f, s.d.width, s.d.depth, s.main, s.main.Shade(s.star > 1 ? 1.5f : 1.3f));
                    return true;
                case "f_bath_mat":
                    s.Soft(-w, w, 0.006f, 0.03f, -z, z, 0.012f, s.main);
                    for (int i = 0; i < 4; i++)
                    {
                        s.Box(-w + 0.05f, w - 0.05f, 0.028f, 0.034f, -z + 0.06f + i * 0.13f, -z + 0.11f + i * 0.13f, s.second, Faces.Bottom);
                    }
                    return true;
                case "f_rug_round":
                    s.Round(0f, 0.012f, 0f, w, w, 0.012f, s.dark, 28);
                    s.Round(0f, 0.024f, 0f, w * 0.86f, w * 0.86f, 0.003f, s.main, 28);
                    s.Round(0f, 0.027f, 0f, w * 0.5f, w * 0.5f, 0.003f, s.dark, 24);
                    s.Round(0f, 0.03f, 0f, w * 0.44f, w * 0.44f, 0.003f, s.main, 24);
                    return true;
            }
            return false;
        }

        /// <summary>A part of a sofa without cushions of its own: seats in a row with a back, and arms where asked.</summary>
        private static void Seat(PieceBrush s, float x0, float x1, float z0, float z1, int seats, bool back, bool left, bool right)
        {
            s.k.Shadow(x0 + 0.05f, x1 - 0.05f, z0 + 0.05f, z1 - 0.05f, 0.18f);
            s.Box(x0 + 0.03f, x1 - 0.03f, 0.08f, 0.26f, z0 + 0.03f, z1 - 0.04f, s.dark, Faces.Top);
            float from = x0 + (left ? 0.2f : 0.02f);
            float to = x1 - (right ? 0.22f : 0.02f);
            float step = (to - from) / seats;
            if (back)
            {
                s.Soft(x0 + 0.02f, x1 - 0.02f, 0.2f, 0.8f, z0 + 0.01f, z0 + 0.22f, 0.07f, s.main);
            }
            for (int i = 0; i < seats; i++)
            {
                s.Soft(from + step * i + 0.008f, from + step * (i + 1) - 0.008f, 0.26f, 0.44f, z0 + (back ? 0.2f : 0.02f), z1, 0.05f, s.main.Shade(1.04f));
                if (back)
                {
                    s.Soft(from + step * i + 0.02f, from + step * (i + 1) - 0.02f, 0.43f, 0.84f, z0 + 0.18f, z0 + 0.35f, 0.07f, s.main.Shade(1.02f));
                }
            }
            if (left)
            {
                s.Soft(x0, x0 + 0.19f, 0.08f, 0.6f, z0 + 0.03f, z1, 0.06f, s.main.Shade(0.95f));
            }
            if (right)
            {
                s.Soft(x1 - 0.22f, x1, 0.2f, 0.8f, z0 - 0.04f, z1, 0.07f, s.main.Shade(0.98f));
            }
        }

        private static void Chesterfield(PieceBrush s)
        {
            float w = s.w, z = s.z;
            s.k.Shadow(-w + 0.05f, w - 0.05f, -z + 0.05f, z - 0.05f, 0.18f);
            s.Legs(0.09f, 0.1f, RoomKit.DarkWood, 0.035f);
            s.Box(-w + 0.04f, w - 0.04f, 0.1f, 0.28f, -z + 0.04f, z - 0.04f, s.dark, Faces.Top);
            s.Soft(-w + 0.04f, w - 0.04f, 0.2f, 0.72f, -z + 0.02f, -z + 0.22f, 0.05f, s.main);
            for (int i = 0; i < 3; i++)
            {
                float a = -w + 0.22f + i * (s.d.width - 0.44f) / 3f;
                s.Soft(a + 0.006f, a + (s.d.width - 0.44f) / 3f - 0.006f, 0.28f, 0.46f, -z + 0.2f, z - 0.02f, 0.05f, s.main.Shade(1.05f));
            }
            // The rolled back and arms, and the buttons.
            s.Bar(new Vector3(-w + 0.1f, 0.71f, -z + 0.11f), new Vector3(w - 0.1f, 0.71f, -z + 0.11f), 0.075f, s.main.Shade(1.08f));
            for (int i = -1; i <= 1; i += 2)
            {
                s.Soft(i * (w - 0.11f) - 0.09f, i * (w - 0.11f) + 0.09f, 0.1f, 0.7f, -z + 0.1f, z - 0.03f, 0.05f, s.main);
                s.Bar(new Vector3(i * (w - 0.11f), 0.71f, -z + 0.08f), new Vector3(i * (w - 0.11f), 0.71f, z - 0.05f), 0.075f, s.main.Shade(1.08f));
            }
            for (int r = 0; r < 2; r++)
            {
                for (int i = 0; i < 9 - r; i++)
                {
                    float x = -w + 0.28f + (i + r * 0.5f) * (s.d.width - 0.56f) / 8f;
                    s.Box(x - 0.012f, x + 0.012f, 0.52f + r * 0.09f, 0.544f + r * 0.09f, -z + 0.22f, -z + 0.228f, s.main.Shade(0.6f), Faces.Back);
                }
            }
        }

        private static void Lounge(PieceBrush s)
        {
            float w = s.w, z = s.z, h = s.h;
            s.k.Shadow(-w + 0.1f, w - 0.1f, -z + 0.1f, z - 0.1f, 0.16f, 0.3f);
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * (w - 0.03f);
                s.Bar(new Vector3(x, 0f, z - 0.06f), new Vector3(x, 0.56f, z - 0.1f), 0.018f, s.wood);
                s.Bar(new Vector3(x, 0f, -z + 0.06f), new Vector3(x, 0.54f, -z + 0.2f), 0.018f, s.wood);
                s.Box(x - 0.03f, x + 0.03f, 0.55f, 0.58f, -z + 0.12f, z - 0.04f, s.wood);
                s.Bar(new Vector3(x, 0.3f, z - 0.08f), new Vector3(x, 0.26f, -z + 0.12f), 0.016f, s.wood);
            }
            s.Box(-w + 0.04f, w - 0.04f, 0.26f, 0.29f, -z + 0.12f, z - 0.06f, s.wood);
            s.Soft(-w + 0.06f, w - 0.06f, 0.29f, 0.43f, -z + 0.14f, z - 0.03f, 0.05f, s.main);
            s.Soft(-w + 0.06f, w - 0.06f, 0.4f, h, -z + 0.03f, -z + 0.18f, 0.06f, s.main.Shade(1.05f));
        }

        private static void Egg(PieceBrush s)
        {
            float w = s.w, h = s.h;
            s.k.Shadow(-0.2f, 0.2f, -0.2f, 0.2f, 0.2f, 0.3f);
            s.Round(0f, 0.005f, 0f, 0.3f, 0.06f, 0.04f, RoomKit.Chrome, 14);
            s.Round(0f, 0.04f, 0f, 0.03f, 0.03f, 0.24f, RoomKit.Chrome, 8, false);
            // The shell: strips around the back, high behind and low in front.
            const int strips = 14;
            Look inside = new Look(s.main.Shade(0.94f).colour, s.main.skin);
            for (int i = 0; i < strips; i++)
            {
                float a = Mathf.Lerp(-1.05f, 4.19f, i / (float)strips);
                float b = Mathf.Lerp(-1.05f, 4.19f, (i + 1f) / strips);
                Vector3 from = Rim(w, h, a, 1f);
                Vector3 to = Rim(w, h, b, 1f);
                Vector3 low = Rim(w, h, a, 0f);
                Vector3 low2 = Rim(w, h, b, 0f);
                Vector3 mid = Rim(w, h, a, 0.5f);
                Vector3 mid2 = Rim(w, h, b, 0.5f);
                Vector3 way = new Vector3(mid.x + mid2.x, 0f, mid.z + mid2.z).normalized;
                s.k.Use(s.main);
                s.k.mesh.Face(low, low2, mid2, mid, way, s.main.colour);
                s.k.mesh.Face(mid, mid2, to, from, way, s.main.colour);
                s.k.Use(inside);
                s.k.mesh.Face(low * 0.97f, low2 * 0.97f, mid2 * 0.96f, mid * 0.96f, -way, inside.colour);
                s.k.mesh.Face(mid * 0.96f, mid2 * 0.96f, to, from, -way, inside.colour);
            }
            s.Round(0f, 0.25f, 0.02f, 0.18f, w * 0.72f, 0.1f, s.main, 14);
            s.Soft(-0.27f, 0.27f, 0.33f, 0.46f, -0.24f, 0.33f, 0.06f, s.second);
            s.Soft(-0.17f, 0.17f, 0.72f, 0.98f, -0.34f, -0.24f, 0.05f, s.second);
        }

        private static Vector3 Rim(float w, float h, float a, float up)
        {
            // a: 1.57 is the back.
            float back = Mathf.Clamp01(Mathf.Sin(a) * 0.5f + 0.5f);
            float high = Mathf.Lerp(0.5f, h, back * back);
            float wide = up < 0.4f ? 0.62f : up < 0.8f ? 1f : 0.86f;
            return new Vector3(Mathf.Cos(a) * w * wide, Mathf.Lerp(0.3f, high, up), -Mathf.Sin(a) * w * 0.92f * wide);
        }

        private static void Rocking(PieceBrush s)
        {
            float w = s.w, z = s.z, h = s.h;
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * (w - 0.04f);
                Vector3 last = Vector3.zero;
                for (int n = 0; n <= 6; n++)
                {
                    float t = n / 6f * 2f - 1f;
                    Vector3 p = new Vector3(x, 0.02f + 0.09f * t * t, t * (z - 0.02f));
                    if (n > 0)
                    {
                        s.Bar(last, p, 0.016f, s.dark);
                    }
                    last = p;
                }
                s.Bar(new Vector3(x, 0.05f, 0.24f), new Vector3(x, 0.66f, 0.22f), 0.015f, s.main);
                s.Bar(new Vector3(x, 0.05f, -0.2f), new Vector3(x, h, -0.36f), 0.017f, s.main);
                s.Box(x - 0.03f, x + 0.03f, 0.66f, 0.69f, -0.28f, 0.28f, s.main);
            }
            s.Soft(-w + 0.05f, w - 0.05f, 0.4f, 0.44f, -0.25f, 0.27f, 0.015f, s.main);
            for (int i = 0; i < 6; i++)
            {
                float x = -w + 0.1f + i * (s.d.width - 0.2f) / 5f;
                s.Bar(new Vector3(x, 0.44f, -0.25f), new Vector3(x, h - 0.06f, -0.35f), 0.01f, s.main);
            }
            s.Box(-w + 0.03f, w - 0.03f, h - 0.1f, h, -0.37f, -0.34f, s.dark);
            s.Soft(-w + 0.07f, w - 0.07f, 0.44f, 0.5f, -0.22f, 0.25f, 0.03f, s.second);
        }

        /// <summary>A cupboard on short legs: doors, or drawers.</summary>
        private static void Cupboard(PieceBrush s, float foot, float top, int across, int rows, bool doors)
        {
            float w = s.w, z = s.z;
            s.k.Shadow(-w + 0.04f, w - 0.04f, -z, z - 0.04f, 0.14f);
            if (foot > 0.03f)
            {
                s.Legs(0.07f, foot, s.metal, 0.02f);
            }
            s.Box(-w + 0.01f, w - 0.01f, foot, top - 0.025f, -z, z - 0.03f, s.dark);
            s.Soft(-w, w, top - 0.025f, top, -z, z, 0.01f, s.main);
            s.Fronts(-w + 0.015f, w - 0.015f, foot + 0.01f, top - 0.03f, z - 0.03f, across, rows, s.main, doors);
        }

        /// <summary>Open shelves between boards, with books when asked.</summary>
        private static void Shelves(PieceBrush s, int levels, int across, int books, float from = 0f)
        {
            float w = s.w, z = s.z, h = s.h;
            s.Box(-w, w, from, h, -z, -z + 0.015f, s.dark);
            for (int i = 0; i <= across; i++)
            {
                float x = Mathf.Lerp(-w + 0.0125f, w - 0.0125f, i / (float)across);
                s.Box(x - 0.0125f, x + 0.0125f, from, h, -z + 0.015f, z, s.main);
            }
            for (int i = 0; i <= levels; i++)
            {
                float y = from + 0.03f + (h - from - 0.03f) * i / levels;
                s.Box(-w, w, y - 0.025f, y, -z + 0.015f, z + (i == levels ? 0.005f : 0f), s.main);
                for (int a = 0; books > 0 && i < levels && a < across; a++)
                {
                    float x = Mathf.Lerp(-w, w, (a + 0.45f) / across);
                    s.k.Books(x, y, 0.02f, (a + i) % 3 == 2 ? 90f : 0f, 4 + (a * 3 + i) % 3, books + a * 7 + i);
                }
            }
        }

        private static void Fireplace(PieceBrush s)
        {
            float w = s.w, z = s.z, h = s.h;
            s.Box(-w, w, 0f, 0.06f, -z, z, s.dark);
            for (int i = -1; i <= 1; i += 2)
            {
                s.Box(i * (w - 0.17f) - 0.15f, i * (w - 0.17f) + 0.15f, 0.06f, 0.95f, -z, z - 0.08f, s.main);
                s.Box(i * (w - 0.17f) - 0.09f, i * (w - 0.17f) + 0.09f, 0.14f, 0.88f, z - 0.08f, z - 0.065f, s.main.Shade(0.9f), Faces.Back);
            }
            s.Box(-w + 0.02f, w - 0.02f, 0.78f, 1.07f, -z, z - 0.08f, s.main);
            s.Soft(-w - 0.0f, w, 1.07f, h, -z, z, 0.02f, s.main.Shade(1.05f));
            Look soot = new Look(38, 32, 30, RoomSkin.Brick);
            s.Box(-w + 0.32f, w - 0.32f, 0.06f, 0.78f, -z, -z + 0.04f, soot);
            s.Box(-w + 0.32f, w - 0.32f, 0.06f, 0.08f, -z, z - 0.06f, soot);
            for (int i = 0; i < 3; i++)
            {
                s.Bar(new Vector3(-0.24f, 0.13f + i % 2 * 0.07f, -0.08f + i * 0.06f), new Vector3(0.24f, 0.13f + i % 2 * 0.07f, -0.04f + i * 0.05f), 0.035f, new Look(92, 62, 42, RoomSkin.WoodGrain));
            }
            Flames(s, 0f, 0.16f, 0.02f, 0.26f, 0.42f);
        }

        /// <summary>Flames of light, when it burns.</summary>
        private static void Flames(PieceBrush s, float x, float y, float z, float wide, float high)
        {
            if (!s.on)
            {
                return;
            }
            CityMesh m = s.k.mesh;
            SurfaceKind before = m.Kind;
            m.Kind = SurfaceKind.Lit;
            for (int i = 0; i < 7; i++)
            {
                float a = x + (i - 3) / 3f * wide * 0.8f;
                float up = high * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(i * 2.1f + 0.6f)));
                Color32 colour = i % 2 == 0 ? new Color32(255, 150, 40, 0) : new Color32(255, 206, 92, 0);
                float r = wide * 0.2f;
                float at = z + (i % 2 == 0 ? 0f : 0.012f);
                m.Triangle(new Vector3(a - r, y, at), new Vector3(a + r, y, at), new Vector3(a + r * 0.3f, y + up, at), Vector3.forward, colour);
                m.Triangle(new Vector3(a, y, at - r), new Vector3(a, y, at + r), new Vector3(a, y + up * 0.9f, at), Vector3.right, colour);
                m.Triangle(new Vector3(a, y, at - r), new Vector3(a, y, at + r), new Vector3(a, y + up * 0.9f, at), Vector3.left, colour);
            }
            m.Kind = before;
        }
    }
}
