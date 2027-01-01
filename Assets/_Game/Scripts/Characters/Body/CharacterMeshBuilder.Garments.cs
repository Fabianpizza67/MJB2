using CityGame.Characters.Animation;
using UnityEngine;
using BottomKind = CityGame.Characters.Bottoms;

namespace CityGame.Characters.Body
{
    /// <summary>
    /// Own clothes on the simple body of Low: the same kinds and colours as <see cref="FineBody"/> draws, each made of a few boxes, so that a street full of
    /// people stays as cheap as it was. This file: what covers the body.
    /// </summary>
    public static partial class CharacterMeshBuilder
    {
        private static readonly Color32 SockWhite = new Color32(222, 220, 214, 255);

        private static void DressedLow(CharacterLooks looks, Build b, Color32 skin)
        {
            Outfit o = DressedOutfit(looks);
            Shirt = o.shirt;
            Kit.Tag = (byte)((int)ClothesSlot.Bottom + 1);
            LowBottom(o, b, skin, looks.gender);
            Kit.Tag = (byte)((int)ClothesSlot.Shoes + 1);
            for (int side = -1; side <= 1; side += 2)
            {
                LowShoe((Footwear)o.clothes.Kind(ClothesSlot.Shoes), o.shoes, b, skin, side);
            }
            Kit.Tag = (byte)((int)ClothesSlot.Top + 1);
            LowTop(o, b, skin, looks.gender);
            LowArms(o, b, skin);
            Kit.Tag = (byte)((int)ClothesSlot.Jacket + 1);
            LowJacket((Jackets)o.clothes.Kind(ClothesSlot.Jacket), o, b);
        }

        // ------------------------------------------------------------------ legs

        private static void LowLeg(Build b, int side, Color32 colour, float bottom, float grow, float flare)
        {
            float x = side * b.waist * 0.5f;
            Vector2 ankle = new Vector2(b.leg * 0.85f, 0.07f) * grow * flare;
            Vector2 hip = new Vector2(b.leg * 1.2f, 0.09f) * grow;
            if (bottom < KneeY - 0.05f)
            {
                Kit.SetBone((int)(side > 0 ? Bone.ShinRight : Bone.ShinLeft));
                Kit.Tapered(new Vector3(x, bottom, 0f), Vector2.Lerp(ankle, hip, (bottom - 0.08f) / 0.84f), new Vector3(x, KneeY, 0f), Vector2.Lerp(ankle, hip, (KneeY - 0.08f) / 0.84f), colour, false);
                bottom = KneeY - 0.02f;
            }
            Kit.SetBone((int)(side > 0 ? Bone.ThighRight : Bone.ThighLeft));
            Kit.Tapered(new Vector3(x, bottom, 0f), Vector2.Lerp(ankle, hip, (bottom - 0.08f) / 0.84f) * 1.02f, new Vector3(x, 0.92f, 0f), hip, colour, false);
        }

