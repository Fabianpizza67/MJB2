using CityGame.Characters;
using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Drugs.Scene
{
    /// <summary>
    /// The shapes of a plant tent, its three invented plants in three sizes, and a lab table. Every shape is made once and shared; they stand on the origin and
    /// look towards +z.
    /// </summary>
    public static class LabShapes
    {
        /// <summary>The highest number that <see cref="LabPiece.look"/> can have.</summary>
        public const int Most = 2 + 3 * 3;

        private static readonly Mesh[] Made = new Mesh[Most];

        private static readonly Color32 Cloth = new Color32(38, 40, 46, 255);
        private static readonly Color32 Silver = new Color32(196, 202, 208, 255);
        private static readonly Color32 Pole = new Color32(222, 224, 222, 255);
        private static readonly Color32 Lamp = new Color32(255, 226, 246, 255);
        private static readonly Color32 Pot = new Color32(150, 84, 58, 255);
        private static readonly Color32 Soil = new Color32(62, 44, 34, 255);
        private static readonly Color32 Steel = new Color32(164, 170, 176, 255);
        private static readonly Color32 Dark = new Color32(52, 56, 62, 255);
        private static readonly Color32 Glass = new Color32(188, 220, 224, 255);
        private static readonly Color32 White = new Color32(234, 236, 234, 255);

        public static bool IsTent(byte look) => look > 0;

        public static Vector3 Size(byte look) => IsTent(look) ? new Vector3(1.1f, 1.95f, 0.95f) : new Vector3(1.3f, 1.35f, 0.62f);

        public static Mesh Of(byte look)
        {
            int i = Mathf.Min(look, Most - 1);
            if (Made[i] == null)
            {
                BodyMeshKit kit = new BodyMeshKit();
                if (i == 0)
                {
                    Table(kit);
                }
                else
                {
                    Tent(kit);
                    if (i >= 2)
                    {
                        Plant(kit, (i - 2) / 3, (i - 2) % 3);
                    }
                }
                Made[i] = kit.ToMesh("Lab " + i);
                Made[i].hideFlags = HideFlags.HideAndDontSave;
            }
            return Made[i];
        }

        private static void Tent(BodyMeshKit kit)
        {
            const float w = 0.55f, d = 0.475f, h = 1.95f, t = 0.012f;
            for (int s = -1; s <= 1; s += 2)
            {
                // The side walls: dark outside, silver inside.
                kit.Box(new Vector3(s * w, h * 0.5f, 0f), new Vector3(t * 2f, h, d * 2f), Cloth);
                kit.Box(new Vector3(s * (w - t * 1.5f), h * 0.5f, 0f), new Vector3(t, h - 0.04f, d * 2f - 0.04f), Silver);
                kit.Box(new Vector3(s * (w - 0.02f), h * 0.5f, d - 0.02f), new Vector3(0.035f, h, 0.035f), Pole);
                // The door of cloth hangs open on both sides.
                kit.Box(new Vector3(s * (w - 0.1f), h * 0.5f - 0.02f, d + 0.012f), new Vector3(0.18f, h - 0.12f, 0.02f), Cloth);
                kit.Box(new Vector3(s * (w - 0.2f), h * 0.5f - 0.02f, d + 0.02f), new Vector3(0.05f, h - 0.16f, 0.045f), Silver);
            }
            kit.Box(new Vector3(0f, h * 0.5f, -d), new Vector3(w * 2f, h, t * 2f), Cloth);
            kit.Box(new Vector3(0f, h * 0.5f, -d + t * 1.5f), new Vector3(w * 2f - 0.04f, h - 0.04f, t), Silver);
            kit.Box(new Vector3(0f, h, 0f), new Vector3(w * 2f + 0.02f, 0.03f, d * 2f + 0.02f), Cloth);
            kit.Box(new Vector3(0f, 0.015f, 0f), new Vector3(w * 2f, 0.03f, d * 2f), Cloth);
            kit.Box(new Vector3(0f, h - 0.1f, d), new Vector3(w * 2f, 0.16f, 0.03f), Cloth);
            // The lamp on two cords, and a pipe that takes the air out.
            kit.Box(new Vector3(0f, h - 0.3f, 0f), new Vector3(0.62f, 0.06f, 0.3f), Dark);
            kit.Box(new Vector3(0f, h - 0.336f, 0f), new Vector3(0.56f, 0.014f, 0.24f), Lamp);
            kit.Box(new Vector3(-0.24f, h - 0.15f, 0f), new Vector3(0.012f, 0.28f, 0.012f), Dark);
            kit.Box(new Vector3(0.24f, h - 0.15f, 0f), new Vector3(0.012f, 0.28f, 0.012f), Dark);
            kit.Box(new Vector3(0.34f, h + 0.08f, -0.2f), new Vector3(0.2f, 0.16f, 0.2f), Silver);
            // The pot.
            kit.Tapered(new Vector3(0f, 0.03f, 0f), new Vector2(0.17f, 0.17f), new Vector3(0f, 0.34f, 0f), new Vector2(0.24f, 0.24f), Pot);
            kit.Box(new Vector3(0f, 0.36f, 0f), new Vector3(0.52f, 0.06f, 0.52f), Pot);
            kit.Box(new Vector3(0f, 0.392f, 0f), new Vector3(0.44f, 0.012f, 0.44f), Soil);
        }

        /// <summary>None of these exists: a curly one, a lump of moss with little hats, and one with bells.</summary>
        private static void Plant(BodyMeshKit kit, int which, int stage)
        {
            float grown = stage == 0 ? 0.3f : stage == 1 ? 0.65f : 1f;
            const float ground = 0.4f;
            if (which == 0)
            {
                Color32 stem = new Color32(70, 128, 96, 255);
                Color32 leaf = stage == 2 ? new Color32(232, 140, 54, 255) : new Color32(92, 164, 110, 255);
                int curls = 2 + stage * 2;
                for (int c = 0; c < curls; c++)
                {
                    float turn = c * 360f / curls + 20f;
                    Vector3 at = new Vector3(0f, ground, 0f);
                    float lean = 14f;
                    for (int i = 0; i < 7; i++)
                    {
                        // Every curl bends further over, like the head of a fern.
                        lean += 8f + i * 7f;
                        Vector3 way = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(lean - 12f, 0f, 0f) * Vector3.up;
                        float size = 0.13f * grown * (1f - i * 0.05f);
                        Vector3 next = at + way * size;
                        kit.Box((at + next) * 0.5f, new Vector3(0.028f, size * 1.15f, 0.028f) * Mathf.Lerp(0.8f, 1.1f, grown), Quaternion.FromToRotation(Vector3.up, way), i < 3 ? stem : leaf);
                        if (i > 1)
                        {
                            kit.Box(next, new Vector3(0.1f, 0.012f, 0.05f) * grown, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(lean, 0f, 0f), leaf);
                        }
                        at = next;
                    }
                }
                return;
            }
            if (which == 1)
            {
                Color32 moss = new Color32(112, 134, 104, 255);
                Color32 hat = stage == 2 ? new Color32(176, 96, 118, 255) : new Color32(142, 160, 128, 255);
                int lumps = 3 + stage * 2;
                for (int i = 0; i < lumps; i++)
                {
                    float turn = i * 137f * Mathf.Deg2Rad;
                    float far = 0.05f + 0.022f * i;
                    Vector3 at = new Vector3(Mathf.Cos(turn) * far, ground + 0.03f * grown, Mathf.Sin(turn) * far);
                    float r = (0.13f - i * 0.006f) * Mathf.Lerp(0.5f, 1f, grown);
                    kit.Ball(at, new Vector3(r, r * 0.8f, r), 8, 5, BodyMeshKit.Shade(moss, 0.88f + 0.06f * (i % 4)));
                    if (stage > 0)
                    {
                        float high = (0.1f + 0.05f * (i % 3)) * grown;
                        kit.Box(at + Vector3.up * (r * 0.8f + high * 0.5f), new Vector3(0.016f, high, 0.016f), Silver);
                        kit.Ball(at + Vector3.up * (r * 0.8f + high), new Vector3(0.045f, 0.03f, 0.045f) * grown, 8, 4, hat);
                    }
                }
                return;
            }
            Color32 stalk = new Color32(64, 104, 116, 255);
            Color32 bell = stage == 2 ? new Color32(120, 226, 232, 255) : new Color32(104, 150, 172, 255);
            int stalks = 2 + stage;
            for (int s = 0; s < stalks; s++)
            {
                float turn = s * 360f / stalks;
                Quaternion lean = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(12f, 0f, 0f);
                float high = 0.85f * grown * (1f - 0.08f * s);
                Vector3 foot = new Vector3(0f, ground, 0f);
                kit.Box(foot + lean * Vector3.up * high * 0.5f, new Vector3(0.02f, high, 0.02f), lean, stalk);
                for (int i = 0; i < 2 + stage * 2; i++)
                {
                    Vector3 at = foot + lean * Vector3.up * high * (0.4f + 0.6f * i / (1f + stage * 2f));
                    Vector3 side = Quaternion.Euler(0f, turn + i * 140f, 0f) * Vector3.forward;
                    kit.Box(at + side * 0.035f, new Vector3(0.01f, 0.01f, 0.08f), Quaternion.LookRotation(side), stalk);
                    if (stage > 0)
                    {
                        Vector3 top = at + side * 0.075f;
                        kit.Tapered(top + Vector3.down * 0.075f * grown, new Vector2(0.036f, 0.036f) * grown, top, new Vector2(0.012f, 0.012f), bell);
                    }
                    else
                    {
                        kit.Box(at + side * 0.06f, new Vector3(0.05f, 0.01f, 0.08f), Quaternion.LookRotation(side), stalk);
                    }
                }
            }
        }

        private static void Table(BodyMeshKit kit)
        {
            const float top = 0.88f;
            kit.Box(new Vector3(0f, top - 0.02f, 0f), new Vector3(1.3f, 0.04f, 0.62f), Steel);
            kit.Box(new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.025f, 0.54f), Steel);
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    kit.Box(new Vector3(x * 0.6f, top * 0.5f - 0.02f, z * 0.27f), new Vector3(0.04f, top - 0.04f, 0.04f), Dark);
                }
            }
            // A burner with a round flask in a stand.
            kit.Box(new Vector3(-0.34f, top + 0.03f, 0.02f), new Vector3(0.24f, 0.06f, 0.24f), Dark);
            kit.Box(new Vector3(-0.34f, top + 0.065f, 0.02f), new Vector3(0.16f, 0.012f, 0.16f), new Color32(214, 96, 44, 255));
            kit.Box(new Vector3(-0.49f, top + 0.21f, 0.02f), new Vector3(0.014f, 0.42f, 0.014f), Steel);
            kit.Box(new Vector3(-0.42f, top + 0.32f, 0.02f), new Vector3(0.15f, 0.014f, 0.014f), Steel);
            kit.Ball(new Vector3(-0.34f, top + 0.17f, 0.02f), new Vector3(0.095f, 0.095f, 0.095f), 12, 8, new Color32(232, 176, 92, 255));
            kit.Tapered(new Vector3(-0.34f, top + 0.24f, 0.02f), new Vector2(0.026f, 0.026f), new Vector3(-0.34f, top + 0.4f, 0.02f), new Vector2(0.022f, 0.022f), Glass);
            // A tube to the next glass.
            kit.Box(new Vector3(-0.19f, top + 0.37f, 0.02f), new Vector3(0.32f, 0.016f, 0.016f), Quaternion.Euler(0f, 0f, -16f), Glass);
            kit.Tapered(new Vector3(-0.03f, top, 0.02f), new Vector2(0.075f, 0.075f), new Vector3(-0.03f, top + 0.2f, 0.02f), new Vector2(0.022f, 0.022f), new Color32(126, 206, 178, 255));
            kit.Tapered(new Vector3(-0.03f, top + 0.2f, 0.02f), new Vector2(0.022f, 0.022f), new Vector3(-0.03f, top + 0.32f, 0.02f), new Vector2(0.024f, 0.024f), Glass);
            // Jars, a scale and small bags.
            Color32[] jars = { new Color32(214, 126, 58, 255), new Color32(170, 98, 122, 255), new Color32(104, 196, 208, 255) };
            for (int i = 0; i < 3; i++)
            {
                float x = 0.2f + i * 0.14f;
                kit.Box(new Vector3(x, top + 0.07f, -0.18f), new Vector3(0.1f, 0.14f, 0.1f), jars[i]);
                kit.Box(new Vector3(x, top + 0.155f, -0.18f), new Vector3(0.105f, 0.03f, 0.105f), White);
            }
            kit.Box(new Vector3(0.3f, top + 0.025f, 0.12f), new Vector3(0.2f, 0.05f, 0.18f), White);
            kit.Box(new Vector3(0.3f, top + 0.06f, 0.12f), new Vector3(0.16f, 0.012f, 0.13f), Steel);
            for (int i = 0; i < 4; i++)
            {
                kit.Box(new Vector3(0.48f + (i & 1) * 0.07f, top + 0.012f, 0.05f + (i >> 1) * 0.09f), new Vector3(0.055f, 0.024f, 0.07f), Quaternion.Euler(0f, i * 23f, 0f), White);
            }
            // A box and a can below.
            kit.Box(new Vector3(-0.3f, 0.42f, 0f), new Vector3(0.4f, 0.22f, 0.34f), new Color32(176, 136, 90, 255));
            kit.Tapered(new Vector3(0.28f, 0.31f, 0f), new Vector2(0.1f, 0.08f), new Vector3(0.28f, 0.56f, 0f), new Vector2(0.09f, 0.07f), new Color32(54, 92, 148, 255));
        }
    }
}
