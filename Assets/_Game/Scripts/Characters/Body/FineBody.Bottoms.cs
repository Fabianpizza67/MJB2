using CityGame.Characters.Animation;
using UnityEngine;
using Ring = CityGame.Characters.Body.SmoothBodyKit.Ring;

namespace CityGame.Characters.Body
{
    /// <summary>What is worn below the waist on the rounded body: trousers, skirts and shoes, and plain underwear where there is nothing.</summary>
    public static partial class FineBody
    {
        private static readonly Color32 Socks = new Color32(222, 220, 214, 255);
        private static readonly Color32 PaleSole = new Color32(226, 222, 212, 255);
        private static readonly Color32 DarkSole = new Color32(44, 40, 38, 255);

        // The leg of a pair of trousers from low to high: height, forward, width as a part of the leg, depth in metres, folds.
        private static readonly float[] LegY = { 0.052f, 0.085f, 0.17f, 0.34f, 0.45f, 0.52f, 0.66f, 0.80f, 0.89f };
        private static readonly float[] LegZ = { 0.004f, 0f, -0.003f, -0.010f, 0f, 0.006f, 0.004f, 0f, -0.004f };
        private static readonly float[] LegWide = { 0.92f, 0.93f, 0.86f, 0.97f, 0.98f, 1.0f, 1.10f, 1.22f, 1.24f };
        private static readonly float[] LegDeep = { 0.076f, 0.073f, 0.064f, 0.073f, 0.073f, 0.077f, 0.086f, 0.097f, 0.103f };
        private static readonly float[] LegFolds = { 0.85f, 0.95f, 0.6f, 0.3f, 0.8f, 0.7f, 0.3f, 0.6f, 0.8f };

        // The same for the bare leg.
        private static readonly float[] SkinWide = { 0.44f, 0.48f, 0.60f, 0.82f, 0.76f, 0.78f, 0.96f, 1.12f, 1.16f };
        private static readonly float[] SkinDeep = { 0.032f, 0.037f, 0.047f, 0.062f, 0.057f, 0.060f, 0.075f, 0.088f, 0.094f };

        private static float Along(float[] list, float y)
        {
            int k = 0;
            while (k < LegY.Length - 2 && y > LegY[k + 1])
            {
                k++;
            }
            return Mathf.Lerp(list[k], list[k + 1], Mathf.Clamp01((y - LegY[k]) / (LegY[k + 1] - LegY[k])));
        }

        private static void ShinBend(int side)
        {
            Kit.Bend((int)(side > 0 ? Bone.ShinRight : Bone.ShinLeft), (int)(side > 0 ? Bone.ThighRight : Bone.ThighLeft), 0.42f, 0.55f);
        }

        /// <summary>One leg of trousers from <paramref name="bottom"/> up.</summary>
        /// <param name="low">How wide it is below, and with <paramref name="high"/> above: 1 is an ordinary one.</param>
        private static void Leg(int side, Color32 cloth, float bottom, float low, float high, float folds = 1f)
        {
            float x = side * body.waist * 0.5f;
            int first = 0;
            while (first < LegY.Length - 2 && LegY[first] <= bottom + 0.012f)
            {
                first++;
            }
            Ring[] rings = new Ring[LegY.Length - first + 2];
            for (int i = 0; i < rings.Length; i++)
            {
                float y = i == 0 ? bottom : i == 1 ? bottom + 0.012f : LegY[first + i - 2];
                float grow = Mathf.Lerp(low, high, y / 0.89f);
                rings[i] = new Ring(x * (y > 0.75f ? 1.02f : 1f), y, Along(LegZ, y), body.leg * Along(LegWide, y) * grow * (i == 0 ? 0.985f : 1f), Along(LegDeep, y) * grow * (i == 0 ? 0.985f : 1f),
                    i == 0 ? Shade(cloth, 0.62f) : cloth, Along(LegFolds, y) * folds);
            }
            Kit.Stuff = BodyStuff.Cloth;
            ShinBend(side);
            Kit.Tube(rings, Around(18), Between, 2.15f, false, false);
        }