        private static void LowBottom(in Outfit o, Build b, Color32 skin, byte gender)
        {
            BottomKind kind = (BottomKind)o.clothes.Kind(ClothesSlot.Bottom);
            Color32 c = o.trousers;
            Color32 dark = BodyMeshKit.Shade(c, 0.76f);
            bool bare = kind == BottomKind.None || kind == BottomKind.Shorts || kind == BottomKind.SportShorts || kind == BottomKind.Skirt || kind == BottomKind.LongSkirt;
            float x = b.waist * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                if (bare)
                {
                    Kit.Tag = 0;
                    LowLeg(b, side, skin, 0.05f, 0.88f, 0.82f);
                    Kit.Tag = (byte)((int)ClothesSlot.Bottom + 1);
                }
                int thigh = (int)(side > 0 ? Bone.ThighRight : Bone.ThighLeft);
                int shin = (int)(side > 0 ? Bone.ShinRight : Bone.ShinLeft);
                switch (kind)
                {
                    case BottomKind.None:
                        if (gender != 0)
                        {
                            LowLeg(b, side, o.underwear, 0.70f, 0.96f, 1f);
                        }
                        break;
                    case BottomKind.Cargo:
                        LowLeg(b, side, c, 0.08f, 1.08f, 1.12f);
                        Kit.SetBone(thigh);
                        Kit.Box(new Vector3(side * (x + b.leg * 1.12f), 0.63f, 0f), new Vector3(0.035f, 0.14f, 0.12f), dark);
                        break;
                    case BottomKind.Joggers:
                        LowLeg(b, side, c, 0.09f, 1.03f, 0.95f);
                        Kit.SetBone(shin);
                        Kit.Box(new Vector3(side * (x + b.leg * 0.93f), 0.30f, 0f), new Vector3(0.012f, 0.38f, 0.03f), SockWhite);
                        Kit.SetBone(thigh);
                        Kit.Box(new Vector3(side * (x + b.leg * 1.13f), 0.70f, 0f), new Vector3(0.012f, 0.40f, 0.03f), SockWhite);
                        break;
                    case BottomKind.Shorts:
                        LowLeg(b, side, c, 0.50f, 1.05f, 1.15f);
                        break;
                    case BottomKind.SportShorts:
                        LowLeg(b, side, c, 0.65f, 1.08f, 1.4f);
                        Kit.SetBone(thigh);
                        Kit.Box(new Vector3(side * (x + b.leg * 1.36f), 0.78f, 0f), new Vector3(0.012f, 0.24f, 0.03f), SockWhite);
                        break;
                    case BottomKind.Skirt:
                    case BottomKind.LongSkirt:
                        bool full = kind == BottomKind.LongSkirt;
                        // One half on each leg: they lie over each other in the middle, so that walking and sitting work.
                        Kit.SetBone(thigh);
                        float low = full ? 0.47f : 0.55f;
                        float wide = b.waist * (full ? 1.22f : 1.32f);
                        Kit.Tapered(new Vector3(side * wide * 0.46f, low, 0f), new Vector2(wide * 0.54f, b.depth * 1.38f), new Vector3(side * b.waist * 0.5f, 0.98f, 0f), new Vector2(b.waist * 0.54f, b.depth * 0.98f), c);
                        if (full)
                        {
                            Kit.SetBone(shin);
                            Kit.Tapered(new Vector3(side * wide * 0.52f, 0.18f, 0f), new Vector2(wide * 0.62f, b.depth * 1.6f), new Vector3(side * wide * 0.46f, 0.49f, 0f), new Vector2(wide * 0.54f, b.depth * 1.38f), c);
                        }
                        break;
                    case BottomKind.Leggings:
                        LowLeg(b, side, c, 0.08f, 0.92f, 0.78f);
                        break;
                    case BottomKind.WideTrousers:
                        LowLeg(b, side, c, 0.06f, 1.06f, 1.42f);
                        break;
                    default:
                        LowLeg(b, side, c, 0.08f, 1f, 1f);
                        break;
                }
                if (o.clothes.State(ClothesSlot.Bottom) >= 2 && kind != BottomKind.None && kind != BottomKind.Skirt && kind != BottomKind.LongSkirt)
                {
                    // A patch on the right knee; torn, a hole in the left one as well.
                    float y = kind == BottomKind.Shorts || kind == BottomKind.SportShorts ? 0.72f : 0.53f;
                    float z = Mathf.Lerp(0.07f, 0.09f, (y - 0.08f) / 0.84f) * (kind == BottomKind.Cargo || kind == BottomKind.SportShorts ? 1.12f : 1.05f);
                    Kit.SetBone(thigh);
                    if (side > 0)
                    {
                        Kit.Box(new Vector3(x, y, z), new Vector3(0.07f, 0.07f, 0.012f), BodyMeshKit.Mix(c, SockWhite, 0.3f));
                    }
                    else if (o.clothes.State(ClothesSlot.Bottom) == 3)
                    {
                        Kit.Box(new Vector3(-x, y, z), new Vector3(0.075f, 0.055f, 0.012f), BodyMeshKit.Mix(c, SockWhite, 0.5f));
                        Kit.Box(new Vector3(-x, y, z), new Vector3(0.055f, 0.035f, 0.016f), BodyMeshKit.Shade(skin, 0.9f));
                    }
                }
            }
            Color32 hips = kind == BottomKind.None ? o.underwear : c;
            bool belt = kind != BottomKind.None && kind != BottomKind.Joggers && kind != BottomKind.SportShorts && kind != BottomKind.Leggings && kind != BottomKind.Skirt && kind != BottomKind.LongSkirt;
            Kit.SetBone((int)Bone.Hips);
            Kit.Box(new Vector3(0f, 0.93f, 0f), new Vector3(b.waist * 2f, 0.14f, b.depth * 1.9f), hips);
            Kit.Box(new Vector3(0f, 1.0f, 0f), new Vector3(b.waist * 2f + 0.01f, 0.04f, b.depth * 1.9f + 0.01f), belt ? Belt : BodyMeshKit.Shade(hips, 0.85f));
        }

