using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>The face, the hair and the beard of <see cref="FineBody"/>, over the same head shapes as the simple body.</summary>
    public static partial class FineBody
    {
        private const float EyeAt = 0.345f;
        private const float EyeHeight = 0.575f;

        private static float Bump(float at, float middle, float wide)
        {
            float d = (at - middle) / wide;
            return Mathf.Exp(-d * d);
        }

        /// <summary>How far the face comes forward of the plain head shape, in metres.</summary>
        private static float Relief(float lon, float t)
        {
            float a = Mathf.Abs(lon);
            if (a > 1.5f)
            {
                return 0f;
            }
            // The bridge of the nose rises from between the eyes to the tip.
            float bridge = t > 0.44f ? Mathf.Lerp(0.0225f, 0.004f, Mathf.Clamp01((t - 0.455f) / 0.165f)) * Mathf.Clamp01((0.70f - t) / 0.08f) : 0.0225f * Bump(t, 0.455f, 0.030f);
            float nose = bridge * Bump(lon, 0f, Mathf.Lerp(0.150f, 0.105f, Mathf.Clamp01((t - 0.45f) / 0.12f)));
            float wings = 0.0095f * Bump(a, 0.150f, 0.060f) * Bump(t, 0.445f, 0.026f);
            float sockets = -0.0095f * Bump(a, EyeAt, 0.19f) * Bump(t, EyeHeight + 0.004f, 0.050f);
            float brow = 0.0045f * Bump(a, 0.33f, 0.26f) * Bump(t, 0.655f, 0.040f);
            float cheeks = 0.0050f * Bump(a, 0.62f, 0.25f) * Bump(t, 0.475f, 0.075f);
            float lips = 0.0058f * Bump(lon, 0f, 0.24f) * (Bump(t, 0.345f, 0.019f) + 1.1f * Bump(t, 0.297f, 0.022f));
            float corner = -0.003f * Bump(a, 0.25f, 0.06f) * Bump(t, 0.32f, 0.03f);
            float under = -0.0035f * Bump(lon, 0f, 0.28f) * Bump(t, 0.250f, 0.024f);
            float chin = 0.0100f * Bump(lon, 0f, 0.30f) * Bump(t, 0.165f, 0.065f);
            float jaw = 0.0070f * Bump(a, 0.85f, 0.38f) * Bump(t, 0.215f, 0.09f);
            return nose + wings + sockets + brow + cheeks + lips + corner + under + chin + jaw;
        }

        /// <summary>A point on the sculpted head. The scale is as in <see cref="HeadShape.Point"/>, so hair fits every face.</summary>
        private static Vector3 OnHead(in HeadShape head, float lon, float t, float scale = 1f, float out0 = 0f)
        {
            Vector3 p = head.Point(lon, t, scale);
            float push = Relief(lon, t) + out0;
            if (push == 0f)
            {
                return p;
            }
            Vector3 way = new Vector3(Mathf.Sin(lon) * 0.8f, 0f, Mathf.Cos(lon)).normalized;
            return p + way * push;
        }

        private static void Head(in HeadShape head, Color32 iris, Color32 hair, float seed)
        {
            Kit.Stuff = BodyStuff.Skin;
            Kit.Folds = 0f;
            Kit.Bend((int)Bone.Spine, (int)Bone.Head, 1.43f, 1.49f);
            Color32 shade = Shade(skin, 0.80f);
            Kit.Tube(new[]
            {
                new SmoothBodyKit.Ring(0f, 1.405f, -0.010f, 0.075f, 0.062f, shade), new SmoothBodyKit.Ring(0f, 1.45f, -0.008f, 0.054f, 0.056f, Shade(skin, 0.93f)), new SmoothBodyKit.Ring(0f, 1.50f, -0.007f, 0.051f, 0.055f, Shade(skin, 0.90f)),
                new SmoothBodyKit.Ring(0f, 1.56f, -0.012f, 0.056f, 0.060f, shade)
            }, Around(16), Between, 2f, false, false);

            Kit.Bone((int)Bone.Head);
            int around = fine ? 34 : 18;
            int rings = fine ? 30 : 15;
            Color32 red = BodyMeshKit.Mix(skin, new Color32(196, 84, 74, 255), 0.22f);
            Kit.Begin(around, rings + 1, true);
            for (int r = 0; r <= rings; r++)
            {
                // More rows between the chin and the brows.
                float k = r / (float)rings;
                float t = k < 0.15f ? k / 0.15f * 0.13f : k < 0.80f ? Mathf.Lerp(0.13f, 0.70f, (k - 0.15f) / 0.65f) : Mathf.Lerp(0.70f, 1f, (k - 0.80f) / 0.20f);
                for (int s = 0; s < around; s++)
                {
                    // And more columns in front.
                    float u = s < around / 2 ? s / (around * 0.5f) : s / (around * 0.5f) - 2f;
                    float lon = Mathf.PI * u * (0.44f + 0.56f * u * u);
                    float flush = mannequin ? 0f : Mathf.Clamp01(Bump(Mathf.Abs(lon), 0.62f, 0.26f) * Bump(t, 0.44f, 0.09f) + 0.7f * Bump(lon, 0f, 0.14f) * Bump(t, 0.45f, 0.04f));
                    float dark = 1f - 0.16f * Bump(Mathf.Abs(lon), EyeAt, 0.20f) * Bump(t, EyeHeight + 0.02f, 0.05f) - 0.18f * Mathf.Clamp01((0.12f - t) / 0.12f);
                    Kit.Point(OnHead(head, lon, t), Shade(BodyMeshKit.Mix(skin, red, flush), dark));
                }
            }
            Kit.End();

            for (int side = -1; side <= 1; side += 2)
            {
                if (!mannequin)
                {
                    Eye(head, side, iris, seed);
                    Brow(head, side, Shade(hair, 0.85f));
                }
                Vector3 ear = head.Point(side * 1.60f, 0.515f, 1.0f);
                Quaternion turn = Quaternion.Euler(-8f, side * 28f, side * -6f);
                Kit.Stuff = BodyStuff.Skin;
                Kit.Ball(ear + new Vector3(side * 0.004f, 0f, 0f), new Vector3(0.0075f, 0.031f, 0.018f), turn, Around(10), fine ? 8 : 5, Shade(skin, 0.96f));
                if (fine)
                {
                    Kit.Ball(ear + turn * new Vector3(side * 0.0085f, 0.004f, 0.002f), new Vector3(0.0035f, 0.018f, 0.009f), turn, 8, 5, Shade(skin, 0.70f));
                }
            }
            if (!mannequin)
            {
                Lips(head);
            }
        }

        /// <summary>A small sheet over the eye; the eye itself, its lids and the blinking are drawn by the shader.</summary>
        private static void Eye(in HeadShape head, int side, Color32 iris, float seed)
        {
            const float halfLon = 0.185f;
            const float halfT = 0.047f;
            int across = fine ? 7 : 5;
            int along = fine ? 6 : 4;
            Kit.Stuff = BodyStuff.Eye;
            // The colour of the eye in one number: five bits each.
            float packed = (iris.r >> 3) * 1024 + (iris.g >> 3) * 32 + (iris.b >> 3);
            Color32 lid = Shade(skin, 0.90f);
            lid.a = (byte)(seed * 255f);
            Kit.Begin(across, along, false);
            for (int r = 0; r < along; r++)
            {
                for (int c = 0; c < across; c++)
                {
                    float u = c / (across - 1f) * 2f - 1f;
                    float v = r / (along - 1f) * 2f - 1f;
                    float ball = 0.0042f * Mathf.Clamp01(1f - 0.55f * u * u - 0.55f * v * v) + 0.0012f;
                    Kit.Point(OnHead(head, side * EyeAt + u * halfLon, EyeHeight + v * halfT, 1f, ball), lid, new Vector4(u, v, packed, (int)BodyStuff.Eye + 0.25f + side * 0.2f));
                }
            }
            Kit.End();
        }

        private static void Lips(in HeadShape head)
        {
            const float halfLon = 0.290f;
            const float low = 0.262f;
            const float high = 0.378f;
            int across = fine ? 11 : 7;
            int along = fine ? 9 : 5;
            Kit.Stuff = BodyStuff.Lips;
            Color32 colour = BodyMeshKit.Mix(Shade(skin, 0.80f), new Color32(176, 72, 72, 255), 0.42f);
            Kit.Begin(across, along, false);
            for (int r = 0; r < along; r++)
            {
                for (int c = 0; c < across; c++)
                {
                    float u = c / (across - 1f) * 2f - 1f;
                    float v = r / (along - 1f) * 2f - 1f;
                    Kit.Point(OnHead(head, u * halfLon, Mathf.Lerp(low, high, (v + 1f) * 0.5f), 1f, 0.0011f), colour, new Vector4(u, v, 0f, (int)BodyStuff.Lips));
                }
            }
            Kit.End();
        }

        private static void Brow(in HeadShape head, int side, Color32 colour)
        {
            Kit.Stuff = BodyStuff.Hair;
            int across = fine ? 8 : 5;
            Kit.Begin(across, 4, false);
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < across; c++)
                {
                    float u = c / (across - 1f);
                    float lon = side * Mathf.Lerp(side > 0 ? 0.13f : 0.58f, side > 0 ? 0.58f : 0.13f, u);
                    float along = (Mathf.Abs(lon) - 0.13f) / 0.45f;
                    float middle = 0.652f + 0.018f * Mathf.Sin(Mathf.Clamp01(along * 1.15f) * Mathf.PI * 0.75f);
                    float half = 0.0125f * Mathf.Lerp(1f, 0.35f, along * along) * Mathf.Clamp01(along * 8f + 0.5f);
                    float v = r / 3f * 2f - 1f;
                    Kit.Point(OnHead(head, lon, middle + v * half, 1f, r == 0 || r == 3 ? -0.0006f : 0.0024f), colour);
                }
            }
            Kit.End();
        }

        // ------------------------------------------------------------------ hair

        private struct Cut
        {
            /// <summary>Where the hair starts: on the forehead, before the ears and in the neck (0 chin, 1 top).</summary>
            public float front;
            public float side;
            public float back;
            public float thick;
            public float lumps;
            public float quiff;
            public float part;
        }

        private static void Hair(in HeadShape head, byte style, Color32 colour)
        {
            Kit.Stuff = BodyStuff.Hair;
            Kit.Bone((int)Bone.Head);
            Cut cut = new Cut { front = 0.775f, side = 0.56f, back = 0.36f, thick = 0.0085f, lumps = 0.0012f };
            switch (style)
            {
                case 0: return;
                case 1: cut.thick = 0.0032f; cut.lumps = 0f; cut.back = 0.42f; break;
                case 2: break;
                case 3: cut.thick = 0.011f; cut.part = 1f; cut.quiff = 0.004f; break;
                case 4: cut.quiff = 0.026f; cut.front = 0.79f; cut.back = 0.42f; break;
                case 5: cut.thick = 0.014f; cut.back = 0.14f; cut.side = 0.42f; cut.lumps = 0.0025f; break;
                case 6: cut.thick = 0.012f; cut.back = 0.10f; cut.side = 0.46f; cut.lumps = 0.0025f; break;
                case 7: cut.thick = 0.0075f; cut.back = 0.32f; break;
                case 8: cut.thick = 0.0085f; cut.back = 0.32f; break;
                default: cut.thick = 0.017f; cut.lumps = 0.0115f; cut.side = 0.50f; cut.back = 0.30f; break;
            }
            Cap(head, cut, colour);
            float backZ = head.center.z - head.radius.z;
            if (style == 5 || style == 6)
            {
                Hanging(head, colour, style == 6 ? 1.27f : 1.44f);
            }
            else if (style == 7)
            {
                Vector3 root = new Vector3(0f, head.center.y + 0.035f, backZ - 0.004f);
                Kit.Ball(root + new Vector3(0f, 0f, -0.006f), new Vector3(0.018f, 0.016f, 0.014f), Quaternion.identity, Around(10), 5, Shade(colour, 0.45f));
                Kit.Line(new[] { root, root + new Vector3(0f, 0.004f, -0.032f), root + new Vector3(0f, -0.045f, -0.052f), root + new Vector3(0f, -0.12f, -0.048f), root + new Vector3(0f, -0.20f, -0.036f), root + new Vector3(0f, -0.25f, -0.028f) }, new[] { 0.016f, 0.024f, 0.031f, 0.030f, 0.022f, 0.006f }, Around(12), colour, 0.85f);
            }
            else if (style == 8)
            {
                Kit.Ball(new Vector3(0f, head.center.y + head.radius.y * 0.74f, backZ + 0.016f), new Vector3(0.043f, 0.038f, 0.038f), Quaternion.Euler(-35f, 0f, 0f), Around(16), fine ? 10 : 6, colour);
            }
        }

        private static float HairLine(in Cut cut, float a)
        {
            // Over the forehead, down to the side burns, over the ear and into the neck.
            float line = Mathf.Lerp(cut.front, cut.side, Mathf.SmoothStep(0f, 1f, (a - 0.75f) / 0.42f));
            line = Mathf.Max(line, 0.60f * Bump(a, 1.62f, 0.16f));
            return Mathf.Lerp(line, cut.back, Mathf.SmoothStep(0f, 1f, (a - 1.72f) / 0.45f)) + 0.018f * Bump(a, 0.62f, 0.14f);
        }

        private static void Cap(in HeadShape head, in Cut cut, Color32 colour)
        {
            int around = fine ? 40 : 20;
            int rings = fine ? 12 : 7;
            Kit.Begin(around, rings + 1, true);
            for (int r = 0; r <= rings; r++)
            {
                float k = r / (float)rings;
                for (int s = 0; s < around; s++)
                {
                    float u = s < around / 2 ? s / (around * 0.5f) : s / (around * 0.5f) - 2f;
                    float lon = Mathf.PI * u;
                    float a = Mathf.Abs(lon);
                    float from = HairLine(cut, a);
                    float t = Mathf.Lerp(from, 1f, k * (0.6f + 0.4f * k));
                    float rise = Mathf.SmoothStep(0f, 1f, k * 4.5f);
                    float thick = Mathf.Lerp(-0.002f, cut.thick, rise);
                    Vector3 on = OnHead(head, lon, t);
                    thick += cut.quiff * Bump(on.x, 0f, 0.070f) * Mathf.SmoothStep(0f, 1f, (on.z - head.center.z + 0.035f) / 0.075f) * rise;
                    // A parting on the left: a groove, and more hair on the other side.
                    float top = Mathf.SmoothStep(0f, 1f, (t - 0.70f) / 0.12f);
                    thick += cut.part * rise * top * (0.007f * Bump(on.x, 0.015f, 0.055f) - 0.008f * Bump(on.x, -0.042f, 0.007f) * Mathf.SmoothStep(0f, 1f, (on.z - head.center.z + 0.04f) / 0.05f));
                    thick += cut.lumps * rise * (Mathf.Sin(lon * 9f + t * 21f) * Mathf.Sin(t * 34f - lon * 5f) + 0.5f * Mathf.Sin(lon * 17f + t * 13f));
                    Vector3 way = (on - (head.center + new Vector3(0f, -0.01f, 0f))).normalized;
                    Kit.Point(on + way * thick, Shade(colour, Mathf.Lerp(0.78f, 1f, rise)));
                }
            }
            Kit.End();
        }

        /// <summary>Hair that hangs over the ears and in the neck, open at the face.</summary>
        private static void Hanging(in HeadShape head, Color32 colour, float bottom)
        {
            const float open = 1.02f;
            int across = fine ? 26 : 14;
            int along = fine ? 11 : 6;
            float top = head.center.y + head.radius.y * 0.30f;
            // Outside and inside, joined at the bottom, so that it is never seen through.
            for (int layer = 0; layer < 2; layer++)
            {
                Kit.Begin(across, along, false);
                for (int r = 0; r < along; r++)
                {
                    float k = r / (along - 1f);
                    for (int c = 0; c < across; c++)
                    {
                        float lon = Mathf.Lerp(open, 2f * Mathf.PI - open, c / (across - 1f));
                        float edge = Mathf.Min(c, across - 1 - c) / (across * 0.16f);
                        float end = bottom + 0.012f * Mathf.Sin(lon * 13f) + (1f - Mathf.Clamp01(edge)) * 0.02f;
                        float y = Mathf.Lerp(end, top, k);
                        float hang = Mathf.Clamp01((head.center.y - y) / 0.16f);
                        float wide = Mathf.Lerp(head.radius.x + 0.014f, 0.102f, hang) + 0.003f * Mathf.Sin(lon * 19f + y * 30f) * (1f - k);
                        float deep = Mathf.Lerp(head.radius.z + 0.014f, 0.088f, hang);
                        float inwards = layer == 1 ? 0.012f * k + 0.001f : (1f - Mathf.Clamp01(edge * 1.5f)) * 0.008f;
                        float shift = -0.030f * hang;
                        Kit.Point(new Vector3(Mathf.Sin(lon) * (wide - inwards), y, Mathf.Cos(lon) * (deep - inwards) + head.center.z + shift), Shade(colour, (layer == 1 ? 0.55f : 1f) * Mathf.Lerp(0.88f, 1f, k)));
                    }
                }
                Kit.End(layer == 1);
            }
        }

        // ------------------------------------------------------------------ beard

        private static void Beard(in HeadShape head, byte style, Color32 hair)
        {
            Kit.Stuff = BodyStuff.Hair;
            Kit.Bone((int)Bone.Head);
            switch (style)
            {
                case 1: Jaw(head, 0.0012f, 0.40f, BodyMeshKit.Mix(skin, hair, 0.30f), true); Moustache(head, 0.0016f, BodyMeshKit.Mix(skin, hair, 0.30f), true); break;
                case 2: Moustache(head, 0.0055f, hair, false); break;
                case 3: Moustache(head, 0.0050f, hair, false); Goatee(head, hair); break;
                case 4: Jaw(head, 0.0055f, 0.42f, hair, false); Moustache(head, 0.0055f, hair, false); break;
                case 5: Jaw(head, 0.0170f, 0.46f, hair, false); Moustache(head, 0.0080f, hair, false); break;
            }
        }

        private static void Jaw(in HeadShape head, float thick, float high, Color32 colour, bool stubble)
        {
            Kit.Stuff = stubble ? BodyStuff.Skin : BodyStuff.Hair;
            int across = fine ? 30 : 16;
            int along = fine ? 10 : 6;
            Kit.Begin(across, along, false);
            for (int r = 0; r < along; r++)
            {
                float k = r / (along - 1f);
                for (int c = 0; c < across; c++)
                {
                    float u = c / (across - 1f) * 2f - 1f;
                    float lon = u * 1.42f;
                    float a = Mathf.Abs(lon);
                    // Below the mouth in the middle, up to the ears at the sides.
                    float upTo = Mathf.Lerp(0.262f, high, Mathf.SmoothStep(0f, 1f, (a - 0.28f) / 0.42f)) + 0.12f * Mathf.SmoothStep(0f, 1f, (a - 1.05f) / 0.35f);
                    float t = Mathf.Lerp(0.015f, upTo, k);
                    float edge = Mathf.Min(Mathf.Min(k, 1f - k) * 5f, (1f - Mathf.Abs(u)) * 9f);
                    float out0 = Mathf.Lerp(-0.0004f, thick * (1f + 0.6f * Bump(lon, 0f, 0.5f) * (1f - k)), Mathf.SmoothStep(0f, 1f, edge)) + (stubble ? 0.0008f : 0.0006f * Mathf.Sin(lon * 40f + k * 9f));
                    Vector3 at = OnHead(head, lon, t, 1f, out0);
                    at.y -= stubble ? 0f : thick * 0.9f * (1f - k) * Bump(lon, 0f, 0.7f);
                    Kit.Point(at, BodyMeshKit.Mix(skin, colour, stubble ? Mathf.Clamp01(edge) : 1f));
                }
            }
            Kit.End();
        }

        private static void Moustache(in HeadShape head, float thick, Color32 colour, bool stubble)
        {
            Kit.Stuff = stubble ? BodyStuff.Skin : BodyStuff.Hair;
            int across = fine ? 13 : 7;
            Kit.Begin(across, 5, false);
            for (int r = 0; r < 5; r++)
            {
                for (int c = 0; c < across; c++)
                {
                    float u = c / (across - 1f) * 2f - 1f;
                    float v = r / 4f;
                    float droop = -0.030f * u * u;
                    float t = Mathf.Lerp(0.362f, 0.412f - 0.022f * u * u, v) + droop;
                    float edge = Mathf.Min(Mathf.Min(v, 1f - v) * 4f, (1f - Mathf.Abs(u)) * 5f);
                    float groove = 1f - 0.45f * Bump(u, 0f, 0.10f);
                    Kit.Point(OnHead(head, u * 0.30f, t, 1f, Mathf.Lerp(-0.0004f, thick * groove, Mathf.SmoothStep(0f, 1f, edge))), BodyMeshKit.Mix(skin, colour, stubble ? Mathf.Clamp01(edge) : 1f));
                }
            }
            Kit.End();
        }

        private static void Goatee(in HeadShape head, Color32 colour)
        {
            int across = fine ? 11 : 7;
            int along = fine ? 8 : 5;
            Kit.Begin(across, along, false);
            for (int r = 0; r < along; r++)
            {
                for (int c = 0; c < across; c++)
                {
                    float u = c / (across - 1f) * 2f - 1f;
                    float k = r / (along - 1f);
                    float edge = Mathf.Min(Mathf.Min(k, 1f - k) * 4f, (1f - Mathf.Abs(u)) * 4f);
                    Vector3 at = OnHead(head, u * (0.22f + 0.08f * k), Mathf.Lerp(0.03f, 0.255f, k), 1f, Mathf.Lerp(-0.0004f, 0.0085f, Mathf.SmoothStep(0f, 1f, edge)));
                    at.y -= 0.010f * (1f - k) * (1f - u * u);
                    Kit.Point(at, colour);
                }
            }
            Kit.End();
        }
    }
}
