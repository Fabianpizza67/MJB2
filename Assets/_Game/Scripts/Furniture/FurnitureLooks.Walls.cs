using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>Things for the wall, rugs with a picture, and small things for on a table.</summary>
    public static partial class FurnitureLooks
    {
        private static bool Walls(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            long picture = s.p != null ? s.p.picture : 0;
            switch (s.d.id)
            {
                case "f_frame_small":
                case "f_frame":
                case "f_frame_gold":
                {
                    float edge = w - s.d.pictureWidth * 0.5f;
                    bool gold = s.d.id == "f_frame_gold";
                    for (int i = 0; i < (gold ? 2 : 1); i++)
                    {
                        // The golden one has a second, higher strip.
                        float a = i * edge * 0.45f;
                        float front = z - (gold ? 0.035f - i * 0.02f : 0f);
                        s.Box(-w + a, w - a, h - edge, h - a, -z, front, s.main.Shade(1f + i * 0.1f), Faces.Back);
                        s.Box(-w + a, w - a, a, edge, -z, front, s.main.Shade(1f + i * 0.1f), Faces.Back);
                        s.Box(-w + a, -w + edge, edge, h - edge, -z, front, s.main.Shade(0.95f + i * 0.1f), Faces.Back);
                        s.Box(w - edge, w - a, edge, h - edge, -z, front, s.main.Shade(0.95f + i * 0.1f), Faces.Back);
                    }
                    s.Box(-w + edge, w - edge, edge, h - edge, -z, -z + 0.01f, new Look(232, 228, 216), Faces.Back);
                    k.Picture(picture, -w + edge, w - edge, edge, h - edge, -z + 0.0115f);
                    return true;
                }
                case "f_poster":
                case "f_canvas_big":
                    s.Box(-w, w, 0f, h, -z, z, s.main, Faces.Back);
                    k.Picture(picture, -s.d.pictureWidth * 0.5f, s.d.pictureWidth * 0.5f, 0.01f, 0.01f + s.d.pictureHeight, z + 0.0015f);
                    return true;
                case "f_rug_picture":
                case "f_rug_picture_big":
                {
                    s.Box(-w, w, 0.012f, 0.024f, -z, z, s.main, Faces.Bottom);
                    float a = s.d.pictureWidth * 0.5f;
                    float b = s.d.pictureHeight * 0.5f;
                    k.PictureFlat(picture, -a, a, -b, b, 0.0255f);
                    return true;
                }
                case "f_mirror_round":
                {
                    const int sides = 24;
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        float b = (i + 1) * Mathf.PI * 2f / sides;
                        Vector3 P(float t, float r, float at) => new Vector3(Mathf.Cos(t) * r, h * 0.5f + Mathf.Sin(t) * r, at);
                        Vector3 way = P(a, 1f, 0f) + P(b, 1f, 0f) - Vector3.up * h;
                        k.Use(s.main);
                        k.mesh.Face(P(a, w, -z), P(b, w, -z), P(b, w, z), P(a, w, z), way, s.main.colour);
                        k.mesh.Face(P(a, w, z), P(b, w, z), P(b, w - 0.03f, z), P(a, w - 0.03f, z), Vector3.forward, s.main.Shade(1.1f).colour);
                        k.Use(new Color32(176, 202, 210, 0));
                        float high = (Mathf.Sin(a) + 1f) * 0.5f;
                        k.mesh.Triangle(new Vector3(0f, h * 0.5f, z - 0.01f), P(a, w - 0.03f, z - 0.01f), P(b, w - 0.03f, z - 0.01f), Vector3.forward, Color32.Lerp(new Color32(146, 168, 178, 0), new Color32(214, 226, 232, 0), high));
                    }
                    return true;
                }
                case "f_wall_clock":
                    k.Clock(0f, h * 0.5f, -z, 0f);
                    return true;
                case "f_shelf":
                    s.Soft(-w, w, 0.015f, h, -z, z, 0.01f, s.main);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.14f) - 0.012f, i * (w - 0.14f) + 0.012f, -0.12f, 0.015f, -z, -z + 0.015f, s.metal);
                        s.Bar(new Vector3(i * (w - 0.14f), -0.11f, -z + 0.01f), new Vector3(i * (w - 0.14f), 0.01f, z - 0.05f), 0.007f, s.metal);
                    }
                    return true;
                case "f_shelf_double":
                    for (int i = 0; i < 2; i++)
                    {
                        float y = s.d.levels[i];
                        s.Box(-w, w, y - 0.03f, y, -z, z, s.main);
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.1f) - 0.01f, i * (w - 0.1f) + 0.01f, 0f, h, -z + 0.01f, -z + 0.03f, s.metal);
                        s.Box(i * (w - 0.1f) - 0.01f, i * (w - 0.1f) + 0.01f, 0f, h, z - 0.03f, z - 0.01f, s.metal);
                    }
                    return true;
                case "f_curtains":
                    s.Bar(new Vector3(-w, h - 0.03f, 0f), new Vector3(w, h - 0.03f, 0f), 0.013f, s.metal);
                    s.Ball(-w + 0.02f, h - 0.03f, 0f, 0.03f, s.metal, 8);
                    s.Ball(w - 0.02f, h - 0.03f, 0f, 0.03f, s.metal, 8);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Open they hang at the sides, shut they cover everything.
                        float wide = s.on ? 0.32f : w - 0.04f;
                        int folds = s.on ? 6 : 11;
                        for (int i = 0; i < folds; i++)
                        {
                            float a = side * (w - 0.03f - i * wide / folds);
                            float b = side * (w - 0.03f - (i + 1) * wide / folds);
                            float front = i % 2 == 0 ? 0.035f : -0.02f;
                            float other = i % 2 == 0 ? -0.02f : 0.035f;
                            Look cloth = s.main.Shade(i % 2 == 0 ? 1.05f : 0.88f);
                            k.Use(cloth);
                            for (int face = -1; face <= 1; face += 2)
                            {
                                k.mesh.Face(new Vector3(a, 0.01f, front), new Vector3(b, 0.01f, other), new Vector3(b, h - 0.04f, other), new Vector3(a, h - 0.04f, front), Vector3.forward * face, cloth.colour);
                            }
                        }
                    }
                    return true;
                case "f_blinds":
                {
                    s.Box(-w, w, h - 0.06f, h, -z, z - 0.01f, s.main.Shade(0.9f));
                    int slats = 24;
                    float low = s.on ? h - 0.28f : 0.02f;
                    for (int i = 0; i < slats; i++)
                    {
                        float y = Mathf.Lerp(h - 0.07f, low, (i + 1f) / slats);
                        s.Box(-w + 0.01f, w - 0.01f, y, y + (s.on ? 0.005f : 0.068f), -0.012f, s.on ? 0.02f : -0.004f, s.main.Shade(i % 2 == 0 ? 1f : 0.95f), Faces.Back);
                    }
                    s.Box(-w, w, low - 0.02f, low, -0.014f, 0.018f, s.main.Shade(0.9f));
                    s.Box(w - 0.1f, w - 0.095f, low - 0.1f, h - 0.06f, 0.02f, 0.025f, RoomKit.White);
                    return true;
                }
                case "f_coat_rack":
                    s.Soft(-w, w, h - 0.12f, h, -z, -z + 0.025f, 0.01f, s.main);
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -w + 0.1f + i * 0.175f;
                        s.Bar(new Vector3(x, h - 0.07f, -z + 0.02f), new Vector3(x, h - 0.05f, z - 0.05f), 0.01f, s.metal);
                        s.Ball(x, h - 0.045f, z - 0.05f, 0.016f, s.metal, 7);
                    }
                    s.Soft(-w + 0.03f, -w + 0.17f, h - 0.62f, h - 0.06f, -z + 0.05f, z - 0.005f, 0.04f, new Look(70, 92, 116, RoomSkin.Fabric));
                    s.Round(w - 0.1f, h - 0.17f, 0f, 0.1f, 0.05f, 0.11f, new Look(150, 120, 84, RoomSkin.Fabric), 10);
                    return true;
                case "f_pinboard":
                    k.PinBoard(0f, 0f, -z, 0f, s.d.width, h, 7);
                    return true;
                case "f_dartboard":
                    for (int ring = 0; ring < 5; ring++)
                    {
                        float r = w * (1f - ring * 0.19f);
                        float at = -z + 0.03f + ring * 0.0015f;
                        for (int i = 0; i < 20; i++)
                        {
                            float a = (i - 0.5f) * 0.314159f;
                            float b = (i + 0.5f) * 0.314159f;
                            bool odd = i % 2 == 1;
                            Look c = ring == 0 ? s.main : ring == 4 ? new Look(190, 44, 40) : ring % 2 == 1 ? (odd ? new Look(44, 130, 70) : new Look(190, 44, 40)) : odd ? new Look(232, 222, 190) : new Look(34, 34, 36);
                            k.Use(c);
                            k.mesh.Triangle(new Vector3(0f, h * 0.5f, at), new Vector3(Mathf.Cos(a) * r, h * 0.5f + Mathf.Sin(a) * r, at), new Vector3(Mathf.Cos(b) * r, h * 0.5f + Mathf.Sin(b) * r, at), Vector3.forward, c.colour);
                            if (ring == 0)
                            {
                                Vector3 way = new Vector3(Mathf.Cos(a + 0.157f), Mathf.Sin(a + 0.157f), 0f);
                                k.mesh.Face(new Vector3(Mathf.Cos(a) * r, h * 0.5f + Mathf.Sin(a) * r, -z), new Vector3(Mathf.Cos(b) * r, h * 0.5f + Mathf.Sin(b) * r, -z), new Vector3(Mathf.Cos(b) * r, h * 0.5f + Mathf.Sin(b) * r, at), new Vector3(Mathf.Cos(a) * r, h * 0.5f + Mathf.Sin(a) * r, at), way, c.colour);
                            }
                        }
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 tip = new Vector3(-0.05f + i * 0.06f, h * 0.5f + 0.1f - i * 0.05f, -z + 0.035f);
                        s.Bar(tip, tip + new Vector3(0.006f, 0.01f, 0.1f), 0.004f, RoomKit.Chrome);
                        s.Bar(tip + new Vector3(0.006f, 0.01f, 0.09f), tip + new Vector3(0.008f, 0.014f, 0.13f), 0.012f, new Look(220, 90, 60));
                    }
                    return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- small things

        private static bool SmallThings(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_vase":
                    k.Vase(0f, 0f, 0f, s.main, new Look(236, 120, 90));
                    return true;
                case "f_fruit_bowl":
                    s.Round(0f, 0f, 0f, 0.07f, w, 0.08f, s.main, 16, false, false, true);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 1.05f;
                        float r = i == 6 ? 0f : 0.085f;
                        Look fruit = i % 3 == 0 ? new Look(206, 62, 50) : i % 3 == 1 ? new Look(240, 170, 52) : new Look(140, 180, 70);
                        s.Ball(Mathf.Cos(a) * r, i == 6 ? 0.115f : 0.075f, Mathf.Sin(a) * r, 0.042f, fruit, 8);
                    }
                    return true;
                case "f_books":
                    for (int i = 0; i < 5; i++)
                    {
                        float turn = (i * 37 % 20 - 10) * 1.2f;
                        k.Begin(0f, i * 0.034f, 0f, turn);
                        Look cover = i == 2 ? s.main : new Look((byte)(70 + i * 41 % 140), (byte)(84 + i * 67 % 110), (byte)(90 + i * 29 % 120));
                        s.Box(-0.13f + i * 0.006f, 0.13f - i * 0.006f, 0f, 0.032f, -0.095f, 0.095f, cover, Faces.Right);
                        s.Box(-0.12f, 0.126f - i * 0.006f, 0.005f, 0.027f, -0.09f, 0.09f, new Look(238, 232, 214), Faces.Left);
                        k.End();
                    }
                    return true;
                case "f_statue":
                    s.Box(-0.07f, 0.07f, 0f, 0.05f, -0.07f, 0.07f, s.dark);
                    Figure(s, 0.05f, (h - 0.05f) / 1.75f);
                    return true;
                case "f_globe":
                    s.Round(0f, 0f, 0f, 0.1f, 0.08f, 0.025f, s.wood, 14);
                    s.Round(0f, 0.025f, 0f, 0.012f, 0.012f, 0.07f, RoomKit.Brass, 6, false);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = -1.2f + i * 0.28f;
                        float b = a + 0.28f;
                        s.Bar(new Vector3(-Mathf.Cos(a) * 0.15f, 0.25f + Mathf.Sin(a) * 0.15f, 0f), new Vector3(-Mathf.Cos(b) * 0.15f, 0.25f + Mathf.Sin(b) * 0.15f, 0f), 0.006f, RoomKit.Brass);
                    }
                    s.Ball(0f, 0.25f, 0f, 0.135f, s.main, 16);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 1.1f;
                        Vector3 way = new Vector3(Mathf.Cos(a), 0.2f + 0.6f * Mathf.Sin(i * 2.2f), Mathf.Sin(a)).normalized;
                        s.Ball(way.x * 0.105f, 0.25f + way.y * 0.105f, way.z * 0.105f, 0.036f, new Look(112, 156, 86), 7);
                    }
                    return true;
                case "f_photo":
                {
                    float edge = w - s.d.pictureWidth * 0.5f;
                    s.Box(-w, w, 0f, h, 0.01f, 0.03f, s.main, Faces.Back);
                    s.Box(-w, w, h - edge, h, 0.03f, 0.036f, s.main.Shade(1.1f), Faces.Back);
                    s.Box(-w, w, 0f, edge, 0.03f, 0.036f, s.main.Shade(1.1f), Faces.Back);
                    s.Box(-w, -w + edge, edge, h - edge, 0.03f, 0.036f, s.main, Faces.Back);
                    s.Box(w - edge, w, edge, h - edge, 0.03f, 0.036f, s.main, Faces.Back);
                    s.Box(-w + edge, w - edge, edge, h - edge, 0.03f, 0.031f, new Look(232, 228, 216), Faces.Back);
                    k.Picture(s.p != null ? s.p.picture : 0, -w + edge, w - edge, edge, h - edge, 0.0325f);
                    s.Bar(new Vector3(0f, h * 0.7f, 0.01f), new Vector3(0f, 0f, -z), 0.008f, s.main);
                    return true;
                }
                case "f_tea_set":
                    s.Soft(-w, w, 0f, 0.015f, -z, z, 0.008f, s.wood);
                    s.Round(-0.07f, 0.015f, 0f, 0.05f, 0.072f, 0.06f, s.main, 12, false);
                    s.Round(-0.07f, 0.075f, 0f, 0.072f, 0.03f, 0.045f, s.main, 12);
                    s.Ball(-0.07f, 0.13f, 0f, 0.012f, s.main, 7);
                    s.Bar(new Vector3(-0.005f, 0.06f, 0f), new Vector3(0.04f, 0.11f, 0f), 0.009f, s.main);
                    s.Bar(new Vector3(-0.13f, 0.05f, 0f), new Vector3(-0.16f, 0.09f, 0f), 0.006f, s.main);
                    for (int i = 0; i < 2; i++)
                    {
                        float at = i == 0 ? -0.06f : 0.06f;
                        s.Round(0.11f, 0.015f, at, 0.05f, 0.055f, 0.006f, s.main, 12);
                        s.Round(0.11f, 0.02f, at, 0.022f, 0.036f, 0.045f, s.main, 10, false, false, true);
                        s.Round(0.11f, 0.05f, at, 0.031f, 0.031f, 0.002f, new Look(150, 92, 44), 10);
                    }
                    return true;
                case "f_chess":
                    s.Box(-w, w, 0f, 0.025f, -z, z, s.main);
                    for (int i = 0; i < 64; i++)
                    {
                        if ((i % 8 + i / 8) % 2 == 0)
                        {
                            float a = -0.176f + i % 8 * 0.044f;
                            float b = -0.176f + i / 8 * 0.044f;
                            s.Box(a, a + 0.044f, 0.025f, 0.0265f, b, b + 0.044f, new Look(232, 214, 176), Faces.Bottom | Faces.Sides);
                        }
                    }
                    for (int i = 0; i < 14; i++)
                    {
                        bool white = i < 7;
                        float a = -0.154f + (i % 7) * 0.044f;
                        float b = (white ? -0.154f : 0.154f) + (i % 7 == 3 ? (white ? 0.088f : -0.088f) : 0f);
                        float high = i % 3 == 0 ? 0.075f : 0.05f;
                        Look piece = white ? new Look(240, 230, 206) : new Look(50, 40, 36);
                        s.Round(a, 0.026f, b, 0.014f, 0.006f, high, piece, 7);
                        s.Ball(a, 0.03f + high, b, 0.01f, piece, 6);
                    }
                    return true;
                case "f_coffee_machine":
                    s.Soft(-w, w, 0f, 0.05f, -z, z, 0.015f, s.main);
                    s.Soft(-w, w, 0.05f, h - 0.02f, -z, 0f, 0.02f, s.main);
                    s.Soft(-w, w, 0.24f, h, -z, z - 0.04f, 0.02f, s.main.Shade(1.1f));
                    s.Box(-0.03f, 0.03f, 0.19f, 0.24f, 0.05f, 0.1f, RoomKit.Chrome);
                    k.Mug(0f, 0.052f, 0.08f, PieceBrush.Ceramic);
                    s.Glow(0.07f, 0.1f, 0.3f, 0.33f, z - 0.04f, z - 0.037f, new Look(120, 220, 150));
                    return true;
                case "f_microwave":
                    s.Soft(-w, w, 0.01f, h, -z, z - 0.015f, 0.01f, s.main);
                    s.Box(-w + 0.02f, w - 0.13f, 0.04f, h - 0.03f, z - 0.015f, z - 0.005f, s.on ? new Look(214, 168, 84) : new Look(28, 30, 34, RoomSkin.Metal), Faces.Back);
                    s.Box(w - 0.15f, w - 0.137f, 0.05f, h - 0.04f, z - 0.015f, z + 0.005f, RoomKit.Chrome, Faces.Back);
                    s.Glow(w - 0.11f, w - 0.03f, h - 0.08f, h - 0.045f, z - 0.015f, z - 0.012f, new Look(100, 230, 190));
                    for (int i = 0; i < 9; i++)
                    {
                        s.Box(w - 0.105f + i % 3 * 0.027f, w - 0.085f + i % 3 * 0.027f, 0.05f + i / 3 * 0.035f, 0.073f + i / 3 * 0.035f, z - 0.015f, z - 0.011f, new Look(120, 124, 130), Faces.Back);
                    }
                    return true;
                case "f_trophy":
                    s.Box(-0.055f, 0.055f, 0f, 0.06f, -0.055f, 0.055f, RoomKit.DarkWood);
                    s.Box(-0.035f, 0.035f, 0.015f, 0.045f, 0.055f, 0.057f, RoomKit.Brass, Faces.Back);
                    s.Round(0f, 0.06f, 0f, 0.035f, 0.01f, 0.05f, s.main, 12, false);
                    s.Round(0f, 0.11f, 0f, 0.012f, 0.066f, 0.1f, s.main, 14, false);
                    s.Round(0f, 0.21f, 0f, 0.066f, 0.072f, h - 0.21f, s.main, 14, false, false, true);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Bar(new Vector3(i * 0.066f, h - 0.03f, 0f), new Vector3(i * 0.087f, h - 0.07f, 0f), 0.006f, s.main);
                        s.Bar(new Vector3(i * 0.087f, h - 0.07f, 0f), new Vector3(i * 0.05f, 0.18f, 0f), 0.006f, s.main);
                    }
                    return true;
                case "f_model_ship":
                    s.Box(-0.13f, 0.13f, 0f, 0.015f, -0.045f, 0.045f, RoomKit.DarkWood);
                    s.Box(-0.08f, -0.07f, 0.015f, 0.05f, -0.02f, 0.02f, RoomKit.Brass);
                    s.Box(0.07f, 0.08f, 0.015f, 0.05f, -0.02f, 0.02f, RoomKit.Brass);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        k.Use(s.main);
                        k.mesh.Face(new Vector3(-0.16f, 0.045f, 0f), new Vector3(0.13f, 0.045f, 0f), new Vector3(0.2f, 0.115f, 0f), new Vector3(0.1f, 0.1f, i * 0.045f), new Vector3(0.3f, -0.3f, i), s.main.colour);
                        k.mesh.Face(new Vector3(-0.16f, 0.045f, 0f), new Vector3(0.13f, 0.045f, 0f), new Vector3(0.1f, 0.1f, i * 0.045f), new Vector3(-0.19f, 0.11f, i * 0.04f), new Vector3(0f, -0.4f, i), s.main.Shade(1.1f).colour);
                    }
                    k.Use(s.wood);
                    k.mesh.Face(new Vector3(-0.19f, 0.1f, -0.04f), new Vector3(0.1f, 0.095f, -0.045f), new Vector3(0.1f, 0.095f, 0.045f), new Vector3(-0.19f, 0.1f, 0.04f), Vector3.up, s.wood.colour);
                    k.mesh.Triangle(new Vector3(0.1f, 0.095f, -0.045f), new Vector3(0.2f, 0.115f, 0f), new Vector3(0.1f, 0.095f, 0.045f), Vector3.up, s.wood.colour);
                    k.mesh.Face(new Vector3(-0.19f, 0.11f, -0.04f), new Vector3(-0.19f, 0.11f, 0.04f), new Vector3(-0.16f, 0.045f, 0f), new Vector3(-0.16f, 0.045f, 0f), Vector3.left, s.main.colour);
                    for (int i = 0; i < 3; i++)
                    {
                        float x = -0.12f + i * 0.1f;
                        float top = h - 0.03f - Mathf.Abs(i - 1) * 0.05f;
                        s.Bar(new Vector3(x, 0.09f, 0f), new Vector3(x, top, 0f), 0.004f, RoomKit.DarkWood);
                        Look sail = new Look(238, 230, 208, RoomSkin.Fabric);
                        for (int n = 0; n < 2; n++)
                        {
                            float y = 0.15f + n * (top - 0.16f) * 0.5f;
                            k.Use(sail);
                            for (int face = -1; face <= 1; face += 2)
                            {
                                k.mesh.Face(new Vector3(x + 0.006f, y, -0.055f), new Vector3(x + 0.006f, y, 0.055f), new Vector3(x + 0.02f, y + (top - 0.18f) * 0.45f, 0.045f), new Vector3(x + 0.02f, y + (top - 0.18f) * 0.45f, -0.045f), Vector3.right * face, sail.colour);
                            }
                        }
                    }
                    return true;
                case "f_radio":
                    s.Soft(-w, w, 0.01f, h - 0.04f, -z, z - 0.01f, 0.025f, s.main);
                    s.Box(-w + 0.02f, 0.03f, 0.04f, h - 0.07f, z - 0.01f, z - 0.004f, new Look(200, 184, 150, RoomSkin.Fabric), Faces.Back);
                    s.Box(0.045f, w - 0.02f, 0.12f, h - 0.07f, z - 0.01f, z - 0.005f, new Look(244, 232, 196), Faces.Back);
                    s.Box(0.09f, 0.093f, 0.12f, h - 0.07f, z - 0.005f, z - 0.003f, new Look(200, 50, 40), Faces.Back);
                    for (int i = 0; i < 2; i++)
                    {
                        s.Box(0.06f + i * 0.05f, 0.09f + i * 0.05f, 0.05f, 0.08f, z - 0.01f, z + 0.005f, RoomKit.Brass, Faces.Back);
                    }
                    s.Bar(new Vector3(-w + 0.04f, h - 0.02f, 0f), new Vector3(w - 0.04f, h - 0.02f, 0f), 0.008f, RoomKit.DarkWood);
                    if (s.p != null && s.p.tune > 0)
                    {
                        s.Glow(0.05f, w - 0.025f, 0.125f, 0.135f, z - 0.005f, z - 0.003f, new Look(255, 190, 90));
                    }
                    return true;
            }
            return false;
        }

        /// <summary>A figure of stone: somebody with a cloth around them, 1.75 high times the scale.</summary>
        private static void Figure(PieceBrush s, float y, float scale)
        {
            float u = scale;
            Look stone = s.main;
            s.Round(0f, y, 0f, 0.2f * u, 0.15f * u, 0.55f * u, stone, 12, false);
            s.Round(0f, y + 0.55f * u, 0f, 0.15f * u, 0.16f * u, 0.3f * u, stone.Shade(1.03f), 12, false);
            s.Round(0f, y + 0.85f * u, 0f, 0.16f * u, 0.12f * u, 0.2f * u, stone, 12, false);
            s.Round(0f, y + 1.05f * u, 0f, 0.12f * u, 0.19f * u, 0.27f * u, stone.Shade(1.03f), 12, false);
            s.Round(0f, y + 1.32f * u, 0f, 0.19f * u, 0.05f * u, 0.1f * u, stone, 12);
            s.Round(0f, y + 1.4f * u, 0f, 0.05f * u, 0.05f * u, 0.09f * u, stone, 8, false);
            s.Ball(0f, y + 1.6f * u, 0.01f * u, 0.115f * u, stone.Shade(1.04f), 12);
            s.Ball(0f, y + 1.64f * u, -0.035f * u, 0.11f * u, stone.Shade(0.9f), 10);
            s.Bar(new Vector3(0.18f, 1.34f, 0f) * u + Vector3.up * y, new Vector3(0.27f, 1.08f, 0.05f) * u + Vector3.up * y, 0.045f * u, stone);
            s.Bar(new Vector3(0.27f, 1.09f, 0.05f) * u + Vector3.up * y, new Vector3(0.1f, 0.98f, 0.18f) * u + Vector3.up * y, 0.04f * u, stone);
            s.Bar(new Vector3(-0.18f, 1.34f, 0f) * u + Vector3.up * y, new Vector3(-0.26f, 1.06f, -0.03f) * u + Vector3.up * y, 0.045f * u, stone);
            s.Bar(new Vector3(-0.26f, 1.07f, -0.03f) * u + Vector3.up * y, new Vector3(-0.24f, 0.8f, 0.04f) * u + Vector3.up * y, 0.038f * u, stone);
            for (int i = 0; i < 8; i++)
            {
                // Folds in the cloth.
                float a = i * 0.785f;
                s.Bar(new Vector3(Mathf.Cos(a) * 0.19f, 0.02f, Mathf.Sin(a) * 0.19f) * u + Vector3.up * y, new Vector3(Mathf.Cos(a + 0.25f) * 0.145f, 0.8f, Mathf.Sin(a + 0.25f) * 0.145f) * u + Vector3.up * y, 0.018f * u, stone.Shade(0.93f));
            }
        }
    }
}