        private static void LowShoe(Footwear kind, Color32 c, Build b, Color32 skin, int side)
        {
            float x = side * b.waist * 0.5f;
            float wide = b.leg * 2f + 0.03f;
            Kit.SetBone((int)(side > 0 ? Bone.ShinRight : Bone.ShinLeft));
            switch (kind)
            {
                case Footwear.None:
                    Kit.Box(new Vector3(x, 0.04f, 0.03f), new Vector3(wide * 0.8f, 0.08f, 0.24f), SockWhite);
                    Kit.Box(new Vector3(x, 0.13f, 0f), new Vector3(wide * 0.76f, 0.12f, 0.125f), SockWhite);
                    return;
                case Footwear.Sandals:
                    Kit.Tag = 0;
                    Kit.Box(new Vector3(x, 0.05f, 0.03f), new Vector3(wide * 0.8f, 0.055f, 0.23f), skin);
                    Kit.Tag = (byte)((int)ClothesSlot.Shoes + 1);
                    Kit.Box(new Vector3(x, 0.013f, 0.035f), new Vector3(wide * 0.92f, 0.026f, 0.26f), c);
                    Kit.Box(new Vector3(x, 0.052f, 0.08f), new Vector3(wide * 0.86f, 0.064f, 0.03f), c);
                    return;
                case Footwear.Clogs:
                    Kit.Box(new Vector3(x, 0.045f, 0.035f), new Vector3(wide * 1.08f, 0.09f, 0.28f), c);
                    Kit.Box(new Vector3(x, 0.07f, 0.185f), new Vector3(wide * 0.5f, 0.05f, 0.05f), c);
                    return;
            }
            bool sport = kind == Footwear.Sneakers || kind == Footwear.HighTops || kind == Footwear.RunningShoes;
            Kit.Box(new Vector3(x, 0.04f, 0.035f), new Vector3(wide, 0.08f, 0.27f), c);
            if (sport)
            {
                Kit.Box(new Vector3(x, 0.014f, 0.036f), new Vector3(wide + 0.012f, 0.028f, 0.284f), SockWhite);
                Kit.Box(new Vector3(x, 0.078f, 0.075f), new Vector3(wide * 0.45f, 0.012f, 0.10f), SockWhite);
            }
            float top = kind == Footwear.HighTops ? 0.16f : kind == Footwear.AnkleBoots ? 0.18f : kind == Footwear.WinterBoots ? 0.24f : kind == Footwear.RubberBoots ? 0.37f : 0f;
            if (top > 0f)
            {
                float grow = kind == Footwear.RubberBoots ? 1.12f : 1.02f;
                Kit.Tapered(new Vector3(x, 0.06f, 0f), new Vector2(b.leg * 0.9f, 0.074f) * grow, new Vector3(x, top, 0f), new Vector2(b.leg * 0.96f, 0.078f) * grow, c, false);
                if (kind == Footwear.WinterBoots)
                {
                    Kit.Box(new Vector3(x, 0.24f, 0f), new Vector3(b.leg * 2.2f, 0.04f, 0.18f), SockWhite);
                }
            }
            else if (kind == Footwear.Loafers)
            {
                Kit.Box(new Vector3(x, 0.078f, 0.07f), new Vector3(wide * 0.9f, 0.012f, 0.03f), BodyMeshKit.Shade(c, 0.6f));
            }
        }

        // ------------------------------------------------------------------ chest and arms

