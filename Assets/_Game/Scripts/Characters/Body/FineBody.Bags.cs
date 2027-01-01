using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>The ten bags of the rounded body.</summary>
    public static partial class FineBody
    {
        /// <summary>A strap from the left hip over the right shoulder and down the back.</summary>
        private static void CrossStrap(Color32 colour, float half = 0.016f)
        {
            byte tag = Kit.Tag;
            Kit.Tag = 0;
            Kit.Stuff = BodyStuff.Leather;
            Kit.Bone((int)Bone.Spine);
            int along = fine ? 27 : 15;
            for (int part = 0; part < 2; part++)
            {
                Kit.Begin(3, along, false);
                for (int r = 0; r < along; r++)
                {
                    float k = r / (along - 1f);
                    float y = Mathf.Lerp(1.02f, 1.425f, Mathf.Sin(k * Pi * 0.5f));
                    float a = Mathf.Lerp(-Pi * 0.5f, 0.95f, k);
                    a = part == 0 ? a : Pi - a;
                    for (int c = 0; c < 3; c++)
                    {
                        float v = (c - 1) * half;
                        Kit.Point(OnChest(a + v / body.depth * 0.45f, y + v * (part == 0 ? -0.6f : 0.6f), (c == 1 ? 0.0075f : 0.005f) + 0.004f * k * k), Shade(colour, 0.8f));
                    }
                }
                Kit.End();
            }
            Kit.Tag = tag;
        }

        /// <summary>Two straps over the shoulders, for what hangs on the back.</summary>
        private static void BackStraps(Color32 colour, float half, float low)
        {
            byte tag = Kit.Tag;
            Kit.Tag = 0;
            Kit.Bone((int)Bone.Spine);
            for (int s = -1; s <= 1; s += 2)
            {
                Panel(s * 0.70f - half, s * 0.70f + half, low, 1.434f, 0.007f, colour, 3, fine ? 9 : 5);
                Panel(Pi + s * 0.66f - half, Pi + s * 0.66f + half, 1.30f, 1.434f, 0.007f, colour, 3, fine ? 5 : 3);
            }
            Kit.Tag = tag;
        }

        /// <summary>Two handles from a bag at the left side up over the left shoulder.</summary>
        private static void ShoulderLoop(Color32 colour, float x, float from, float apart)
        {
            byte tag = Kit.Tag;
            Kit.Tag = 0;
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Spine);
            float top = -body.shoulder * 0.72f;
            Kit.Line(new[]
            {
                new Vector3(x, from, apart), new Vector3(x + 0.012f, 1.22f, apart * 1.1f + 0.010f), new Vector3(-body.shoulder * 0.96f - 0.01f, 1.36f, body.depth * 0.62f + loose), new Vector3(top, 1.444f + loose, 0.012f),
                new Vector3(-body.shoulder * 0.96f - 0.01f, 1.36f, -body.depth * 0.72f - loose), new Vector3(x + 0.012f, 1.22f, -apart * 1.1f - 0.012f), new Vector3(x, from, -apart)
            }, new[] { 0.006f, 0.006f, 0.007f, 0.008f, 0.007f, 0.006f, 0.006f }, fine ? 7 : 5, colour);
            Kit.Tag = tag;
        }

        private static void Bag(Bags kind, Color32 c)
        {
            if (kind == Bags.None)
            {
                return;
            }
            Color32 dark = Shade(c, 0.72f);
            Color32 silver = CharacterMeshBuilder.Silver;
            float hip = -body.waist * 1.09f - loose;
            float back = -body.depth * 1.1f - loose;
            switch (kind)
            {
                case Bags.ShoulderBag:
                    Bag(c);
                    Kit.Stuff = BodyStuff.Leather;
                    Kit.Bone((int)Bone.Hips);
                    Pouch(new Vector3(hip - 0.042f, 0.985f, -0.01f), new Vector3(0.036f, 0.045f, 0.128f), dark);
                    Kit.Ball(new Vector3(hip - 0.080f, 0.945f, -0.01f), new Vector3(0.004f, 0.010f, 0.012f), Quaternion.identity, Around(8), 4, silver);
                    break;
                case Bags.Rucksack:
                    Kit.Stuff = BodyStuff.Cloth;
                    Kit.Bone((int)Bone.Spine);
                    Pouch(new Vector3(0f, 1.235f, back - 0.062f), new Vector3(0.128f, 0.170f, 0.060f), c);
                    Pouch(new Vector3(0f, 1.165f, back - 0.130f), new Vector3(0.096f, 0.075f, 0.026f), dark);
                    Pouch(new Vector3(0f, 1.262f, back - 0.121f), new Vector3(0.085f, 0.006f, 0.005f), silver);
                    BackStraps(dark, 0.16f, 1.10f);
                    break;
                case Bags.HipBag:
                    Kit.Bone((int)Bone.Hips);
                    byte hipTag = Kit.Tag;
                    Kit.Tag = 0;
                    Kit.Stuff = BodyStuff.Leather;
                    Kit.Tube(new[]
                    {
                        new SmoothBodyKit.Ring(0f, 1.000f, -0.002f, body.waist * 1.10f + loose, body.depth * 1.10f + loose, dark), new SmoothBodyKit.Ring(0f, 1.028f, -0.001f, body.waist * 1.09f + loose, body.depth * 1.09f + loose, dark)
                    }, Around(26), 1, 2.4f, false, false);
                    Kit.Stuff = BodyStuff.Cloth;
                    Kit.Tag = hipTag;
                    Pouch(new Vector3(0.012f, 1.000f, body.depth * 1.08f + 0.030f + loose), new Vector3(0.100f, 0.052f, 0.034f), c);
                    Pouch(new Vector3(0.012f, 1.022f, body.depth * 1.08f + 0.062f + loose), new Vector3(0.075f, 0.004f, 0.004f), silver);
                    break;
                case Bags.Tote:
                    Kit.Bone((int)Bone.Hips);
                    Kit.Stuff = BodyStuff.Cloth;
                    Kit.Folds = 0.4f;
                    Pouch(new Vector3(hip - 0.040f, 0.930f, -0.005f), new Vector3(0.026f, 0.165f, 0.150f), c);
                    Kit.Folds = 0f;
                    Pouch(new Vector3(hip - 0.067f, 0.930f, -0.005f), new Vector3(0.002f, 0.050f, 0.055f), Shade(c, c.r + c.g + c.b > 380 ? 0.6f : 1.8f));
                    ShoulderLoop(c, hip - 0.040f, 1.085f, 0.075f);
                    break;
                case Bags.SportsBag:
                    CrossStrap(dark, 0.020f);
                    Kit.Bone((int)Bone.Hips);
                    Kit.Stuff = BodyStuff.Cloth;
                    Kit.Line(new[] { new Vector3(hip - 0.095f, 0.930f, -0.355f), new Vector3(hip - 0.095f, 0.930f, -0.340f), new Vector3(hip - 0.095f, 0.930f, 0.080f), new Vector3(hip - 0.095f, 0.930f, 0.095f) }, new[] { 0.070f, 0.092f, 0.092f, 0.070f }, Around(18), c);
                    Kit.Stuff = BodyStuff.Leather;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Line(new[] { new Vector3(hip - 0.095f, 0.930f, s * 0.11f - 0.136f), new Vector3(hip - 0.095f, 0.930f, s * 0.11f - 0.116f) }, new[] { 0.0945f, 0.0945f }, Around(18), dark);
                    }
                    break;
                case Bags.Handbag:
                    Kit.Bone((int)Bone.Hips);
                    Kit.Stuff = BodyStuff.Leather;
                    Pouch(new Vector3(hip - 0.040f, 1.055f, 0.012f), new Vector3(0.032f, 0.072f, 0.112f), c);
                    Pouch(new Vector3(hip - 0.043f, 1.092f, 0.012f), new Vector3(0.034f, 0.038f, 0.114f), dark);
                    Kit.Ball(new Vector3(hip - 0.080f, 1.058f, 0.012f), new Vector3(0.005f, 0.011f, 0.014f), Quaternion.identity, Around(8), 4, ClothesCatalog.Colours[30]);
                    ShoulderLoop(dark, hip - 0.040f, 1.120f, 0.085f);
                    break;
                case Bags.SlingBag:
                    CrossStrap(dark, 0.018f);
                    Kit.Bone((int)Bone.Spine);
                    Kit.Stuff = BodyStuff.Cloth;
                    Vector3 chest = OnChest(-0.12f, 1.235f, 0.020f);
                    Kit.Ball(chest, new Vector3(0.115f, 0.060f, 0.034f), Quaternion.Euler(0f, 0f, 38f), Around(20), fine ? 10 : 6, c);
                    Kit.Ball(chest + new Vector3(0f, 0.004f, 0.026f), new Vector3(0.068f, 0.006f, 0.010f), Quaternion.Euler(0f, 0f, 38f), Around(10), 4, silver);
                    break;
                case Bags.GymBag:
                    Kit.Bone((int)Bone.Spine);
                    Kit.Stuff = BodyStuff.Cloth;
                    Kit.Tube(new[]
                    {
                        new SmoothBodyKit.Ring(0f, 1.045f, back - 0.040f, 0.120f, 0.030f, dark, 0.5f), new SmoothBodyKit.Ring(0f, 1.075f, back - 0.045f, 0.138f, 0.052f, c, 0.8f), new SmoothBodyKit.Ring(0f, 1.250f, back - 0.040f, 0.130f, 0.046f, c, 0.9f),
                        new SmoothBodyKit.Ring(0f, 1.375f, back - 0.026f, 0.078f, 0.026f, c, 0.95f), new SmoothBodyKit.Ring(0f, 1.395f, back - 0.022f, 0.092f, 0.030f, dark, 0.9f)
                    }, Around(20), Between, 2.8f, true, true);
                    BackStraps(PaleSole, 0.045f, 1.04f);
                    break;
                case Bags.Basket:
                    Kit.Bone((int)Bone.Hips);
                    Kit.Stuff = BodyStuff.Hair;
                    Kit.Tube(new[]
                    {
                        new SmoothBodyKit.Ring(hip - 0.072f, 0.820f, 0f, 0.046f, 0.100f, dark), new SmoothBodyKit.Ring(hip - 0.072f, 0.835f, 0f, 0.052f, 0.112f, c), new SmoothBodyKit.Ring(hip - 0.076f, 0.985f, 0f, 0.064f, 0.142f, c),
                        new SmoothBodyKit.Ring(hip - 0.076f, 1.000f, 0f, 0.070f, 0.150f, dark), new SmoothBodyKit.Ring(hip - 0.076f, 1.004f, 0f, 0.058f, 0.136f, dark), new SmoothBodyKit.Ring(hip - 0.076f, 0.960f, 0f, 0.052f, 0.128f, Shade(dark, 0.6f))
                    }, Around(20), Between, 2.4f, true, true);
                    ShoulderLoop(dark, hip - 0.074f, 0.995f, 0.110f);
                    break;
                default:
                    CrossStrap(dark, 0.018f);
                    Kit.Bone((int)Bone.Hips);
                    Kit.Stuff = BodyStuff.Leather;
                    Pouch(new Vector3(hip - 0.032f, 0.900f, -0.005f), new Vector3(0.028f, 0.120f, 0.175f), c);
                    Pouch(new Vector3(hip - 0.062f, 0.880f, -0.005f), new Vector3(0.004f, 0.060f, 0.140f), dark);
                    Pouch(new Vector3(hip - 0.032f, 1.012f, -0.005f), new Vector3(0.010f, 0.006f, 0.060f), dark);
                    break;
            }
            Kit.Stuff = BodyStuff.Cloth;
        }
    }
}
