using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The machines of the hospital: for operating, watching over somebody, X-rays and the laboratory.</summary>
    public static partial class HospitalRooms
    {
        /// <summary>A narrow table under two round lamps. The feet point the way of the yaw.</summary>
        private static void SurgeryTable(RoomKit k, List<DeskSpec> desks, Vector3 at, float yaw, float top)
        {
            const float bed = HospitalPlaces.BedTop;
            k.Begin(at.x, 0f, at.z, yaw);
            k.Shadow(-0.4f, 0.4f, -1.05f, 1.05f, 0.2f, 0.4f);
            k.Soft(-0.3f, 0.3f, 0f, 0.12f, -0.5f, 0.6f, 0.03f, Enamel);
            k.Box(-0.13f, 0.13f, 0.12f, 0.5f, -0.2f, 0.2f, RoomKit.Steel);
            k.Box(-0.31f, 0.31f, 0.5f, bed - 0.06f, -1.0f, 1.02f, RoomKit.Steel);
            k.Soft(-0.3f, 0.3f, bed - 0.06f, bed, -1.0f, 1.02f, 0.025f, new Look(44, 62, 74, RoomSkin.Leather));
            k.Soft(-0.17f, 0.17f, bed, bed + 0.06f, -0.98f, -0.7f, 0.025f, new Look(66, 150, 140, RoomSkin.Fabric));
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 0.33f - 0.012f, s * 0.33f + 0.012f, bed - 0.12f, bed - 0.09f, -0.9f, 0.9f, RoomKit.Chrome);
            }
            // The green cloth over the legs.
            k.Soft(-0.36f, 0.36f, bed - 0.16f, bed + 0.012f, 0.25f, 1.06f, 0.02f, new Look(66, 150, 140, RoomSkin.Fabric));
            k.Block(-0.36f, 0.36f, 0f, 0.7f, -1.05f, 1.05f);
            SurgeryLamp(k, 0.45f, top, -0.15f, 0.44f);
            SurgeryLamp(k, -0.55f, top, 0.5f, 0.34f);
            k.End();
            BedDesk(desks, at, yaw, 0.42f, 1.1f);
        }

        private static void SurgeryLamp(RoomKit k, float x, float top, float z, float radius)
        {
            k.Round(x * 0.35f, top - 0.05f, 0f, 0.14f, 0.14f, 0.05f, Enamel, 12, false);
            k.Box(x * 0.35f - 0.03f, x * 0.35f + 0.03f, 2.72f, top - 0.05f, -0.03f, 0.03f, Enamel);
            k.Box(Mathf.Min(x * 0.35f, x) - 0.03f, Mathf.Max(x * 0.35f, x) + 0.03f, 2.68f, 2.74f, Mathf.Min(0f, z) - 0.03f, Mathf.Max(0f, z) + 0.03f, Enamel);
            k.Round(x, 2.2f, z, radius, radius * 0.5f, 0.2f, Enamel, 18);
            k.Round(x, 2.19f, z, radius * 0.92f, radius * 0.92f, 0.012f, new Look(214, 224, 228), 18, false, true);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                float lx = x + Mathf.Cos(a) * radius * 0.6f;
                float lz = z + Mathf.Sin(a) * radius * 0.6f;
                k.Glow(lx - 0.07f, lx + 0.07f, 2.18f, 2.19f, lz - 0.07f, lz + 0.07f, new Look(255, 252, 240));
            }
            k.LightFrom(new Vector3(x, 2.05f, z), 0.8f, false);
        }

        /// <summary>A screen on a pole with lines and numbers, as beside every bed where somebody is watched.</summary>
        private static void VitalScreen(RoomKit k, float x, float y, float z, float turn)
        {
            k.Begin(x, y, z, turn);
            k.Soft(-0.3f, 0.3f, 0f, 0.42f, -0.06f, 0.03f, 0.02f, Enamel);
            k.Box(-0.27f, 0.27f, 0.03f, 0.39f, 0.03f, 0.036f, Screen, false, Faces.Back);
            Look[] lines = { new Look(96, 226, 120), new Look(98, 190, 236), new Look(236, 214, 92), new Look(240, 120, 110) };
            for (int l = 0; l < lines.Length; l++)
            {
                float line = 0.33f - l * 0.085f;
                for (int i = 0; i < 8; i++)
                {
                    float at = -0.25f + i * 0.04f;
                    float up = l == 0 ? i % 4 == 2 ? 0.035f : i % 4 == 3 ? -0.012f : 0f : i % 3 == 1 ? 0.014f : 0f;
                    k.Glow(at, at + 0.037f, line + up, line + up + 0.006f, 0.036f, 0.039f, lines[l]);
                }
                k.Glow(0.12f, 0.17f, line, line + 0.04f, 0.036f, 0.039f, lines[l]);
                k.Glow(0.19f, 0.24f, line, line + 0.04f, 0.036f, 0.039f, lines[l]);
            }
            k.End();
        }

        /// <summary>The machine at the head of the table that lets somebody sleep and breathe; also used on the intensive care.</summary>
        private static void BreathingMachine(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Shadow(-0.35f, 0.35f, -0.3f, 0.3f, 0.12f, 0.3f);
            k.Soft(-0.34f, 0.34f, 0.1f, 1.0f, -0.28f, 0.28f, 0.03f, Enamel);
            k.Box(-0.3f, 0.3f, 0f, 0.1f, -0.24f, 0.24f, RoomKit.Black);
            for (int i = 0; i < 3; i++)
            {
                k.Box(-0.29f, 0.29f, 0.18f + i * 0.2f, 0.35f + i * 0.2f, 0.28f, 0.295f, Mint, false, Faces.Back);
                k.Box(-0.08f, 0.08f, 0.29f + i * 0.2f, 0.31f + i * 0.2f, 0.295f, 0.31f, RoomKit.Chrome, false, Faces.Back);
            }
            k.Box(-0.34f, 0.34f, 1.0f, 1.03f, -0.28f, 0.32f, RoomKit.Steel);
            VitalScreen(k, 0f, 1.32f, -0.1f, 0f);
            k.Box(-0.03f, 0.03f, 1.03f, 1.34f, -0.16f, -0.1f, RoomKit.Steel);
            // The glass with the bellows, two bottles of gas and the hose.
            k.Round(-0.18f, 1.03f, 0.14f, 0.08f, 0.08f, 0.2f, new Look(196, 220, 226), 10);
            for (int i = 0; i < 3; i++)
            {
                k.Round(-0.18f, 1.05f + i * 0.055f, 0.14f, 0.085f, 0.085f, 0.03f, new Look(74, 128, 176), 10, false);
            }
            k.Round(0.46f, 0.06f, -0.12f, 0.1f, 0.1f, 1.0f, new Look(70, 140, 200), 10);
            k.Round(0.46f, 0.06f, 0.12f, 0.1f, 0.1f, 1.0f, new Look(222, 224, 222), 10);
            k.Box(0.05f, 0.3f, 1.06f, 1.1f, 0.2f, 0.24f, new Look(206, 216, 220));
            k.Block(-0.36f, 0.58f, 0f, 1.5f, -0.3f, 0.32f);
            k.End();
        }

        /// <summary>Two steel tables on wheels with the tools of a surgeon in rows on green cloth.</summary>
        private static void ToolTable(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Shadow(-0.6f, 0.6f, -0.28f, 0.28f, 0.1f, 0.3f);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int e = -1; e <= 1; e += 2)
                {
                    k.Post(new Vector3(s * 0.55f, 0.03f, e * 0.24f), 0.013f, 0.86f, RoomKit.Chrome);
                }
            }
            k.Box(-0.6f, 0.6f, 0.86f, 0.885f, -0.28f, 0.28f, new Look(66, 150, 140, RoomSkin.Fabric));
            k.Box(-0.58f, 0.58f, 0.32f, 0.34f, -0.26f, 0.26f, RoomKit.Steel);
            for (int i = 0; i < 13; i++)
            {
                float at = -0.53f + i * 0.075f;
                float length = 0.1f + i * 5 % 4 * 0.02f;
                k.Box(at, at + 0.012f, 0.885f, 0.893f, -0.2f, -0.2f + length * 2f, RoomKit.Chrome, false, Faces.Bottom);
                if (i % 3 != 0)
                {
                    k.Box(at - 0.012f, at + 0.024f, 0.885f, 0.892f, -0.2f, -0.17f, RoomKit.Chrome, false, Faces.Bottom);
                }
            }
            k.Round(0.5f, 0.885f, 0.12f, 0.085f, 0.07f, 0.06f, RoomKit.Steel, 12);
            k.Carton(-0.3f, 0.34f, 0f, 0.4f, 0.18f, 0.3f);
            k.Block(-0.6f, 0.6f, 0f, 0.9f, -0.28f, 0.28f);
            k.End();
        }

        /// <summary>A table for pictures of bones with the arm of the machine above it.</summary>
        private static void XRayTable(RoomKit k, List<DeskSpec> desks, Vector3 at, float yaw, float top)
        {
            const float bed = HospitalPlaces.BedTop;
            k.Begin(at.x, 0f, at.z, yaw);
            k.Shadow(-0.45f, 0.45f, -1.15f, 1.15f, 0.2f, 0.4f);
            k.Soft(-0.32f, 0.32f, 0f, 0.5f, -0.75f, 0.75f, 0.04f, Enamel);
            k.Soft(-0.42f, 0.42f, 0.5f, bed, -1.12f, 1.12f, 0.02f, new Look(70, 82, 90));
            k.Box(-0.42f, 0.42f, bed - 0.005f, bed, -0.01f, 0.01f, RoomKit.White);
            k.Soft(-0.18f, 0.18f, bed, bed + 0.05f, -1.05f, -0.78f, 0.02f, Blanket);
            k.Block(-0.42f, 0.42f, 0f, 0.7f, -1.12f, 1.12f);
            // The column beside it, with the lamp that is no lamp.
            k.Box(-1.05f, -0.75f, 0f, 0.1f, -0.9f, 0.9f, RoomKit.Steel);
            k.Soft(-1.0f, -0.8f, 0.1f, 2.6f, -0.14f, 0.14f, 0.03f, Enamel);
            k.Box(-0.8f, 0.05f, 1.82f, 1.94f, -0.06f, 0.06f, Enamel);
            k.Soft(-0.2f, 0.2f, 1.62f, 2.02f, -0.2f, 0.2f, 0.04f, Teal);
            k.Box(-0.14f, 0.14f, 1.5f, 1.62f, -0.14f, 0.14f, RoomKit.Black);
            k.Glow(-0.08f, 0.08f, 1.495f, 1.5f, -0.08f, 0.08f, new Look(255, 236, 170));
            k.Block(-1.05f, -0.75f, 0f, 2.6f, -0.2f, 0.2f);
            k.End();
            k.Box(at.x - 0.95f, at.x - 0.85f, 2.6f, top, at.z - 0.05f, at.z + 0.05f, RoomKit.Steel, false, Faces.Top | Faces.Bottom);
            BedDesk(desks, at, yaw, 0.45f, 1.15f);
        }

        /// <summary>A lit box with pictures of bones on a wall.</summary>
        private static void LightBox(RoomKit k, float x, float z, float turn, int pictures)
        {
            float half = pictures * 0.36f + 0.02f;
            k.Begin(x, 0f, z, turn);
            k.Box(-half, half, 1.2f, 2.1f, 0f, 0.07f, RoomKit.Steel, false, Faces.Back);
            for (int i = 0; i < pictures; i++)
            {
                float at = (i - (pictures - 1) * 0.5f) * 0.72f;
                k.Glow(at - 0.32f, at + 0.32f, 1.26f, 2.04f, 0.07f, 0.074f, new Look(206, 226, 236));
                k.Box(at - 0.26f, at + 0.26f, 1.3f, 2.0f, 0.074f, 0.078f, Screen, false, Faces.Back);
                Bones(k, at, 1.65f, i % 3);
            }
            k.End();
        }

        /// <summary>A wall that is glass above a low part, solid.</summary>
        private static void GlassX(RoomKit k, float x0, float x1, float z)
        {
            k.Box(x0, x1, 0f, 0.95f, z - 0.05f, z + 0.05f, Mint, true, Faces.Bottom);
            k.Box(x0, x1, 0.95f, 1.0f, z - 0.07f, z + 0.07f, Enamel);
            k.Box(x0, x1, 2.4f, 2.48f, z - 0.05f, z + 0.05f, RoomKit.Chrome);
            int posts = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.6f));
            for (int i = 0; i <= posts; i++)
            {
                float x = Mathf.Lerp(x0 + 0.03f, x1 - 0.03f, i / (float)posts);
                k.Box(x - 0.03f, x + 0.03f, 1.0f, 2.4f, z - 0.05f, z + 0.05f, RoomKit.Chrome, false, Faces.Top | Faces.Bottom);
            }
            k.mesh.Solid(new Vector3(x0, 0.95f, z - 0.05f), new Vector3(x1, 2.48f, z + 0.05f));
        }

        /// <summary>A long steel trough with taps where hands are washed before an operation.</summary>
        private static void ScrubSink(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Box(-1.2f, 1.2f, 0.72f, 0.94f, 0f, 0.5f, RoomKit.Steel, false, Faces.Back);
            k.Box(-1.14f, 1.14f, 0.935f, 0.945f, 0.06f, 0.44f, RoomKit.Steel.Shade(0.7f), false, Faces.Bottom);
            k.Box(-1.2f, 1.2f, 0.94f, 1.5f, 0f, 0.02f, Enamel, false, Faces.Back);
            for (int i = 0; i < 3; i++)
            {
                float at = -0.8f + i * 0.8f;
                k.Post(new Vector3(at, 1.2f, 0.05f), 0.016f, 0.16f, RoomKit.Chrome);
                k.Box(at - 0.013f, at + 0.013f, 1.34f, 1.365f, 0.05f, 0.26f, RoomKit.Chrome);
                k.Box(at + 0.18f, at + 0.27f, 1.15f, 1.35f, 0.02f, 0.1f, i == 1 ? Orange : Mint);
            }
            k.Block(-1.2f, 1.2f, 0f, 0.94f, 0f, 0.5f);
            k.End();
        }

        /// <summary>A worktop along a wall with cupboards below; what stands on it is put there by the room.</summary>
        private static void Worktop(RoomKit k, float x, float z, float turn, float width, bool above)
        {
            float w = width * 0.5f;
            int doors = Mathf.Max(2, Mathf.RoundToInt(width / 0.74f));
            k.Begin(x, 0f, z, turn);
            k.Box(-w, w, 0.1f, 0.86f, 0f, 0.55f, Enamel, false, Faces.Back | Faces.Bottom);
            k.Box(-w, w, 0f, 0.1f, 0f, 0.48f, RoomKit.Black, false, Faces.Back | Faces.Bottom);
            k.Soft(-w - 0.04f, w + 0.04f, 0.86f, 0.91f, 0f, 0.6f, 0.015f, new Look(96, 116, 120));
            if (above)
            {
                k.Box(-w, w, 1.5f, 2.2f, 0f, 0.34f, Enamel, false, Faces.Back);
            }
            for (int i = 0; i < doors; i++)
            {
                float at = -w + (i + 0.5f) * width / doors;
                k.Box(at - 0.34f, at + 0.34f, 0.16f, 0.82f, 0.55f, 0.565f, i % 3 == 1 ? Mint : new Look(224, 230, 230), false, Faces.Back);
                k.Box(at + 0.22f, at + 0.25f, 0.62f, 0.76f, 0.565f, 0.585f, RoomKit.Chrome, false, Faces.Back);
                if (above)
                {
                    k.Box(at - 0.34f, at + 0.34f, 1.54f, 2.16f, 0.34f, 0.355f, i % 2 == 0 ? new Look(224, 230, 230) : Mint, false, Faces.Back);
                    k.Box(at + 0.22f, at + 0.25f, 1.6f, 1.74f, 0.355f, 0.375f, RoomKit.Chrome, false, Faces.Back);
                }
            }
            k.Block(-w, w, 0f, 0.91f, 0f, 0.58f);
            k.End();
        }

        private static void Microscope(RoomKit k, float x, float y, float z, float turn)
        {
            k.Begin(x, y, z, turn);
            k.Box(-0.09f, 0.09f, 0f, 0.03f, -0.12f, 0.12f, RoomKit.Black);
            k.Box(-0.03f, 0.03f, 0.03f, 0.3f, -0.11f, -0.05f, Enamel);
            k.Box(-0.08f, 0.08f, 0.13f, 0.145f, -0.06f, 0.09f, RoomKit.Black);
            k.Box(-0.03f, 0.03f, 0.26f, 0.31f, -0.08f, 0.08f, Enamel);
            k.Round(0f, 0.16f, 0.05f, 0.022f, 0.022f, 0.1f, RoomKit.Chrome, 8);
            k.Round(0f, 0.31f, 0.06f, 0.026f, 0.026f, 0.08f, RoomKit.Black, 8);
            k.End();
        }

        /// <summary>A white box with a round lid and a small screen: blood goes round and round in it.</summary>
        private static void Centrifuge(RoomKit k, float x, float y, float z, float turn)
        {
            k.Begin(x, y, z, turn);
            k.Soft(-0.25f, 0.25f, 0f, 0.3f, -0.25f, 0.25f, 0.04f, Enamel);
            k.Round(0f, 0.3f, -0.03f, 0.19f, 0.17f, 0.04f, new Look(120, 140, 150), 16);
            k.Box(-0.18f, 0.04f, 0.08f, 0.2f, 0.25f, 0.254f, Screen, false, Faces.Back);
            k.Glow(-0.14f, 0f, 0.12f, 0.15f, 0.254f, 0.256f, new Look(96, 226, 120));
            k.Round(0.14f, 0.12f, 0.24f, 0.03f, 0.03f, 0.03f, Orange, 8);
            k.End();
        }

        /// <summary>A rack with tubes of blood.</summary>
        private static void Tubes(RoomKit k, float x, float y, float z, float turn)
        {
            k.Begin(x, y, z, turn);
            k.Box(-0.16f, 0.16f, 0f, 0.05f, -0.05f, 0.05f, Enamel);
            for (int i = 0; i < 7; i++)
            {
                float at = -0.13f + i * 0.043f;
                k.Box(at - 0.011f, at + 0.011f, 0.05f, 0.13f, -0.011f, 0.011f, new Look(150, 30, 34), false, Faces.Bottom);
                k.Box(at - 0.014f, at + 0.014f, 0.13f, 0.155f, -0.014f, 0.014f, i % 3 == 0 ? new Look(96, 60, 150) : i % 3 == 1 ? new Look(222, 186, 70) : Red, false, Faces.Bottom);
            }
            k.End();
        }

        /// <summary>A tall fridge with a glass door full of bags of blood.</summary>
        private static void BloodFridge(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Box(-0.45f, 0.45f, 0f, 2.0f, 0f, 0.06f, Enamel, false, Faces.Back | Faces.Bottom);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(Mathf.Min(s * 0.45f, s * 0.39f), Mathf.Max(s * 0.45f, s * 0.39f), 0f, 2.0f, 0.06f, 0.6f, Enamel, false, Faces.Back | Faces.Bottom);
            }
            k.Box(-0.45f, 0.45f, 1.9f, 2.0f, 0.06f, 0.6f, Enamel);
            k.Box(-0.45f, 0.45f, 0f, 0.18f, 0.06f, 0.6f, Enamel);
            for (int level = 0; level < 4; level++)
            {
                float y = 0.2f + level * 0.42f;
                k.Box(-0.39f, 0.39f, y, y + 0.015f, 0.08f, 0.52f, RoomKit.Chrome);
                for (int i = 0; i < 6; i++)
                {
                    float at = -0.33f + i * 0.125f;
                    k.Soft(at - 0.05f, at + 0.05f, y + 0.015f, y + 0.2f, 0.36f, 0.42f, 0.015f, new Look(146, 28, 34));
                    k.Box(at - 0.035f, at + 0.035f, y + 0.08f, y + 0.15f, 0.42f, 0.423f, RoomKit.White, false, Faces.Back);
                }
            }
            k.Glow(-0.3f, 0.3f, 1.88f, 1.9f, 0.3f, 0.4f, new Look(226, 240, 255));
            k.Box(0.33f, 0.36f, 0.8f, 1.3f, 0.6f, 0.64f, RoomKit.Chrome);
            k.Block(-0.45f, 0.45f, 0f, 2.0f, 0f, 0.62f);
            k.End();
        }

        /// <summary>The cart with the paddles, for when a heart stops.</summary>
        private static void CrashCart(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Shadow(-0.3f, 0.3f, -0.25f, 0.25f, 0.1f, 0.3f);
            k.Soft(-0.3f, 0.3f, 0.1f, 0.95f, -0.24f, 0.24f, 0.02f, Red);
            k.Box(-0.26f, 0.26f, 0f, 0.1f, -0.2f, 0.2f, RoomKit.Black);
            for (int i = 0; i < 4; i++)
            {
                k.Box(-0.27f, 0.27f, 0.16f + i * 0.19f, 0.32f + i * 0.19f, 0.24f, 0.252f, Red.Shade(0.85f), false, Faces.Back);
                k.Box(-0.08f, 0.08f, 0.27f + i * 0.19f, 0.285f + i * 0.19f, 0.252f, 0.27f, RoomKit.Chrome, false, Faces.Back);
            }
            k.Soft(-0.2f, 0.2f, 0.95f, 1.2f, -0.16f, 0.12f, 0.03f, new Look(226, 200, 70));
            k.Box(-0.13f, 0.09f, 1.02f, 1.16f, 0.12f, 0.124f, Screen, false, Faces.Back);
            k.Glow(-0.11f, 0.07f, 1.09f, 1.096f, 0.124f, 0.126f, new Look(96, 226, 120));
            k.Block(-0.3f, 0.3f, 0f, 1.2f, -0.25f, 0.26f);
            k.End();
        }
    }
}
