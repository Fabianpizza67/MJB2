using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Medical.Scene
{
    /// <summary>
    /// The shapes of injuries. Each follows the surface of the body it lies on, so it fits thin and wide people, every face, bare arms and a thick coat. Made
    /// once for every kind of body and shared.
    /// </summary>
    public static class WoundShapes
    {
        private const float Pi = Mathf.PI;

        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();
        private static readonly BodyMeshKit Kit = new BodyMeshKit();
        private static readonly Vector3[] Pivots = new Vector3[CharacterBones.Count];

        public static readonly Bone[] Bones = { Bone.Head, Bone.Spine, Bone.ForearmLeft, Bone.ForearmRight, Bone.ShinLeft, Bone.ShinRight };

        private static readonly Color32 Blood = new Color32(126, 18, 20, 255);
        private static readonly Color32 DarkBlood = new Color32(84, 12, 16, 255);
        private static readonly Color32 Purple = new Color32(104, 62, 108, 255);
        private static readonly Color32 Blue = new Color32(74, 56, 92, 255);
        private static readonly Color32 Gauze = new Color32(238, 234, 222, 255);
        private static readonly Color32 Fold = new Color32(208, 202, 188, 255);

        /// <summary>A point on the body: how far around, how high, and how many metres above the skin or the clothes.</summary>
        private delegate Vector3 Surface(float around, float high, float above);

        /// <param name="look">1 a bruise, 2 blood, 3 a bandage.</param>
        public static Mesh Of(int part, int look, CharacterLooks looks)
        {
            CharacterMeshBuilder.Outfit wear = CharacterMeshBuilder.OutfitOf(looks);
            bool coat = wear.over == CharacterMeshBuilder.Over.Coat || wear.dressed && wear.clothes.Kind(ClothesSlot.Jacket) != 0 || looks.uniform > 0 && looks.uniform < CharacterMeshBuilder.TownClothes;
            int kind = part == 0 ? looks.faceShape : part == 1 ? coat ? 1 : 0 : wear.longSleeves ? 1 : 0;
            int key = (((part * 4 + look) * 8 + kind) << 4) + looks.bodyType;
            if (Meshes.TryGetValue(key, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }
            CharacterMeshBuilder.BonePivots(looks.bodyType, Pivots);
            CharacterMeshBuilder.Build body = CharacterMeshBuilder.BuildOf(looks.bodyType);
            Vector3 joint = Pivots[(int)Bones[part]];
            Kit.Clear();
            if (part == 0)
            {
                HeadShape head = HeadShape.For(looks.faceShape);
                Head((a, y, up) => head.Point(a, y, 1f) + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * up - joint, look);
            }
            else if (part == 1)
            {
                byte type = looks.bodyType;
                float thick = coat ? 0.018f : 0.004f;
                Chest((a, y, up) => FineBody.ChestPoint(type, a, y, up + thick) - joint, look);
            }
            else
            {
                bool arm = part < 4;
                float side = part % 2 == 0 ? -1f : 1f;
                Vector3 middle = arm ? new Vector3(side * (body.shoulder + body.arm * 0.58f + 0.0145f), 0f, 0.010f) : new Vector3(side * body.waist * 0.5f, 0f, 0f);
                float wide = arm ? body.arm * (wear.longSleeves ? 1.03f : 0.92f) : body.leg * 0.95f;
                float deep = arm ? body.arm * (wear.longSleeves ? 1.05f : 0.93f) : 0.077f;
                Limb((a, y, up) => middle + new Vector3(Mathf.Sin(a) * (wide + 0.003f + up), y, Mathf.Cos(a) * (deep + 0.003f + up)) - joint, look, arm ? 1.02f : 0.31f, arm, side);
            }
            mesh = Kit.ToMesh("Wound_" + key);
            mesh.hideFlags = HideFlags.HideAndDontSave;
            Meshes[key] = mesh;
            return mesh;
        }

        // For the head, high goes from the chin (0) to the top (1): the brows are at 0.655.
        private static void Head(Surface on, int look)
        {
            if (look == 3)
            {
                Band(on, 0.685f, 0.80f, 0.011f, 3);
                Patch(on, 0.45f, 0.745f, 0.12f, 0.022f, 0.0145f, Blood, 2f);
                return;
            }
            if (look == 1)
            {
                Patch(on, 0.62f, 0.50f, 0.26f, 0.06f, 0.0055f, Purple, 1f);
                Patch(on, 0.66f, 0.495f, 0.14f, 0.032f, 0.0075f, Blue, 4f);
                return;
            }
            Patch(on, 0.46f, 0.725f, 0.17f, 0.034f, 0.0055f, Blood, 1f);
            Run(on, 0.60f, 0.72f, 0.70f, 0.28f, 0.045f, 0.0062f);
            Run(on, 0.42f, 0.70f, 0.50f, 0.60f, 0.03f, 0.0055f);
        }

        private static void Chest(Surface on, int look)
        {
            const float at = -0.46f, y = 1.265f;
            if (look == 3)
            {
                // A pad with four strips of tape.
                Sheet(on, at - 0.36f, at + 0.36f, y - 0.05f, y + 0.05f, 0.008f, Gauze);
                Sheet(on, at - 0.44f, at + 0.44f, y + 0.030f, y + 0.042f, 0.0095f, Fold);
                Sheet(on, at - 0.44f, at + 0.44f, y - 0.042f, y - 0.030f, 0.0095f, Fold);
                Patch(on, at, y, 0.13f, 0.02f, 0.011f, Blood, 3f);
                return;
            }
            Patch(on, at, y, 0.28f, 0.046f, 0.005f, look == 2 ? Blood : Purple, 1f);
            if (look == 2)
            {
                Patch(on, at + 0.05f, y - 0.07f, 0.17f, 0.055f, 0.0045f, DarkBlood, 5f);
            }
        }

        private static void Limb(Surface on, int look, float y, bool arm, float side)
        {
            float tall = arm ? 0.05f : 0.06f;
            // Seen from the front, a little to the outside.
            float at = side * 0.35f;
            if (look == 3)
            {
                Band(on, y - tall, y + tall, 0.006f, 4);
                return;
            }
            Patch(on, at, y, 0.62f, tall * 0.72f, 0.004f, look == 2 ? Blood : Purple, 1f);
            if (look == 2)
            {
                Run(on, at + 0.15f, y - tall * 0.3f, at + 0.1f, y - tall * 1.9f, 0.16f, 0.0045f);
            }
            else
            {
                Patch(on, at + 0.1f, y, 0.32f, tall * 0.35f, 0.006f, Blue, 4f);
            }
        }

        // ---------------------------------------------------------------- building blocks

        /// <summary>A spot with an uneven edge that lies on the body like paint.</summary>
        private static void Patch(Surface on, float a, float y, float halfA, float halfY, float above, Color32 colour, float seed)
        {
            const int around = 14;
            Vector3 middle = on(a, y, above);
            Vector3 outward = (middle - on(a, y, above - 0.02f)).normalized;
            for (int ring = 0; ring < 2; ring++)
            {
                for (int i = 0; i < around; i++)
                {
                    Vector3 p0 = Edge(on, a, y, halfA, halfY, above, ring * 0.55f, i, around, seed);
                    Vector3 p1 = Edge(on, a, y, halfA, halfY, above, ring * 0.55f, i + 1, around, seed);
                    float far = ring == 0 ? 0.55f : 1f;
                    Vector3 q0 = Edge(on, a, y, halfA, halfY, above, far, i, around, seed);
                    Vector3 q1 = Edge(on, a, y, halfA, halfY, above, far, i + 1, around, seed);
                    Face(p0, q0, q1, outward, colour);
                    if (ring > 0)
                    {
                        Face(p0, q1, p1, outward, colour);
                    }
                }
            }
        }

        private static Vector3 Edge(Surface on, float a, float y, float halfA, float halfY, float above, float far, int i, int around, float seed)
        {
            float turn = i % around * 2f * Pi / around;
            float r = far * (1f + 0.16f * Mathf.Sin(turn * 3f + seed) + 0.09f * Mathf.Sin(turn * 5f + seed * 2.3f));
            return on(a + Mathf.Cos(turn) * halfA * r, y + Mathf.Sin(turn) * halfY * r, far >= 1f ? above * 0.35f : above);
        }

        /// <summary>Blood that ran down: a thin strip that ends in a point.</summary>
        private static void Run(Surface on, float a0, float y0, float a1, float y1, float half, float above)
        {
            const int steps = 7;
            for (int i = 0; i < steps; i++)
            {
                float k0 = i / (float)steps;
                float k1 = (i + 1f) / steps;
                float m0 = Mathf.Lerp(a0, a1, k0) + 0.03f * Mathf.Sin(k0 * 7f);
                float m1 = Mathf.Lerp(a0, a1, k1) + 0.03f * Mathf.Sin(k1 * 7f);
                float w0 = half * (1f - 0.6f * k0);
                float w1 = i == steps - 1 ? 0f : half * (1f - 0.6f * k1);
                float h0 = Mathf.Lerp(y0, y1, k0);
                float h1 = Mathf.Lerp(y0, y1, k1);
                Vector3 outward = on(m0, h0, 0.02f) - on(m0, h0, 0f);
                Vector3 a = on(m0 - w0, h0, above), b = on(m0 + w0, h0, above), c = on(m1 + w1, h1, above), d = on(m1 - w1, h1, above);
                Face(a, b, c, outward, DarkBlood);
                Face(a, c, d, outward, DarkBlood);
            }
        }

        /// <summary>A piece of cloth on the body, a few points wide so that it bends along.</summary>
        private static void Sheet(Surface on, float a0, float a1, float y0, float y1, float above, Color32 colour)
        {
            const int across = 7;
            for (int i = 0; i < across; i++)
            {
                float l = Mathf.Lerp(a0, a1, i / (float)across);
                float r = Mathf.Lerp(a0, a1, (i + 1f) / across);
                for (int row = 0; row < 2; row++)
                {
                    float low = Mathf.Lerp(y0, y1, row * 0.5f);
                    float high = Mathf.Lerp(y0, y1, row * 0.5f + 0.5f);
                    Vector3 outward = on(l, low, 0.02f) - on(l, low, 0f);
                    Face(on(l, low, above), on(r, low, above), on(r, high, above), outward, colour);
                    Face(on(l, low, above), on(r, high, above), on(l, high, above), outward, colour);
                }
            }
        }

        /// <summary>A bandage all around, in turns that lie a little over each other.</summary>
        private static void Band(Surface on, float low, float high, float above, int turns)
        {
            const int around = 22;
            float step = (high - low) / turns;
            for (int turn = 0; turn < turns; turn++)
            {
                Color32 colour = turn % 2 == 0 ? Gauze : Fold;
                for (int i = 0; i < around; i++)
                {
                    float a = i * 2f * Pi / around;
                    float b = (i + 1) * 2f * Pi / around;
                    float y0 = low + turn * step;
                    float y1 = y0 + step * 1.04f;
                    // Every turn starts a little further out than the one below ends, which gives the folds.
                    Vector3 outward = on(a, y0, 0.02f) - on(a, y0, 0f);
                    Vector3 p0 = on(a, y0, above + 0.0025f), p1 = on(b, y0, above + 0.0025f), q0 = on(a, y1, above), q1 = on(b, y1, above);
                    Face(p0, p1, q1, outward, colour);
                    Face(p0, q1, q0, outward, colour);
                    if (turn == 0 || turn == turns - 1)
                    {
                        // Closed at the ends: nobody looks under it.
                        float y = turn == 0 ? y0 : y1;
                        Vector3 way = turn == 0 ? Vector3.down : Vector3.up;
                        float up = turn == 0 ? above + 0.0025f : above;
                        Face(on(a, y, -0.004f), on(b, y, -0.004f), on(b, y, up), way, Fold);
                        Face(on(a, y, -0.004f), on(b, y, up), on(a, y, up), way, Fold);
                    }
                }
            }
        }

        private static void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color32 colour)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
            {
                (b, c) = (c, b);
            }
            Kit.Triangle(a, b, c, colour);
        }
    }
}
