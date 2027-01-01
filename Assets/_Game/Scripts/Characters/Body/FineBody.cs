using CityGame.Characters.Animation;
using UnityEngine;
using Ring = CityGame.Characters.Body.SmoothBodyKit.Ring;

namespace CityGame.Characters.Body
{
    /// <summary>
    /// The rounded body of Medium, High and Ultra: the same person as <see cref="CharacterMeshBuilder"/> makes for Low (same bones, same sizes, same
    /// choices), but with a sculpted face, hands, folds in the clothes and joints that bend. Step 1 is for Medium and for people further away, step 2
    /// for close by. This file: the body and the hands.
    /// </summary>
    public static partial class FineBody
    {
        private static readonly SmoothBodyKit Kit = new SmoothBodyKit();
        private static readonly Vector3[] Pivots = new Vector3[CharacterBones.Count];

        private static bool fine;
        private static CharacterMeshBuilder.Build body;
        private static CharacterMeshBuilder.Outfit wear;
        private static Color32 skin;

        /// <summary>The triangles of the last body (for tests).</summary>
        public static int LastTriangles { get; private set; }

        private static int Around(int most)
        {
            return fine ? most : Mathf.Max(6, most * 6 / 10);
        }

        /// <summary>A mannequin has a head with a nose, and nothing painted on it.</summary>
        private static bool mannequin;

        private static int Between => fine ? 3 : 1;

        public static Mesh Create(CharacterLooks looks, int step)
        {
            Kit.Clear();
            fine = step >= 2;
            body = CharacterMeshBuilder.BuildOf(looks.bodyType);
            wear = CharacterMeshBuilder.OutfitOf(looks);
            skin = CharacterCatalog.SkinOf(looks);
            mannequin = looks.skinTone == CharacterCatalog.Mannequin;
            Color32 hair = CharacterCatalog.HairOf(looks);
            Color32 eyes = CharacterCatalog.EyesOf(looks);

            if (wear.dressed)
            {
                Dressed(looks.gender);
            }
            else
            {
                Legs();
                Torso();
                Arms();
            }
            Kit.Tag = 0;
            HeadShape head = HeadShape.For(looks.faceShape);
            float seed = (looks.PackBody() * 2654435761UL % 251UL) / 251f;
            Head(head, eyes, hair, seed);
            Hair(head, wear.dressed ? CharacterMeshBuilder.HairUnderHat(wear.clothes, looks.hairStyle) : looks.hairStyle, hair);
            Beard(head, looks.facialHair, hair);
            if (wear.dressed)
            {
                Things(head);
            }
            else
            {
                Extras();
            }

            CharacterMeshBuilder.BonePivots(looks.bodyType, Pivots);
            Matrix4x4[] bindposes = new Matrix4x4[CharacterBones.Count];
            for (int i = 0; i < bindposes.Length; i++)
            {
                bindposes[i] = Matrix4x4.Translate(-Pivots[i]);
            }
            LastTriangles = Kit.TriangleCount;
            return Kit.ToMesh("Person_" + looks.PackBody().ToString("X"), bindposes, body);
        }

        private static Color32 Shade(Color32 c, float by)
        {
            return BodyMeshKit.Shade(c, by);
        }

        // ------------------------------------------------------------------ legs and shoes

