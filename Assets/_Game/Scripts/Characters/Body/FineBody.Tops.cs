using CityGame.Characters.Animation;
using UnityEngine;
using Ring = CityGame.Characters.Body.SmoothBodyKit.Ring;

namespace CityGame.Characters.Body
{
    /// <summary>What is worn on the chest and the arms of the rounded body: shirts and jackets, and plain underwear where there is nothing.</summary>
    public static partial class FineBody
    {
        private const float KnitLoose = 0.008f;

        // The sleeve from the wrist to the shoulder: height, how far out from the arm, forward, width and depth as parts of the arm, folds.
        private static readonly float[] SleeveY = { 0.852f, 0.872f, 0.96f, 1.06f, 1.13f, 1.22f, 1.30f, 1.355f, 1.392f, 1.412f, 1.420f };
        private static readonly float[] SleeveX = { 0.020f, 0.020f, 0.017f, 0.014f, 0.012f, 0.008f, -0.002f, -0.010f, -0.024f, -0.040f, -0.052f };
        private static readonly float[] SleeveZ = { 0.019f, 0.018f, 0.013f, 0.008f, 0.003f, 0f, 0f, -0.002f, -0.004f, -0.006f, -0.007f };
        private static readonly float[] SleeveWide = { 0.74f, 0.80f, 0.95f, 1.06f, 1.04f, 1.12f, 1.20f, 1.16f, 0.94f, 0.62f, 0.25f };
        private static readonly float[] SleeveDeep = { 0.80f, 0.86f, 0.98f, 1.08f, 1.12f, 1.18f, 1.38f, 1.42f, 1.20f, 0.80f, 0.35f };
        private static readonly float[] SleeveFolds = { 0.7f, 0.9f, 0.5f, 0.75f, 0.95f, 0.6f, 0.4f, 0.3f, 0.2f, 0.1f, 0f };

        private static void Dressed(byte gender)
        {
            loose = 0f;
            Kit.Tag = (byte)((int)ClothesSlot.Bottom + 1);
            Below(gender);
            Jackets jacket = (Jackets)wear.clothes.Kind(ClothesSlot.Jacket);
            Tops top = (Tops)wear.clothes.Kind(ClothesSlot.Top);
            bool sleeved = jacket != Jackets.None && jacket != Jackets.BodyWarmer;
            Kit.Tag = (byte)((int)ClothesSlot.Top + 1);
            Top(top, gender, sleeved);
            if (jacket != Jackets.None)
            {
                Kit.Tag = (byte)((int)ClothesSlot.Jacket + 1);
                Jacket(jacket);
            }
            loose = 0f;
        }

        // ------------------------------------------------------------------ arms

        private static void BareArm(int side, bool shoulder)
        {
            float arm = body.arm;
            float x = body.shoulder + arm * 0.58f;
            int upper = (int)(side > 0 ? Bone.UpperArmRight : Bone.UpperArmLeft);
            int fore = (int)(side > 0 ? Bone.ForearmRight : Bone.ForearmLeft);
            float h = side * (x + 0.020f);
            Kit.Stuff = BodyStuff.Skin;
            Kit.Bend(fore, upper, 1.09f, 1.17f);
            Ring[] rings = new Ring[shoulder ? 11 : 6];
            rings[0] = new Ring(h, 0.835f, 0.020f, arm * 0.56f, arm * 0.70f, skin);
            rings[1] = new Ring(h, 0.87f, 0.019f, arm * 0.58f, arm * 0.70f, skin);
            rings[2] = new Ring(side * (x + 0.017f), 0.96f, 0.013f, arm * 0.80f, arm * 0.84f, skin);
            rings[3] = new Ring(side * (x + 0.014f), 1.05f, 0.008f, arm * 0.95f, arm * 0.95f, skin);
            rings[4] = new Ring(side * (x + 0.012f), 1.13f, 0.003f, arm * 0.88f, arm * 0.92f, skin);
            rings[5] = new Ring(side * (x + 0.008f), 1.22f, 0f, arm * 0.95f, arm * 1.0f, skin);
            if (shoulder)
            {
                rings[6] = new Ring(side * (x - 0.004f), 1.30f, 0f, arm * 1.06f, arm * 1.18f, skin);
                rings[7] = new Ring(side * (x - 0.014f), 1.355f, -0.002f, arm * 1.06f, arm * 1.24f, skin);
                rings[8] = new Ring(side * (x - 0.028f), 1.390f, -0.004f, arm * 0.90f, arm * 1.08f, skin);
                rings[9] = new Ring(side * (x - 0.044f), 1.408f, -0.006f, arm * 0.60f, arm * 0.74f, skin);
                rings[10] = new Ring(side * (x - 0.056f), 1.415f, -0.007f, arm * 0.25f, arm * 0.35f, skin);
            }
            Kit.Tube(rings, Around(14), Between, 2f, false, shoulder);
            Kit.Bone(fore);
            Hand(h, side, Mathf.Lerp(1f, arm / 0.047f, 0.5f));
        }