        private static void LowChest(Build b, Color32 c)
        {
            Kit.SetBones((int)Bone.Spine, (int)Bone.Hips, TorsoSplitY);
            Kit.Tapered(new Vector3(0f, 1.02f, 0f), new Vector2(b.waist, b.depth * 0.95f), new Vector3(0f, 1.39f, 0f), new Vector2(b.shoulder, b.depth * 1.05f), c);
            Kit.SetBone((int)Bone.Spine);
            Kit.Tapered(new Vector3(0f, 1.39f, 0f), new Vector2(b.shoulder, b.depth * 1.05f), new Vector3(0f, 1.45f, 0f), new Vector2(b.shoulder * 0.62f, b.depth * 0.8f), c);
        }

        private static void LowStraps(Build b, Color32 c)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Kit.Box(new Vector3(s * b.shoulder * 0.5f, 1.38f, 0f), new Vector3(0.05f, 0.125f, b.depth * 2.1f + 0.016f), c);
            }
        }

        private static void LowTop(in Outfit o, Build b, Color32 skin, byte gender)
        {
            Tops kind = (Tops)o.clothes.Kind(ClothesSlot.Top);
            Color32 c = o.shirt;
            Color32 dark = BodyMeshKit.Shade(c, 0.8f);
            float front = b.depth * 1.05f;
            if (kind == Tops.None || kind == Tops.TankTop)
            {
                Kit.Tag = 0;
                LowChest(b, skin);
                Kit.Tag = (byte)((int)ClothesSlot.Top + 1);
                if (kind == Tops.TankTop || gender == 2)
                {
                    Band(b, 1.18f, 0.32f, c);
                    LowStraps(b, c);
                }
                else if (gender == 0)
                {
                    Band(b, 1.27f, 0.13f, c);
                    LowStraps(b, c);
                }
                return;
            }
            LowChest(b, c);
            if (kind != Tops.Turtleneck)
            {
                Kit.Box(new Vector3(0f, 1.44f, 0.01f), new Vector3(0.13f, 0.03f, 0.12f), BodyMeshKit.Shade(c, 0.85f));
            }
            switch (kind)
            {
                case Tops.Shirt:
                case Tops.SummerShirt:
                    Kit.Box(new Vector3(0f, 1.22f, front * 0.985f), new Vector3(0.02f, 0.36f, 0.012f), dark);
                    break;
                case Tops.Polo:
                    Kit.Box(new Vector3(0f, 1.37f, front), new Vector3(0.03f, 0.1f, 0.012f), dark);
                    Kit.Tapered(new Vector3(0f, 1.42f, 0.01f), new Vector2(0.095f, 0.09f), new Vector3(0f, 1.465f, 0.005f), new Vector2(0.06f, 0.06f), dark);
                    break;
                case Tops.StripedShirt:
                    Color32 other = c.r + c.g + c.b > 560 ? OwnTrousers : SockWhite;
                    for (int i = 0; i < 4; i++)
                    {
                        Band(b, 1.08f + i * 0.09f, 0.035f, other, -0.004f);
                    }
                    break;
                case Tops.Turtleneck:
                    Kit.Box(new Vector3(0f, 1.468f, 0f), new Vector3(0.115f, 0.075f, 0.115f), c);
                    break;
                case Tops.Sweater:
                case Tops.Hoodie:
                    Band(b, 1.04f, 0.045f, dark, 0.002f);
                    if (kind == Tops.Hoodie)
                    {
                        LowHood(b, c);
                        Kit.Box(new Vector3(0f, 1.12f, front * 0.97f), new Vector3(b.waist * 1.1f, 0.11f, 0.016f), BodyMeshKit.Shade(c, 0.92f));
                    }
                    break;
            }
            if (o.clothes.State(ClothesSlot.Top) >= 2 && o.clothes.Kind(ClothesSlot.Jacket) == 0)
            {
                LowWorn(b, c, skin, o.clothes.State(ClothesSlot.Top) == 3, 0f);
            }
        }

        private static void LowHood(Build b, Color32 c)
        {
            Kit.Box(new Vector3(0f, 1.41f, -b.depth * 1.0f - 0.01f), new Vector3(0.19f, 0.13f, 0.07f), c);
            Kit.Box(new Vector3(0f, 1.455f, -0.005f), new Vector3(0.17f, 0.035f, 0.165f), BodyMeshKit.Shade(c, 0.93f));
        }

        private static void LowWorn(Build b, Color32 c, Color32 under, bool torn, float above)
        {
            float z = b.depth + above;
            Kit.SetBone((int)Bone.Spine);
            Kit.Box(new Vector3(b.waist * 0.5f, 1.18f, z), new Vector3(0.06f, 0.06f, 0.014f), BodyMeshKit.Mix(c, SockWhite, 0.3f));
            if (torn)
            {
                Kit.Box(new Vector3(-b.waist * 0.5f, 1.24f, z), new Vector3(0.08f, 0.06f, 0.014f), BodyMeshKit.Mix(c, SockWhite, 0.5f));
                Kit.Box(new Vector3(-b.waist * 0.5f, 1.24f, z), new Vector3(0.055f, 0.038f, 0.018f), above > 0f ? BodyMeshKit.Shade(c, 0.4f) : BodyMeshKit.Shade(under, 0.9f));
                Kit.Box(new Vector3(0.03f, 1.28f, -z), new Vector3(0.07f, 0.05f, 0.018f), above > 0f ? BodyMeshKit.Shade(c, 0.4f) : BodyMeshKit.Shade(under, 0.9f));
            }
        }

        private static void LowArms(in Outfit o, Build b, Color32 skin)
        {
            Tops top = (Tops)o.clothes.Kind(ClothesSlot.Top);
            Jackets jacket = (Jackets)o.clothes.Kind(ClothesSlot.Jacket);
            bool sleeved = jacket != Jackets.None && jacket != Jackets.BodyWarmer;
            Color32 c = sleeved ? o.overColour : o.shirt;
            Color32 upper = !sleeved && (top == Tops.None || top == Tops.TankTop) ? skin : c;
            float grow = jacket == Jackets.Puffer || jacket == Jackets.Bomber || jacket == Jackets.Raincoat ? 1.22f : sleeved || top == Tops.Hoodie || top == Tops.Sweater ? 1.1f : 1f;
            float x = b.shoulder + b.arm * 0.75f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 shoulder = new Vector3(side * x, 1.43f, 0f);
                Vector3 elbow = new Vector3(side * (x + 0.012f), 1.13f, 0.005f);
                Vector3 wrist = new Vector3(side * (x + 0.02f), 0.84f, 0.02f);
                Kit.SetBone((int)(side > 0 ? Bone.UpperArmRight : Bone.UpperArmLeft));
                byte cloth = (byte)((int)(sleeved ? ClothesSlot.Jacket : ClothesSlot.Top) + 1 | ClothUv.Sleeve);
                Kit.Tag = !sleeved && (top == Tops.None || top == Tops.TankTop) ? (byte)0 : cloth;
                Kit.Tapered(elbow, new Vector2(b.arm * 1.05f, b.arm * 1.05f) * grow, shoulder, new Vector2(b.arm * 1.15f, b.arm * 1.2f) * grow, upper);
                Kit.SetBone((int)(side > 0 ? Bone.ForearmRight : Bone.ForearmLeft));
                float low = o.longSleeves ? 0.92f * grow : 0.72f;
                Kit.Tag = o.longSleeves ? cloth : (byte)0;
                Kit.Tapered(wrist, new Vector2(b.arm * low, b.arm * low), elbow, new Vector2(b.arm * 0.88f, b.arm * 0.88f) * (o.longSleeves ? 1.12f * grow : 1f), o.longSleeves ? c : skin, false);
                Kit.Tag = 0;
                Kit.Box(wrist + new Vector3(0f, -0.045f, 0.005f), new Vector3(b.arm * 1.3f, 0.09f, b.arm * 1.9f), BodyMeshKit.Shade(skin, 0.96f));
                if (jacket == Jackets.TrackJacket)
                {
                    Kit.Tag = cloth;
                    Kit.Box(new Vector3(side * (x + 0.02f + b.arm * 1.05f), 0.98f, 0.012f), new Vector3(0.012f, 0.27f, 0.025f), SockWhite);
                }
            }
        }

        // ------------------------------------------------------------------ jackets

        private static void LowJacket(Jackets kind, in Outfit o, Build b)
        {
            if (kind == Jackets.None)
            {
                return;
            }
            Color32 c = o.overColour;
            Color32 dark = BodyMeshKit.Shade(c, 0.72f);
            Kit.SetBone((int)Bone.Spine);
            float thick = kind == Jackets.Puffer ? 0.022f : kind == Jackets.Bomber || kind == Jackets.BodyWarmer || kind == Jackets.Raincoat ? 0.014f : 0.006f;
            float z = b.depth * 1.02f + 0.006f + thick;
            Band(b, 1.2f, 0.36f, c, thick);
            Kit.Tapered(new Vector3(0f, 1.38f, 0f), new Vector2(b.shoulder + 0.008f, b.depth * 1.05f + thick), new Vector3(0f, 1.458f, -0.004f), new Vector2(b.shoulder * 0.62f, b.depth * 0.82f), c);
            bool open = kind == Jackets.DenimJacket || kind == Jackets.LeatherJacket || kind == Jackets.Blazer || kind == Jackets.LongCoat || kind == Jackets.Cardigan;
            if (open)
            {
                Kit.Box(new Vector3(0f, 1.225f, z), new Vector3(kind == Jackets.LongCoat ? 0.05f : 0.075f, 0.39f, 0.014f), Shirt);
            }
            float tail = kind == Jackets.LongCoat ? 0.74f : kind == Jackets.Raincoat ? 0.70f : kind == Jackets.Blazer ? 0.85f : kind == Jackets.Cardigan ? 0.89f : kind == Jackets.Puffer ? 0.92f : 0f;
            switch (kind)
            {
                case Jackets.DenimJacket:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(s * b.shoulder * 0.55f, 1.30f, z), new Vector3(0.08f, 0.03f, 0.012f), dark);
                    }
                    break;
                case Jackets.LeatherJacket:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(s * 0.075f, 1.35f, z), new Vector3(0.05f, 0.12f, 0.016f), Quaternion.Euler(0f, 0f, s * -18f), dark);
                        Kit.Box(new Vector3(s * 0.042f, 1.13f, z), new Vector3(0.008f, 0.2f, 0.018f), Silver);
                    }
                    break;
                case Jackets.Bomber:
                    Band(b, 1.035f, 0.05f, dark, 0.012f);
                    Kit.Box(new Vector3(0f, 1.23f, z), new Vector3(0.010f, 0.38f, 0.014f), Silver);
                    Kit.Box(new Vector3(0f, 1.455f, 0f), new Vector3(0.15f, 0.045f, 0.145f), dark);
                    break;
                case Jackets.Blazer:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(s * 0.062f, 1.31f, z), new Vector3(0.036f, 0.2f, 0.014f), Quaternion.Euler(0f, 0f, s * -10f), BodyMeshKit.Shade(c, 0.84f));
                    }
                    break;
                case Jackets.Raincoat:
                    LowHood(b, c);
                    Kit.Box(new Vector3(0f, 1.2f, z), new Vector3(0.018f, 0.4f, 0.014f), dark);
                    break;
                case Jackets.Puffer:
                case Jackets.BodyWarmer:
                    for (int i = 0; i < 3; i++)
                    {
                        Band(b, 1.09f + i * 0.11f, 0.018f, dark, thick - 0.004f + 0.006f);
                    }
                    Kit.Box(new Vector3(0f, 1.465f, 0f), new Vector3(0.16f, 0.07f, 0.155f), c);
                    break;
                case Jackets.Cardigan:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(s * 0.045f, 1.225f, z), new Vector3(0.018f, 0.38f, 0.016f), dark);
                    }
                    break;
                case Jackets.TrackJacket:
                    Kit.Box(new Vector3(0f, 1.22f, z), new Vector3(0.010f, 0.4f, 0.014f), SockWhite);
                    Kit.Box(new Vector3(0f, 1.46f, 0f), new Vector3(0.14f, 0.055f, 0.135f), c);
                    break;
            }
            if (o.clothes.State(ClothesSlot.Jacket) >= 2)
            {
                LowWorn(b, c, c, o.clothes.State(ClothesSlot.Jacket) == 3, thick + 0.012f);
            }
            if (tail > 0f)
            {
                float flare = kind == Jackets.LongCoat || kind == Jackets.Raincoat ? 0.045f : 0.02f;
                Kit.SetBone((int)Bone.Hips);
                Kit.Tapered(new Vector3(0f, tail, 0f), new Vector2(b.waist + flare, b.depth + flare), new Vector3(0f, 1.05f, 0f), new Vector2(b.waist + 0.012f + thick, b.depth + 0.008f + thick), c);
            }
        }
    }
}
