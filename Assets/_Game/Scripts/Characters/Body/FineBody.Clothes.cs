using CityGame.Characters.Animation;
using UnityEngine;
using Ring = CityGame.Characters.Body.SmoothBodyKit.Ring;

namespace CityGame.Characters.Body
{
    /// <summary>What is worn over the shirt: coats, scarves, vests, aprons, caps and helmets of <see cref="FineBody"/>.</summary>
    public static partial class FineBody
    {
        private const float Pi = Mathf.PI;

        private static void Extras()
        {
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Spine);
            if (wear.over == CharacterMeshBuilder.Over.Coat)
            {
                Coat(wear.overColour);
            }
            else if (wear.over == CharacterMeshBuilder.Over.Scarf)
            {
                Scarf(wear.scarf);
                Bag(wear.overColour);
            }
            Color32 silver = CharacterMeshBuilder.Silver;
            Color32 white = CharacterMeshBuilder.White;
            Color32 navy = CharacterMeshBuilder.Navy;
            float d = body.depth;
            switch (wear.uniform)
            {
                case CharacterMeshBuilder.Medic:
                    Band(1.245f, 1.295f, 0.0035f, silver);
                    Band(1.12f, 1.16f, 0.0035f, silver);
                    Panel(0.45f, 0.45f + 0.05f / d * 0.6f, 1.362f, 1.378f, 0.004f, CharacterMeshBuilder.Green, 3, 2);
                    Panel(0.45f + 0.017f / d * 0.6f, 0.45f + 0.033f / d * 0.6f, 1.345f, 1.395f, 0.0048f, CharacterMeshBuilder.Green, 2, 3);
                    break;
                case CharacterMeshBuilder.Doctor:
                    Coat(white);
                    break;
                case CharacterMeshBuilder.Police:
                    Band(1.24f, 1.30f, 0.004f, CharacterMeshBuilder.Lime);
                    Badge(-0.62f, 1.36f, 0.024f, silver);
                    Panel(0.35f, 0.35f + 0.09f / d * 0.6f, 1.35f, 1.37f, 0.004f, white, 4, 2);
                    Kit.Bone((int)Bone.Hips);
                    Kit.Stuff = BodyStuff.Leather;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Pouch(new Vector3(s * (body.waist * 1.08f + 0.014f), 0.945f, 0.015f), new Vector3(0.018f, 0.055f, 0.036f), wear.belt);
                    }
                    Peaked(navy, new Color32(16, 18, 28, 255));
                    break;
                case CharacterMeshBuilder.Soldier:
                    Vest(new Color32(58, 62, 42, 255), 1.03f, 1.415f);
                    Helmet(new Color32(62, 68, 46, 255));
                    break;
                case CharacterMeshBuilder.Port:
                    Vest(CharacterMeshBuilder.Orange, 1.03f, 1.415f);
                    Band(1.15f, 1.19f, 0.0125f, silver);
                    Band(1.28f, 1.32f, 0.0125f, silver);
                    Helmet(CharacterMeshBuilder.Lime);
                    break;
                case CharacterMeshBuilder.Cafe:
                    Apron(CharacterMeshBuilder.Green);
                    break;
                case CharacterMeshBuilder.Market:
                    Apron(new Color32(238, 190, 62, 255));
                    break;
                case CharacterMeshBuilder.Post:
                    Band(1.245f, 1.295f, 0.0035f, silver);
                    Peaked(CharacterMeshBuilder.Red, new Color32(120, 34, 26, 255));
                    break;
                case CharacterMeshBuilder.Bus:
                    Tie(navy);
                    Panel(0.40f, 0.40f + 0.08f / d * 0.6f, 1.35f, 1.37f, 0.004f, white, 4, 2);
                    Peaked(navy, CharacterMeshBuilder.Teal);
                    break;
            }
            Kit.Stuff = BodyStuff.Cloth;
        }

        /// <summary>A strip all around the chest.</summary>
        private static void Band(float low, float high, float out0, Color32 colour)
        {
            int around = Around(30);
            Kit.Bone((int)Bone.Spine);
            Kit.Begin(around, 4, true);
            for (int r = 0; r < 4; r++)
            {
                for (int s = 0; s < around; s++)
                {
                    Kit.Point(OnChest(2f * Pi * s / around, r < 2 ? low : high, r == 0 || r == 3 ? 0f : out0), colour);
                }
            }
            Kit.End();
        }

        /// <summary>A sleeveless vest, a little wider than the shirt, closed at the front with a line.</summary>
        private static void Vest(Color32 colour, float low, float high)
        {
            int around = Around(30);
            int along = fine ? 12 : 6;
            Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
            Kit.Folds = 0.45f;
            Kit.Begin(around, along + 1, true);
            for (int r = 0; r <= along; r++)
            {
                float k = Mathf.Max(0, r - 1) / (along - 1f);
                for (int s = 0; s < around; s++)
                {
                    float a = 2f * Pi * s / around;
                    Vector3 p = OnChest(a, Mathf.Lerp(low, high, k), r == 0 ? 0.002f : 0.009f);
                    Kit.Point(p, r == 0 ? Shade(colour, 0.6f) : colour);
                }
            }
            Kit.End();
            Kit.Folds = 0f;
            Kit.Bone((int)Bone.Spine);
            Strip(0f, 0.008f, low + 0.01f, high - 0.02f, 0.0105f, Shade(colour, 0.6f));
        }

        /// <summary>An open coat down to the thighs. Its two edges stand a little apart, so that the shirt is seen.</summary>
        private static void Coat(Color32 colour)
        {
            const float open = 0.42f;
            int across = fine ? 34 : 18;
            int along = fine ? 20 : 10;
            byte tag = Kit.Tag;
            for (int layer = 0; layer < 2; layer++)
            {
                // Outside and lining; the lining never has a design.
                Kit.Tag = layer == 0 ? tag : (byte)0;
                Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
                Kit.Begin(across, along, false);
                for (int r = 0; r < along; r++)
                {
                    float k = r / (along - 1f);
                    float y = Mathf.Lerp(0.79f, 1.432f, k);
                    float skirt = Mathf.Clamp01((0.98f - y) / 0.19f);
                    float gap = open * Mathf.Lerp(1f, 0.62f, Mathf.Clamp01((y - 1.0f) / 0.3f)) + 0.10f * skirt + 0.25f * Mathf.Clamp01((y - 1.33f) / 0.1f);
                    Kit.Folds = Mathf.Lerp(0.55f, 0.35f, k);
                    for (int c = 0; c < across; c++)
                    {
                        float a = Mathf.Lerp(gap, 2f * Pi - gap, c / (across - 1f));
                        float edge = Mathf.Clamp01(Mathf.Min(c, across - 1 - c) / 1.5f);
                        float out0 = (0.013f + 0.022f * skirt) * Mathf.Lerp(0.75f, 1f, edge) - (layer == 1 ? 0.004f : 0f) + 0.006f * skirt * Mathf.Sin(a * 5f);
                        Kit.Point(OnChest(a, y, out0), Shade(colour, layer == 1 ? 0.6f : 1f));
                    }
                }
                Kit.End(layer == 1);
            }
            Kit.Folds = 0f;
            Kit.Tag = tag;
            // The collar of the coat stands up in the neck.
            Kit.Bone((int)Bone.Spine);
            int around = Around(20);
            for (int layer = 0; layer < 2; layer++)
            {
                Kit.Begin(around, 3, false);
                for (int r = 0; r < 3; r++)
                {
                    for (int c = 0; c < around; c++)
                    {
                        float a = Mathf.Lerp(0.75f, 2f * Pi - 0.75f, c / (around - 1f));
                        float grow = 0.012f + r * 0.004f - layer * 0.004f;
                        float back = 0.5f - 0.5f * Mathf.Cos(a);
                        Kit.Point(new Vector3(Mathf.Sin(a) * (0.066f + grow), 1.425f + r * 0.022f * back + 0.006f, Mathf.Cos(a) * (0.064f + grow) - 0.008f), Shade(colour, layer == 1 ? 0.6f : 0.92f));
                    }
                }
                Kit.End(layer == 1);
            }
        }

        private static void Scarf(Color32 wool)
        {
            Kit.Folds = 0.95f;
            int around = Around(24);
            int ringsOf = fine ? 10 : 6;
            Kit.Begin(ringsOf, around + 1, true);
            for (int s = 0; s <= around; s++)
            {
                float a = -2f * Pi * s / around;
                float front = Mathf.Max(0f, Mathf.Cos(a));
                Vector3 middle = new Vector3(Mathf.Sin(a) * 0.071f, 1.452f - 0.014f * front, Mathf.Cos(a) * 0.070f - 0.006f);
                Vector3 outwards = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int r = 0; r < ringsOf; r++)
                {
                    float b = 2f * Pi * r / ringsOf;
                    Kit.Point(middle + outwards * (Mathf.Cos(b) * 0.019f) + Vector3.up * (Mathf.Sin(b) * 0.027f + 0.003f * Mathf.Sin(a * 4f)), wool);
                }
            }
            Kit.End();
            // The end that hangs down at the front.
            Panel(0.10f, 0.10f + 0.075f / body.depth * 0.6f, 1.16f, 1.445f, 0.014f, wool, 5, fine ? 10 : 6);
            Panel(0.02f, 0.02f + 0.070f / body.depth * 0.6f, 1.24f, 1.445f, 0.020f, Shade(wool, 0.94f), 5, fine ? 9 : 5);
            Kit.Folds = 0f;
        }

        /// <summary>A bag on the left hip, with its strap over the right shoulder.</summary>
        private static void Bag(Color32 colour)
        {
            Kit.Stuff = BodyStuff.Leather;
            Kit.Bone((int)Bone.Hips);
            Pouch(new Vector3(-body.waist * 1.09f - 0.036f, 0.93f, -0.01f), new Vector3(0.034f, 0.105f, 0.125f), colour);
            byte tag = Kit.Tag;
            Kit.Tag = 0;
            Kit.Bone((int)Bone.Spine);
            int along = fine ? 27 : 15;
            for (int half = 0; half < 2; half++)
            {
                Kit.Begin(3, along, false);
                for (int r = 0; r < along; r++)
                {
                    float k = r / (along - 1f);
                    float y = Mathf.Lerp(1.02f, 1.425f, Mathf.Sin(k * Pi * 0.5f));
                    float a = Mathf.Lerp(-Pi * 0.5f, 0.95f, k);
                    a = half == 0 ? a : Pi - a;
                    for (int c = 0; c < 3; c++)
                    {
                        // From left to right on both halves: the other way round the back half looks inwards and is not drawn.
                        float v = (c - 1) * 0.016f;
                        float tilt = half == 0 ? -0.6f : 0.6f;
                        Kit.Point(OnChest(a + v / body.depth * 0.45f, y + v * tilt, (c == 1 ? 0.0075f : 0.005f) + 0.004f * k * k), Shade(colour, 0.8f));
                    }
                }
                Kit.End();
            }
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Tag = tag;
        }

        /// <summary>A box with round corners.</summary>
        private static void Pouch(Vector3 middle, Vector3 half, Color32 colour)
        {
            Kit.Tube(new[]
            {
                new Ring(middle.x, middle.y - half.y, middle.z, half.x * 0.8f, half.z * 0.86f, Shade(colour, 0.8f)), new Ring(middle.x, middle.y - half.y * 0.86f, middle.z, half.x, half.z, colour),
                new Ring(middle.x, middle.y + half.y * 0.86f, middle.z, half.x, half.z * 0.98f, colour), new Ring(middle.x, middle.y + half.y, middle.z, half.x * 0.8f, half.z * 0.84f, Shade(colour, 1.05f))
            }, Around(16), 1, 4.5f, true, true);
        }

        private static void Badge(float angle, float y, float size, Color32 colour)
        {
            Kit.Stuff = BodyStuff.Leather;
            Kit.Ball(OnChest(angle, y, 0.001f), new Vector3(size, size * 1.1f, 0.005f), Quaternion.Euler(0f, angle * 30f, 0f), 10, 4, colour);
            Kit.Stuff = BodyStuff.Cloth;
        }

        private static void Tie(Color32 colour)
        {
            Kit.Begin(3, 6, false);
            float[] y = { 1.08f, 1.115f, 1.25f, 1.38f, 1.405f, 1.43f };
            float[] half = { 0.004f, 0.030f, 0.022f, 0.013f, 0.019f, 0.013f };
            for (int r = 0; r < 6; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    Kit.Point(OnChest((c - 1) * half[r] / body.depth * 0.6f, y[r], c == 1 ? 0.0075f : 0.004f), Shade(colour, r == 4 ? 1.25f : 1f));
                }
            }
            Kit.End();
        }

        private static void Apron(Color32 colour)
        {
            Kit.Folds = 0.4f;
            Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
            Panel(-0.78f, 0.78f, 1.0f, 1.34f, 0.006f, colour, fine ? 13 : 7, fine ? 10 : 5);
            Kit.Bone((int)Bone.Hips);
            Kit.Folds = 0.6f;
            int across = fine ? 17 : 9;
            int along = fine ? 9 : 5;
            Kit.Begin(across, along, false);
            for (int r = 0; r < along; r++)
            {
                float k = r / (along - 1f);
                for (int c = 0; c < across; c++)
                {
                    float a = Mathf.Lerp(-1.45f, 1.45f, c / (across - 1f));
                    float low = 1f - k;
                    Kit.Point(OnChest(a, Mathf.Lerp(0.66f, 1.025f, k), 0.008f + 0.016f * low + 0.005f * low * Mathf.Sin(a * 6f)), colour);
                }
            }
            Kit.End();
            Kit.Folds = 0f;
            int around = Around(30);
            Kit.Begin(around, 3, true);
            for (int r = 0; r < 3; r++)
            {
                for (int s = 0; s < around; s++)
                {
                    Kit.Point(OnChest(2f * Pi * s / around, 1.012f + r * 0.013f, r == 1 ? 0.0135f : 0.010f), Shade(colour, 0.85f));
                }
            }
            Kit.End();
            Kit.Bone((int)Bone.Spine);
            for (int s = -1; s <= 1; s += 2)
            {
                Panel(s * 0.52f - 0.05f, s * 0.52f + 0.05f, 1.33f, 1.43f, 0.0055f, Shade(colour, 0.85f), 3, 5);
            }
        }

        private static void Peaked(Color32 colour, Color32 brim)
        {
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Head);
            Kit.Tube(new[]
            {
                new Ring(0f, 1.678f, 0.000f, 0.107f, 0.121f, brim), new Ring(0f, 1.700f, -0.001f, 0.109f, 0.123f, brim), new Ring(0f, 1.706f, -0.001f, 0.110f, 0.124f, colour), new Ring(0f, 1.742f, -0.002f, 0.121f, 0.135f, colour),
                new Ring(0f, 1.765f, -0.004f, 0.118f, 0.132f, colour), new Ring(0f, 1.782f, -0.008f, 0.075f, 0.085f, colour)
            }, Around(26), fine ? 2 : 1, 2f, false, true);
            Brim(brim, 1.682f, 0.105f, 0.118f, 0.062f, 1.12f, -0.016f);
        }

        private static void Helmet(Color32 colour)
        {
            Kit.Stuff = BodyStuff.Leather;
            Kit.Bone((int)Bone.Head);
            Kit.Tube(new[]
            {
                new Ring(0f, 1.682f, -0.004f, 0.128f, 0.146f, Shade(colour, 0.8f)), new Ring(0f, 1.690f, -0.004f, 0.128f, 0.146f, colour), new Ring(0f, 1.697f, -0.004f, 0.116f, 0.132f, colour), new Ring(0f, 1.735f, -0.004f, 0.112f, 0.127f, colour),
                new Ring(0f, 1.775f, -0.005f, 0.092f, 0.104f, colour), new Ring(0f, 1.802f, -0.006f, 0.052f, 0.060f, colour), new Ring(0f, 1.810f, -0.006f, 0.02f, 0.024f, colour)
            }, Around(26), fine ? 2 : 1, 2f, false, true);
            Brim(colour, 1.688f, 0.118f, 0.135f, 0.040f, 1.0f, -0.008f);
            Kit.Stuff = BodyStuff.Cloth;
        }

        /// <summary>The peak of a cap: seen from above and from below.</summary>
        private static void Brim(Color32 colour, float y, float wide, float deep, float reach, float span, float drop)
        {
            int across = fine ? 15 : 8;
            Kit.Stuff = BodyStuff.Leather;
            for (int layer = 0; layer < 2; layer++)
            {
                Kit.Begin(across, 4, false);
                for (int r = 0; r < 4; r++)
                {
                    float k = r / 3f;
                    for (int c = 0; c < across; c++)
                    {
                        float u = c / (across - 1f) * 2f - 1f;
                        float a = u * span;
                        float far = reach * k * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                        Kit.Point(new Vector3(Mathf.Sin(a) * wide, y + drop * k * (1f - u * u) - layer * 0.004f, Mathf.Cos(a) * deep + far), Shade(colour, layer == 1 ? 0.6f : 1f));
                    }
                }
                Kit.End(layer == 0);
            }
        }
    }
}