        /// <param name="from">Where it begins: 0 at the wrist, 5 just above the elbow.</param>
        /// <param name="grow">Metres wider than the sleeve of a shirt.</param>
        private static void Sleeve(int side, int from, float grow, Color32 cloth, BodyStuff stuff, float folds = 1f, Color32? cuff = null, float rolls = 0f)
        {
            float arm = body.arm;
            float x = body.shoulder + arm * 0.58f;
            Kit.Stuff = stuff;
            Kit.Bend((int)(side > 0 ? Bone.ForearmRight : Bone.ForearmLeft), (int)(side > 0 ? Bone.UpperArmRight : Bone.UpperArmLeft), 1.09f, 1.17f);
            Kit.Tag |= ClothUv.Sleeve;
            if (rolls > 0f)
            {
                Rolls(side, grow, rolls, cloth);
                Kit.Tag &= 15;
                return;
            }
            bool half = from > 0;
            Ring[] rings = new Ring[SleeveY.Length - from + (half ? 2 : 0)];
            for (int i = 0; i < rings.Length; i++)
            {
                if (half && i < 2)
                {
                    // The open end of a short sleeve.
                    rings[i] = new Ring(side * (x + 0.0085f), i == 0 ? 1.175f : 1.19f, 0f, arm * (i == 0 ? 1.22f : 1.27f) + grow, arm * (i == 0 ? 1.30f : 1.35f) + grow, i == 0 ? Shade(cloth, 0.65f) : cuff ?? cloth, 0.7f * folds);
                    continue;
                }
                int k = i + from - (half ? 2 : 0);
                float wider = grow * Mathf.Clamp01((10 - k) / 2.5f) * (k < 2 && !half ? 0.6f : 1f);
                rings[i] = new Ring(side * (x + SleeveX[k]), SleeveY[k], SleeveZ[k], arm * SleeveWide[k] + wider, arm * SleeveDeep[k] + wider,
                    k == 0 ? Shade(cuff ?? cloth, 0.7f) : k == 1 && cuff.HasValue ? cuff.Value : cloth, SleeveFolds[k] * folds);
            }
            Kit.Tube(rings, Around(16), Between, 2.1f, false, true);
            Kit.Tag &= 15;
        }

        /// <summary>The quilted sleeve of a winter coat.</summary>
        private static void Rolls(int side, float grow, float rolls, Color32 cloth)
        {
            float arm = body.arm;
            float x = body.shoulder + arm * 0.58f;
            int steps = fine ? 4 : 2;
            const int number = 7;
            Ring[] rings = new Ring[number * steps + 3];
            for (int i = 0; i < rings.Length; i++)
            {
                float y = i <= number * steps ? Mathf.Lerp(0.858f, 1.375f, i / (float)(number * steps)) : i == rings.Length - 2 ? 1.408f : 1.422f;
                int k = 0;
                while (k < SleeveY.Length - 2 && y > SleeveY[k + 1])
                {
                    k++;
                }
                float t = Mathf.Clamp01((y - SleeveY[k]) / (SleeveY[k + 1] - SleeveY[k]));
                float roll = i <= number * steps ? rolls * Mathf.Abs(Mathf.Sin(i / (float)steps * Pi)) : 0f;
                float wider = i >= rings.Length - 2 ? 0f : grow * 0.6f + roll;
                rings[i] = new Ring(side * (x + Mathf.Lerp(SleeveX[k], SleeveX[k + 1], t)), y, Mathf.Lerp(SleeveZ[k], SleeveZ[k + 1], t), arm * Mathf.Lerp(SleeveWide[k], SleeveWide[k + 1], t) + wider,
                    arm * Mathf.Lerp(SleeveDeep[k], SleeveDeep[k + 1], t) + wider, Shade(cloth, Mathf.Lerp(0.86f, 1f, roll / rolls)), 0.15f);
            }
            Kit.Tube(rings, Around(16), 1, 2.1f, false, true);
        }

