using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>
    /// Builds one low-poly, vertex-coloured mesh for a look: body type, skin, face shape, eyes, hair, facial hair and
    /// the basic outfit. Built for a person of <see cref="ReferenceHeight"/>; the model is scaled for the chosen height.
    /// Feet at the origin, facing +Z. About 1000 triangles. The mesh is skinned to the bones of <see cref="CharacterBones"/>:
    /// every part follows one bone, the torso bends between hips and spine.
    /// </summary>
    public static partial class CharacterMeshBuilder
    {
        public const float ReferenceHeight = 1.75f;

        // The basic outfit everybody wears for now (clothing slot 0).
        private static readonly Color32 OwnShirt = new Color32(92, 116, 134, 255);
        private static readonly Color32 OwnTrousers = new Color32(50, 58, 78, 255);

        // What is worn on the mesh that is being made now: the basic outfit or work clothes.
        private static Color32 Shirt = OwnShirt;
        private static Color32 Trousers = OwnTrousers;
        private static readonly Color32 Shoes = new Color32(58, 44, 36, 255);
        private static readonly Color32 Belt = new Color32(36, 30, 26, 255);
        private static readonly Color32 EyeWhite = new Color32(236, 234, 228, 255);
        private static readonly Color32 Pupil = new Color32(22, 20, 20, 255);

        public struct Build
        {
            public float shoulder;
            public float waist;
            public float depth;
            public float leg;
            public float arm;
        }

        private static readonly Build[] Builds =
        {
            new Build { shoulder = 0.19f, waist = 0.150f, depth = 0.100f, leg = 0.064f, arm = 0.040f },
            new Build { shoulder = 0.21f, waist = 0.170f, depth = 0.115f, leg = 0.072f, arm = 0.047f },
            new Build { shoulder = 0.245f, waist = 0.210f, depth = 0.135f, leg = 0.082f, arm = 0.056f }
        };

        private static readonly BodyMeshKit Kit = new BodyMeshKit();
        private static readonly Vector3[] Pivots = new Vector3[CharacterBones.Count];

        private const float KneeY = 0.49f;
        private const float TorsoSplitY = 1.15f;

        /// <summary>Where each bone turns, in the model at the reference height, for a body type (fills <paramref name="into"/>).</summary>
        public static void BonePivots(byte bodyType, Vector3[] into)
        {
            Build b = Builds[Mathf.Min(bodyType, (byte)(Builds.Length - 1))];
            float arm = b.shoulder + b.arm * 0.75f;
            float leg = b.waist * 0.5f;
            into[(int)Bone.Hips] = new Vector3(0f, 0.95f, 0f);
            into[(int)Bone.Spine] = new Vector3(0f, 1.06f, 0f);
            into[(int)Bone.Head] = new Vector3(0f, 1.43f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                bool right = side > 0;
                into[(int)(right ? Bone.UpperArmRight : Bone.UpperArmLeft)] = new Vector3(side * arm, 1.40f, 0f);
                into[(int)(right ? Bone.ForearmRight : Bone.ForearmLeft)] = new Vector3(side * (arm + 0.012f), 1.13f, 0.005f);
                into[(int)(right ? Bone.ThighRight : Bone.ThighLeft)] = new Vector3(side * leg, 0.90f, 0f);
                into[(int)(right ? Bone.ShinRight : Bone.ShinLeft)] = new Vector3(side * leg, KneeY, 0f);
            }
        }

        /// <summary>The scale to give the model for a height step (taller people are a little wider too).</summary>
        public static Vector3 Scale(byte heightStep)
        {
            float s = CharacterCatalog.HeightMetres(heightStep) / ReferenceHeight;
            float side = 1f + (s - 1f) * 0.5f;
            return new Vector3(side, s, side);
        }

        /// <summary>The same with the width slider on top: shoulders and hips follow it, the depth of the body a little less.</summary>
        public static Vector3 Scale(CharacterLooks looks)
        {
            Vector3 scale = Scale(looks.height);
            float width = looks.width == 0 ? 1f : looks.width * 0.01f;
            return new Vector3(scale.x * width, scale.y, scale.z * Mathf.Lerp(1f, width, 0.6f));
        }

        /// <summary>The head hardly gets wider with the body: this takes most of the width off it again.</summary>
        public static Vector3 HeadScale(CharacterLooks looks)
        {
            float width = looks.width == 0 ? 1f : looks.width * 0.01f;
            return new Vector3(Mathf.Lerp(1f, width, 0.3f) / width, 1f, Mathf.Lerp(1f, width, 0.2f) / Mathf.Lerp(1f, width, 0.6f));
        }

        public static Mesh Create(CharacterLooks looks)
        {
            Kit.Clear();
            Dress(looks.uniform);
            if (looks.uniform == 0)
            {
                Shirt = Shirts[looks.top % Shirts.Length];
                Trousers = Bottoms[looks.bottom % Bottoms.Length];
            }
            Build b = Builds[Mathf.Min(looks.bodyType, (byte)(Builds.Length - 1))];
            Color32 skin = CharacterCatalog.SkinTones[Mathf.Min(looks.skinTone, (byte)(CharacterCatalog.SkinTones.Length - 1))];
            Color32 hair = CharacterCatalog.HairColors[Mathf.Min(looks.hairColor, (byte)(CharacterCatalog.HairColors.Length - 1))];
            Color32 eyes = CharacterCatalog.EyeColors[Mathf.Min(looks.eyeColor, (byte)(CharacterCatalog.EyeColors.Length - 1))];

            bool dressed = looks.uniform == 0 && looks.clothes.Dressed;
            if (dressed)
            {
                DressedLow(looks, b, skin);
            }
            else
            {
                Legs(b);
                Torso(b);
                Arms(b, skin);
            }
            Kit.SetBone((int)Bone.Head);
            Kit.Box(new Vector3(0f, 1.465f, 0f), new Vector3(0.09f, 0.13f, 0.09f), BodyMeshKit.Shade(skin, 0.93f));

            HeadShape head = HeadShape.For(looks.faceShape);
            head.Surface(Kit, skin);
            Face(head, skin, eyes, hair);
            CharacterHairBuilder.Hair(Kit, head, dressed ? HairUnderHat(looks.clothes, looks.hairStyle) : looks.hairStyle, hair);
            CharacterHairBuilder.FacialHair(Kit, head, looks.facialHair, hair, skin);
            WorkClothes(looks.uniform, b);
            if (dressed)
            {
                LowThings(looks.clothes, b, head);
            }
            BonePivots(looks.bodyType, Pivots);
            Matrix4x4[] bindposes = new Matrix4x4[CharacterBones.Count];
            for (int i = 0; i < bindposes.Length; i++)
            {
                bindposes[i] = Matrix4x4.Translate(-Pivots[i]);
            }
            return Kit.ToMesh("Character_" + looks.PackBody().ToString("X"), bindposes);
        }

        private static void Legs(Build b)
        {
            float x = b.waist * 0.5f;
            Vector2 ankle = new Vector2(b.leg * 0.85f, 0.07f);
            Vector2 hip = new Vector2(b.leg * 1.2f, 0.09f);
            Vector2 knee = Vector2.Lerp(ankle, hip, (KneeY - 0.08f) / 0.84f);
            for (int side = -1; side <= 1; side += 2)
            {
                Kit.SetBone((int)(side > 0 ? Bone.ShinRight : Bone.ShinLeft));
                Kit.Box(new Vector3(side * x, 0.04f, 0.035f), new Vector3(b.leg * 2f + 0.03f, 0.08f, 0.27f), Shoes);
                Kit.Tapered(new Vector3(side * x, 0.08f, 0f), ankle, new Vector3(side * x, KneeY, 0f), knee, Trousers, false);
                Kit.SetBone((int)(side > 0 ? Bone.ThighRight : Bone.ThighLeft));
                Kit.Tapered(new Vector3(side * x, KneeY - 0.02f, 0f), knee * 1.02f, new Vector3(side * x, 0.92f, 0f), hip, Trousers, false);
            }
            Kit.SetBone((int)Bone.Hips);
            Kit.Box(new Vector3(0f, 0.93f, 0f), new Vector3(b.waist * 2f, 0.14f, b.depth * 1.9f), Trousers);
            Kit.Box(new Vector3(0f, 1.0f, 0f), new Vector3(b.waist * 2f + 0.01f, 0.04f, b.depth * 1.9f + 0.01f), Belt);
        }

        private static void Torso(Build b)
        {
            Kit.SetBones((int)Bone.Spine, (int)Bone.Hips, TorsoSplitY);
            Kit.Tapered(new Vector3(0f, 1.02f, 0f), new Vector2(b.waist, b.depth * 0.95f), new Vector3(0f, 1.39f, 0f), new Vector2(b.shoulder, b.depth * 1.05f), Shirt);
            Kit.SetBone((int)Bone.Spine);
            // Rounded shoulders: a lower, narrower block on top.
            Kit.Tapered(new Vector3(0f, 1.39f, 0f), new Vector2(b.shoulder, b.depth * 1.05f), new Vector3(0f, 1.45f, 0f), new Vector2(b.shoulder * 0.62f, b.depth * 0.8f), Shirt);
            // Collar.
            Kit.Box(new Vector3(0f, 1.44f, 0.01f), new Vector3(0.13f, 0.03f, 0.12f), BodyMeshKit.Shade(Shirt, 0.85f));
        }

        private static void Arms(Build b, Color32 skin)
        {
            float x = b.shoulder + b.arm * 0.75f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 top = new Vector3(side * x, 1.43f, 0f);
                Vector3 elbow = new Vector3(side * (x + 0.012f), 1.13f, 0.005f);
                Vector3 wrist = new Vector3(side * (x + 0.02f), 0.84f, 0.02f);
                Kit.SetBone((int)(side > 0 ? Bone.UpperArmRight : Bone.UpperArmLeft));
                Kit.Tapered(elbow, new Vector2(b.arm * 1.05f, b.arm * 1.05f), top, new Vector2(b.arm * 1.15f, b.arm * 1.2f), Shirt);
                Kit.SetBone((int)(side > 0 ? Bone.ForearmRight : Bone.ForearmLeft));
                Kit.Tapered(wrist, new Vector2(b.arm * 0.72f, b.arm * 0.72f), elbow, new Vector2(b.arm * 0.88f, b.arm * 0.88f), skin, false);
                Kit.Box(wrist + new Vector3(0f, -0.045f, 0.005f), new Vector3(b.arm * 1.3f, 0.09f, b.arm * 1.9f), BodyMeshKit.Shade(skin, 0.96f));
            }
        }

        private static void Face(HeadShape head, Color32 skin, Color32 eyes, Color32 hair)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 eye = head.Point(side * 0.36f, 0.57f, 1f);
                Kit.Box(eye + new Vector3(0f, 0f, 0.002f), new Vector3(0.03f, 0.017f, 0.012f), EyeWhite);
                Kit.Box(eye + new Vector3(side * 0.002f, 0f, 0.006f), new Vector3(0.015f, 0.015f, 0.01f), eyes);
                Kit.Box(eye + new Vector3(side * 0.002f, 0f, 0.0105f), new Vector3(0.006f, 0.006f, 0.004f), Pupil);
                Vector3 brow = head.Point(side * 0.36f, 0.66f, 1.01f);
                Kit.Box(brow, new Vector3(0.036f, 0.009f, 0.012f), Quaternion.Euler(0f, 0f, side * -6f), BodyMeshKit.Shade(hair, 0.9f));
                Vector3 ear = head.Point(side * 1.55f, 0.52f, 0.97f);
                Kit.Box(ear, new Vector3(0.02f, 0.05f, 0.035f), BodyMeshKit.Shade(skin, 0.9f));
            }
            Vector3 nose = head.Point(0f, 0.46f, 1f);
            Kit.Box(nose + new Vector3(0f, 0f, 0.012f), new Vector3(0.026f, 0.048f, 0.03f), Quaternion.Euler(-12f, 0f, 0f), BodyMeshKit.Shade(skin, 0.95f));
            Vector3 mouth = head.Point(0f, 0.31f, 1f);
            Kit.Box(mouth + new Vector3(0f, 0f, 0.001f), new Vector3(0.046f, 0.011f, 0.01f), BodyMeshKit.Mix(BodyMeshKit.Shade(skin, 0.72f), new Color32(150, 60, 60, 255), 0.35f));
        }
    }
}
