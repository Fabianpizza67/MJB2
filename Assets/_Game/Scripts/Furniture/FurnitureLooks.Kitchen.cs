using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>Kitchen, dining room and bathroom.</summary>
    public static partial class FurnitureLooks
    {
        private static readonly Look Stone = new Look(216, 212, 204, RoomSkin.Marble);

        private static bool Kitchen(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_kitchen_unit":
                case "f_kitchen_sink":
                    s.Box(-w + 0.01f, w - 0.01f, 0f, 0.1f, -z, z - 0.08f, RoomKit.Black);
                    s.Box(-w, w, 0.1f, h - 0.04f, -z, z - 0.03f, s.main);
                    s.Fronts(-w, w, 0.1f, 0.66f, z - 0.03f, 2, 1, s.main, true);
                    s.Fronts(-w, w, 0.66f, h - 0.04f, z - 0.03f, 2, 1, s.main);
                    s.Soft(-w, w, h - 0.04f, h, -z, z, 0.01f, Stone);
                    if (s.d.id == "f_kitchen_sink")
                    {
                        s.Box(-0.28f, 0.28f, h, h + 0.004f, -0.17f, 0.2f, RoomKit.Chrome, Faces.Bottom);
                        s.Box(-0.25f, 0.25f, h + 0.004f, h + 0.006f, -0.14f, 0.17f, new Look(104, 110, 114, RoomSkin.Metal), Faces.Bottom);
                        s.Round(0f, h, -0.22f, 0.018f, 0.014f, 0.24f, RoomKit.Chrome, 8);
                        s.Bar(new Vector3(0f, h + 0.23f, -0.22f), new Vector3(0f, h + 0.22f, -0.04f), 0.011f, RoomKit.Chrome);
                    }
                    return true;
                case "f_cooker":
                    s.Box(-w, w, 0.04f, h - 0.02f, -z, z - 0.03f, s.main);
                    s.Box(-w + 0.05f, w - 0.05f, 0.2f, 0.66f, z - 0.03f, z - 0.012f, RoomKit.Black, Faces.Back);
                    s.Box(-w + 0.1f, w - 0.1f, 0.28f, 0.58f, z - 0.012f, z - 0.008f, s.on ? new Look(196, 110, 44) : new Look(58, 62, 66), Faces.Back);
                    s.Bar(new Vector3(-w + 0.08f, 0.69f, z - 0.005f), new Vector3(w - 0.08f, 0.69f, z - 0.005f), 0.01f, RoomKit.Chrome);
                    for (int i = 0; i < 5; i++)
                    {
                        s.Box(-0.22f + i * 0.11f - 0.016f, -0.22f + i * 0.11f + 0.016f, 0.79f, 0.822f, z - 0.03f, z - 0.005f, RoomKit.Black, Faces.Back);
                    }
                    s.Box(-w, w, h - 0.02f, h, -z, z, new Look(34, 34, 38, RoomSkin.Metal));
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? -0.15f : 0.15f;
                        float at = i < 2 ? -0.14f : 0.14f;
                        s.Round(x, h, at, 0.085f, 0.085f, 0.004f, s.on && i == 1 ? new Look(224, 74, 34) : new Look(66, 66, 70), 14, true, s.on && i == 1);
                    }
                    s.Round(0.15f, h + 0.004f, -0.14f, 0.1f, 0.1f, 0.11f, RoomKit.Steel, 14, false);
                    s.Round(0.15f, h + 0.11f, -0.14f, 0.104f, 0.02f, 0.025f, RoomKit.Steel, 14);
                    return true;
                case "f_dishwasher":
                    s.Box(-w, w, 0.08f, h, -z, z - 0.03f, s.main);
                    s.Box(-w + 0.008f, w - 0.008f, 0.1f, 0.74f, z - 0.03f, z - 0.01f, s.main.Shade(1.05f), Faces.Back);
                    s.Box(-w + 0.008f, w - 0.008f, 0.75f, h - 0.01f, z - 0.03f, z - 0.015f, RoomKit.Black, Faces.Back);
                    s.Bar(new Vector3(-w + 0.08f, 0.7f, z - 0.002f), new Vector3(w - 0.08f, 0.7f, z - 0.002f), 0.009f, RoomKit.Chrome);
                    s.Glow(0.16f, 0.22f, 0.79f, 0.82f, z - 0.015f, z - 0.012f, new Look(120, 220, 160));
                    return true;
                case "f_kitchen_island":
                    s.Box(-w + 0.1f, w - 0.1f, 0f, 0.1f, -z + 0.1f, z - 0.2f, RoomKit.Black);
                    s.Box(-w + 0.04f, w - 0.04f, 0.1f, h - 0.05f, -z + 0.04f, z - 0.25f, s.main);
                    s.Fronts(-w + 0.04f, w - 0.04f, 0.1f, h - 0.05f, z - 0.25f, 3, 1, s.main.Shade(1.06f), true);
                    s.Soft(-w, w, h - 0.05f, h, -z, z, 0.015f, Stone);
                    return true;
                case "f_wall_cabinet":
                    s.Box(-w, w, 0f, h, -z, z - 0.02f, s.main);
                    s.Fronts(-w, w, 0f, h, z - 0.02f, 2, 1, s.main.Shade(1.03f), true);
                    return true;
                case "f_fridge_big":
                    s.Box(-w, w, 0.03f, h, -z, z - 0.06f, s.main.Shade(0.8f));
                    for (int i = 0; i < 2; i++)
                    {
                        float a = i == 0 ? -w : 0.004f;
                        s.Soft(a, a + w - 0.004f, 0.62f, h, z - 0.06f, z - 0.015f, 0.01f, s.main);
                        s.Bar(new Vector3(i == 0 ? -0.05f : 0.05f, 0.85f, z), new Vector3(i == 0 ? -0.05f : 0.05f, h - 0.25f, z), 0.011f, RoomKit.Chrome);
                    }
                    s.Soft(-w, w, 0.05f, 0.61f, z - 0.06f, z - 0.015f, 0.01f, s.main);
                    s.Bar(new Vector3(-w + 0.15f, 0.54f, z), new Vector3(w - 0.15f, 0.54f, z), 0.011f, RoomKit.Chrome);
                    s.Box(-w + 0.12f, -0.14f, 1.1f, 1.45f, z - 0.016f, z - 0.01f, RoomKit.Black, Faces.Back);
                    return true;
                case "f_fridge_small":
                    s.Soft(-w, w, 0.03f, h, -z, z - 0.05f, 0.03f, s.main);
                    s.Soft(-w, w, 0.06f, h - 0.02f, z - 0.05f, z - 0.01f, 0.03f, s.main.Shade(1.06f));
                    s.Box(-w + 0.06f, -w + 0.09f, 0.5f, 0.72f, z - 0.01f, z + 0.01f, RoomKit.Chrome, Faces.Back);
                    return true;
                case "f_bar_stool":
                    k.Stool(0f, 0f, 0f, h, s.main);
                    return true;
                case "f_chair_modern":
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? -1f : 1f;
                        float at = i < 2 ? -1f : 1f;
                        s.Bar(new Vector3(x * 0.21f, 0f, at * 0.21f), new Vector3(x * 0.1f, 0.42f, at * 0.1f), 0.014f, s.wood);
                    }
                    s.Soft(-w + 0.02f, w - 0.02f, 0.42f, 0.47f, -0.2f, z - 0.03f, 0.03f, s.main);
                    s.Soft(-w + 0.03f, w - 0.03f, 0.44f, h, -z + 0.01f, -0.17f, 0.045f, s.main.Shade(1.04f));
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Soft(i * (w - 0.035f) - 0.025f, i * (w - 0.035f) + 0.025f, 0.43f, 0.62f, -0.2f, 0.06f, 0.02f, s.main);
                    }
                    return true;
                case "f_chair_metal":
                    s.Legs(0.04f, 0.44f, s.main, 0.016f);
                    s.Soft(-w + 0.02f, w - 0.02f, 0.44f, 0.46f, -z + 0.03f, z - 0.02f, 0.01f, s.main);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Bar(new Vector3(i * (w - 0.04f), 0.44f, -z + 0.04f), new Vector3(i * (w - 0.06f), h, -z + 0.01f), 0.013f, s.main);
                    }
                    s.Box(-w + 0.06f, w - 0.06f, h - 0.03f, h, -z, -z + 0.025f, s.main);
                    s.Box(-0.06f, 0.06f, 0.46f, h - 0.03f, -z + 0.01f, -z + 0.022f, s.main.Shade(0.9f));
                    return true;
                case "f_chair_velvet":
                    s.Legs(0.08f, 0.38f, RoomKit.Brass, 0.014f);
                    s.Soft(-w + 0.03f, w - 0.03f, 0.37f, 0.48f, -z + 0.1f, z - 0.02f, 0.05f, s.main);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.Lerp(-1.25f, 1.25f, i / 6f);
                        s.Round(Mathf.Sin(a) * (w - 0.05f), 0.42f, 0.02f - Mathf.Cos(a) * (z - 0.07f), 0.045f, 0.05f, h - 0.44f - 0.04f * Mathf.Abs(i - 3), s.main.Shade(i % 2 == 0 ? 1.05f : 0.95f), 8);
                    }
                    return true;
                case "f_table_round":
                    k.RoundTable(0f, 0f, 0f, w, s.main);
                    return true;
                case "f_table_long":
                    s.Soft(-w, w, h - 0.05f, h, -z, z, 0.012f, s.main);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        float x = i * (w - 0.38f);
                        s.Box(x - 0.05f, x + 0.05f, 0f, 0.06f, -z + 0.12f, z - 0.12f, s.dark);
                        s.Bar(new Vector3(x, 0.05f, -z + 0.16f), new Vector3(x, h - 0.05f, z - 0.2f), 0.035f, s.dark);
                        s.Bar(new Vector3(x, 0.05f, z - 0.16f), new Vector3(x, h - 0.05f, -z + 0.2f), 0.035f, s.dark);
                    }
                    s.Box(-w + 0.38f, w - 0.38f, 0.34f, 0.4f, -0.03f, 0.03f, s.dark);
                    return true;
                case "f_table_bar":
                    s.Round(0f, 0f, 0f, 0.26f, 0.06f, 0.04f, s.metal, 14);
                    s.Round(0f, 0.04f, 0f, 0.03f, 0.03f, h - 0.07f, s.metal, 8, false);
                    s.Round(0f, h - 0.03f, 0f, w, w, 0.03f, s.main, 20);
                    return true;
                case "f_trolley":
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 == 0 ? -1f : 1f) * (w - 0.03f);
                        float at = i < 2 ? -z + 0.03f : z - 0.03f;
                        s.Round(x, 0.04f, at, 0.011f, 0.011f, h, s.main, 6);
                        s.Round(x, 0f, at, 0.03f, 0.03f, 0.05f, RoomKit.Black, 8);
                    }
                    s.Box(-w + 0.02f, w - 0.02f, 0.28f, 0.3f, -z + 0.02f, z - 0.02f, s.wood);
                    s.Box(-w + 0.02f, w - 0.02f, h - 0.04f, h - 0.02f, -z + 0.02f, z - 0.02f, s.wood);
                    k.Bottles(0f, 0.3f, 0f, 4, 9);
                    return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- bathroom

        private static bool Bathroom(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_toilet":
                    k.Toilet(0f, 0f, -z, 0f);
                    return true;
                case "f_basin":
                    k.Basin(0f, 0f, -z, 0f, false);
                    return true;
                case "f_basin_double":
                    s.Box(-w, w, 0.2f, 0.76f, -z, z - 0.03f, s.main);
                    s.Fronts(-w, w, 0.2f, 0.76f, z - 0.03f, 2, 2, s.main);
                    s.Legs(0.06f, 0.2f, s.metal);
                    s.Soft(-w, w, 0.76f, 0.8f, -z, z, 0.01f, Stone);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Round(i * 0.32f, 0.8f, 0.03f, 0.13f, 0.2f, 0.08f, PieceBrush.Ceramic, 18, false, false, true);
                        s.Round(i * 0.32f, 0.805f, 0.03f, 0.14f, 0.14f, 0.004f, new Look(206, 212, 212), 16);
                        s.Round(i * 0.32f, 0.8f, -z + 0.06f, 0.015f, 0.012f, 0.17f, RoomKit.Chrome, 8);
                        s.Bar(new Vector3(i * 0.32f, 0.96f, -z + 0.06f), new Vector3(i * 0.32f, 0.955f, -0.04f), 0.01f, RoomKit.Chrome);
                    }
                    return true;
                case "f_bathtub":
                    Tub(s, 0f);
                    s.Box(-w, w, 0f, h - 0.03f, -z, -z + 0.02f, s.main);
                    s.Box(-w, w, 0f, h - 0.03f, z - 0.02f, z, s.main);
                    s.Box(-w, -w + 0.02f, 0f, h - 0.03f, -z, z, s.main);
                    s.Box(w - 0.02f, w, 0f, h - 0.03f, -z, z, s.main);
                    return true;
                case "f_bathtub_feet":
                    for (int i = 0; i < 4; i++)
                    {
                        s.Round((i % 2 == 0 ? -1f : 1f) * 0.24f, 0f, i < 2 ? -z + 0.3f : z - 0.3f, 0.05f, 0.03f, 0.14f, RoomKit.Brass, 8);
                    }
                    Tub(s, 0.12f);
                    return true;
                case "f_shower":
                    k.Shower(0f, 0f, -z + 0.02f, 0f);
                    if (s.on)
                    {
                        Look drop = new Look(190, 220, 232);
                        for (int i = 0; i < 9; i++)
                        {
                            float x = -0.05f + (i % 3 - 1) * 0.045f;
                            float at = -z + 0.35f + (i / 3 - 1) * 0.045f;
                            s.Box(x - 0.003f, x + 0.003f, 0.1f, 1.98f, at - 0.003f, at + 0.003f, drop, Faces.Top | Faces.Bottom);
                        }
                    }
                    return true;
                case "f_washer":
                    k.Washer(0f, 0f, -z, 0f);
                    if (s.on)
                    {
                        s.Glow(0.14f, 0.24f, 0.76f, 0.8f, z - 0.03f, z - 0.026f, new Look(130, 226, 160));
                    }
                    return true;
                case "f_towel_rail":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.02f) - 0.015f, i * (w - 0.02f) + 0.015f, 0f, 0.025f, -z, z, s.main);
                        s.Round(i * (w - 0.02f), 0.02f, 0f, 0.011f, 0.011f, h - 0.02f, s.main, 6);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.35f + i * 0.27f;
                        s.Bar(new Vector3(-w + 0.02f, y, (i - 1) * 0.06f), new Vector3(w - 0.02f, y, (i - 1) * 0.06f), 0.009f, s.main);
                    }
                    s.Soft(-0.25f, 0.05f, 0.42f, h + 0.005f, 0.045f, 0.085f, 0.015f, new Look(104, 156, 160, RoomSkin.Fabric));
                    s.Soft(0.02f, 0.28f, 0.2f, 0.645f, -0.02f, 0.02f, 0.015f, new Look(232, 226, 210, RoomSkin.Fabric));
                    return true;
                case "f_laundry":
                    s.Round(0f, 0f, 0f, 0.15f, 0.19f, h - 0.06f, s.main, 12, false);
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.08f + i * 0.13f;
                        s.Round(0f, y, 0f, 0.155f + y * 0.07f, 0.157f + y * 0.07f, 0.02f, s.dark, 12, false);
                    }
                    s.Round(0f, h - 0.06f, 0f, 0.2f, 0.18f, 0.05f, s.main.Shade(1.1f), 12);
                    return true;
                case "f_bath_cabinet":
                    s.Box(-w, w, 0f, h, -z, z - 0.015f, s.main);
                    for (int i = 0; i < 2; i++)
                    {
                        float a = i == 0 ? -w : 0.004f;
                        s.Box(a, a + w - 0.004f, 0f, h, z - 0.015f, z - 0.004f, s.metal, Faces.Back);
                        s.Mirror(a + 0.012f, a + w - 0.016f, 0.012f, h - 0.012f, z - 0.002f);
                    }
                    return true;
            }
            return false;
        }

        /// <summary>A bath with water in it, a tap at the back.</summary>
        private static void Tub(PieceBrush s, float low)
        {
            float w = s.w, z = s.z, h = s.h;
            CityMesh m = s.k.mesh;
            const int sides = 20;
            Vector3 Point(int i, float grow, float y)
            {
                float a = i * 2f * Mathf.PI / sides;
                float c = Mathf.Cos(a);
                float n = Mathf.Sin(a);
                // Between an oval and a rectangle.
                float r = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 3.2f) + Mathf.Pow(Mathf.Abs(n), 3.2f), 1f / 3.2f);
                return new Vector3(c * r * (w - 0.01f) * grow, y, n * r * (z - 0.01f) * grow);
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 way = Point(i, 1f, 0f) + Point(i + 1, 1f, 0f);
                s.k.Use(s.main);
                m.Face(Point(i, 0.8f, low), Point(i + 1, 0.8f, low), Point(i + 1, 0.98f, h - 0.03f), Point(i, 0.98f, h - 0.03f), way, s.main.colour);
                s.k.Use(PieceBrush.Ceramic);
                m.Face(Point(i, 0.98f, h - 0.03f), Point(i + 1, 0.98f, h - 0.03f), Point(i + 1, 1f, h), Point(i, 1f, h), way, PieceBrush.Ceramic.colour);
                m.Face(Point(i, 1f, h), Point(i + 1, 1f, h), Point(i + 1, 0.87f, h - 0.005f), Point(i, 0.87f, h - 0.005f), Vector3.up, PieceBrush.Ceramic.colour);
                m.Face(Point(i, 0.87f, h - 0.005f), Point(i + 1, 0.87f, h - 0.005f), Point(i + 1, 0.8f, h - 0.17f), Point(i, 0.8f, h - 0.17f), -way, PieceBrush.Ceramic.colour);
                Color32 water = new Color32(150, 196, 208, 0);
                s.k.Use(water);
                m.Triangle(new Vector3(0f, h - 0.165f, 0f), Point(i, 0.81f, h - 0.165f), Point(i + 1, 0.81f, h - 0.165f), Vector3.up, water);
            }
            s.Round(0f, h - 0.01f, -z + 0.06f, 0.018f, 0.014f, 0.17f, RoomKit.Chrome, 8);
            s.Bar(new Vector3(0f, h + 0.14f, -z + 0.06f), new Vector3(0f, h + 0.13f, -z + 0.2f), 0.012f, RoomKit.Chrome);
        }
    }
}