        private static void Legs()
        {
            float x = body.waist * 0.5f;
            float leg = body.leg;
            Color32 cloth = wear.trousers;
            Color32 inner = Shade(cloth, 0.72f);
            for (int side = -1; side <= 1; side += 2)
            {
                int thigh = (int)(side > 0 ? Bone.ThighRight : Bone.ThighLeft);
                int shin = (int)(side > 0 ? Bone.ShinRight : Bone.ShinLeft);
                float a = side * x;
                Kit.Stuff = BodyStuff.Cloth;
                Kit.Bend(shin, thigh, 0.42f, 0.55f);
                Kit.Tube(new[]
                {
                    new Ring(a, 0.052f, 0.004f, leg * 0.92f, 0.076f, inner, 0.85f), new Ring(a, 0.085f, 0f, leg * 0.93f, 0.073f, cloth, 0.95f), new Ring(a, 0.17f, -0.003f, leg * 0.86f, 0.064f, cloth, 0.6f),
                    new Ring(a, 0.34f, -0.010f, leg * 0.97f, 0.073f, cloth, 0.3f), new Ring(a, 0.45f, 0f, leg * 0.98f, 0.073f, cloth, 0.8f), new Ring(a, 0.52f, 0.006f, leg * 1.0f, 0.077f, cloth, 0.7f),
                    new Ring(a, 0.66f, 0.004f, leg * 1.10f, 0.086f, cloth, 0.3f), new Ring(a * 1.02f, 0.80f, 0f, leg * 1.22f, 0.097f, cloth, 0.6f), new Ring(a * 1.02f, 0.89f, -0.004f, leg * 1.24f, 0.103f, cloth, 0.8f)
                }, Around(18), Between, 2.15f, false, false);
                Kit.Bone(shin);
                Shoe(a, leg / 0.072f);
            }
            float w = body.waist;
            float d = body.depth;
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bone((int)Bone.Hips);
            Kit.Tube(new[]
            {
                new Ring(0f, 0.825f, -0.002f, w * 0.55f, d * 0.72f, inner, 0.5f), new Ring(0f, 0.85f, -0.004f, w * 0.98f, d * 0.98f, cloth, 0.7f), new Ring(0f, 0.91f, -0.006f, w * 1.06f, d * 1.05f, cloth, 0.4f),
                new Ring(0f, 0.97f, -0.003f, w * 1.03f, d * 1.0f, cloth, 0.3f), new Ring(0f, 1.03f, 0f, w * 0.98f, d * 0.95f, cloth, 0f)
            }, Around(26), Between, 2.4f, true, false);
            Kit.Stuff = BodyStuff.Leather;
            Kit.Tube(new[] { new Ring(0f, 0.990f, -0.002f, w * 1.035f, d * 1.0f, wear.belt), new Ring(0f, 1.024f, -0.001f, w * 1.015f, d * 0.985f, wear.belt) }, Around(26), 1, 2.4f, false, false);
        }

        /// <summary>From the heel to the toe: a sole, and the upper on it.</summary>
        private static void Shoe(float x, float size)
        {
            Shoe(x, size, wear.shoes, wear.sole, BodyStuff.Leather, 0.020f, 1f);
        }

        /// <param name="thick">Of the sole; 0 for a bare foot or a sock.</param>
        /// <param name="tall">How high the upper is, 1 for an ordinary shoe.</param>
        private static void Shoe(float x, float size, Color32 upper, Color32 under, BodyStuff stuff, float thick, float tall1)
        {
            float wide = Mathf.Lerp(1f, size, 0.6f) * (thick <= 0f ? 0.9f : 1f);
            float[] z = { -0.074f, -0.066f, -0.035f, 0.01f, 0.05f, 0.095f, 0.14f, 0.172f, 0.186f };
            float[] half = { 0.018f, 0.030f, 0.037f, 0.036f, 0.038f, 0.044f, 0.043f, 0.030f, 0.014f };
            float[] high = { 0.045f, 0.075f, 0.088f, 0.092f, 0.078f, 0.060f, 0.048f, 0.040f, 0.030f };
            int around = Around(14);
            Kit.Stuff = stuff;
            for (int part = thick <= 0f ? 1 : 0; part < 2; part++)
            {
                bool sole = part == 0;
                Kit.Begin(around, z.Length + 2, true);
                for (int i = -1; i <= z.Length; i++)
                {
                    int k = Mathf.Clamp(i, 0, z.Length - 1);
                    bool tip = i != k;
                    float w = (half[k] + (sole ? 0.004f : 0f)) * wide * (tip ? 0f : 1f);
                    float top = sole ? thick : Mathf.Lerp(high[8], high[k], tall1) + Mathf.Max(0f, thick - 0.020f);
                    float bottom = sole || thick <= 0f ? 0f : 0.012f;
                    float middle = (top + bottom) * 0.5f;
                    float tall = (top - bottom) * 0.5f * (tip ? 0f : 1f);
                    float at = z[k] * (sole ? 1.025f : 1f);
                    for (int s = 0; s < around; s++)
                    {
                        Vector2 p = SmoothBodyKit.Round(2f * Mathf.PI * s / around, sole ? 5f : 2.5f);
                        Kit.Point(new Vector3(x - p.x * w, middle + p.y * tall, at), sole ? under : upper);
                    }
                }
                Kit.End();
            }
        }

