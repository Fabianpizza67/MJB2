using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>How beds and everything else for a bedroom look.</summary>
    public static partial class FurnitureLooks
    {
        private static bool Bedroom(PieceBrush s)
        {
            RoomKit k = s.k;
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_bed_single":
                    k.BedAt(0f, 0f, -z, 0f, s.d.width, s.d.depth - 0.03f, s.main, s.wood);
                    return true;
                case "f_bed_big":
                    k.Shadow(-w + 0.05f, w - 0.05f, -z, z - 0.05f, 0.2f);
                    s.Soft(-w, w, 0.1f, h, -z, -z + 0.14f, 0.06f, s.main);
                    for (int i = 0; i < 5; i++)
                    {
                        s.Soft(-w + 0.06f + i * (s.d.width - 0.12f) / 5f, -w + 0.05f + (i + 1) * (s.d.width - 0.12f) / 5f, 0.5f, h - 0.05f, -z + 0.12f, -z + 0.18f, 0.03f, s.main.Shade(1.08f));
                    }
                    Mattress(s, 0.1f, 0.34f, s.main);
                    return true;
                case "f_bed_canopy":
                    Mattress(s, 0.16f, 0.36f, s.wood);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 == 0 ? -1f : 1f) * (w - 0.035f);
                        float at = i < 2 ? -z + 0.035f : z - 0.035f;
                        s.Box(x - 0.035f, x + 0.035f, 0f, h, at - 0.035f, at + 0.035f, s.wood);
                        // The curtains, tied to the posts.
                        float side = i < 2 ? 1f : -1f;
                        s.Round(x * 0.97f, 1.0f, at + side * 0.09f, 0.03f, 0.1f, h - 1.05f, s.main, 8, false);
                        s.Round(x * 0.97f, 0.3f, at + side * 0.09f, 0.08f, 0.03f, 0.7f, s.main.Shade(0.95f), 8, false);
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.035f) - 0.03f, i * (w - 0.035f) + 0.03f, h - 0.06f, h, -z + 0.07f, z - 0.07f, s.wood);
                        s.Box(-w + 0.07f, w - 0.07f, h - 0.06f, h, i * (z - 0.035f) - 0.03f, i * (z - 0.035f) + 0.03f, s.wood);
                        s.Box(-w + 0.07f, w - 0.07f, h - 0.22f, h - 0.06f, i * (z - 0.03f) - 0.012f, i * (z - 0.03f) + 0.012f, s.main);
                    }
                    s.Box(-w + 0.06f, w - 0.06f, h - 0.03f, h - 0.02f, -z + 0.06f, z - 0.06f, s.main);
                    s.Box(-w + 0.07f, w - 0.07f, 0.36f, 1.15f, -z + 0.01f, -z + 0.05f, s.wood.Shade(0.9f));
                    return true;
                case "f_bed_bunk":
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 == 0 ? -1f : 1f) * (w - 0.035f);
                        float at = i < 2 ? -z + 0.035f : z - 0.035f;
                        s.Box(x - 0.035f, x + 0.035f, 0f, h, at - 0.035f, at + 0.035f, s.main);
                    }
                    for (int b = 0; b < 2; b++)
                    {
                        float y = 0.22f + b * 0.98f;
                        s.Box(-w + 0.01f, w - 0.01f, y, y + 0.1f, -z + 0.02f, z - 0.02f, s.main);
                        s.Soft(-w + 0.05f, w - 0.05f, y + 0.1f, y + 0.22f, -z + 0.06f, z - 0.06f, 0.04f, RoomKit.White);
                        s.Soft(-w + 0.045f, w - 0.045f, y + 0.12f, y + 0.24f, -0.45f, z - 0.05f, 0.04f, b == 0 ? new Look(92, 138, 166, RoomSkin.Fabric) : new Look(196, 110, 84, RoomSkin.Fabric));
                        s.Soft(-w + 0.14f, w - 0.14f, y + 0.2f, y + 0.31f, -z + 0.1f, -z + 0.45f, 0.05f, RoomKit.White);
                    }
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.035f) - 0.015f, i * (w - 0.035f) + 0.015f, h - 0.12f, h - 0.05f, -z + 0.07f, i > 0 ? 0.35f : z - 0.07f, s.main);
                    }
                    s.Box(w - 0.05f, w - 0.015f, 0f, h - 0.05f, 0.38f, 0.42f, s.dark);
                    for (int i = 0; i < 4; i++)
                    {
                        s.Box(w - 0.045f, w - 0.02f, 0.3f + i * 0.3f, 0.34f + i * 0.3f, 0.42f, z - 0.07f, s.dark);
                    }
                    return true;
                case "f_bed_kids":
                    s.Box(-w, w, 0.08f, 0.3f, -z, z, s.main);
                    s.Soft(-w, w, 0.08f, h, -z, -z + 0.05f, 0.05f, s.main);
                    s.Soft(-w, w, 0.08f, 0.48f, z - 0.05f, z, 0.04f, s.main);
                    s.Round(-0.2f, h - 0.17f, -z + 0.05f, 0.08f, 0.08f, 0.006f, RoomKit.White, 10);
                    s.Soft(-w + 0.04f, w - 0.04f, 0.28f, 0.42f, -z + 0.06f, z - 0.06f, 0.04f, RoomKit.White);
                    s.Soft(-w + 0.03f, w - 0.03f, 0.3f, 0.45f, -0.25f, z - 0.05f, 0.04f, new Look(238, 200, 92, RoomSkin.Fabric));
                    s.Soft(-0.25f, 0.25f, 0.4f, 0.5f, -z + 0.09f, -z + 0.38f, 0.05f, new Look(244, 244, 238));
                    return true;
                case "f_futon":
                    for (int i = 0; i < 6; i++)
                    {
                        s.Box(-w, w, 0.07f, 0.1f, -z + 0.05f + i * 0.36f, -z + 0.2f + i * 0.36f, s.wood);
                    }
                    s.Box(-w + 0.15f, -w + 0.22f, 0f, 0.07f, -z + 0.03f, z - 0.03f, s.wood);
                    s.Box(w - 0.22f, w - 0.15f, 0f, 0.07f, -z + 0.03f, z - 0.03f, s.wood);
                    s.Soft(-w + 0.04f, w - 0.04f, 0.1f, 0.24f, -z + 0.04f, z - 0.04f, 0.05f, RoomKit.White);
                    s.Soft(-w + 0.03f, w - 0.03f, 0.12f, 0.26f, -0.4f, z - 0.03f, 0.05f, s.main);
                    s.Soft(-0.5f, 0.02f - 0.04f, 0.23f, h, -z + 0.1f, -z + 0.45f, 0.05f, s.second);
                    s.Soft(0.04f, 0.5f, 0.23f, h, -z + 0.1f, -z + 0.45f, 0.05f, s.second);
                    return true;
                case "f_nightstand":
                    Cupboard(s, 0.1f, h, 1, 2, false);
                    return true;
                case "f_vanity":
                    s.Legs(0.05f, 0.58f, s.main, 0.022f);
                    s.Box(-w, w, 0.56f, 0.72f, -z, z - 0.02f, s.main);
                    s.Fronts(-w + 0.01f, w - 0.01f, 0.57f, 0.71f, z - 0.02f, 3, 1, s.main.Shade(1.04f));
                    s.Soft(-w, w, 0.72f, 0.75f, -z, z, 0.01f, s.wood);
                    s.Soft(-0.32f, 0.32f, 0.78f, h, -z, -z + 0.035f, 0.02f, s.main);
                    s.Mirror(-0.28f, 0.28f, 0.82f, h - 0.04f, -z + 0.037f);
                    s.Round(0.4f, 0.75f, 0f, 0.025f, 0.02f, 0.1f, new Look(214, 130, 150), 8);
                    s.Round(0.33f, 0.75f, 0.06f, 0.03f, 0.03f, 0.05f, RoomKit.Brass, 8);
                    return true;
                case "f_wardrobe_big":
                    Cupboard(s, 0.05f, h, 4, 1, true);
                    return true;
                case "f_wardrobe_mirror":
                    s.Box(-w, w, 0f, h, -z, z - 0.05f, s.main);
                    for (int i = 0; i < 2; i++)
                    {
                        float a = i == 0 ? -w + 0.02f : 0f;
                        float at = z - 0.05f + i * 0.025f;
                        s.Box(a, a + w - 0.02f, 0.05f, h - 0.05f, at, at + 0.02f, s.metal, Faces.Back);
                        s.Mirror(a + 0.03f, a + w - 0.05f, 0.08f, h - 0.08f, at + 0.022f);
                    }
                    return true;
                case "f_chest":
                    s.k.Shadow(-w + 0.04f, w - 0.04f, -z, z, 0.14f);
                    s.Box(-w + 0.01f, w - 0.01f, 0.02f, h - 0.1f, -z + 0.01f, z - 0.01f, s.main);
                    s.Soft(-w, w, h - 0.1f, h, -z, z, 0.05f, s.main.Shade(1.08f));
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * 0.34f - 0.03f, i * 0.34f + 0.03f, 0.02f, h - 0.02f, z - 0.01f, z + 0.002f, s.metal, Faces.Back);
                    }
                    s.Box(-0.045f, 0.045f, h - 0.19f, h - 0.09f, z - 0.01f, z + 0.008f, RoomKit.Brass, Faces.Back);
                    return true;
                case "f_clothes_rail":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.02f) - 0.015f, i * (w - 0.02f) + 0.015f, 0.06f, 0.09f, -z, z, s.main);
                        s.Round(i * (w - 0.02f), 0.06f, 0f, 0.014f, 0.014f, h - 0.07f, s.main, 8, false);
                        s.Round(i * (w - 0.02f), 0f, z - 0.03f, 0.025f, 0.025f, 0.05f, RoomKit.Black, 8);
                        s.Round(i * (w - 0.02f), 0f, -z + 0.03f, 0.025f, 0.025f, 0.05f, RoomKit.Black, 8);
                    }
                    s.Bar(new Vector3(-w + 0.02f, h - 0.01f, 0f), new Vector3(w - 0.02f, h - 0.01f, 0f), 0.012f, s.main);
                    for (int i = 0; i < 7; i++)
                    {
                        Look cloth = new Look(new Look((byte)(90 + i * 37 % 140), (byte)(80 + i * 53 % 130), (byte)(90 + i * 71 % 130)).colour, RoomSkin.Fabric);
                        float x = -w + 0.16f + i * 0.13f;
                        s.Bar(new Vector3(x, h - 0.01f, 0f), new Vector3(x, h - 0.1f, 0f), 0.005f, RoomKit.Chrome);
                        s.Soft(x - 0.02f, x + 0.02f, h - 0.1f - 0.55f - 0.1f * (i % 3), h - 0.1f, -0.19f, 0.19f, 0.018f, cloth);
                    }
                    return true;
                case "f_mirror_stand":
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(i * (w - 0.02f) - 0.02f, i * (w - 0.02f) + 0.02f, 0f, 0.03f, -z, z, s.main);
                        s.Box(i * (w - 0.02f) - 0.015f, i * (w - 0.02f) + 0.015f, 0.03f, 1.05f, -0.02f, 0.02f, s.main);
                    }
                    s.Soft(-w + 0.045f, w - 0.045f, 0.12f, h, -0.02f, 0.02f, 0.015f, s.main);
                    s.Mirror(-w + 0.08f, w - 0.08f, 0.16f, h - 0.04f, 0.022f);
                    return true;
                case "f_bed_bench":
                    s.Legs(0.07f, 0.34f, s.metal, 0.018f);
                    s.Soft(-w, w, 0.34f, h, -z, z, 0.05f, s.main);
                    return true;
            }
            return false;
        }

        /// <summary>The frame, the mattress, a blanket and two pillows.</summary>
        private static void Mattress(PieceBrush s, float foot, float frame, Look look)
        {
            float w = s.w, z = s.z;
            s.Legs(0.09f, foot, s.metal, 0.025f);
            s.Box(-w, w, foot, frame, -z + 0.08f, z, look);
            s.Soft(-w + 0.05f, w - 0.05f, frame - 0.02f, frame + 0.16f, -z + 0.1f, z - 0.04f, 0.05f, RoomKit.White);
            s.Soft(-w + 0.03f, w - 0.03f, frame, frame + 0.19f, -z + 0.8f, z - 0.02f, 0.06f, s.second);
            s.Soft(-w + 0.03f, w - 0.03f, frame + 0.01f, frame + 0.21f, z - 0.75f, z - 0.25f, 0.06f, s.main.Shade(0.9f));
            for (int i = -1; i <= 1; i += 2)
            {
                s.Soft(i * w * 0.5f - w * 0.4f, i * w * 0.5f + w * 0.4f, frame + 0.14f, frame + 0.28f, -z + 0.16f, -z + 0.55f, 0.06f, new Look(246, 244, 238));
                s.Soft(i * w * 0.42f - w * 0.28f, i * w * 0.42f + w * 0.28f, frame + 0.18f, frame + 0.36f, -z + 0.44f, -z + 0.6f, 0.06f, s.second);
            }
        }
    }
}
