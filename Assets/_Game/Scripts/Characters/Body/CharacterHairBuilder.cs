using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>The ten hairstyles and five kinds of facial hair, built as shells and blocks over the head shape.</summary>
    public static class CharacterHairBuilder
    {
        private const float Front = 0.95f;

        public static void Hair(BodyMeshKit kit, HeadShape head, byte style, Color32 color)
        {
            Color32 dark = BodyMeshKit.Shade(color, 0.86f);
            switch (style)
            {
                case 0:
                    return;
                case 1:
                    Cap(kit, head, BodyMeshKit.Mix(color, BodyMeshKit.Shade(color, 1.15f), 0.5f), 1.02f, 0.78f, 0.5f);
                    return;
                case 2:
                    Cap(kit, head, color, 1.06f, 0.76f, 0.42f);
                    return;
                case 3:
                    Cap(kit, head, color, 1.07f, 0.75f, 0.42f);
                    kit.Box(head.Point(-0.35f, 0.8f, 1.07f), new Vector3(0.14f, 0.032f, 0.05f), Quaternion.Euler(-14f, 0f, -12f), dark);
                    return;
                case 4:
                    Cap(kit, head, color, 1.06f, 0.78f, 0.42f);
                    kit.Box(head.Point(0f, 0.86f, 1.05f) + new Vector3(0f, 0.035f, 0.005f), new Vector3(0.13f, 0.06f, 0.08f), Quaternion.Euler(-22f, 0f, 0f), color);
                    return;
                case 5:
                    Cap(kit, head, color, 1.08f, 0.76f, 0.32f);
                    head.Shell(kit, dark, 0.2f, 0.62f, 1.05f, 2f * Mathf.PI - 1.05f, 1.13f, 10, 3);
                    return;
                case 6:
                    Long(kit, head, color, dark);
                    return;
                case 7:
                    Cap(kit, head, color, 1.06f, 0.76f, 0.4f);
                    Vector3 band = head.Point(Mathf.PI, 0.55f, 1.1f);
                    kit.Box(band, new Vector3(0.03f, 0.03f, 0.03f), BodyMeshKit.Shade(color, 0.5f));
                    kit.Tapered(band + new Vector3(0f, -0.19f, -0.03f), new Vector2(0.018f, 0.018f), band + new Vector3(0f, -0.005f, -0.012f), new Vector2(0.03f, 0.03f), color);
                    return;
                case 8:
                    Cap(kit, head, color, 1.06f, 0.76f, 0.4f);
                    kit.Ball(head.Point(Mathf.PI, 0.86f, 1.12f) + new Vector3(0f, 0.02f, -0.02f), new Vector3(0.055f, 0.05f, 0.05f), 8, 5, color);
                    return;
                default:
                    Curls(kit, head, color, dark);
                    return;
            }
        }

        public static void FacialHair(BodyMeshKit kit, HeadShape head, byte style, Color32 hair, Color32 skin)
        {
            switch (style)
            {
                case 1:
                    head.Shell(kit, BodyMeshKit.Mix(skin, hair, 0.35f), 0.06f, 0.4f, -1.5f, 1.5f, 1.012f, 8, 3);
                    Mouth(kit, head, skin, 1.013f);
                    return;
                case 2:
                    Moustache(kit, head, hair, 1.0f);
                    return;
                case 3:
                    Moustache(kit, head, hair, 1.0f);
                    kit.Box(head.Point(0f, 0.13f, 1.0f) + new Vector3(0f, 0f, 0.008f), new Vector3(0.046f, 0.055f, 0.03f), hair);
                    return;
                case 4:
                    head.Shell(kit, hair, 0.02f, 0.42f, -1.6f, 1.6f, 1.04f, 8, 3);
                    Mouth(kit, head, skin, 1.045f);
                    Moustache(kit, head, hair, 1.04f);
                    return;
                case 5:
                    head.Shell(kit, hair, 0f, 0.46f, -1.65f, 1.65f, 1.08f, 8, 3);
                    kit.Box(head.Point(0f, 0.02f, 1.06f) + new Vector3(0f, -0.02f, -0.01f), new Vector3(0.11f, 0.07f, 0.07f), BodyMeshKit.Shade(hair, 0.92f));
                    Mouth(kit, head, skin, 1.085f);
                    Moustache(kit, head, hair, 1.08f);
                    return;
            }
        }

        /// <summary>Hair over the top and back: the front stops at the hairline, the back reaches lower.</summary>
        private static void Cap(BodyMeshKit kit, HeadShape head, Color32 color, float scale, float frontStart, float backStart)
        {
            head.Shell(kit, color, frontStart, 1f, -Front, Front, scale, 6, 3);
            head.Shell(kit, color, backStart, 1f, Front, 2f * Mathf.PI - Front, scale, 10, 4);
        }

        private static void Long(BodyMeshKit kit, HeadShape head, Color32 color, Color32 dark)
        {
            Cap(kit, head, color, 1.07f, 0.76f, 0.3f);
            float backZ = head.center.z - head.radius.z * 1.02f;
            kit.Tapered(new Vector3(0f, 1.27f, backZ - 0.01f), new Vector2(0.1f, 0.025f), new Vector3(0f, head.center.y, backZ + 0.015f), new Vector2(0.105f, 0.04f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 top = head.Point(side * 1.45f, 0.62f, 1.1f);
                kit.Tapered(new Vector3(top.x + side * 0.005f, 1.38f, top.z - 0.02f), new Vector2(0.02f, 0.035f), top, new Vector2(0.025f, 0.045f), color);
            }
        }

        private static void Curls(BodyMeshKit kit, HeadShape head, Color32 color, Color32 dark)
        {
            Cap(kit, head, dark, 1.08f, 0.74f, 0.36f);
            for (int ring = 0; ring < 3; ring++)
            {
                float t = 0.62f + ring * 0.15f;
                int count = 9 - ring * 2;
                for (int i = 0; i < count; i++)
                {
                    float lon = Mathf.Lerp(-1.1f, 2f * Mathf.PI - 1.1f, (i + 0.5f * ring) / count);
                    if (ring == 0 && Mathf.Abs(Mathf.DeltaAngle(0f, lon * Mathf.Rad2Deg)) < 55f)
                    {
                        continue;
                    }
                    kit.Ball(head.Point(lon, t, 1.1f), new Vector3(0.034f, 0.032f, 0.034f), 6, 4, (i + ring) % 2 == 0 ? color : dark);
                }
            }
        }

        private static void Moustache(BodyMeshKit kit, HeadShape head, Color32 hair, float scale)
        {
            kit.Box(head.Point(0f, 0.365f, scale) + new Vector3(0f, 0f, 0.01f), new Vector3(0.064f, 0.015f, 0.02f), hair);
        }

        private static void Mouth(BodyMeshKit kit, HeadShape head, Color32 skin, float scale)
        {
            kit.Box(head.Point(0f, 0.31f, scale) + new Vector3(0f, 0f, 0.002f), new Vector3(0.044f, 0.011f, 0.01f), BodyMeshKit.Mix(BodyMeshKit.Shade(skin, 0.72f), new Color32(150, 60, 60, 255), 0.35f));
        }
    }
}