        /// <summary>A stripe down the outside of a sleeve, from the shoulder to the wrist.</summary>
        private static void SleeveStripe(int side, float grow, Color32 colour, float at = 0f)
        {
            float arm = body.arm;
            float x = body.shoulder + arm * 0.58f;
            int along = fine ? 14 : 8;
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bend((int)(side > 0 ? Bone.ForearmRight : Bone.ForearmLeft), (int)(side > 0 ? Bone.UpperArmRight : Bone.UpperArmLeft), 1.09f, 1.17f);
            Kit.Tag |= ClothUv.Sleeve;
            Kit.Begin(3, along, false);
            for (int r = 0; r < along; r++)
            {
                float y = Mathf.Lerp(0.875f, 1.335f, r / (along - 1f));
                int k = 0;
                while (k < SleeveY.Length - 2 && y > SleeveY[k + 1])
                {
                    k++;
                }
                float t = Mathf.Clamp01((y - SleeveY[k]) / (SleeveY[k + 1] - SleeveY[k]));
                float wide = arm * Mathf.Lerp(SleeveWide[k], SleeveWide[k + 1], t) + grow + 0.0022f;
                float deep = arm * Mathf.Lerp(SleeveDeep[k], SleeveDeep[k + 1], t) + grow + 0.0022f;
                for (int c = 0; c < 3; c++)
                {
                    float a = side * Pi * 0.5f + at + (c - 1) * 0.17f;
                    Kit.Point(new Vector3(side * (x + Mathf.Lerp(SleeveX[k], SleeveX[k + 1], t)) + Mathf.Sin(a) * wide, y, Mathf.Cos(a) * deep + Mathf.Lerp(SleeveZ[k], SleeveZ[k + 1], t)), colour);
                }
            }
            Kit.End();
            Kit.Tag &= 15;
        }

        // ------------------------------------------------------------------ shirts

        /// <summary>The bare upper body, with plain underwear on it.</summary>
        private static void BareChest(byte gender, bool underwear)
        {
            loose = -0.007f;
            Kit.Stuff = BodyStuff.Skin;
            Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
            Ring[] rings = new Ring[ChestY.Length + 1];
            for (int i = 0; i < ChestY.Length; i++)
            {
                ChestAt(i, out float wide, out float deep, out float shift, out _);
                rings[i] = new Ring(0f, ChestY[i], shift, wide, deep, skin);
            }
            rings[ChestY.Length] = new Ring(0f, 1.458f, NeckShift, NeckWide - 0.006f, NeckDeep - 0.004f, skin);
            Kit.Tube(rings, Around(30), Between, 2.45f, false, false);
            Kit.Stuff = BodyStuff.Cloth;
            if (underwear && gender == 0)
            {
                // A plain sports top.
                Color32 c = wear.underwear;
                Wrap(1.205f, 1.335f, 0.0065f, c, 0f);
                Wrap(1.198f, 1.214f, 0.0078f, Shade(c, 0.88f), 0f);
                Straps(c, 1.325f, 0.0045f);
            }
            else if (underwear && gender == 2)
            {
                Singlet(wear.underwear, 0.002f);
            }
        }

        private static void Straps(Color32 colour, float low, float above)
        {
            Kit.Bone((int)Bone.Spine);
            for (int s = -1; s <= 1; s += 2)
            {
                Panel(s * 0.66f - 0.13f, s * 0.66f + 0.13f, low, 1.434f, above, colour, 4, fine ? 7 : 4);
                Panel(Pi + s * 0.66f - 0.13f, Pi + s * 0.66f + 0.13f, low, 1.434f, above, colour, 4, fine ? 7 : 4);
            }
        }

        /// <summary>A shirt without sleeves: from the hips to below the arms, and two broad straps.</summary>
        private static void Singlet(Color32 colour, float above)
        {
            int around = Around(30);
            int along = fine ? 13 : 7;
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
            Kit.Begin(around, along, true);
            for (int r = 0; r < along; r++)
            {
                float k = r / (along - 1f);
                Kit.Folds = Mathf.Lerp(0.9f, 0.3f, k);
                for (int s = 0; s < around; s++)
                {
                    float a = 2f * Pi * s / around;
                    // Lower under the arms and in the middle, higher where the straps are.
                    float high = 1.352f - 0.042f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 3f);
                    Kit.Point(OnChest(a, Mathf.Lerp(0.965f, high, k), r == along - 1 ? 0.001f : 0.0075f + above), r == 0 ? Shade(colour, 0.7f) : colour);
                }
            }
            Kit.End();
            Kit.Folds = 0f;
            Straps(colour, 1.325f, 0.0065f + above);
        }