        private static void BareLeg(int side, bool covered)
        {
            float x = side * body.waist * 0.5f;
            Ring[] rings = new Ring[LegY.Length];
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = new Ring(x * (i > 6 ? 1.02f : 1f), LegY[i], LegZ[i] - (i == 3 ? 0.006f : 0f), body.leg * SkinWide[i] * (covered && i > 6 ? 0.86f : 1f), SkinDeep[i] * (covered && i > 6 ? 0.78f : 1f), skin);
            }
            Kit.Stuff = BodyStuff.Skin;
            ShinBend(side);
            Kit.Tube(rings, Around(16), Between, 2f, false, false);
        }

        /// <summary>A point on the outside of a trouser leg: angle 0 is in front, positive to the character's right.</summary>
        private static Vector3 OnLeg(int side, float angle, float y, float grow, float above)
        {
            Vector2 p = SmoothBodyKit.Round(angle, 2.15f);
            return new Vector3(side * body.waist * 0.5f * (y > 0.75f ? 1.02f : 1f) + p.x * (body.leg * Along(LegWide, y) * grow + above), y, p.y * (Along(LegDeep, y) * grow + above) + Along(LegZ, y));
        }

        /// <summary>A patch that lies on a leg: a pocket, a stripe, a knee that was mended.</summary>
        private static void LegPanel(int side, float a0, float a1, float low, float high, float grow, float above, Color32 colour, int along = 4)
        {
            ShinBend(side);
            Kit.Begin(3, along, false);
            for (int r = 0; r < along; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    bool edge = c != 1 || r == 0 || r == along - 1;
                    Kit.Point(OnLeg(side, Mathf.Lerp(a0, a1, c * 0.5f), Mathf.Lerp(low, high, r / (along - 1f)), grow, edge ? above * 0.35f + 0.0015f : above + 0.002f), colour);
                }
            }
            Kit.End();
        }

        /// <summary>The part around the hips that joins the two legs, with or without a belt.</summary>
        private static void Hips(Color32 cloth, float grow, bool belt, Color32 band)
        {
            float w = body.waist * grow;
            float d = body.depth * grow;
            Color32 inner = Shade(cloth, 0.72f);
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Hips);
            Kit.Tube(new[]
            {
                new Ring(0f, 0.825f, -0.002f, w * 0.55f, d * 0.72f, inner, 0.5f), new Ring(0f, 0.85f, -0.004f, w * 0.98f, d * 0.98f, cloth, 0.7f), new Ring(0f, 0.91f, -0.006f, w * 1.06f, d * 1.05f, cloth, 0.4f),
                new Ring(0f, 0.97f, -0.003f, w * 1.03f, d * 1.0f, cloth, 0.3f), new Ring(0f, 1.03f, 0f, w * 0.98f, d * 0.95f, cloth, 0f)
            }, Around(26), Between, 2.4f, true, false);
            Kit.Stuff = belt ? BodyStuff.Leather : BodyStuff.Cloth;
            Kit.Tube(new[] { new Ring(0f, belt ? 0.990f : 0.984f, -0.002f, w * 1.035f, d * 1.0f, band), new Ring(0f, 1.024f, -0.001f, w * 1.015f, d * 0.985f, band) }, Around(26), 1, 2.4f, false, false);
        }

        private static void Below(byte gender)
        {
            Bottoms kind = (Bottoms)wear.clothes.Kind(ClothesSlot.Bottom);
            Color32 c = wear.trousers;
            Color32 belt = wear.belt;
            Color32 dark = Shade(c, 0.78f);
            bool bare = kind == Bottoms.None || kind == Bottoms.Shorts || kind == Bottoms.SportShorts || kind == Bottoms.Skirt || kind == Bottoms.LongSkirt;
            for (int side = -1; side <= 1; side += 2)
            {
                if (bare)
                {
                    BareLeg(side, kind == Bottoms.Skirt || kind == Bottoms.LongSkirt);
                }
                // Trousers go into tall boots.
                float into = Mathf.Max(0f, BootTop((Footwear)wear.clothes.Kind(ClothesSlot.Shoes)) - 0.035f);
                switch (kind)
                {
                    case Bottoms.None:
                        if (gender != 0)
                        {
                            Leg(side, wear.underwear, 0.69f, 0.94f, 0.985f, 0.5f);
                        }
                        break;
                    case Bottoms.Jeans:
                        Leg(side, c, Mathf.Max(0.052f, into), 0.95f, 0.99f, 0.8f);
                        LegPanel(side, side * 1.45f, side * 1.45f + 0.10f, Mathf.Max(0.10f, into + 0.02f), 0.88f, 0.98f, 0.0008f, Shade(c, 0.7f), fine ? 12 : 6);
                        if (into <= 0f)
                        {
                            LegPanel(side, -1.2f, 1.2f, 0.055f, 0.092f, 0.975f, 0.004f, BodyMeshKit.Mix(c, PaleSole, 0.35f), 3);
                        }
                        break;
                    case Bottoms.Cargo:
                        Leg(side, c, Mathf.Max(0.052f, into), 1.13f, 1.06f);
                        LegPanel(side, side * 1.57f - 0.62f, side * 1.57f + 0.62f, 0.555f, 0.69f, 1.09f, 0.014f, Shade(c, 0.93f));
                        LegPanel(side, side * 1.57f - 0.68f, side * 1.57f + 0.68f, 0.668f, 0.705f, 1.09f, 0.019f, dark, 3);
                        break;
                    case Bottoms.Joggers:
                        Leg(side, c, Mathf.Max(0.10f, into), 1.08f, 1.04f);
                        if (into <= 0f)
                        {
                            Leg(side, dark, 0.066f, 0.80f, 1.0f);
                        }
                        LegPanel(side, side * 1.57f - 0.16f, side * 1.57f + 0.16f, Mathf.Max(0.13f, into + 0.02f), 0.88f, 1.05f, 0.002f, Socks, fine ? 12 : 6);
                        break;
                    case Bottoms.Shorts:
                        Leg(side, c, 0.50f, 1.16f, 1.05f);
                        break;
                    case Bottoms.SportShorts:
                        Leg(side, c, 0.64f, 1.32f, 1.06f);
                        LegPanel(side, side * 1.57f - 0.22f, side * 1.57f + 0.22f, 0.645f, 0.89f, 1.14f, 0.002f, Socks);
                        break;
                    case Bottoms.Skirt:
                    case Bottoms.LongSkirt:
                        break;
                    case Bottoms.Leggings:
                        Leg(side, c, Mathf.Max(0.075f, into), 0.70f, 0.95f, 0.25f);
                        break;
                    case Bottoms.WideTrousers:
                        Leg(side, c, 0.040f, 1.42f, 1.06f);
                        break;
                    default:
                        Leg(side, c, Mathf.Max(0.052f, into), 1f, 1f);
                        break;
                }
                if (wear.clothes.State(ClothesSlot.Bottom) >= 2 && kind != Bottoms.None && kind != Bottoms.Skirt && kind != Bottoms.LongSkirt)
                {
                    WornLeg(side, kind);
                }
                Kit.Tag = (byte)((int)ClothesSlot.Shoes + 1);
                Foot(side);
                Kit.Tag = (byte)((int)ClothesSlot.Bottom + 1);
            }
            if (kind == Bottoms.None)
            {
                Hips(wear.underwear, 0.985f, false, Shade(wear.underwear, 0.9f));
            }
            else if (kind == Bottoms.Skirt || kind == Bottoms.LongSkirt)
            {
                Hips(c, 1f, false, dark);
                Skirt(c, kind == Bottoms.Skirt ? 0.53f : 0.17f, kind == Bottoms.Skirt ? 1.42f : 1.55f);
            }
            else
            {
                bool belted = kind != Bottoms.Joggers && kind != Bottoms.SportShorts && kind != Bottoms.Leggings;
                Hips(c, kind == Bottoms.Leggings ? 0.985f : kind == Bottoms.Cargo ? 1.02f : 1f, belted, belted ? belt : dark);
            }
        }

        /// <summary>Shabby: a patch on one knee. Torn: a hole in the other one as well.</summary>
        private static void WornLeg(int side, Bottoms kind)
        {
            bool torn = wear.clothes.State(ClothesSlot.Bottom) == 3;
            float at = kind == Bottoms.Shorts || kind == Bottoms.SportShorts ? 0.70f : 0.46f;
            float grow = kind == Bottoms.Cargo ? 1.09f : kind == Bottoms.WideTrousers ? 1.23f : kind == Bottoms.Leggings ? 0.83f : kind == Bottoms.Shorts || kind == Bottoms.SportShorts ? 1.12f : 1f;
            Kit.Stuff = BodyStuff.Cloth;
            if (side > 0)
            {
                LegPanel(side, -0.42f, 0.30f, at, at + 0.085f, grow, 0.002f, BodyMeshKit.Mix(wear.trousers, PaleSole, 0.28f));
            }
            else if (torn)
            {
                LegPanel(side, -0.50f, 0.52f, at + 0.005f, at + 0.080f, grow, 0.0008f, BodyMeshKit.Mix(wear.trousers, PaleSole, 0.55f));
                Kit.Stuff = BodyStuff.Skin;
                LegPanel(side, -0.36f, 0.38f, at + 0.018f, at + 0.066f, grow, 0.0022f, Shade(skin, 0.9f));
                Kit.Stuff = BodyStuff.Cloth;
            }
        }

        /// <summary>One bell around both legs. Below the hips it follows the thighs and, when it is long, the shins, so that it also fits somebody who sits.</summary>
        private static void Skirt(Color32 cloth, float low, float flare)
        {
            int around = Around(34);
            int along = fine ? 14 : 8;
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Folds = 0.7f;
            for (int layer = 0; layer < 2; layer++)
            {
                Kit.Begin(around, along, true);
                for (int r = 0; r < along; r++)
                {
                    float k = r / (along - 1f);
                    float y = Mathf.Lerp(low, 1.012f, k);
                    float grow = Mathf.Lerp(flare, 1.03f, Mathf.Pow(k, 0.75f));
                    for (int s = 0; s < around; s++)
                    {
                        float a = 2f * Pi * s / around;
                        Vector2 p = SmoothBodyKit.Round(a, 2.2f);
                        float wave = (1f - k) * 0.012f * Mathf.Sin(a * 9f);
                        float w = body.waist * grow + wave - layer * 0.004f;
                        float d = body.depth * Mathf.Lerp(grow * 1.08f, 1.0f, k) + wave - layer * 0.004f + (1f - k) * 0.012f;
                        Vector3 at = new Vector3(p.x * w, y, p.y * d - 0.003f);
                        Kit.Point(at, Shade(cloth, layer == 1 ? 0.55f : r == 0 ? 0.85f : 1f), SkirtWeight(p.x, y));
                    }
                }
                Kit.End(layer == 1);
            }
            Kit.Folds = 0f;
        }

        private static BoneWeight SkirtWeight(float across, float y)
        {
            Bone right = y < 0.48f ? Bone.ShinRight : Bone.ThighRight;
            Bone left = y < 0.48f ? Bone.ShinLeft : Bone.ThighLeft;
            float legs = Mathf.SmoothStep(0f, 1f, (0.93f - y) / 0.16f);
            float r = Mathf.SmoothStep(0f, 1f, across * 0.9f + 0.5f);
            Bone main = r >= 0.5f ? right : left;
            Bone other = r >= 0.5f ? left : right;
            float share = Mathf.Max(r, 1f - r);
            if (legs < 1f)
            {
                return legs >= 0.5f ? new BoneWeight { boneIndex0 = (int)main, weight0 = legs, boneIndex1 = (int)Bone.Hips, weight1 = 1f - legs }
                    : new BoneWeight { boneIndex0 = (int)Bone.Hips, weight0 = 1f - legs, boneIndex1 = (int)main, weight1 = legs };
            }
            return new BoneWeight { boneIndex0 = (int)main, weight0 = share, boneIndex1 = (int)other, weight1 = 1f - share };
        }

        // ------------------------------------------------------------------ shoes

        /// <summary>How high a boot is that trousers go into; 0 for shoes that they fall over.</summary>
        private static float BootTop(Footwear kind)
        {
            return kind == Footwear.RubberBoots ? 0.37f : kind == Footwear.WinterBoots ? 0.24f : 0f;
        }

        /// <summary>The shaft of a boot around the ankle and up.</summary>
        private static void Shaft(float x, float top, float grow, Color32 colour, BodyStuff stuff)
        {
            Kit.Stuff = stuff;
            float w = body.leg * grow;
            bool tall = top > 0.21f;
            Kit.Tube(new[]
            {
                new Ring(x, 0.050f, -0.004f, w * 0.62f, 0.058f, colour), new Ring(x, 0.095f, -0.010f, w * 0.62f, 0.053f, colour), new Ring(x, Mathf.Lerp(0.095f, top, 0.6f), -0.008f, w * 0.70f, 0.056f, colour, 0.3f),
                new Ring(x, top, -0.008f, w * (tall ? 0.98f : 0.80f), tall ? 0.082f : 0.062f, colour), new Ring(x, top - 0.004f, -0.008f, w * (tall ? 0.90f : 0.72f), tall ? 0.075f : 0.056f, Shade(colour, 0.5f))
            }, Around(16), Between, 2.1f, false, false);
        }

        /// <summary>A flat strip over the foot: laces, the band of a sandal.</summary>
        private static void OverFoot(float x, float z, float half, float tall, float wide, Color32 colour)
        {
            Kit.Begin(7, 3, false);
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 7; c++)
                {
                    float a = Mathf.Lerp(-1.45f, 1.45f, c / 6f);
                    Kit.Point(new Vector3(x + Mathf.Sin(a) * wide, 0.012f + Mathf.Cos(a) * tall, z - (r - 1) * half), colour);
                }
            }
            Kit.End();
        }

        private static void Foot(int side)
        {
            Footwear kind = (Footwear)wear.clothes.Kind(ClothesSlot.Shoes);
            float x = side * body.waist * 0.5f;
            float size = body.leg / 0.072f;
            Color32 c = wear.shoes;
            Kit.Bone((int)(side > 0 ? Bone.ShinRight : Bone.ShinLeft));
            float wide = 0.040f * Mathf.Lerp(1f, size, 0.6f);
            switch (kind)
            {
                case Footwear.None:
                    Shoe(x, size, Socks, Socks, BodyStuff.Cloth, 0f, 1f);
                    Shaft(x, 0.20f, 0.92f, Socks, BodyStuff.Cloth);
                    break;
                case Footwear.Sneakers:
                    Shoe(x, size, c, PaleSole, BodyStuff.Cloth, 0.030f, 1f);
                    Laces(x, wide, 0.010f);
                    break;
                case Footwear.HighTops:
                    Shoe(x, size, c, PaleSole, BodyStuff.Cloth, 0.030f, 1f);
                    Shaft(x, 0.155f, 1.0f, c, BodyStuff.Cloth);
                    Laces(x, wide, 0.010f);
                    Kit.Ball(new Vector3(x + side * wide * 1.02f, 0.105f, -0.010f), new Vector3(0.004f, 0.018f, 0.018f), Quaternion.identity, Around(10), 4, PaleSole);
                    break;
                case Footwear.AnkleBoots:
                    Shoe(x, size, c, DarkSole, BodyStuff.Leather, 0.032f, 1.1f);
                    Shaft(x, 0.18f, 1.05f, c, BodyStuff.Leather);
                    break;
                case Footwear.RubberBoots:
                    Shoe(x, size * 1.12f, c, Shade(c, 0.6f), BodyStuff.Leather, 0.028f, 1.25f);
                    Shaft(x, 0.37f, 1.18f, c, BodyStuff.Leather);
                    break;
                case Footwear.Sandals:
                    Shoe(x, size, skin, skin, BodyStuff.Skin, 0f, 0.9f);
                    Kit.Stuff = BodyStuff.Leather;
                    Shoe(x, size, c, Shade(c, 0.7f), BodyStuff.Leather, 0.022f, 0f);
                    OverFoot(x, 0.085f, 0.014f, 0.056f, wide * 1.12f, c);
                    OverFoot(x, 0.030f, 0.010f, 0.082f, wide * 1.0f, c);
                    break;
                case Footwear.Loafers:
                    Shoe(x, size, c, DarkSole, BodyStuff.Leather, 0.018f, 0.72f);
                    Kit.Stuff = BodyStuff.Leather;
                    OverFoot(x, 0.070f, 0.011f, 0.056f, wide * 1.08f, Shade(c, 0.6f));
                    Kit.Tag = 0;
                    Shaft(x, 0.13f, 0.90f, Socks, BodyStuff.Cloth);
                    break;
                case Footwear.RunningShoes:
                    Shoe(x, size, c, PaleSole, BodyStuff.Cloth, 0.036f, 1f);
                    Laces(x, wide, 0.016f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Stuff = BodyStuff.Leather;
                        Kit.Ball(new Vector3(x + s * wide * 0.98f, 0.052f, 0.012f), new Vector3(0.005f, 0.008f, 0.050f), Quaternion.Euler(18f, 0f, 0f), Around(10), 4, PaleSole);
                    }
                    break;
                case Footwear.WinterBoots:
                    Shoe(x, size * 1.1f, c, DarkSole, BodyStuff.Leather, 0.036f, 1.2f);
                    Shaft(x, 0.24f, 1.18f, c, BodyStuff.Leather);
                    Kit.Stuff = BodyStuff.Hair;
                    Kit.Tube(new[]
                    {
                        new Ring(x, 0.215f, -0.008f, body.leg * 1.10f, 0.078f, PaleSole), new Ring(x, 0.236f, -0.008f, body.leg * 1.25f, 0.092f, PaleSole), new Ring(x, 0.257f, -0.008f, body.leg * 1.02f, 0.074f, PaleSole)
                    }, Around(16), Between, 2f, false, false);
                    break;
                case Footwear.Clogs:
                    Shoe(x, size * 1.22f, c, Shade(c, 0.8f), BodyStuff.Leather, 0.026f, 1.05f);
                    Kit.Ball(new Vector3(x, 0.052f, 0.186f), new Vector3(0.021f, 0.016f, 0.026f), Quaternion.Euler(-38f, 0f, 0f), Around(10), 6, c);
                    Kit.Tag = 0;
                    Shaft(x, 0.14f, 0.92f, Socks, BodyStuff.Cloth);
                    break;
                default:
                    Shoe(x, size, c, DarkSole, BodyStuff.Leather, 0.020f, 1f);
                    break;
            }
            if (wear.clothes.State(ClothesSlot.Shoes) == 3 && kind != Footwear.Sandals && kind != Footwear.None)
            {
                // The sole lets go: a sock looks out.
                Kit.Tag = 0;
                Kit.Stuff = BodyStuff.Cloth;
                Kit.Ball(new Vector3(x + 0.010f, 0.040f, 0.172f), new Vector3(0.018f, 0.012f, 0.016f), Quaternion.identity, Around(8), 4, Socks);
            }
            Kit.Stuff = BodyStuff.Cloth;
        }

        private static void Laces(float x, float wide, float up)
        {
            Kit.Stuff = BodyStuff.Cloth;
            for (int i = 0; i < (fine ? 4 : 2); i++)
            {
                float k = fine ? i / 3f : i;
                OverFoot(x, Mathf.Lerp(0.045f, 0.105f, k), 0.004f, Mathf.Lerp(0.072f, 0.050f, k) + up, wide * 0.72f, PaleSole);
            }
        }
    }
}
