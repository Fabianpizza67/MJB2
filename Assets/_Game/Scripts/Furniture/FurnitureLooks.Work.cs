using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>Office and garden.</summary>
    public static partial class FurnitureLooks
    {
        private static bool Office(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_chair_office":
                    k.OfficeChair(0f, 0f, 0f, 0f, s.main);
                    return true;
                case "f_chair_boss":
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 1.2566f;
                        s.Bar(new Vector3(0f, 0.1f, 0f), new Vector3(Mathf.Sin(a) * 0.31f, 0.06f, Mathf.Cos(a) * 0.31f), 0.02f, s.metal);
                        s.Round(Mathf.Sin(a) * 0.31f, 0f, Mathf.Cos(a) * 0.31f, 0.03f, 0.03f, 0.06f, RoomKit.Black, 6);
                    }
                    s.Round(0f, 0.08f, 0f, 0.03f, 0.03f, 0.34f, RoomKit.Chrome, 8, false);
                    s.Soft(-0.27f, 0.27f, 0.4f, 0.54f, -0.24f, 0.28f, 0.06f, s.main);
                    s.Soft(-0.26f, 0.26f, 0.5f, h, -0.33f, -0.18f, 0.07f, s.main.Shade(1.04f));
                    s.Soft(-0.19f, 0.19f, h - 0.3f, h - 0.06f, -0.2f, -0.13f, 0.04f, s.main.Shade(1.12f));
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * 0.31f - 0.02f, i * 0.31f + 0.02f, 0.46f, 0.68f, -0.06f, 0.0f, s.metal);
                        s.Soft(i * 0.31f - 0.035f, i * 0.31f + 0.035f, 0.67f, 0.72f, -0.16f, 0.16f, 0.02f, s.main);
                    }
                    return true;
                case "f_desk_boss":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        float a = i > 0 ? w - 0.5f : -w + 0.03f;
                        s.Box(a, a + 0.47f, 0f, h - 0.05f, -z + 0.06f, z - 0.08f, s.main.Shade(0.9f));
                        s.Fronts(a + 0.01f, a + 0.46f, 0.06f, h - 0.06f, z - 0.08f, 1, 3, s.main);
                    }
                    s.Box(-w + 0.4f, w - 0.4f, 0.12f, h - 0.05f, -z + 0.06f, -z + 0.09f, s.main);
                    s.Soft(-w, w, h - 0.05f, h, -z, z, 0.015f, s.main);
                    s.Box(-0.45f, 0.45f, h, h + 0.004f, -0.12f, z - 0.06f, new Look(48, 86, 66, RoomSkin.Leather), Faces.Bottom);
                    return true;
                case "f_desk_corner":
                    s.Soft(-w, w, h - 0.03f, h, -z, -z + 0.68f, 0.01f, s.main);
                    s.Soft(w - 0.62f, w, h - 0.03f, h, -z + 0.68f, z, 0.01f, s.main);
                    s.Box(-w + 0.04f, -w + 0.08f, 0f, h - 0.03f, -z + 0.05f, -z + 0.6f, s.metal);
                    s.Box(w - 0.55f, w - 0.07f, 0f, h - 0.03f, z - 0.08f, z - 0.04f, s.metal);
                    s.Box(w - 0.08f, w - 0.04f, 0f, h - 0.03f, -z + 0.05f, -z + 0.09f, s.metal);
                    s.Box(-w + 0.1f, -w + 0.5f, 0.08f, h - 0.06f, -z + 0.06f, -z + 0.56f, s.dark);
                    s.Fronts(-w + 0.1f, -w + 0.5f, 0.08f, h - 0.06f, -z + 0.56f, 1, 3, s.main);
                    return true;
                case "f_desk_stand":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.25f) - 0.04f, i * (w - 0.25f) + 0.04f, 0f, 0.03f, -z + 0.03f, z - 0.03f, s.metal);
                        s.Box(i * (w - 0.25f) - 0.035f, i * (w - 0.25f) + 0.035f, 0.03f, 0.6f, -0.04f, 0.04f, s.metal);
                        s.Box(i * (w - 0.25f) - 0.025f, i * (w - 0.25f) + 0.025f, 0.6f, h - 0.03f, -0.03f, 0.03f, RoomKit.Chrome);
                    }
                    s.Box(-w + 0.25f, w - 0.25f, h - 0.08f, h - 0.03f, -0.03f, 0.03f, s.metal);
                    s.Soft(-w, w, h - 0.03f, h, -z, z, 0.01f, s.main);
                    return true;
                case "f_filing":
                    k.Filing(0f, 0f, -z, 0f, s.main);
                    return true;
                case "f_lockers":
                    k.Lockers(0f, 0f, -z, 0f, 3, s.main);
                    return true;
                case "f_steel_rack":
                    s.Legs(0.03f, h, s.main, 0.02f);
                    for (int i = 0; i < s.d.levels.Length; i++)
                    {
                        s.Box(-w, w, s.d.levels[i] - 0.03f, s.d.levels[i], -z, z, s.main);
                    }
                    return true;
                case "f_whiteboard":
                    s.Box(-w, w, 0f, h, -z, 0.005f, RoomKit.Chrome);
                    s.Box(-w + 0.025f, w - 0.025f, 0.025f, h - 0.025f, 0.005f, 0.008f, s.main, Faces.Back);
                    s.Box(-0.4f, 0.4f, 0f, 0.015f, 0.005f, z + 0.03f, RoomKit.Chrome);
                    for (int i = 0; i < 3; i++)
                    {
                        Look pen = i == 0 ? new Look(198, 52, 44) : i == 1 ? new Look(44, 86, 160) : new Look(44, 130, 76);
                        s.Bar(new Vector3(-0.2f + i * 0.14f, 0.025f, 0.03f), new Vector3(-0.09f + i * 0.14f, 0.025f, 0.03f), 0.008f, pen);
                        s.Box(w - 0.5f - i * 0.13f, w - 0.14f, h - 0.2f - i * 0.1f, h - 0.188f - i * 0.1f, 0.008f, 0.0095f, pen, Faces.Back);
                    }
                    return true;
                case "f_meeting_table":
                    s.Soft(-w, w, h - 0.04f, h, -z, z, 0.02f, s.main);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * 0.75f - 0.06f, i * 0.75f + 0.06f, 0.03f, h - 0.04f, -0.25f, 0.25f, s.metal);
                        s.Box(i * 0.75f - 0.3f, i * 0.75f + 0.3f, 0f, 0.03f, -0.35f, 0.35f, s.metal);
                    }
                    s.Box(-0.18f, 0.18f, h, h + 0.006f, -0.08f, 0.08f, RoomKit.Black, Faces.Bottom);
                    return true;
                case "f_printer":
                    s.Box(-w, w, 0.03f, 0.55f, -z, z - 0.04f, s.main.Shade(0.86f));
                    s.Fronts(-w, w, 0.05f, 0.54f, z - 0.04f, 1, 3, s.main);
                    s.Soft(-w, w, 0.55f, h - 0.06f, -z, z - 0.06f, 0.03f, s.main);
                    s.Soft(-w + 0.02f, w - 0.02f, h - 0.06f, h, -z + 0.02f, z - 0.12f, 0.02f, RoomKit.Black);
                    s.Box(-0.18f, 0.12f, 0.7f, 0.74f, z - 0.07f, z - 0.055f, RoomKit.Black, Faces.Back);
                    s.Box(-0.17f, 0.11f, 0.7f, 0.706f, z - 0.06f, z + 0.03f, RoomKit.White);
                    Screen(s, 0.14f, 0.27f, 0.79f, 0.88f, z - 0.058f);
                    return true;
                case "f_reception":
                    s.Box(-w, w, 0f, h - 0.04f, z - 0.1f, z - 0.02f, s.main);
                    for (int i = 0; i < 9; i++)
                    {
                        s.Box(-w + 0.06f + i * 0.2f, -w + 0.2f + i * 0.2f, 0.1f, h - 0.12f, z - 0.02f, z, s.main.Shade(i % 2 == 0 ? 1.08f : 0.94f), Faces.Back);
                    }
                    s.Box(-w, -w + 0.05f, 0f, h - 0.04f, -z, z - 0.1f, s.main);
                    s.Box(w - 0.05f, w, 0f, h - 0.04f, -z, z - 0.1f, s.main);
                    s.Soft(-w, w, h - 0.04f, h, 0f, z, 0.01f, Stone);
                    s.Box(-w + 0.05f, w - 0.05f, 0.7f, 0.74f, -z, z - 0.1f, s.wood);
                    return true;
                case "f_computer":
                    s.Box(-0.11f, 0.11f, 0f, 0.012f, -z + 0.05f, -z + 0.2f, s.main);
                    s.Box(-0.015f, 0.015f, 0.012f, 0.16f, -z + 0.1f, -z + 0.12f, s.main);
                    s.Soft(-w, w, 0.14f, h, -z + 0.11f, -z + 0.14f, 0.008f, s.main);
                    Screen(s, -w + 0.012f, w - 0.012f, 0.155f, h - 0.012f, -z + 0.141f);
                    s.Box(-0.2f, 0.16f, 0f, 0.016f, 0.05f, 0.18f, RoomKit.Black, Faces.Bottom);
                    s.Box(-0.19f, 0.15f, 0.016f, 0.02f, 0.06f, 0.17f, new Look(92, 94, 98), Faces.Bottom);
                    s.Soft(0.2f, 0.25f, 0f, 0.025f, 0.08f, 0.16f, 0.012f, RoomKit.Black);
                    return true;
                case "f_laptop":
                    s.Box(-w, w, 0f, 0.015f, -z + 0.02f, z, s.main);
                    s.Box(-w + 0.03f, w - 0.03f, 0.015f, 0.017f, -z + 0.05f, 0.03f, RoomKit.Black, Faces.Bottom);
                    s.Box(-0.05f, 0.05f, 0.015f, 0.017f, 0.05f, z - 0.01f, s.dark, Faces.Bottom);
                    if (s.on)
                    {
                        s.Box(-w, w, 0.015f, h, -z + 0.005f, -z + 0.015f, s.main);
                        Screen(s, -w + 0.01f, w - 0.01f, 0.03f, h - 0.01f, -z + 0.016f);
                    }
                    else
                    {
                        s.Box(-w, w, 0.018f, 0.026f, -z + 0.02f, z, s.main.Shade(1.05f));
                    }
                    return true;
                case "f_bin":
                    s.Round(0f, 0f, 0f, w * 0.78f, w, h, s.main, 14, false, false, true);
                    s.Round(0f, 0.02f, 0f, w * 0.76f, w * 0.76f, 0.01f, s.dark, 14);
                    return true;
            }
            return false;
        }

        /// <summary>A small screen with windows and lines on it when it is on, else dark glass.</summary>
        private static void Screen(PieceBrush s, float x0, float x1, float y0, float y1, float at)
        {
            if (!s.on)
            {
                s.Box(x0, x1, y0, y1, at - 0.002f, at, new Look(26, 30, 38, RoomSkin.Metal), Faces.Back);
                return;
            }
            float a = x1 - x0;
            float b = y1 - y0;
            s.Glow(x0, x1, y0, y1, at - 0.002f, at, new Look(70, 120, 168));
            s.Glow(x0 + a * 0.45f, x0 + a * 0.92f, y0 + b * 0.2f, y0 + b * 0.85f, at, at + 0.001f, new Look(236, 240, 244));
            s.Glow(x0 + a * 0.08f, x0 + a * 0.38f, y0 + b * 0.5f, y0 + b * 0.85f, at, at + 0.001f, new Look(244, 196, 96));
            for (int i = 0; i < 3; i++)
            {
                s.Glow(x0 + a * (0.55f + 0.06f * i), x0 + a * 0.88f, y0 + b * (0.66f - i * 0.14f), y0 + b * (0.7f - i * 0.14f), at + 0.001f, at + 0.002f, new Look(110, 120, 130));
            }
        }

        // ---------------------------------------------------------------- garden

        private static bool Garden(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_garden_chair":
                    s.Legs(0.05f, 0.4f, s.main, 0.02f);
                    for (int i = 0; i < 6; i++)
                    {
                        s.Box(-w + 0.05f, w - 0.05f, 0.4f, 0.42f, -0.2f + i * 0.085f, -0.13f + i * 0.085f, s.main);
                        s.Box(-w + 0.06f + i * 0.077f, -w + 0.12f + i * 0.077f, 0.44f, h, -z + 0.02f, -z + 0.04f, s.main);
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.03f) - 0.025f, i * (w - 0.03f) + 0.025f, 0.62f, 0.64f, -z + 0.02f, z - 0.05f, s.main);
                        s.Box(i * (w - 0.03f) - 0.012f, i * (w - 0.03f) + 0.012f, 0.4f, 0.62f, z - 0.1f, z - 0.07f, s.main);
                    }
                    s.Soft(-w + 0.07f, w - 0.07f, 0.42f, 0.47f, -0.2f, 0.25f, 0.02f, s.second);
                    return true;
                case "f_garden_table":
                    s.Legs(0.08f, h - 0.03f, s.dark, 0.03f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = -z + i * s.d.depth / 8f;
                        s.Box(-w, w, h - 0.03f, h, a + 0.004f, a + s.d.depth / 8f - 0.004f, s.main.Shade(0.95f + i % 3 * 0.05f));
                    }
                    s.Box(-w + 0.06f, w - 0.06f, h - 0.08f, h - 0.03f, -0.03f, 0.03f, s.dark);
                    return true;
                case "f_garden_bench":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        float x = i * (w - 0.06f);
                        s.Box(x - 0.03f, x + 0.03f, 0f, 0.62f, z - 0.1f, z - 0.04f, s.dark);
                        s.Bar(new Vector3(x, 0f, -z + 0.12f), new Vector3(x, h, -z + 0.03f), 0.03f, s.dark);
                        s.Box(x - 0.035f, x + 0.035f, 0.6f, 0.64f, -z + 0.08f, z - 0.02f, s.main);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        s.Box(-w + 0.03f, w - 0.03f, 0.41f, 0.44f, -0.16f + i * 0.11f, -0.07f + i * 0.11f, s.main);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        s.Box(-w + 0.06f, w - 0.06f, 0.52f + i * 0.12f, 0.6f + i * 0.12f, -z + 0.06f - i * 0.012f, -z + 0.085f - i * 0.012f, s.main);
                    }
                    return true;
                case "f_lounger":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.03f) - 0.025f, i * (w - 0.03f) + 0.025f, 0.26f, 0.31f, -z + 0.05f, z, s.wood);
                        s.Box(i * (w - 0.03f) - 0.025f, i * (w - 0.03f) + 0.025f, 0f, 0.26f, z - 0.2f, z - 0.15f, s.wood);
                        s.Box(i * (w - 0.03f) - 0.025f, i * (w - 0.03f) + 0.025f, 0f, 0.26f, -z + 0.4f, -z + 0.45f, s.wood);
                    }
                    s.Soft(-w + 0.05f, w - 0.05f, 0.3f, 0.38f, -z + 0.62f, z - 0.02f, 0.03f, s.main);
                    for (int i = 0; i < 5; i++)
                    {
                        // The back goes up in steps.
                        s.Soft(-w + 0.05f, w - 0.05f, 0.34f + i * 0.11f, 0.44f + i * 0.11f, -z + 0.5f - i * 0.11f, -z + 0.66f - i * 0.11f, 0.03f, i % 2 == 0 ? s.main : s.main.Shade(0.93f));
                    }
                    s.Soft(-0.2f, 0.2f, h - 0.13f, h - 0.02f, -z + 0.06f, -z + 0.22f, 0.04f, s.second);
                    return true;
                case "f_parasol":
                    s.Round(0f, 0f, 0f, 0.27f, 0.24f, 0.07f, new Look(120, 118, 112, RoomSkin.Concrete), 16);
                    s.Round(0f, 0.07f, 0f, 0.022f, 0.022f, h - 0.07f, s.wood, 8);
                    if (s.on)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * Mathf.PI / 4f;
                            float b = a + Mathf.PI / 4f;
                            Look cloth = i % 2 == 0 ? s.main : s.second;
                            Vector3 p = new Vector3(Mathf.Cos(a) * w, h - 0.45f, Mathf.Sin(a) * z);
                            Vector3 q = new Vector3(Mathf.Cos(b) * w, h - 0.45f, Mathf.Sin(b) * z);
                            Vector3 up = new Vector3(0f, h - 0.03f, 0f);
                            k.Use(cloth);
                            k.mesh.Triangle(up, p, q, p + q + Vector3.up, cloth.colour);
                            k.mesh.Triangle(up, p, q, -(p + q) - Vector3.up * 3f, cloth.Shade(0.7f).colour);
                            k.mesh.Face(p, q, q + Vector3.down * 0.13f, p + Vector3.down * 0.13f, p + q, cloth.colour);
                            k.mesh.Face(p, q, q + Vector3.down * 0.13f, p + Vector3.down * 0.13f, -p - q, cloth.Shade(0.8f).colour);
                        }
                    }
                    else
                    {
                        s.Round(0f, 0.95f, 0f, 0.1f, 0.05f, h - 1.0f, s.main, 10, false);
                        s.Round(0f, 1.2f, 0f, 0.1f, 0.1f, 0.03f, s.second, 10, false);
                    }
                    return true;
                case "f_bbq":
                    s.Box(-w + 0.28f, w - 0.28f, 0.1f, 0.6f, -z + 0.06f, z - 0.08f, s.main);
                    s.Fronts(-w + 0.28f, w - 0.28f, 0.12f, 0.58f, z - 0.08f, 2, 1, s.main.Shade(1.3f), true);
                    s.Soft(-w + 0.22f, w - 0.22f, 0.6f, 0.78f, -z + 0.02f, z - 0.05f, 0.02f, RoomKit.Steel);
                    for (int i = 0; i < 3; i++)
                    {
                        s.Box(-0.18f + i * 0.16f, -0.14f + i * 0.16f, 0.66f, 0.7f, z - 0.05f, z - 0.02f, RoomKit.Black, Faces.Back);
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i > 0 ? w - 0.22f : -w, i > 0 ? w : -w + 0.22f, 0.74f, 0.77f, -z + 0.05f, z - 0.08f, RoomKit.Steel);
                        s.Round(i * 0.24f, 0f, 0f, 0.05f, 0.05f, 0.1f, RoomKit.Black, 8);
                    }
                    if (s.on)
                    {
                        s.Glow(-w + 0.26f, w - 0.26f, 0.78f, 0.785f, -z + 0.08f, z - 0.1f, new Look(255, 116, 40));
                        for (int i = 0; i < 9; i++)
                        {
                            s.Box(-w + 0.27f + i * 0.068f, -w + 0.278f + i * 0.068f, 0.795f, 0.803f, -z + 0.06f, z - 0.08f, RoomKit.Black);
                        }
                        s.Soft(-0.2f, -0.06f, 0.803f, 0.825f, -0.1f, 0.0f, 0.01f, new Look(132, 70, 42));
                        s.Soft(0.05f, 0.18f, 0.803f, 0.825f, -0.05f, 0.06f, 0.01f, new Look(150, 84, 50));
                        s.Bar(new Vector3(-w + 0.24f, 1.03f, -z + 0.03f), new Vector3(w - 0.24f, 1.03f, -z + 0.03f), 0.02f, s.main);
                        s.Box(-w + 0.24f, w - 0.24f, 0.78f, 1.03f, -z + 0.02f, -z + 0.05f, s.main);
                    }
                    else
                    {
                        s.Soft(-w + 0.22f, w - 0.22f, 0.78f, h, -z + 0.02f, z - 0.06f, 0.1f, s.main);
                        s.Bar(new Vector3(-0.22f, 0.9f, z - 0.03f), new Vector3(0.22f, 0.9f, z - 0.03f), 0.012f, RoomKit.Chrome);
                    }
                    return true;
                case "f_fountain":
                    s.Round(0f, 0f, 0f, w * 0.94f, w, 0.3f, s.main, 20, false, false, true);
                    s.Round(0f, 0.22f, 0f, w * 0.93f, w * 0.93f, 0.01f, new Look(112, 166, 184), 20);
                    s.Round(0f, 0f, 0f, 0.14f, 0.07f, 0.68f, s.main, 12, false);
                    s.Round(0f, 0.68f, 0f, 0.07f, 0.3f, 0.09f, s.main, 16, false, false, true);
                    s.Round(0f, 0.74f, 0f, 0.27f, 0.27f, 0.008f, new Look(128, 180, 196), 16);
                    s.Round(0f, 0.74f, 0f, 0.05f, 0.03f, 0.26f, s.main, 10);
                    if (s.on)
                    {
                        Look water = new Look(196, 224, 234);
                        for (int i = 0; i < 10; i++)
                        {
                            float a = i * 0.628f;
                            Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            s.Bar(way * 0.29f + Vector3.up * 0.77f, way * 0.36f + Vector3.up * 0.23f, 0.008f, water);
                            s.Bar(Vector3.up * h, way * 0.14f + Vector3.up * (h - 0.06f), 0.006f, water);
                            s.Bar(way * 0.14f + Vector3.up * (h - 0.06f), way * 0.2f + Vector3.up * 0.75f, 0.006f, water);
                        }
                        s.Round(0f, 1.0f, 0f, 0.012f, 0.006f, h - 1.0f, water, 6);
                    }
                    return true;
                case "f_swing_seat":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Bar(new Vector3(i * (w - 0.04f), 0f, -z + 0.03f), new Vector3(i * (w - 0.04f), h - 0.12f, 0f), 0.022f, s.metal);
                        s.Bar(new Vector3(i * (w - 0.04f), 0f, z - 0.03f), new Vector3(i * (w - 0.04f), h - 0.12f, 0f), 0.022f, s.metal);
                        s.Bar(new Vector3(i * (w - 0.2f), 0.44f, 0.18f), new Vector3(i * (w - 0.2f), h - 0.14f, 0f), 0.006f, RoomKit.Chrome);
                        s.Bar(new Vector3(i * (w - 0.2f), 0.75f, -0.26f), new Vector3(i * (w - 0.2f), h - 0.14f, 0f), 0.006f, RoomKit.Chrome);
                        k.Use(s.main);
                        k.mesh.Face(new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, h - 0.18f, i * (z - 0.05f)), new Vector3(-w, h - 0.18f, i * (z - 0.05f)), Vector3.up, s.main.colour);
                        k.mesh.Face(new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, h - 0.18f, i * (z - 0.05f)), new Vector3(-w, h - 0.18f, i * (z - 0.05f)), Vector3.down, s.main.Shade(0.7f).colour);
                    }
                    s.Bar(new Vector3(-w + 0.04f, h - 0.12f, 0f), new Vector3(w - 0.04f, h - 0.12f, 0f), 0.022f, s.metal);
                    s.Soft(-w + 0.16f, w - 0.16f, 0.38f, 0.47f, -0.25f, 0.25f, 0.04f, s.main);
                    s.Soft(-w + 0.16f, w - 0.16f, 0.45f, 0.88f, -0.34f, -0.22f, 0.05f, s.main.Shade(1.06f));
                    return true;
                case "f_fire_bowl":
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2.094f + 0.5f;
                        s.Bar(new Vector3(Mathf.Cos(a) * 0.3f, 0f, Mathf.Sin(a) * 0.3f), new Vector3(Mathf.Cos(a) * 0.17f, 0.2f, Mathf.Sin(a) * 0.17f), 0.018f, s.dark);
                    }
                    s.Round(0f, 0.16f, 0f, 0.14f, w, 0.16f, s.main, 18, false, false, true);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 0.8f;
                        s.Bar(new Vector3(Mathf.Cos(a) * 0.24f, 0.26f + i * 0.02f, Mathf.Sin(a) * 0.24f), new Vector3(-Mathf.Cos(a) * 0.24f, 0.28f + i * 0.02f, -Mathf.Sin(a) * 0.24f), 0.028f, new Look(96, 66, 44, RoomSkin.WoodGrain));
                    }
                    Flames(s, 0f, 0.3f, 0f, 0.24f, 0.4f);
                    return true;
                case "f_planter":
                    s.Box(-w, w, 0.03f, 0.38f, -z, z, s.main);
                    for (int i = 0; i < 3; i++)
                    {
                        s.Box(-w - 0.005f, w + 0.005f, 0.05f + i * 0.11f, 0.06f + i * 0.11f, z, z + 0.004f, s.dark, Faces.Back);
                    }
                    s.Box(-w + 0.03f, w - 0.03f, 0.38f, 0.385f, -z + 0.03f, z - 0.03f, PieceBrush.Soil, Faces.Bottom);
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -w + 0.12f + i * 0.145f;
                        float at = i % 2 == 0 ? -0.05f : 0.06f;
                        s.Tuft(new Vector3(x, 0.46f, at), 0.13f, 7, 0.035f, PieceBrush.Leaf, i * 3);
                        Look petal = i % 3 == 0 ? new Look(232, 96, 92) : i % 3 == 1 ? new Look(246, 200, 76) : new Look(186, 110, 200);
                        s.Round(x, 0.38f, at, 0.005f, 0.005f, 0.24f + i % 2 * 0.06f, PieceBrush.Leaf, 4, false);
                        s.Round(x, 0.61f + i % 2 * 0.06f, at, 0.015f, 0.055f, 0.035f, petal, 7);
                    }
                    return true;
                case "f_picnic":
                    for (int i = 0; i < 5; i++)
                    {
                        s.Box(-w, w, h - 0.04f, h, -0.37f + i * 0.15f, -0.235f + i * 0.15f, s.main.Shade(0.95f + i % 2 * 0.07f));
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(-w, w, 0.4f, 0.44f, i * (z - 0.13f) - 0.12f, i * (z - 0.13f) + 0.12f, s.main);
                        float x = i * (w - 0.3f);
                        s.Box(x - 0.03f, x + 0.03f, 0.34f, 0.4f, -z + 0.04f, z - 0.04f, s.dark);
                        s.Bar(new Vector3(x, 0f, -0.52f), new Vector3(x, h - 0.04f, -0.24f), 0.03f, s.dark);
                        s.Bar(new Vector3(x, 0f, 0.52f), new Vector3(x, h - 0.04f, 0.24f), 0.03f, s.dark);
                    }
                    return true;
            }
            return false;
        }
    }
}
