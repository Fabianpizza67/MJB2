using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>Things for shops and clubs.</summary>
    public static partial class FurnitureLooks
    {
        private static bool Club(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_shop_counter":
                    s.Box(-w + 0.02f, w - 0.02f, 0f, h - 0.04f, -z + 0.03f, z - 0.05f, s.main);
                    s.Box(-w + 0.08f, w - 0.08f, 0.14f, h - 0.14f, z - 0.05f, z - 0.04f, s.main.Shade(1.1f), Faces.Back);
                    s.Soft(-w, w, h - 0.04f, h, -z, z, 0.01f, s.wood);
                    s.Box(-w + 0.02f, w - 0.02f, 0f, 0.08f, z - 0.05f, z - 0.035f, RoomKit.Black, Faces.Back);
                    return true;
                case "f_display_table":
                    s.Legs(0.05f, h - 0.05f, s.wood, 0.03f);
                    s.Soft(-w, w, h - 0.05f, h, -z, z, 0.015f, s.main);
                    s.Box(-w + 0.06f, w - 0.06f, 0.26f, 0.29f, -z + 0.06f, z - 0.06f, s.main);
                    return true;
                case "f_rope_posts":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Round(i * (w - 0.15f), 0f, 0f, 0.15f, 0.13f, 0.03f, s.main, 16);
                        s.Round(i * (w - 0.15f), 0.03f, 0f, 0.022f, 0.022f, h - 0.1f, s.main, 10, false);
                        s.Ball(i * (w - 0.15f), h - 0.045f, 0f, 0.04f, s.main, 10);
                    }
                    Vector3 last = new Vector3(-w + 0.17f, h - 0.16f, 0f);
                    for (int i = 1; i <= 8; i++)
                    {
                        float t = i / 8f;
                        Vector3 p = new Vector3(Mathf.Lerp(-w + 0.17f, w - 0.17f, t), h - 0.16f - 0.8f * t * (1f - t), 0f);
                        s.Bar(last, p, 0.018f, new Look(142, 30, 44, RoomSkin.Fabric));
                        last = p;
                    }
                    return true;
                case "f_bar_counter":
                    s.Box(-w + 0.03f, w - 0.03f, 0f, h - 0.06f, -z + 0.12f, z - 0.12f, s.main);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = -w + 0.08f + i * (s.d.width - 0.12f) / 4f;
                        float b = a + (s.d.width - 0.12f) / 4f - 0.05f;
                        s.Box(a, b, 0.22f, h - 0.18f, z - 0.12f, z - 0.1f, s.main.Shade(1.25f), Faces.Back);
                        s.Box(a + 0.05f, b - 0.05f, 0.27f, h - 0.23f, z - 0.1f, z - 0.095f, s.main.Shade(0.9f), Faces.Back);
                    }
                    s.Soft(-w, w, h - 0.06f, h, -z, z, 0.025f, s.main.Shade(1.35f));
                    s.Bar(new Vector3(-w + 0.06f, 0.16f, z - 0.03f), new Vector3(w - 0.06f, 0.16f, z - 0.03f), 0.018f, RoomKit.Brass);
                    for (int i = 0; i < 3; i++)
                    {
                        float x = -w + 0.2f + i * (w - 0.2f);
                        s.Bar(new Vector3(x, 0.16f, z - 0.12f), new Vector3(x, 0.16f, z - 0.03f), 0.01f, RoomKit.Brass);
                    }
                    s.Round(0.5f, h, -0.08f, 0.03f, 0.03f, 0.24f, RoomKit.Brass, 10);
                    for (int i = -1; i <= 1; i++)
                    {
                        s.Bar(new Vector3(0.5f + i * 0.05f, h + 0.2f, -0.08f), new Vector3(0.5f + i * 0.05f, h + 0.3f, -0.05f), 0.01f, i == 0 ? RoomKit.Black : RoomKit.DarkWood);
                    }
                    return true;
                case "f_bar_shelf":
                    Shelves(s, 4, 1, 0);
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.032f + (h - 0.03f) * i / 4f;
                        k.Bottles(-w + 0.12f, y, 0.02f, 7, i * 3 + 1);
                        k.Bottles(0.08f, y, 0.02f, 7, i * 5 + 2);
                    }
                    s.Glow(-w + 0.03f, w - 0.03f, h - 0.05f, h - 0.035f, -z + 0.02f, -z + 0.035f, new Look(255, 200, 130));
                    return true;
                case "f_booth":
                    s.Box(-w, w, 0f, 0.12f, -z + 0.05f, z - 0.12f, RoomKit.Black);
                    s.Soft(-w, w, 0.12f, 0.46f, -z + 0.05f, z, 0.06f, s.main);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = -w + i * s.d.width / 9f;
                        s.Soft(a + 0.004f, a + s.d.width / 9f - 0.004f, 0.44f, h, -z, -z + 0.24f, 0.07f, s.main.Shade(i % 2 == 0 ? 1.06f : 0.98f));
                    }
                    s.Box(-w, w, 0.1f, 0.125f, z - 0.12f, z - 0.11f, RoomKit.Brass, Faces.Back);
                    return true;
                case "f_stage":
                    s.Box(-w, w, 0f, h - 0.02f, -z + 0.01f, z - 0.01f, new Look(36, 34, 38));
                    s.Box(-w, w, h - 0.02f, h, -z, z, s.main);
                    s.Box(-w, w, h - 0.05f, h - 0.02f, z - 0.01f, z, RoomKit.Brass, Faces.Back);
                    return true;
                case "f_dance_floor":
                    s.Box(-w, w, 0.006f, 0.03f, -z, z, s.main);
                    Look[] lit = { new Look(255, 70, 130), new Look(90, 160, 255), new Look(255, 220, 80), new Look(110, 240, 150), new Look(190, 100, 255) };
                    for (int i = 0; i < 25; i++)
                    {
                        float a = -w + 0.04f + i % 5 * (s.d.width - 0.08f) / 5f;
                        float b = -z + 0.04f + i / 5 * (s.d.depth - 0.08f) / 5f;
                        float size = (s.d.width - 0.08f) / 5f - 0.02f;
                        Look c = lit[(i * 3 + i / 5) % 5];
                        if (s.on) s.Glow(a, a + size, 0.03f, 0.036f, b, b + size, c);
                        else s.Box(a, a + size, 0.03f, 0.036f, b, b + size, c.Shade(0.4f), Faces.Bottom);
                    }
                    return true;
                case "f_dj_booth":
                    s.Box(-w, w, 0f, h - 0.12f, z - 0.12f, z - 0.02f, s.main);
                    s.Box(-w, -w + 0.05f, 0f, h - 0.12f, -z + 0.05f, z - 0.12f, s.main);
                    s.Box(w - 0.05f, w, 0f, h - 0.12f, -z + 0.05f, z - 0.12f, s.main);
                    s.Soft(-w, w, h - 0.16f, h - 0.12f, -z, z, 0.01f, RoomKit.Black);
                    bool plays = s.p != null && s.p.tune > 0;
                    for (int i = 0; i < 12; i++)
                    {
                        float high = 0.1f + 0.5f * Mathf.Abs(Mathf.Sin(i * 1.3f + 0.4f));
                        float a = -w + 0.1f + i * 0.11f;
                        Look bar = new Look((byte)(90 + i * 14), 90, (byte)(250 - i * 10));
                        s.Glow(a, a + 0.08f, 0.14f, 0.14f + high, z - 0.02f, z - 0.016f, plays ? bar : bar.Shade(0.35f));
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Soft(i * 0.42f - 0.2f, i * 0.42f + 0.2f, h - 0.12f, h - 0.08f, -0.2f, 0.2f, 0.01f, RoomKit.Steel);
                        s.Round(i * 0.42f - 0.02f, h - 0.08f, 0f, 0.15f, 0.15f, 0.014f, RoomKit.Black, 20);
                        s.Round(i * 0.42f - 0.02f, h - 0.066f, 0f, 0.05f, 0.05f, 0.002f, i < 0 ? new Look(230, 90, 70) : new Look(90, 170, 230), 12);
                        s.Bar(new Vector3(i * 0.42f + 0.16f, h - 0.06f, -0.15f), new Vector3(i * 0.42f + 0.07f, h - 0.06f, 0.05f), 0.006f, RoomKit.Chrome);
                    }
                    s.Soft(-0.17f, 0.17f, h - 0.12f, h - 0.07f, -0.2f, 0.2f, 0.01f, RoomKit.Black);
                    for (int i = 0; i < 12; i++)
                    {
                        s.Round(-0.11f + i % 4 * 0.073f, h - 0.07f, -0.14f + i / 4 * 0.08f, 0.014f, 0.01f, 0.018f, RoomKit.Chrome, 7);
                    }
                    return true;
                case "f_pool_table":
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 == 0 ? -1f : 1f) * (w - 0.2f);
                        float at = i < 2 ? -z + 0.18f : z - 0.18f;
                        s.Round(x, 0f, at, 0.05f, 0.08f, 0.56f, RoomKit.DarkWood, 10, false);
                    }
                    s.Box(-w + 0.06f, w - 0.06f, 0.56f, h - 0.05f, -z + 0.06f, z - 0.06f, RoomKit.DarkWood);
                    s.Box(-w + 0.1f, w - 0.1f, h - 0.05f, h - 0.045f, -z + 0.1f, z - 0.1f, s.main, Faces.Bottom);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(-w, w, h - 0.1f, h, i * (z - 0.05f) - 0.05f, i * (z - 0.05f) + 0.05f, RoomKit.DarkWood);
                        s.Box(i * (w - 0.05f) - 0.05f, i * (w - 0.05f) + 0.05f, h - 0.1f, h, -z + 0.1f, z - 0.1f, RoomKit.DarkWood);
                        s.Box(-w + 0.16f, w - 0.16f, h - 0.045f, h - 0.01f, i * (z - 0.115f) - 0.015f, i * (z - 0.115f) + 0.015f, s.main.Shade(0.85f), Faces.Bottom);
                        for (int n = -1; n <= 1; n++)
                        {
                            s.Round(n * (w - 0.11f), h - 0.046f, i * (z - 0.11f), 0.05f, 0.05f, 0.048f, RoomKit.Black, 10);
                        }
                    }
                    int ball = 0;
                    for (int row = 0; row < 5; row++)
                    {
                        for (int n = 0; n <= row; n++, ball++)
                        {
                            Look c = new[] { new Look(244, 200, 50), new Look(40, 70, 160), new Look(204, 50, 42), new Look(96, 50, 120), new Look(236, 130, 46), new Look(40, 110, 66), new Look(124, 40, 40), new Look(28, 28, 30) }[ball % 8];
                            s.Ball(0.45f + row * 0.051f, h - 0.016f, (n - row * 0.5f) * 0.059f, 0.0285f, c, 7);
                        }
                    }
                    s.Ball(-0.6f, h - 0.016f, 0.03f, 0.0285f, new Look(246, 244, 236), 7);
                    s.Bar(new Vector3(-1.1f, h + 0.01f, 0.25f), new Vector3(0.1f, h + 0.01f, 0.42f), 0.01f, RoomKit.Pine);
                    return true;
                case "f_football_table":
                    s.Legs(0.07f, h - 0.24f, RoomKit.DarkWood, 0.04f);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(-w, w, h - 0.28f, h, i * (z - 0.02f) - 0.02f, i * (z - 0.02f) + 0.02f, s.main);
                        s.Box(i * (w - 0.02f) - 0.02f, i * (w - 0.02f) + 0.02f, h - 0.28f, h, -z + 0.04f, z - 0.04f, s.main);
                        s.Box(i * (w - 0.045f) - 0.006f, i * (w - 0.045f) + 0.006f, h - 0.15f, h - 0.06f, -0.1f, 0.1f, RoomKit.Black);
                    }
                    s.Box(-w + 0.04f, w - 0.04f, h - 0.18f, h - 0.16f, -z + 0.04f, z - 0.04f, new Look(58, 138, 76));
                    s.Box(-0.006f, 0.006f, h - 0.16f, h - 0.158f, -z + 0.04f, z - 0.04f, RoomKit.White, Faces.Bottom);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = -w + 0.18f + i * (s.d.width - 0.36f) / 5f;
                        s.Bar(new Vector3(x, h - 0.05f, -z - 0.08f), new Vector3(x, h - 0.05f, z + 0.08f), 0.008f, RoomKit.Chrome);
                        s.Bar(new Vector3(x, h - 0.05f, i % 2 == 0 ? z + 0.03f : -z - 0.1f), new Vector3(x, h - 0.05f, i % 2 == 0 ? z + 0.1f : -z - 0.03f), 0.015f, RoomKit.Black);
                        int men = i == 0 || i == 5 ? 1 : i == 2 || i == 3 ? 4 : 3;
                        for (int n = 0; n < men; n++)
                        {
                            float at = (n - (men - 1) * 0.5f) * 0.14f;
                            Look shirt = i % 2 == 0 ? new Look(206, 50, 46) : new Look(50, 84, 170);
                            s.Box(x - 0.012f, x + 0.012f, h - 0.14f, h - 0.02f, at - 0.016f, at + 0.016f, shirt);
                            s.Ball(x, h - 0.008f, at, 0.014f, new Look(222, 176, 140), 6);
                        }
                    }
                    return true;
                case "f_piano":
                    s.Box(-w, w, 0.05f, h - 0.03f, -z, -z + 0.34f, s.main);
                    s.Soft(-w - 0.0f, w, h - 0.03f, h, -z, -z + 0.37f, 0.01f, s.main.Shade(1.2f));
                    s.Box(-w, w, 0.62f, 0.7f, -z + 0.34f, z - 0.02f, s.main);
                    s.Box(-w + 0.08f, w - 0.08f, 0.7f, 0.715f, -z + 0.38f, z - 0.05f, new Look(246, 244, 236));
                    for (int i = 0; i < 34; i++)
                    {
                        float x = -w + 0.1f + i * (s.d.width - 0.2f) / 34f;
                        int key = i % 7;
                        if (key != 2 && key != 6)
                        {
                            s.Box(x + 0.022f, x + 0.042f, 0.715f, 0.727f, -z + 0.38f, -z + 0.48f, RoomKit.Black, Faces.Bottom);
                        }
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.04f) - 0.04f, i * (w - 0.04f) + 0.04f, 0.7f, 0.78f, -z + 0.34f, z - 0.02f, s.main);
                        s.Box(i * (w - 0.05f) - 0.03f, i * (w - 0.05f) + 0.03f, 0f, 0.62f, z - 0.12f, z - 0.05f, s.main);
                    }
                    s.Box(-0.25f, 0.25f, 0.83f, 1.05f, -z + 0.34f, -z + 0.36f, new Look(244, 240, 226), Faces.Back);
                    for (int i = 0; i < 4; i++)
                    {
                        s.Box(-0.22f, 0.22f, 0.87f + i * 0.04f, 0.873f + i * 0.04f, -z + 0.36f, -z + 0.362f, RoomKit.Black, Faces.Back);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        s.Box(-0.09f + i * 0.07f, -0.05f + i * 0.07f, 0.05f, 0.065f, -z + 0.34f, -z + 0.45f, RoomKit.Brass);
                    }
                    return true;
                case "f_aquarium": Aquarium(s); return true;
                case "f_room_divider":
                    for (int i = 0; i < 4; i++)
                    {
                        float a = -w + i * s.d.width / 4f;
                        float b = a + s.d.width / 4f;
                        float from = i % 2 == 0 ? -z + 0.04f : z - 0.04f;
                        float to = -from;
                        Vector3 side = new Vector3(b - a, 0f, to - from);
                        Vector3 way = new Vector3(-side.z, 0f, side.x).normalized;
                        for (int face = -1; face <= 1; face += 2)
                        {
                            Look paper = new Look(240, 232, 212, RoomSkin.Fabric);
                            k.Use(paper);
                            k.mesh.Face(new Vector3(a, 0.1f, from), new Vector3(b, 0.1f, to), new Vector3(b, h - 0.05f, to), new Vector3(a, h - 0.05f, from), way * face, paper.colour);
                        }
                        s.Bar(new Vector3(a, 0f, from), new Vector3(a, h, from), 0.02f, s.main);
                        s.Bar(new Vector3(b, 0f, to), new Vector3(b, h, to), 0.02f, s.main);
                        for (int n = 0; n < 5; n++)
                        {
                            float y = 0.1f + n * (h - 0.15f) / 4f;
                            s.Bar(new Vector3(a, y, from), new Vector3(b, y, to), 0.012f, s.main);
                        }
                        s.Bar(new Vector3((a + b) * 0.5f, 0.1f, 0f), new Vector3((a + b) * 0.5f, h - 0.05f, 0f), 0.009f, s.main);
                    }
                    return true;
                case "f_column":
                    s.Box(-w, w, 0f, 0.1f, -z, z, s.main);
                    s.Round(0f, 0.1f, 0f, w * 0.92f, w * 0.76f, 0.1f, s.main, 18, false);
                    s.Round(0f, 0.2f, 0f, w * 0.74f, w * 0.66f, h - 0.44f, s.main, 18, false);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 0.5236f;
                        s.Bar(new Vector3(Mathf.Cos(a) * w * 0.73f, 0.22f, Mathf.Sin(a) * w * 0.73f), new Vector3(Mathf.Cos(a) * w * 0.655f, h - 0.26f, Mathf.Sin(a) * w * 0.655f), 0.012f, s.main.Shade(1.05f));
                    }
                    s.Round(0f, h - 0.24f, 0f, w * 0.66f, w * 0.95f, 0.14f, s.main, 18);
                    s.Box(-w, w, h - 0.1f, h, -z, z, s.main);
                    return true;
                case "f_statue_big":
                    s.Box(-w, w, 0f, 0.08f, -z, z, s.dark);
                    s.Box(-w + 0.05f, w - 0.05f, 0.08f, 0.4f, -z + 0.05f, z - 0.05f, s.main.Shade(0.9f));
                    s.Box(-0.15f, 0.15f, 0.2f, 0.28f, z - 0.05f, z - 0.045f, RoomKit.Brass, Faces.Back);
                    Figure(s, 0.4f, (h - 0.4f) / 1.75f);
                    return true;
            }
            return false;
        }

        private static void Aquarium(PieceBrush s)
        {
            float w = s.w, z = s.z, h = s.h;
            s.Box(-w, w, 0f, 0.66f, -z, z - 0.02f, s.main);
            s.Fronts(-w, w, 0.02f, 0.65f, z - 0.02f, 2, 1, s.main.Shade(1.2f), true);
            Look water = s.on ? new Look(96, 176, 214) : new Look(58, 96, 116, RoomSkin.Metal);
            // The water is its back wall: fish and plants stand in front of it, between the edges of the glass.
            if (s.on) s.Glow(-w + 0.02f, w - 0.02f, 0.68f, h - 0.09f, -z + 0.01f, -z + 0.02f, water);
            else s.Box(-w + 0.02f, w - 0.02f, 0.68f, h - 0.09f, -z + 0.01f, -z + 0.02f, water);
            s.Box(-w + 0.02f, w - 0.02f, 0.66f, 0.72f, -z + 0.02f, z - 0.02f, new Look(214, 190, 140));
            for (int i = 0; i < 9; i++)
            {
                float x = -w + 0.12f + i * 0.12f;
                for (int n = 0; n < 3; n++)
                {
                    s.Blade(new Vector3(x, 0.72f, -0.1f + i % 3 * 0.06f), i * 1.9f + n * 2.1f, 0.07f, 0.014f, 0.2f + 0.05f * (i % 3), -0.1f, new Look(70, 150, 84).Shade(0.85f + n * 0.12f));
                }
            }
            s.Ball(0.3f, 0.75f, 0.02f, 0.07f, new Look(128, 124, 118), 7);
            for (int i = 0; i < 7; i++)
            {
                float x = -w + 0.2f + i * 0.14f;
                float y = 0.84f + (i * 53 % 7) * 0.045f;
                float at = -0.08f + i % 3 * 0.08f;
                Look fish = i % 3 == 0 ? new Look(255, 140, 40) : i % 3 == 1 ? new Look(250, 220, 80) : new Look(120, 130, 240);
                float way = i % 2 == 0 ? 1f : -1f;
                for (int face = -1; face <= 1; face += 2)
                {
                    SurfaceKind before = s.k.mesh.Kind;
                    s.k.Use(fish);
                    if (s.on) s.k.mesh.Kind = SurfaceKind.Lit;
                    s.k.mesh.Face(new Vector3(x - way * 0.03f, y, at), new Vector3(x, y - 0.018f, at), new Vector3(x + way * 0.035f, y, at), new Vector3(x, y + 0.018f, at), Vector3.forward * face, fish.colour);
                    s.k.mesh.Triangle(new Vector3(x - way * 0.025f, y, at), new Vector3(x - way * 0.05f, y - 0.015f, at), new Vector3(x - way * 0.05f, y + 0.015f, at), Vector3.forward * face, fish.colour);
                    s.k.mesh.Kind = before;
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (w - 0.01f);
                float at = i < 2 ? -z + 0.01f : z - 0.03f;
                s.Box(x - 0.01f, x + 0.01f, 0.66f, h - 0.08f, at - 0.01f, at + 0.01f, RoomKit.Black);
            }
            s.Box(-w, w, h - 0.09f, h, -z, z - 0.02f, s.main);
        }
    }
}
