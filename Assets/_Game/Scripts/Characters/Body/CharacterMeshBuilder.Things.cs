using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>Hats, glasses, jewellery and bags on the simple body of Low.</summary>
    public static partial class CharacterMeshBuilder
    {
        private static void LowThings(WornClothes w, Build b, HeadShape head)
        {
            Kit.Tag = (byte)((int)ClothesSlot.Glasses + 1);
            LowGlasses((Eyewear)w.Kind(ClothesSlot.Glasses), ColourOf(w, ClothesSlot.Glasses), head);
            Kit.Tag = (byte)((int)ClothesSlot.Hat + 1);
            LowHat((Hats)w.Kind(ClothesSlot.Hat), ColourOf(w, ClothesSlot.Hat));
            Kit.Tag = (byte)((int)ClothesSlot.Jewellery + 1);
            LowJewel((Jewels)w.Kind(ClothesSlot.Jewellery), ColourOf(w, ClothesSlot.Jewellery), b, head);
            Kit.Tag = (byte)((int)ClothesSlot.Bag + 1);
            LowBag((Bags)w.Kind(ClothesSlot.Bag), ColourOf(w, ClothesSlot.Bag), b, w.Kind(ClothesSlot.Jacket) != 0 ? 0.015f : 0f);
            Kit.Tag = 0;
        }

        private static void Crown(Color32 c, float low, float top, float tight = 0.72f)
        {
            Kit.Tapered(new Vector3(0f, low, -0.005f), new Vector2(0.108f, 0.122f), new Vector3(0f, Mathf.Lerp(low, top, 0.65f), -0.005f), new Vector2(0.104f, 0.117f), c, false);
            Kit.Tapered(new Vector3(0f, Mathf.Lerp(low, top, 0.65f), -0.005f), new Vector2(0.104f, 0.117f), new Vector3(0f, top, -0.008f), new Vector2(0.104f, 0.117f) * tight, c, false);
        }

        private static void LowHat(Hats kind, Color32 c)
        {
            if (kind == Hats.None)
            {
                return;
            }
            Color32 dark = BodyMeshKit.Shade(c, 0.72f);
            Kit.SetBone((int)Bone.Head);
            switch (kind)
            {
                case Hats.Cap:
                case Hats.CapBack:
                    Crown(c, 1.688f, 1.795f);
                    Kit.Box(new Vector3(0f, 1.694f, kind == Hats.Cap ? 0.15f : -0.16f), new Vector3(0.16f, 0.012f, 0.09f), dark);
                    break;
                case Hats.Beanie:
                case Hats.BobbleHat:
                    Color32 edge = kind == Hats.BobbleHat ? SockWhite : dark;
                    Crown(c, 1.69f, 1.81f, 0.6f);
                    Kit.Tapered(new Vector3(0f, 1.675f, -0.003f), new Vector2(0.115f, 0.129f), new Vector3(0f, 1.715f, -0.003f), new Vector2(0.115f, 0.129f), edge);
                    if (kind == Hats.BobbleHat)
                    {
                        Kit.Ball(new Vector3(0f, 1.838f, -0.008f), new Vector3(0.036f, 0.034f, 0.036f), 6, 4, edge);
                    }
                    break;
                case Hats.BucketHat:
                    Crown(c, 1.70f, 1.795f, 0.85f);
                    Kit.Tapered(new Vector3(0f, 1.668f, 0f), new Vector2(0.152f, 0.166f), new Vector3(0f, 1.706f, 0f), new Vector2(0.112f, 0.126f), c);
                    break;
                case Hats.SunHat:
                    Crown(c, 1.70f, 1.80f);
                    Kit.Tapered(new Vector3(0f, 1.70f, -0.005f), new Vector2(0.112f, 0.126f), new Vector3(0f, 1.728f, -0.005f), new Vector2(0.111f, 0.125f), new Color32(70, 52, 44, 255));
                    Kit.Box(new Vector3(0f, 1.698f, 0f), new Vector3(0.44f, 0.01f, 0.46f), c);
                    break;
                case Hats.FlatCap:
                    Kit.Tapered(new Vector3(0f, 1.69f, 0.004f), new Vector2(0.112f, 0.132f), new Vector3(0f, 1.765f, -0.006f), new Vector2(0.09f, 0.1f), c);
                    Kit.Box(new Vector3(0f, 1.70f, 0.142f), new Vector3(0.15f, 0.012f, 0.055f), dark);
                    break;
                case Hats.Fedora:
                    Crown(c, 1.70f, 1.815f, 0.78f);
                    Kit.Tapered(new Vector3(0f, 1.70f, -0.005f), new Vector2(0.112f, 0.126f), new Vector3(0f, 1.728f, -0.005f), new Vector2(0.111f, 0.125f), dark);
                    Kit.Box(new Vector3(0f, 1.698f, 0f), new Vector3(0.33f, 0.012f, 0.36f), c);
                    break;
                case Hats.Beret:
                    Kit.Tapered(new Vector3(0f, 1.698f, 0f), new Vector2(0.109f, 0.123f), new Vector3(0.018f, 1.73f, -0.003f), new Vector2(0.134f, 0.142f), c);
                    Kit.Tapered(new Vector3(0.018f, 1.73f, -0.003f), new Vector2(0.134f, 0.142f), new Vector3(0.026f, 1.77f, -0.008f), new Vector2(0.09f, 0.096f), c, false);
                    break;
                default:
                    Kit.Tapered(new Vector3(0f, 1.678f, -0.003f), new Vector2(0.111f, 0.125f), new Vector3(0f, 1.714f, -0.003f), new Vector2(0.111f, 0.125f), c);
                    break;
            }
        }

        private static void LowGlasses(Eyewear kind, Color32 c, HeadShape head)
        {
            if (kind == Eyewear.None)
            {
                return;
            }
            Kit.SetBone((int)Bone.Head);
            Color32 lens = new Color32(24, 24, 28, 255);
            Vector3 middle = head.Point(0f, kind == Eyewear.Goggles ? 0.74f : 0.57f, 1f);
            if (kind == Eyewear.Visor || kind == Eyewear.Goggles)
            {
                Kit.Box(middle + new Vector3(0f, 0f, 0.012f), new Vector3(0.150f, 0.045f, 0.02f), c);
                Kit.Box(middle + new Vector3(0f, 0f, 0.018f), new Vector3(0.136f, 0.033f, 0.02f), BodyMeshKit.Mix(lens, c, 0.18f));
            }
            else
            {
                bool sun = kind >= Eyewear.SunAviator;
                bool big = kind == Eyewear.SunBig || kind == Eyewear.SunAviator;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 eye = head.Point(side * 0.36f, 0.57f, 1f) + new Vector3(0f, kind == Eyewear.GlassesReading ? -0.006f : 0f, 0.0135f);
                    float wide = big ? 0.054f : 0.046f;
                    float tall = big ? 0.044f : kind == Eyewear.GlassesReading ? 0.022f : 0.036f;
                    if (sun)
                    {
                        Kit.Box(eye, new Vector3(wide, tall, 0.005f), lens);
                        Kit.Box(eye + new Vector3(0f, tall * 0.5f, 0.001f), new Vector3(wide + 0.004f, 0.005f, 0.007f), c);
                        continue;
                    }
                    // Only a rim: the eye behind it stays to be seen.
                    Kit.Box(eye + new Vector3(0f, tall * 0.5f, 0f), new Vector3(wide, 0.004f, 0.005f), c);
                    Kit.Box(eye - new Vector3(0f, tall * 0.5f, 0f), new Vector3(wide, 0.004f, 0.005f), c);
                    Kit.Box(eye + new Vector3(wide * 0.5f, 0f, 0f), new Vector3(0.004f, tall, 0.005f), c);
                    Kit.Box(eye - new Vector3(wide * 0.5f, 0f, 0f), new Vector3(0.004f, tall, 0.005f), c);
                }
                Kit.Box(middle + new Vector3(0f, 0.004f, 0.014f), new Vector3(0.022f, 0.004f, 0.005f), c);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Kit.Box(head.Point(side * 1.2f, kind == Eyewear.Goggles ? 0.74f : 0.58f, 1.03f) + new Vector3(side * 0.004f, 0f, 0f), new Vector3(0.005f, kind == Eyewear.Goggles ? 0.02f : 0.006f, 0.1f), c);
            }
        }

        private static void LowJewel(Jewels kind, Color32 c, Build b, HeadShape head)
        {
            Kit.SetBone((int)Bone.Spine);
            float z = b.depth * 1.05f + 0.01f;
            float x = b.shoulder + b.arm * 0.75f + 0.019f;
            switch (kind)
            {
                case Jewels.Necklace:
                case Jewels.Pendant:
                case Jewels.Pearls:
                case Jewels.Chain:
                    float thick = kind == Jewels.Chain ? 0.014f : kind == Jewels.Pearls ? 0.011f : 0.006f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(s * 0.036f, 1.395f, z * 0.93f), new Vector3(thick, 0.095f, thick), Quaternion.Euler(-18f, 0f, s * -38f), c);
                    }
                    if (kind == Jewels.Pendant)
                    {
                        Kit.Box(new Vector3(0f, 1.342f, z + 0.004f), new Vector3(0.02f, 0.026f, 0.01f), c);
                    }
                    break;
                case Jewels.Choker:
                    Kit.SetBone((int)Bone.Head);
                    Kit.Box(new Vector3(0f, 1.488f, 0f), new Vector3(0.096f, 0.018f, 0.096f), c);
                    break;
                case Jewels.Studs:
                case Jewels.Hoops:
                    Kit.SetBone((int)Bone.Head);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 lobe = head.Point(s * 1.55f, 0.52f, 0.97f) + new Vector3(s * 0.011f, kind == Jewels.Studs ? -0.024f : -0.038f, 0f);
                        Kit.Box(lobe, kind == Jewels.Studs ? new Vector3(0.008f, 0.009f, 0.009f) : new Vector3(0.004f, 0.03f, 0.024f), c);
                    }
                    break;
                case Jewels.Watch:
                    Kit.SetBone((int)Bone.ForearmLeft);
                    Kit.Box(new Vector3(-x, 0.862f, 0.018f), new Vector3(b.arm * 1.68f, 0.022f, b.arm * 1.68f), new Color32(48, 40, 36, 255));
                    Kit.Box(new Vector3(-x - b.arm * 0.84f, 0.862f, 0.018f), new Vector3(0.012f, 0.03f, 0.032f), c);
                    break;
                case Jewels.Bracelets:
                    Kit.SetBone((int)Bone.ForearmRight);
                    Kit.Box(new Vector3(x, 0.855f, 0.018f), new Vector3(b.arm * 1.68f, 0.007f, b.arm * 1.68f), c);
                    Kit.Box(new Vector3(x, 0.875f, 0.018f), new Vector3(b.arm * 1.72f, 0.007f, b.arm * 1.72f), c);
                    break;
                case Jewels.Brooch:
                    Kit.Box(new Vector3(-b.shoulder * 0.5f, 1.34f, z + 0.004f), new Vector3(0.028f, 0.028f, 0.014f), c);
                    break;
            }
        }

        private static void LowBag(Bags kind, Color32 c, Build b, float above)
        {
            if (kind == Bags.None)
            {
                return;
            }
            Color32 dark = BodyMeshKit.Shade(c, 0.72f);
            float hip = -b.waist - above;
            float back = -b.depth - above;
            bool across = kind == Bags.ShoulderBag || kind == Bags.SportsBag || kind == Bags.SlingBag || kind == Bags.LaptopBag;
            Kit.SetBone((int)Bone.Spine);
            byte tag = Kit.Tag;
            if (across)
            {
                // Straps have no design.
                Kit.Tag = 0;
                // The strap: once in front and once behind.
                float reach = b.shoulder + b.waist * 0.9f;
                float turn = Mathf.Atan2(0.36f, reach) * Mathf.Rad2Deg;
                float length = Mathf.Sqrt(reach * reach + 0.36f * 0.36f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Kit.Box(new Vector3(-b.shoulder * 0.12f, 1.22f, s * (b.depth * 1.02f + 0.008f + above)), new Vector3(length * 0.92f, 0.03f, 0.012f), Quaternion.Euler(0f, 0f, turn), dark);
                }
            }
            Kit.Tag = tag;
            switch (kind)
            {
                case Bags.Rucksack:
                case Bags.GymBag:
                    bool gym = kind == Bags.GymBag;
                    Kit.Tapered(new Vector3(0f, 1.06f, back - 0.065f), new Vector2(0.125f, 0.055f), new Vector3(0f, 1.395f, back - 0.05f), gym ? new Vector2(0.08f, 0.03f) : new Vector2(0.115f, 0.05f), c);
                    if (!gym)
                    {
                        Kit.Box(new Vector3(0f, 1.15f, back - 0.13f), new Vector3(0.18f, 0.13f, 0.03f), dark);
                    }
                    Kit.Tag = 0;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(s * b.shoulder * 0.55f, 1.27f, b.depth * 1.04f + 0.006f + above), new Vector3(gym ? 0.012f : 0.035f, 0.32f, 0.012f), gym ? SockWhite : dark);
                    }
                    break;
                case Bags.HipBag:
                    Kit.SetBone((int)Bone.Hips);
                    Kit.Tag = 0;
                    Kit.Box(new Vector3(0f, 1.015f, 0f), new Vector3((b.waist + above) * 2f + 0.03f, 0.03f, (b.depth + above) * 2f + 0.02f), dark);
                    Kit.Tag = tag;
                    Kit.Box(new Vector3(0.01f, 1.0f, b.depth + above + 0.035f), new Vector3(0.19f, 0.1f, 0.06f), c);
                    break;
                case Bags.SlingBag:
                    Kit.Box(new Vector3(0.01f, 1.24f, b.depth + above + 0.035f), new Vector3(0.21f, 0.11f, 0.055f), Quaternion.Euler(0f, 0f, 38f), c);
                    break;
                case Bags.SportsBag:
                    Kit.SetBone((int)Bone.Hips);
                    Kit.Box(new Vector3(hip - 0.1f, 0.93f, 0f), new Vector3(0.17f, 0.17f, 0.46f), c);
                    Kit.Box(new Vector3(hip - 0.1f, 0.93f, 0.11f), new Vector3(0.176f, 0.176f, 0.025f), dark);
                    Kit.Box(new Vector3(hip - 0.1f, 0.93f, -0.11f), new Vector3(0.176f, 0.176f, 0.025f), dark);
                    break;
                case Bags.ShoulderBag:
                case Bags.LaptopBag:
                    Kit.SetBone((int)Bone.Hips);
                    Kit.Box(new Vector3(hip - 0.045f, 0.93f, 0f), kind == Bags.LaptopBag ? new Vector3(0.05f, 0.24f, 0.35f) : new Vector3(0.075f, 0.2f, 0.25f), c);
                    Kit.Box(new Vector3(hip - 0.047f, 0.98f, 0f), kind == Bags.LaptopBag ? new Vector3(0.056f, 0.1f, 0.3f) : new Vector3(0.082f, 0.1f, 0.256f), dark);
                    break;
                default:
                    bool small = kind == Bags.Handbag;
                    float low = small ? 0.98f : 0.78f;
                    float high = small ? 1.12f : kind == Bags.Basket ? 1.0f : 1.09f;
                    float bottom = kind == Bags.Basket ? 0.1f : small ? 0.115f : 0.145f;
                    Kit.Tag = 0;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(-b.shoulder * 0.98f, 1.28f, s * (b.depth * 0.85f + above)), new Vector3(0.02f, 0.34f, 0.014f), dark);
                    }
                    Kit.Box(new Vector3(-b.shoulder * 0.86f, 1.452f, 0f), new Vector3(0.03f, 0.012f, b.depth * 1.8f + above * 2f), dark);
                    Kit.Tag = tag;
                    Kit.SetBone((int)Bone.Hips);
                    Kit.Tapered(new Vector3(hip - 0.045f, low, 0f), new Vector2(small ? 0.034f : 0.028f, bottom), new Vector3(hip - 0.045f, high, 0f), new Vector2(kind == Bags.Basket ? 0.06f : 0.03f, kind == Bags.Basket ? 0.14f : bottom), c);
                    break;
            }
        }
    }
}