        // ------------------------------------------------------------------ torso

        // Height, width, depth and shift of the clothed chest and belly, as factors of the body type.
        private static readonly float[] ChestY = { 0.965f, 0.985f, 1.03f, 1.09f, 1.16f, 1.24f, 1.32f, 1.372f, 1.408f, 1.436f };

        private const float NeckWide = 0.066f;
        private const float NeckDeep = 0.062f;
        private const float NeckShift = -0.008f;

        /// <summary>How much wider than a plain shirt the thing on the chest is now, in metres. Everything that lies on it follows.</summary>
        private static float loose;

        private static void ChestAt(int i, out float wide, out float deep, out float shift, out float folds)
        {
            float w = body.waist;
            float s = body.shoulder;
            float d = body.depth;
            switch (i)
            {
                case 0: wide = w * 1.085f; deep = d * 1.085f; shift = -0.004f; folds = 0.4f; break;
                case 1: wide = w * 1.09f; deep = d * 1.09f; shift = -0.003f; folds = 0.9f; break;
                case 2: wide = w * 1.065f; deep = d * 1.05f; shift = 0f; folds = 0.95f; break;
                case 3: wide = w * 1.03f; deep = d * 1.02f; shift = 0.002f; folds = 0.8f; break;
                case 4: wide = Mathf.Lerp(w, s, 0.22f) * 1.03f; deep = d * 1.05f; shift = 0.004f; folds = 0.45f; break;
                case 5: wide = Mathf.Lerp(w, s, 0.60f) * 1.0f; deep = d * 1.12f; shift = 0.006f; folds = 0.3f; break;
                case 6: wide = s * 0.985f; deep = d * 1.13f; shift = 0.004f; folds = 0.35f; break;
                case 7: wide = s * 1.02f; deep = d * 1.00f; shift = -0.003f; folds = 0.35f; break;
                case 8: wide = s * 0.93f; deep = d * 0.84f; shift = -0.008f; folds = 0.2f; break;
                default: wide = s * 0.60f; deep = d * 0.68f; shift = -0.010f; folds = 0.1f; break;
            }
            wide += loose;
            deep += loose;
        }

        /// <summary>A point on the clothes: angle 0 is the middle of the front, positive to the character's right.</summary>
        private static Vector3 OnChest(float angle, float y, float out0)
        {
            int k = 0;
            while (k < ChestY.Length - 2 && y > ChestY[k + 1])
            {
                k++;
            }
            float t = Mathf.Clamp((y - ChestY[k]) / (ChestY[k + 1] - ChestY[k]), -4f, 1f);
            ChestAt(k, out float w0, out float d0, out float s0, out _);
            ChestAt(k + 1, out float w1, out float d1, out float s1, out _);
            float u = Mathf.Clamp01(t);
            Vector2 p = SmoothBodyKit.Round(angle, 2.45f);
            float wide = Mathf.Lerp(w0, w1, u);
            float deep = Mathf.Lerp(d0, d1, u);
            float shift = Mathf.Lerp(s0, s1, u);
            if (fine)
            {
                // Round between the rings, just like the body itself: else the back bulges out through what lies on it.
                ChestRing(k - 1, out float wa, out float da, out float sa);
                ChestRing(k + 2, out float wd, out float dd, out float sd);
                wide = SmoothBodyKit.Curve(wa, w0, w1, wd, u);
                deep = SmoothBodyKit.Curve(da, d0, d1, dd, u);
                shift = SmoothBodyKit.Curve(sa, s0, s1, sd, u);
            }
            return new Vector3(p.x * (wide + out0), y, p.y * (deep + out0) + shift);
        }

