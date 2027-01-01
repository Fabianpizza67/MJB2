using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>The ten jackets and coats of the rounded body: one open shell with other lengths, edges and collars.</summary>
    public static partial class FineBody
    {
        /// <summary>What makes one jacket look different from another.</summary>
        private struct JacketCut
        {
            public float low;

            /// <summary>Half the opening in front, in radians, at the hem and at the chest.</summary>
            public float openLow;
            public float openHigh;
            public float thick;
            public float folds;
            public BodyStuff stuff;

            /// <summary>Quilted: how far the rolls stand out, and how many there are.</summary>
            public float rolls;
            public int number;
        }

        private static void Jacket(Jackets kind)
        {
            Color32 c = wear.overColour;
            Color32 dark = Shade(c, 0.74f);
            Color32 silver = CharacterMeshBuilder.Silver;
            float grow = 0.009f;
            BodyStuff stuff = BodyStuff.Cloth;
            Color32? cuff = null;
            switch (kind)
            {
                case Jackets.DenimJacket:
                    Shell(new JacketCut { low = 0.960f, openLow = 0.26f, openHigh = 0.30f, thick = 0.012f, folds = 0.45f, stuff = BodyStuff.Cloth }, c);
                    Collar(c, 0.036f, 0.022f);
                    Wrap(0.960f, 0.998f, 0.0180f, dark, 0.27f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Panel(s * 0.72f - 0.24f, s * 0.72f + 0.24f, 1.235f, 1.320f, 0.0140f, Shade(c, 0.90f), 4, 4);
                        Panel(s * 0.72f - 0.26f, s * 0.72f + 0.26f, 1.300f, 1.334f, 0.0165f, dark, 4, 3);
                        Buttons(1.308f, 1.308f, 1, silver, s * 0.72f, 0.0200f);
                        Edge(1.00f, 1.42f, s * 0.31f, 0.0135f, dark);
                    }
                    cuff = dark;
                    break;
                case Jackets.LeatherJacket:
                    stuff = BodyStuff.Leather;
                    Shell(new JacketCut { low = 0.958f, openLow = 0.24f, openHigh = 0.36f, thick = 0.013f, stuff = stuff }, c);
                    Lapels(c, 1.22f, 0.36f, 0.24f, 0.0150f, stuff);
                    Collar(c, 0.040f, 0.022f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Edge(0.985f, 1.24f, s * 0.25f, 0.0150f, silver);
                        Panel(s * 0.95f - 0.02f, s * 0.95f + 0.02f, 1.06f, 1.15f, 0.0155f, silver, 3, 3);
                    }
                    Wrap(0.958f, 0.990f, 0.0185f, dark, 0.25f);
                    grow = 0.008f;
                    break;
                case Jackets.Bomber:
                    Shell(new JacketCut { low = 0.960f, openLow = -0.03f, openHigh = -0.03f, thick = 0.018f, folds = 0.8f, stuff = BodyStuff.Cloth }, c);
                    Neck(dark, 1.424f, 1.478f, 0.013f);
                    Wrap(0.955f, 1.000f, 0.0225f, dark, 0f);
                    Edge(1.00f, 1.43f, 0f, 0.0195f, silver, 0.03f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Panel(s * 0.80f - 0.03f, s * 0.80f + 0.03f, 1.06f, 1.16f, 0.0190f, dark, 3, 4);
                    }
                    grow = 0.014f;
                    cuff = dark;
                    break;
                case Jackets.Blazer:
                    Shell(new JacketCut { low = 0.860f, openLow = 0.30f, openHigh = 0.30f, thick = 0.011f, folds = 0.2f, stuff = BodyStuff.Cloth }, c);
                    Lapels(c, 1.10f, 0.32f, 0.27f, 0.0130f, BodyStuff.Cloth);
                    Collar(c, 0.030f, 0.020f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Panel(s * 0.92f - 0.26f, s * 0.92f + 0.26f, 0.985f, 1.008f, 0.0140f, dark, 4, 3);
                    }
                    Panel(-0.80f, -0.50f, 1.290f, 1.306f, 0.0130f, PaleSole, 4, 3);
                    Buttons(1.02f, 1.09f, 2, Shade(c, 0.5f), 0.36f, 0.0150f);
                    grow = 0.006f;
                    break;
                case Jackets.Raincoat:
                    stuff = BodyStuff.Leather;
                    Shell(new JacketCut { low = 0.720f, openLow = -0.03f, openHigh = -0.03f, thick = 0.020f, stuff = stuff }, c);
                    Kit.Stuff = stuff;
                    Hood(c, true);
                    Kit.Stuff = stuff;
                    Edge(0.80f, 1.42f, 0f, 0.0215f, Shade(c, 0.88f), 0.05f);
                    Buttons(0.86f, 1.36f, 5, PaleSole, 0f, 0.0250f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Panel(s * 0.90f - 0.27f, s * 0.90f + 0.27f, 0.985f, 1.030f, 0.0235f, Shade(c, 0.88f), 4, 3);
                    }
                    grow = 0.015f;
                    break;
                case Jackets.Puffer:
                case Jackets.BodyWarmer:
                    bool warmer = kind == Jackets.BodyWarmer;
                    Shell(new JacketCut { low = warmer ? 0.958f : 0.915f, openLow = -0.03f, openHigh = -0.03f, thick = warmer ? 0.013f : 0.018f, stuff = BodyStuff.Cloth, folds = 0.15f, rolls = warmer ? 0.010f : 0.014f, number = warmer ? 6 : 7 }, c);
                    Neck(c, 1.420f, warmer ? 1.482f : 1.505f, warmer ? 0.014f : 0.018f);
                    Edge(warmer ? 0.985f : 0.93f, 1.42f, 0f, warmer ? 0.0200f : 0.0260f, dark, 0.035f);
                    grow = 0.018f;
                    break;
                case Jackets.Cardigan:
                    Shell(new JacketCut { low = 0.900f, openLow = 0.24f, openHigh = 0.20f, thick = 0.012f, folds = 0.6f, stuff = BodyStuff.Cloth }, c);
                    Wrap(0.900f, 0.940f, 0.0175f, dark, 0.25f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Edge(0.905f, 1.425f, s * 0.27f, 0.0140f, dark, 0.05f);
                        Panel(s * 0.95f - 0.25f, s * 0.95f + 0.25f, 0.985f, 1.080f, 0.0140f, Shade(c, 0.92f), 4, 4);
                    }
                    Buttons(0.96f, 1.22f, 4, PaleSole, 0.27f, 0.0165f);
                    cuff = dark;
                    break;
                case Jackets.TrackJacket:
                    Shell(new JacketCut { low = 0.960f, openLow = -0.03f, openHigh = -0.03f, thick = 0.012f, folds = 0.5f, stuff = BodyStuff.Cloth }, c);
                    Neck(c, 1.424f, 1.488f, 0.010f);
                    Wrap(0.955f, 0.990f, 0.0170f, dark, 0f);
                    Edge(0.975f, 1.43f, 0f, 0.0145f, PaleSole, 0.03f);
                    cuff = dark;
                    break;
                default:
                    Coat(c);
                    Yoke(c, 0.012f, 0.42f);
                    grow = 0.006f;
                    break;
            }
            for (int side = -1; side <= 1 && kind != Jackets.BodyWarmer; side += 2)
            {
                Sleeve(side, 0, grow, c, stuff, kind == Jackets.LeatherJacket || kind == Jackets.Raincoat ? 0f : 1f, cuff, kind == Jackets.Puffer ? 0.011f : 0f);
                if (kind == Jackets.TrackJacket)
                {
                    SleeveStripe(side, grow, PaleSole, 0.21f);
                    SleeveStripe(side, grow, PaleSole, -0.21f);
                }
            }
            if (wear.clothes.State(ClothesSlot.Jacket) >= 2)
            {
                Worn(c, wear.clothes.State(ClothesSlot.Jacket) == 3, kind == Jackets.Puffer || kind == Jackets.Raincoat || kind == Jackets.BodyWarmer ? 0.026f : 0.016f);
            }
            Kit.Stuff = BodyStuff.Cloth;
        }

        /// <summary>The body of a jacket, outside and lining, open in front.</summary>
        private static void Shell(in JacketCut cut, Color32 colour)
        {
            int across = fine ? 34 : 18;
            int along = cut.number > 0 ? (fine ? cut.number * 4 + 1 : cut.number * 2 + 1) : fine ? 16 : 8;
            Kit.Stuff = cut.stuff;
            byte tag = Kit.Tag;
            for (int layer = 0; layer < 2; layer++)
            {
                // No design on the lining.
                Kit.Tag = layer == 0 ? tag : (byte)0;
                Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
                Kit.Begin(across, along, false);
                for (int r = 0; r < along; r++)
                {
                    float k = r / (along - 1f);
                    float y = Mathf.Lerp(cut.low, 1.432f, k);
                    float skirt = Mathf.Clamp01((0.98f - y) / 0.19f);
                    float gap = Mathf.Lerp(cut.openLow, cut.openHigh, Mathf.Clamp01((y - 1.0f) / 0.3f)) + 0.25f * Mathf.Clamp01((y - 1.35f) / 0.1f) * (cut.openHigh > 0f ? 1f : 0f);
                    float roll = cut.number > 0 && layer == 0 ? cut.rolls * Mathf.Abs(Mathf.Sin(k * cut.number * Pi)) : 0f;
                    Kit.Folds = cut.folds * Mathf.Lerp(1f, 0.6f, k);
                    for (int c = 0; c < across; c++)
                    {
                        float a = Mathf.Lerp(gap, 2f * Pi - gap, c / (across - 1f));
                        float edge = Mathf.Clamp01(Mathf.Min(c, across - 1 - c) / 1.5f);
                        float out0 = (cut.thick + 0.022f * skirt) * Mathf.Lerp(0.8f, 1f, edge) + roll - (layer == 1 ? 0.004f : 0f) + 0.005f * skirt * Mathf.Sin(a * 5f);
                        Kit.Point(OnChest(a, y, out0), Shade(colour, layer == 1 ? 0.55f : cut.number > 0 ? Mathf.Lerp(0.86f, 1f, roll / cut.rolls) : 1f));
                    }
                }
                Kit.End(layer == 1);
            }
            Kit.Tag = tag;
            Kit.Folds = 0f;
            Kit.Bone((int)Bone.Spine);
            Yoke(colour, cut.thick, cut.openHigh);
        }

        /// <summary>The top of a jacket: from the shoulders up to the neck, so that the shirt does not show there.</summary>
        private static void Yoke(Color32 colour, float thick, float gap)
        {
            int across = fine ? 30 : 16;
            Kit.Begin(across, 4, false);
            for (int r = 0; r < 4; r++)
            {
                float k = r / 3f;
                float open = gap > 0f ? Mathf.Lerp(gap + 0.18f, 0.95f, k) : gap;
                for (int c = 0; c < across; c++)
                {
                    float a = Mathf.Lerp(open, 2f * Pi - open, c / (across - 1f));
                    Vector3 low = OnChest(a, 1.424f, thick);
                    Vector3 high = new Vector3(Mathf.Sin(a) * 0.080f, 1.462f, Mathf.Cos(a) * 0.077f + NeckShift);
                    Vector3 at = Vector3.Lerp(low, high, k);
                    at.y += 0.006f * Mathf.Sin(k * Pi);
                    Kit.Point(at, colour);
                }
            }
            Kit.End();
        }

        /// <summary>A thin line from low to high: a zip, or a row of stitches along the opening.</summary>
        private static void Edge(float low, float high, float angle, float above, Color32 colour, float half = 0.022f)
        {
            Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
            Panel(angle - half, angle + half, low, high, above, colour, 3, fine ? 12 : 6);
            Kit.Bone((int)Bone.Spine);
        }

        /// <summary>The turned-back edges of a blazer or a biker jacket: narrow at the button, wide on the chest.</summary>
        private static void Lapels(Color32 colour, float low, float gap, float wide, float above, BodyStuff stuff)
        {
            Kit.Stuff = stuff;
            Kit.Bone((int)Bone.Spine);
            int along = fine ? 8 : 5;
            for (int s = -1; s <= 1; s += 2)
            {
                Kit.Begin(3, along, false);
                for (int r = 0; r < along; r++)
                {
                    float k = r / (along - 1f);
                    float y = Mathf.Lerp(low, 1.422f, k);
                    float reach = wide * Mathf.Sin(Mathf.Min(1f, k * 1.25f) * Pi * 0.5f) * (k > 0.8f ? Mathf.Lerp(1f, 0.55f, (k - 0.8f) / 0.2f) : 1f);
                    for (int c = 0; c < 3; c++)
                    {
                        float a = gap * 0.92f + reach * (s > 0 ? c : 2 - c) * 0.5f;
                        Kit.Point(OnChest(s * a, y, above + (c == 1 ? 0.004f : 0.0015f)), Shade(colour, 0.86f));
                    }
                }
                Kit.End();
            }
        }
    }
}