        private static void Top(Tops kind, byte gender, bool underSleeves)
        {
            Color32 c = wear.shirt;
            Color32 dark = Shade(c, 0.80f);
            if (kind == Tops.None || kind == Tops.TankTop)
            {
                BareChest(gender, kind == Tops.None);
                if (kind == Tops.TankTop)
                {
                    Singlet(c, 0f);
                }
                loose = 0f;
            }
            else
            {
                bool knit = kind == Tops.Sweater || kind == Tops.Hoodie;
                loose = knit ? KnitLoose : 0f;
                Torso(kind != Tops.Turtleneck && kind != Tops.Hoodie);
            }
            bool sleeves = kind == Tops.Longsleeve || kind == Tops.Shirt || kind == Tops.StripedShirt || kind == Tops.Turtleneck || kind == Tops.Sweater || kind == Tops.Hoodie;
            float grow = loose > 0f ? 0.006f : 0f;
            for (int side = -1; side <= 1; side += 2)
            {
                bool arms = kind == Tops.None || kind == Tops.TankTop;
                BareArm(side, arms && !underSleeves);
                if (!arms && !underSleeves)
                {
                    Sleeve(side, sleeves ? 0 : 5, grow, c, BodyStuff.Cloth, 1f, loose > 0f || kind == Tops.Polo ? dark : (Color32?)null);
                }
            }
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Spine);
            switch (kind)
            {
                case Tops.Polo:
                    Collar(c, 0.034f);
                    Strip(0f, 0.012f, 1.30f, 1.43f, 0.0025f, dark);
                    Buttons(1.32f, 1.41f, 3, PaleSole);
                    break;
                case Tops.StripedShirt:
                    Color32 other = BodyMeshKit.Mix(PaleSole, c, c.r + c.g + c.b > 560 ? 0f : 0.05f);
                    other = c.r + c.g + c.b > 560 ? new Color32(50, 58, 78, 255) : other;
                    for (int i = 0; i < 6; i++)
                    {
                        float y = 1.03f + i * 0.066f;
                        Stripe(y, y + 0.026f, other);
                    }
                    break;
                case Tops.Turtleneck:
                    Neck(c, 1.428f, 1.505f, 0.004f);
                    break;
                case Tops.Sweater:
                    Stripe(0.968f, 1.005f, dark, 0.003f);
                    break;
                case Tops.Hoodie:
                    Hood(c, false);
                    Stripe(0.968f, 1.005f, dark, 0.003f);
                    Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
                    Panel(-0.72f, 0.72f, 1.02f, 1.13f, 0.007f, Shade(c, 0.93f), fine ? 9 : 5, 4);
                    Kit.Bone((int)Bone.Spine);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Strip(s * 0.20f, 0.0035f, 1.30f, 1.425f, 0.005f, PaleSole);
                    }
                    break;
            }
            if (wear.clothes.State(ClothesSlot.Top) >= 2 && kind != Tops.None && wear.clothes.Kind(ClothesSlot.Jacket) == 0)
            {
                Worn(c, wear.clothes.State(ClothesSlot.Top) == 3, 0f);
            }
        }

        /// <summary>Shabby: a patch. Torn: holes with a frayed edge as well.</summary>
        private static void Worn(Color32 colour, bool torn, float above)
        {
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Spine);
            Panel(0.55f, 0.90f, 1.10f, 1.165f, above + 0.003f, BodyMeshKit.Mix(colour, PaleSole, 0.3f), 4, 4);
            if (!torn)
            {
                return;
            }
            Color32 thread = BodyMeshKit.Mix(colour, PaleSole, 0.55f);
            Panel(-0.86f, -0.44f, 1.19f, 1.262f, above + 0.0015f, thread, 4, 4);
            Panel(Pi - 0.30f, Pi + 0.22f, 1.24f, 1.322f, above + 0.0015f, thread, 4, 4);
            Kit.Stuff = above > 0f ? BodyStuff.Cloth : BodyStuff.Skin;
            Color32 under = above > 0f ? Shade(colour, 0.4f) : Shade(skin, 0.9f);
            Panel(-0.80f, -0.51f, 1.203f, 1.249f, above + 0.003f, under, 4, 4);
            Panel(Pi - 0.22f, Pi + 0.14f, 1.253f, 1.309f, above + 0.003f, under, 4, 4);
            Kit.Stuff = BodyStuff.Cloth;
        }

        private static void Stripe(float low, float high, Color32 colour, float above = 0.0016f)
        {
            Wrap(low, high, above, colour, 0f);
        }

        /// <summary>A band of cloth around the chest that follows it closely, with a thin edge above and below.</summary>
        /// <param name="gap">Half the opening it leaves in front, in radians; 0 for none.</param>
        private static void Wrap(float low, float high, float above, Color32 colour, float gap)
        {
            bool closed = gap <= 0f;
            int across = closed ? Around(30) : fine ? 30 : 16;
            int along = Mathf.Max(4, Mathf.CeilToInt((high - low) / (fine ? 0.012f : 0.03f)) + 3);
            Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
            Kit.Begin(across, along, closed);
            for (int r = 0; r < along; r++)
            {
                float y = Mathf.Lerp(low, high, (r - 1f) / (along - 3f));
                bool edge = r == 0 || r == along - 1;
                for (int c = 0; c < across; c++)
                {
                    float a = closed ? 2f * Pi * c / across : Mathf.Lerp(gap, 2f * Pi - gap, c / (across - 1f));
                    Kit.Point(OnChest(a, y, edge ? Mathf.Max(0f, above - 0.006f) : above + 0.018f * Mathf.Clamp01((0.98f - y) / 0.19f)), colour);
                }
            }
            Kit.End();
            Kit.Bone((int)Bone.Spine);
        }

        private static void Buttons(float low, float high, int number, Color32 colour, float angle = 0f, float above = 0.004f)
        {
            for (int i = 0; i < number; i++)
            {
                Kit.Ball(OnChest(angle, Mathf.Lerp(low, high, number == 1 ? 0f : i / (number - 1f)), above), new Vector3(0.0052f, 0.0052f, 0.0028f), Quaternion.identity, Around(8), 4, colour);
            }
        }

        /// <summary>A round collar in the neck, closed all around.</summary>
        private static void Neck(Color32 colour, float low, float high, float grow)
        {
            Kit.Bend((int)Bone.Spine, (int)Bone.Head, 1.43f, 1.52f);
            Kit.Tube(new[]
            {
                new Ring(0f, low, -0.008f, 0.076f + grow, 0.072f + grow, colour, 0.3f), new Ring(0f, Mathf.Lerp(low, high, 0.4f), -0.007f, 0.060f + grow, 0.062f + grow, colour, 0.6f), new Ring(0f, high, -0.006f, 0.057f + grow, 0.060f + grow, colour, 0.5f),
                new Ring(0f, high - 0.004f, -0.006f, 0.051f + grow, 0.055f + grow, Shade(colour, 0.6f))
            }, Around(20), Between, 2f, false, false);
            Kit.Bone((int)Bone.Spine);
        }

        /// <summary>A collar that is folded down, with two points in front.</summary>
        private static void Collar(Color32 colour, float drop, float grow = 0f)
        {
            int around = fine ? 29 : 15;
            Kit.Bone((int)Bone.Spine);
            for (int layer = 0; layer < 2; layer++)
            {
                Kit.Begin(around, 3, false);
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 0; c < around; c++)
                    {
                        float a = Mathf.Lerp(0.13f, 2f * Pi - 0.13f, c / (around - 1f));
                        float front = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 6f);
                        float k = 1f - r * 0.5f;
                        float up = 1.474f - 0.026f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 3f);
                        float reach = 0.067f + grow + k * (0.026f + 0.010f * front) - layer * 0.003f;
                        Kit.Point(new Vector3(Mathf.Sin(a) * reach, up - k * (drop + 0.020f * front), Mathf.Cos(a) * (reach - 0.002f) - 0.006f), Shade(colour, layer == 1 ? 0.6f : 0.94f));
                    }
                }
                Kit.End(layer == 1);
            }
        }

        /// <summary>A hood that lies on the back.</summary>
        private static void Hood(Color32 colour, bool wide)
        {
            float g = wide ? 0.010f : 0f;
            Kit.Bone((int)Bone.Spine);
            Kit.Folds = 0.5f;
            Vector3[] line = new Vector3[fine ? 15 : 9];
            float[] thick = new float[line.Length];
            for (int i = 0; i < line.Length; i++)
            {
                float k = i / (line.Length - 1f);
                float a = Mathf.Lerp(0.35f, 2f * Pi - 0.35f, k);
                float back = 0.5f - 0.5f * Mathf.Cos(a);
                line[i] = new Vector3(Mathf.Sin(a) * (0.074f + g), 1.432f + 0.018f * back, Mathf.Cos(a) * (0.072f + g) - 0.012f - 0.020f * back * back);
                thick[i] = 0.012f + g * 0.4f + 0.016f * back * back;
            }
            Kit.Line(line, thick, Around(10), colour);
            Kit.Ball(new Vector3(0f, 1.388f, -body.depth * 0.86f - 0.026f - g), new Vector3(0.112f, 0.078f, 0.030f), Quaternion.Euler(14f, 0f, 0f), Around(18), fine ? 9 : 6, Shade(colour, 0.95f));
            Kit.Folds = 0f;
        }
    }
}