        /// <summary>The same for things that are made apart from the body and laid on it, such as a bandage.</summary>
        public static Vector3 ChestPoint(byte bodyType, float angle, float y, float above)
        {
            body = CharacterMeshBuilder.BuildOf(bodyType);
            fine = true;
            loose = 0f;
            return OnChest(angle, y, above);
        }

        /// <summary>A ring of the chest, or the one of the neck above it.</summary>
        private static void ChestRing(int i, out float wide, out float deep, out float shift)
        {
            if (i >= ChestY.Length)
            {
                wide = NeckWide;
                deep = NeckDeep;
                shift = NeckShift;
                return;
            }
            ChestAt(Mathf.Max(0, i), out wide, out deep, out shift, out _);
        }

        private static void Torso(bool collar = true)
        {
            Kit.Stuff = BodyStuff.Cloth;
            Kit.Bend((int)Bone.Hips, (int)Bone.Spine, 1.02f, 1.20f);
            Ring[] rings = new Ring[ChestY.Length + 1];
            for (int i = 0; i < ChestY.Length; i++)
            {
                ChestAt(i, out float wide, out float deep, out float shift, out float folds);
                rings[i] = new Ring(0f, ChestY[i], shift, wide, deep, i == 0 ? Shade(wear.shirt, 0.7f) : wear.shirt, folds);
            }
            rings[ChestY.Length] = new Ring(0f, 1.458f, NeckShift, NeckWide, NeckDeep, Shade(wear.shirt, 0.9f));
            Kit.Tube(rings, Around(30), Between, 2.45f, false, false);

            Kit.Bone((int)Bone.Spine);
            if (!collar)
            {
                return;
            }
            // The collar, a little open at the front.
            int around = Around(20);
            Kit.Begin(around, 3, true);
            for (int r = 0; r < 3; r++)
            {
                for (int s = 0; s < around; s++)
                {
                    float a = 2f * Mathf.PI * s / around;
                    float front = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 4f);
                    float grow = r == 1 ? 0.004f : r == 2 ? -0.004f : 0.002f;
                    Kit.Point(new Vector3(Mathf.Sin(a) * (0.064f + grow), 1.446f + r * 0.017f - front * (0.012f + r * 0.012f), Mathf.Cos(a) * (0.063f + grow) - 0.006f + front * 0.006f), Shade(wear.shirt, r == 2 ? 0.75f : 0.92f));
                }
            }
            Kit.End();
            if (wear.buttons)
            {
                Strip(0f, 0.012f, 1.0f, 1.425f, 0.0022f, Shade(wear.shirt, 0.86f));
            }
        }

        /// <summary>A strip that lies on the clothes: a row of buttons, a tie, a badge, the pocket of a coat.</summary>
        private static void Strip(float angle, float half, float low, float high, float out0, Color32 colour)
        {
            Panel(angle - half / body.depth * 0.5f, angle + half / body.depth * 0.5f, low, high, out0, colour, 3, fine ? 9 : 5);
        }

        private static void Panel(float a0, float a1, float low, float high, float out0, Color32 colour, int across, int along)
        {
            Kit.Begin(across, along, false);
            for (int r = 0; r < along; r++)
            {
                for (int c = 0; c < across; c++)
                {
                    Kit.Point(OnChest(Mathf.Lerp(a0, a1, c / (across - 1f)), Mathf.Lerp(low, high, r / (along - 1f)), c == 0 || c == across - 1 || r == 0 || r == along - 1 ? 0.0022f : out0 + 0.0026f), colour);
                }
            }
            Kit.End();
        }

