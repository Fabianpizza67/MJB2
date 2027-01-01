using CityGame.Characters.Animation;
using UnityEngine;
using Ring = CityGame.Characters.Body.SmoothBodyKit.Ring;

namespace CityGame.Characters.Body
{
    /// <summary>Hats, glasses, jewellery and bags of the rounded body.</summary>
    public static partial class FineBody
    {
        private static void Things(in HeadShape head)
        {
            WornClothes w = wear.clothes;
            Kit.Tag = (byte)((int)ClothesSlot.Glasses + 1);
            Glasses(head, (Eyewear)w.Kind(ClothesSlot.Glasses), CharacterMeshBuilder.ColourOf(w, ClothesSlot.Glasses));
            Kit.Tag = (byte)((int)ClothesSlot.Hat + 1);
            Hat((Hats)w.Kind(ClothesSlot.Hat), CharacterMeshBuilder.ColourOf(w, ClothesSlot.Hat));
            Kit.Tag = (byte)((int)ClothesSlot.Jewellery + 1);
            Jewel(head, (Jewels)w.Kind(ClothesSlot.Jewellery), CharacterMeshBuilder.ColourOf(w, ClothesSlot.Jewellery));
            // Bags and what hangs on the chest lie on the jacket.
            loose = w.Kind(ClothesSlot.Jacket) != 0 ? 0.016f : w.Kind(ClothesSlot.Top) == (int)Tops.Hoodie || w.Kind(ClothesSlot.Top) == (int)Tops.Sweater ? KnitLoose : 0f;
            Kit.Tag = (byte)((int)ClothesSlot.Bag + 1);
            Bag((Bags)w.Kind(ClothesSlot.Bag), CharacterMeshBuilder.ColourOf(w, ClothesSlot.Bag));
            loose = 0f;
            Kit.Tag = 0;
            Kit.Stuff = BodyStuff.Cloth;
        }

        // ------------------------------------------------------------------ hats

        private static void Dome(Color32 c, Color32 band, float low, float grow, float top, float folds)
        {
            Kit.Tube(new[]
            {
                new Ring(0f, low, 0f, 0.108f + grow, 0.122f + grow, band), new Ring(0f, low + 0.028f, -0.001f, 0.112f + grow, 0.126f + grow, band), new Ring(0f, low + 0.030f, -0.001f, 0.112f + grow, 0.126f + grow, c, folds),
                new Ring(0f, Mathf.Lerp(low, top, 0.60f), -0.002f, 0.108f + grow, 0.121f + grow, c, folds), new Ring(0f, Mathf.Lerp(low, top, 0.86f), -0.005f, 0.078f + grow * 0.7f, 0.088f + grow * 0.7f, c, folds),
                new Ring(0f, top, -0.006f, 0.030f, 0.034f, c, folds)
            }, Around(26), fine ? 2 : 1, 2f, false, true);
        }

        /// <summary>A brim all around, seen from above and from below.</summary>
        private static void RoundBrim(Color32 c, float yIn, float yOut, float reach, float wave = 0f)
        {
            int around = Around(32);
            for (int layer = 0; layer < 2; layer++)
            {
                Kit.Begin(around, 4, true);
                for (int r = 0; r < 4; r++)
                {
                    float k = r / 3f;
                    for (int s = 0; s < around; s++)
                    {
                        float a = 2f * Pi * s / around;
                        float y = Mathf.Lerp(yIn, yOut, k * k) + wave * k * Mathf.Cos(a * 2f) - layer * 0.003f;
                        Kit.Point(new Vector3(Mathf.Sin(a) * (0.108f + reach * k), y, Mathf.Cos(a) * (0.122f + reach * k)), Shade(c, layer == 1 ? 0.6f : 1f));
                    }
                }
                Kit.End(layer == 0);
            }
        }