        // ------------------------------------------------------------------ arms and hands

        private static void Arms()
        {
            float arm = body.arm;
            float x = body.shoulder + arm * 0.58f;
            Color32 cloth = wear.over == CharacterMeshBuilder.Over.Coat ? wear.overColour : wear.shirt;
            for (int side = -1; side <= 1; side += 2)
            {
                int upper = (int)(side > 0 ? Bone.UpperArmRight : Bone.UpperArmLeft);
                int fore = (int)(side > 0 ? Bone.ForearmRight : Bone.ForearmLeft);
                float a = side * x;
                float e = side * (x + 0.012f);
                float h = side * (x + 0.020f);
                Kit.Stuff = BodyStuff.Skin;
                Kit.Bend(fore, upper, 1.09f, 1.17f);
                Kit.Tube(new[]
                {
                    new Ring(h, 0.835f, 0.020f, arm * 0.56f, arm * 0.70f, skin), new Ring(h, 0.87f, 0.019f, arm * 0.58f, arm * 0.70f, skin), new Ring(side * (x + 0.017f), 0.96f, 0.013f, arm * 0.80f, arm * 0.84f, skin),
                    new Ring(side * (x + 0.014f), 1.05f, 0.008f, arm * 0.95f, arm * 0.95f, skin), new Ring(e, 1.13f, 0.003f, arm * 0.88f, arm * 0.92f, skin), new Ring(side * (x + 0.008f), 1.22f, 0f, arm * 0.95f, arm * 1.0f, skin)
                }, Around(14), Between, 2f, false, false);
                Kit.Stuff = BodyStuff.Cloth;
                if (wear.longSleeves)
                {
                    Kit.Tube(new[]
                    {
                        new Ring(h, 0.852f, 0.019f, arm * 0.74f, arm * 0.80f, Shade(cloth, 0.7f), 0.7f), new Ring(h, 0.872f, 0.018f, arm * 0.80f, arm * 0.86f, cloth, 0.9f), new Ring(side * (x + 0.017f), 0.96f, 0.013f, arm * 0.95f, arm * 0.98f, cloth, 0.5f),
                        new Ring(side * (x + 0.014f), 1.06f, 0.008f, arm * 1.06f, arm * 1.08f, cloth, 0.75f), new Ring(e, 1.13f, 0.003f, arm * 1.04f, arm * 1.12f, cloth, 0.95f), new Ring(side * (x + 0.008f), 1.22f, 0f, arm * 1.12f, arm * 1.18f, cloth, 0.6f),
                        new Ring(a - side * 0.002f, 1.30f, 0f, arm * 1.20f, arm * 1.38f, cloth, 0.4f), new Ring(a - side * 0.010f, 1.355f, -0.002f, arm * 1.16f, arm * 1.42f, cloth, 0.3f), new Ring(a - side * 0.024f, 1.392f, -0.004f, arm * 0.94f, arm * 1.20f, cloth, 0.2f), new Ring(a - side * 0.040f, 1.412f, -0.006f, arm * 0.62f, arm * 0.80f, cloth, 0.1f), new Ring(a - side * 0.052f, 1.420f, -0.007f, arm * 0.25f, arm * 0.35f, cloth)
                    }, Around(16), Between, 2.1f, false, true);
                }
                else
                {
                    Kit.Tube(new[]
                    {
                        new Ring(side * (x + 0.009f), 1.175f, 0f, arm * 1.22f, arm * 1.30f, Shade(cloth, 0.65f), 0.6f), new Ring(side * (x + 0.008f), 1.19f, 0f, arm * 1.27f, arm * 1.35f, cloth, 0.8f), new Ring(side * (x + 0.004f), 1.25f, 0f, arm * 1.23f, arm * 1.33f, cloth, 0.6f),
                        new Ring(a - side * 0.002f, 1.30f, 0f, arm * 1.20f, arm * 1.38f, cloth, 0.4f), new Ring(a - side * 0.010f, 1.355f, -0.002f, arm * 1.16f, arm * 1.42f, cloth, 0.3f), new Ring(a - side * 0.024f, 1.392f, -0.004f, arm * 0.94f, arm * 1.20f, cloth, 0.2f), new Ring(a - side * 0.040f, 1.412f, -0.006f, arm * 0.62f, arm * 0.80f, cloth, 0.1f), new Ring(a - side * 0.052f, 1.420f, -0.007f, arm * 0.25f, arm * 0.35f, cloth)
                    }, Around(16), Between, 2.1f, false, true);
                }
                Kit.Bone(fore);
                Hand(h, side, Mathf.Lerp(1f, arm / 0.047f, 0.5f));
            }
        }

        /// <summary>A relaxed hand: the palm towards the thigh, fingers a little bent, the thumb in front.</summary>
        private static void Hand(float x, int side, float size)
        {
            Kit.Stuff = BodyStuff.Skin;
            Color32 dark = Shade(skin, 0.95f);
            Vector3 wrist = new Vector3(x, 0.845f, 0.020f);
            Kit.Tube(new[]
            {
                new Ring(x - side * 0.006f, 0.845f - 0.092f * size, 0.022f, 0.0095f * size, 0.034f * size, skin), new Ring(x - side * 0.004f, 0.845f - 0.070f * size, 0.022f, 0.0135f * size, 0.039f * size, skin),
                new Ring(x - side * 0.001f, 0.845f - 0.035f * size, 0.021f, 0.0155f * size, 0.036f * size, skin), new Ring(x, 0.85f, 0.020f, 0.0175f * size, 0.026f * size, skin)
            }, Around(12), Between, 2.6f, true, false);
            if (!fine)
            {
                Kit.Tube(new[]
                {
                    new Ring(x - side * 0.030f, 0.845f - 0.150f * size, 0.022f, 0.008f, 0.024f * size, dark), new Ring(x - side * 0.014f, 0.845f - 0.120f * size, 0.022f, 0.009f, 0.031f * size, skin), new Ring(x - side * 0.005f, 0.845f - 0.080f * size, 0.022f, 0.011f, 0.035f * size, skin)
                }, 7, 1, 2.6f, true, false);
            }
            else
            {
                Vector3[] line = new Vector3[5];
                float[] thick = new float[5];
                for (int f = 0; f < 4; f++)
                {
                    float z = 0.022f + (1.5f - f) * 0.0178f * size;
                    float lengthOf = (f == 0 ? 0.066f : f == 1 ? 0.075f : f == 2 ? 0.070f : 0.055f) * size;
                    float bend = 0.30f + f * 0.07f;
                    Vector3 at = wrist + new Vector3(-side * 0.0055f, -0.084f * size, z - 0.020f);
                    float angle = 0.10f;
                    for (int i = 0; i < line.Length; i++)
                    {
                        line[i] = at;
                        thick[i] = (0.0086f - i * 0.0008f) * size * (f == 3 ? 0.88f : 1f);
                        at += new Vector3(-side * Mathf.Sin(angle), -Mathf.Cos(angle), 0f) * (lengthOf / 4f);
                        angle += bend * 0.75f;
                    }
                    Kit.Line(line, thick, 7, skin);
                }
            }
            Vector3 root = wrist + new Vector3(-side * 0.004f, -0.028f * size, 0.026f * size);
            Kit.Line(new[] { root, root + new Vector3(-side * 0.006f, -0.022f, 0.016f) * size, root + new Vector3(-side * 0.013f, -0.044f, 0.022f) * size, root + new Vector3(-side * 0.019f, -0.062f, 0.021f) * size }, new[] { 0.0125f * size, 0.0115f * size, 0.0096f * size, 0.0078f * size }, fine ? 8 : 5, dark);
        }
    }
}