        private static void Hat(Hats kind, Color32 c)
        {
            if (kind == Hats.None)
            {
                return;
            }
            Color32 dark = Shade(c, 0.72f);
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Head);
            switch (kind)
            {
                case Hats.Cap:
                case Hats.CapBack:
                    Dome(c, c, 1.690f, 0.002f, 1.800f, 0f);
                    Kit.Ball(new Vector3(0f, 1.801f, -0.006f), new Vector3(0.010f, 0.006f, 0.010f), Quaternion.identity, Around(8), 4, dark);
                    if (kind == Hats.Cap)
                    {
                        Brim(dark, 1.694f, 0.106f, 0.120f, 0.088f, 1.10f, -0.022f);
                    }
                    else
                    {
                        Brim(dark, 1.694f, -0.106f, -0.120f, -0.088f, 1.10f, -0.022f);
                    }
                    break;
                case Hats.Beanie:
                case Hats.BobbleHat:
                    Color32 edge = kind == Hats.BobbleHat ? PaleSole : dark;
                    Dome(c, c, 1.688f, 0.003f, 1.812f, 0.9f);
                    Kit.Folds = 0.9f;
                    Kit.Tube(new[]
                    {
                        new Ring(0f, 1.676f, 0f, 0.106f, 0.120f, Shade(edge, 0.7f)), new Ring(0f, 1.682f, 0f, 0.118f, 0.132f, edge, 0.9f), new Ring(0f, 1.712f, -0.001f, 0.120f, 0.134f, edge, 0.9f), new Ring(0f, 1.720f, -0.001f, 0.110f, 0.124f, Shade(edge, 0.8f))
                    }, Around(26), fine ? 2 : 1, 2f, false, false);
                    if (kind == Hats.BobbleHat)
                    {
                        Kit.Stuff = BodyStuff.Hair;
                        Kit.Ball(new Vector3(0f, 1.838f, -0.006f), new Vector3(0.036f, 0.034f, 0.036f), Quaternion.identity, Around(14), fine ? 9 : 6, edge);
                    }
                    break;
                case Hats.BucketHat:
                    Dome(c, c, 1.700f, 0.002f, 1.797f, 0.4f);
                    RoundBrim(c, 1.710f, 1.680f, 0.046f);
                    break;
                case Hats.SunHat:
                    Dome(c, wear.clothes.Colour(ClothesSlot.Hat) == 4 ? CharacterMeshBuilder.Red : new Color32(70, 52, 44, 255), 1.698f, 0.003f, 1.806f, 0.3f);
                    RoundBrim(c, 1.702f, 1.690f, 0.115f, 0.009f);
                    break;
                case Hats.FlatCap:
                    Kit.Tube(new[]
                    {
                        new Ring(0f, 1.692f, 0f, 0.108f, 0.122f, dark, 0.4f), new Ring(0f, 1.716f, 0.006f, 0.119f, 0.138f, c, 0.6f), new Ring(0f, 1.742f, 0.012f, 0.114f, 0.134f, c, 0.6f), new Ring(0f, 1.766f, 0.002f, 0.084f, 0.096f, c, 0.4f),
                        new Ring(0f, 1.777f, -0.006f, 0.030f, 0.034f, c)
                    }, Around(26), fine ? 2 : 1, 2f, false, true);
                    Brim(dark, 1.700f, 0.104f, 0.122f, 0.044f, 0.95f, -0.014f);
                    break;
                case Hats.Fedora:
                    Kit.Tube(new[]
                    {
                        new Ring(0f, 1.696f, 0f, 0.110f, 0.126f, dark), new Ring(0f, 1.724f, -0.001f, 0.110f, 0.126f, dark), new Ring(0f, 1.726f, -0.001f, 0.108f, 0.124f, c), new Ring(0f, 1.790f, -0.002f, 0.090f, 0.112f, c),
                        new Ring(0f, 1.815f, -0.004f, 0.066f, 0.090f, c), new Ring(0f, 1.806f, -0.004f, 0.020f, 0.050f, Shade(c, 0.85f))
                    }, Around(26), fine ? 2 : 1, 2.1f, false, true);
                    RoundBrim(c, 1.699f, 1.692f, 0.062f, -0.010f);
                    break;
                case Hats.Beret:
                    Kit.Tube(new[]
                    {
                        new Ring(0f, 1.700f, 0f, 0.107f, 0.121f, dark), new Ring(0.004f, 1.714f, 0f, 0.112f, 0.126f, c), new Ring(0.020f, 1.732f, -0.004f, 0.138f, 0.146f, c, 0.5f), new Ring(0.026f, 1.752f, -0.008f, 0.130f, 0.138f, c, 0.6f),
                        new Ring(0.028f, 1.768f, -0.010f, 0.082f, 0.088f, c, 0.4f), new Ring(0.026f, 1.774f, -0.010f, 0.016f, 0.016f, c)
                    }, Around(26), fine ? 2 : 1, 2f, false, true);
                    Kit.Ball(new Vector3(0.026f, 1.780f, -0.010f), new Vector3(0.005f, 0.012f, 0.005f), Quaternion.identity, Around(8), 4, dark);
                    break;
                case Hats.Headband:
                    Kit.Tube(new[]
                    {
                        new Ring(0f, 1.676f, -0.001f, 0.104f, 0.118f, dark), new Ring(0f, 1.681f, -0.001f, 0.112f, 0.126f, c, 0.5f), new Ring(0f, 1.712f, -0.004f, 0.112f, 0.126f, c, 0.5f), new Ring(0f, 1.718f, -0.005f, 0.102f, 0.116f, dark)
                    }, Around(26), fine ? 2 : 1, 2f, false, false);
                    break;
            }
        }

        // ------------------------------------------------------------------ glasses

        private static void Loop(Vector3 middle, float wide, float tall, float thick, Color32 c, float square, Quaternion turn)
        {
            int n = fine ? 15 : 9;
            Vector3[] line = new Vector3[n];
            float[] fat = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 p = SmoothBodyKit.Round(2f * Pi * i / (n - 1f), square);
                line[i] = middle + turn * new Vector3(p.x * wide, p.y * tall, 0f);
                fat[i] = thick;
            }
            Kit.Line(line, fat, fine ? 6 : 4, c);
        }

        private static void Glasses(in HeadShape head, Eyewear kind, Color32 c)
        {
            if (kind == Eyewear.None)
            {
                return;
            }
            Kit.Stuff = BodyStuff.Leather;
            Kit.Bone((int)Bone.Head);
            Color32 lens = kind == Eyewear.SunRound || kind == Eyewear.SunAviator ? new Color32(46, 40, 34, 255) : new Color32(22, 24, 30, 255);
            bool sun = kind >= Eyewear.SunAviator && kind <= Eyewear.SunSport;
            float wide = kind == Eyewear.SunBig ? 0.030f : kind == Eyewear.SunAviator ? 0.027f : kind == Eyewear.GlassesReading ? 0.022f : kind == Eyewear.SunRound ? 0.0225f : 0.0255f;
            float tall = kind == Eyewear.SunBig ? 0.026f : kind == Eyewear.SunAviator ? 0.023f : kind == Eyewear.GlassesReading ? 0.0115f : kind == Eyewear.GlassesRound || kind == Eyewear.SunRound ? 0.0225f : kind == Eyewear.SunSport ? 0.015f : 0.0185f;
            float square = kind == Eyewear.GlassesSquare || kind == Eyewear.SunBig ? 3.6f : 2f;
            float thick = kind == Eyewear.GlassesSquare || kind == Eyewear.GlassesCat || kind == Eyewear.SunBig ? 0.0030f : 0.0019f;
            if (kind == Eyewear.Visor || kind == Eyewear.Goggles)
            {
                // One lens over both eyes. Goggles sit on the forehead.
                float at = kind == Eyewear.Goggles ? 0.735f : 0.575f;
                float half = kind == Eyewear.Goggles ? 0.075f : 0.058f;
                int across = fine ? 17 : 9;
                Kit.Begin(across, 5, false);
                for (int r = 0; r < 5; r++)
                {
                    for (int i = 0; i < across; i++)
                    {
                        float lon = Mathf.Lerp(-0.86f, 0.86f, i / (across - 1f));
                        bool rim = r == 0 || r == 4 || i == 0 || i == across - 1;
                        float nose = kind == Eyewear.Visor ? 0.03f * Bump(lon, 0f, 0.12f) * (r == 0 ? 1f : 0f) : 0f;
                        Kit.Point(head.Point(lon, at + (r - 2) * 0.5f * half + nose, 1f) + Vector3.forward * (rim ? 0.010f : 0.021f), rim ? c : BodyMeshKit.Mix(lens, c, 0.18f));
                    }
                }
                Kit.End();
                Temples(head, c, at, 0.86f, kind == Eyewear.Goggles ? 0.0065f : 0.003f, kind == Eyewear.Goggles);
                return;
            }
            Vector3[] inner = new Vector3[2];
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 eye = head.Point(side * EyeAt, EyeHeight - (kind == Eyewear.GlassesReading ? 0.022f : 0.004f), 1f);
                Vector3 middle = new Vector3(side * Mathf.Max(Mathf.Abs(eye.x), wide + 0.007f), eye.y, eye.z + 0.0125f);
                Quaternion turn = Quaternion.Euler(0f, side * 9f, kind == Eyewear.GlassesCat ? side * 12f : kind == Eyewear.SunSport ? side * 7f : 0f);
                if (sun)
                {
                    Kit.Ball(middle, new Vector3(wide, tall, 0.0035f), turn, Around(16), fine ? 11 : 7, lens);
                }
                Loop(middle, wide, tall, thick, c, square, turn);
                if (kind == Eyewear.GlassesCat)
                {
                    Kit.Line(new[] { middle + turn * new Vector3(side * wide * 0.4f, tall * 0.95f, 0f), middle + turn * new Vector3(side * wide * 1.28f, tall * 1.25f, -0.002f) }, new[] { 0.003f, 0.0038f }, fine ? 6 : 4, c);
                }
                inner[side > 0 ? 1 : 0] = middle + new Vector3(-side * wide, tall * 0.25f, 0.001f);
                Temples(head, c, EyeHeight, EyeAt + 0.28f, 0.0022f, false, side, middle + new Vector3(side * wide, tall * 0.35f, -0.002f));
            }
            Kit.Line(new[] { inner[0], (inner[0] + inner[1]) * 0.5f + new Vector3(0f, 0.004f, 0.003f), inner[1] }, new[] { thick, thick, thick }, fine ? 6 : 4, c);
            if (kind == Eyewear.SunAviator)
            {
                Kit.Line(new[] { inner[0] + Vector3.up * 0.011f, inner[1] + Vector3.up * 0.011f }, new[] { 0.0015f, 0.0015f }, fine ? 6 : 4, c);
            }
        }

        /// <summary>From the glass to the ear, or a strap around the whole head.</summary>
        private static void Temples(in HeadShape head, Color32 c, float t, float from, float thick, bool strap, int only = 0, Vector3 start = default)
        {
            int n = strap ? 19 : 4;
            for (int side = -1; side <= 1; side += 2)
            {
                if (only != 0 && side != only)
                {
                    continue;
                }
                Vector3[] line = new Vector3[n];
                float[] fat = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float k = i / (n - 1f);
                    float lon = Mathf.Lerp(from, strap ? Pi : 1.62f, k);
                    line[i] = i == 0 && only != 0 ? start : head.Point(side * lon, t + (strap ? 0f : 0.02f * k), 1f) + new Vector3(Mathf.Sin(side * lon), 0f, Mathf.Cos(lon)) * (strap ? 0.016f : 0.006f);
                    fat[i] = thick;
                }
                Kit.Line(line, fat, fine ? 6 : 4, c);
            }
        }

        // ------------------------------------------------------------------ jewellery

        /// <summary>How far to the front the cloth on the chest lies at a place across.</summary>
        private static float ChestFront(float across, float y)
        {
            // Above the shoulders the cloth goes on to the neck.
            float up = Mathf.Clamp01((y - 1.434f) / 0.024f);
            Vector3 side = Vector3.Lerp(OnChest(Pi * 0.5f, y, 0f), new Vector3(NeckWide, y, NeckShift), up);
            Vector3 middle = Vector3.Lerp(OnChest(0f, y, 0f), new Vector3(0f, y, NeckShift + NeckDeep), up);
            float part = Mathf.Clamp01(Mathf.Abs(across) / side.x);
            return side.z + (middle.z - side.z) * Mathf.Pow(1f - Mathf.Pow(part, 2.45f), 1f / 2.45f);
        }

        /// <summary>A chain around the neck that hangs down to <paramref name="low"/> in front.</summary>
        private static void Chain(float low, float thick, Color32 c, bool beads)
        {
            int n = beads ? (fine ? 49 : 29) : fine ? 25 : 15;
            Vector3[] line = new Vector3[n];
            float[] fat = new float[n];
            float above = wear.clothes.Kind(ClothesSlot.Jacket) != 0 || wear.clothes.Kind(ClothesSlot.Top) == (int)Tops.Hoodie || wear.clothes.Kind(ClothesSlot.Top) == (int)Tops.Sweater ? 0.012f : 0.005f;
            for (int i = 0; i < n; i++)
            {
                float a = 2f * Pi * i / (n - 1f);
                float front = 0.5f + 0.5f * Mathf.Cos(a);
                float y = Mathf.Lerp(1.470f, low, Mathf.Pow(front, 2.4f));
                float across = Mathf.Sin(a) * Mathf.Lerp(0.078f, 0.088f, front);
                float around = Mathf.Cos(a) * 0.076f + NeckShift;
                // On the chest it lies on the cloth, in the neck around the collar.
                line[i] = new Vector3(across, y, front > 0.5f ? Mathf.Max(around, ChestFront(across, y) + above + thick) : around);
                fat[i] = beads && i % 2 == 0 ? thick * 0.45f : thick;
            }
            Kit.Line(line, fat, fine ? 7 : 5, c);
        }

        private static void Jewel(in HeadShape head, Jewels kind, Color32 c)
        {
            if (kind == Jewels.None)
            {
                return;
            }
            Kit.Stuff = BodyStuff.Leather;
            Kit.Bone((int)Bone.Spine);
            float arm = body.arm;
            float x = body.shoulder + arm * 0.58f + 0.020f;
            bool covered = wear.longSleeves;
            float y = covered ? 0.848f : 0.866f;
            float wide = arm * 0.60f + 0.004f;
            float deep = arm * 0.72f + 0.004f;
            switch (kind)
            {
                case Jewels.Necklace:
                    Chain(1.385f, 0.0022f, c, false);
                    break;
                case Jewels.Pendant:
                    Chain(1.350f, 0.0020f, c, false);
                    Vector3 hang = OnChest(0f, 1.342f, 0.014f);
                    Kit.Ball(hang, new Vector3(0.011f, 0.014f, 0.005f), Quaternion.identity, Around(12), 6, c);
                    Kit.Ball(hang + Vector3.forward * 0.004f, new Vector3(0.006f, 0.008f, 0.003f), Quaternion.identity, Around(8), 4, new Color32(52, 112, 168, 255));
                    break;
                case Jewels.Pearls:
                    Chain(1.392f, 0.0062f, c, true);
                    break;
                case Jewels.Chain:
                    Chain(1.335f, 0.0070f, c, true);
                    break;
                case Jewels.Choker:
                    Kit.Stuff = BodyStuff.Cloth;
                    Kit.Bend((int)Bone.Spine, (int)Bone.Head, 1.43f, 1.52f);
                    Kit.Tube(new[] { new Ring(0f, 1.482f, -0.007f, 0.0535f, 0.0575f, c), new Ring(0f, 1.488f, -0.007f, 0.0560f, 0.0600f, c), new Ring(0f, 1.500f, -0.007f, 0.0560f, 0.0600f, c), new Ring(0f, 1.506f, -0.007f, 0.0530f, 0.0570f, c) }, Around(18), 1, 2f, false, false);
                    break;
                case Jewels.Studs:
                case Jewels.Hoops:
                    Kit.Bone((int)Bone.Head);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 lobe = head.Point(side * 1.60f, 0.515f, 1.0f) + new Vector3(side * 0.012f, -0.028f, 0.002f);
                        if (kind == Jewels.Studs)
                        {
                            Kit.Ball(lobe, new Vector3(0.0055f, 0.0055f, 0.0055f), Quaternion.identity, Around(8), 5, c);
                        }
                        else
                        {
                            Loop(lobe + Vector3.down * 0.016f, 0.016f, 0.018f, 0.0018f, c, 2f, Quaternion.Euler(0f, 90f, 0f));
                        }
                    }
                    break;
                case Jewels.Watch:
                    Kit.Bone((int)Bone.ForearmLeft);
                    Kit.Tube(new[] { new Ring(-x, y - 0.010f, 0.0195f, wide, deep, new Color32(48, 40, 36, 255)), new Ring(-x, y + 0.010f, 0.0195f, wide, deep, new Color32(48, 40, 36, 255)) }, Around(14), 1, 2f, false, false);
                    Kit.Ball(new Vector3(-x - wide, y, 0.0195f), new Vector3(0.005f, 0.017f, 0.017f), Quaternion.identity, Around(12), 5, c);
                    Kit.Ball(new Vector3(-x - wide - 0.0035f, y, 0.0195f), new Vector3(0.003f, 0.013f, 0.013f), Quaternion.identity, Around(12), 5, PaleSole);
                    break;
                case Jewels.Bracelets:
                    Kit.Bone((int)Bone.ForearmRight);
                    for (int i = 0; i < 3; i++)
                    {
                        Loop(new Vector3(x, y + 0.014f - i * 0.011f, 0.0195f), wide + 0.002f, deep + 0.002f, 0.0024f, i == 1 ? Shade(c, 0.8f) : c, 2f, Quaternion.Euler(90f, 0f, i * 4f - 4f));
                    }
                    break;
                case Jewels.Brooch:
                    loose = wear.clothes.Kind(ClothesSlot.Jacket) != 0 ? 0.014f : wear.clothes.Kind(ClothesSlot.Top) >= (int)Tops.Sweater ? KnitLoose : 0f;
                    for (int i = 0; i < 5; i++)
                    {
                        float a = 2f * Pi * i / 5f;
                        Kit.Ball(OnChest(-0.70f + Mathf.Sin(a) * 0.075f, 1.345f + Mathf.Cos(a) * 0.011f, 0.005f), new Vector3(0.0085f, 0.0085f, 0.004f), Quaternion.identity, Around(8), 4, c);
                    }
                    Kit.Ball(OnChest(-0.70f, 1.345f, 0.007f), new Vector3(0.006f, 0.006f, 0.005f), Quaternion.identity, Around(8), 4, CharacterMeshBuilder.Red);
                    loose = 0f;
                    break;
            }
        }
    }
}
