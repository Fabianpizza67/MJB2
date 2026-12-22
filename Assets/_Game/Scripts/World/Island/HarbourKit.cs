using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>What stands on the cargo quay (containers, crates, the crane) and the ships. Any thread.</summary>
    public static class HarbourKit
    {
        public const int Containers = 0;
        public const int Crates = 1;
        public const int Crane = 2;

        /// <summary>x, z, yaw, kind. The middle of the quay stays free for people with a crate.</summary>
        public static readonly Vector4[] Things =
        {
            new Vector4(1004f, 22f, 0f, Containers), new Vector4(1010f, 22f, 0f, Containers), new Vector4(1004f, 30.5f, 0f, Containers), new Vector4(1010f, 30.5f, 0f, Containers),
            new Vector4(1007f, 39f, 0f, Containers), new Vector4(1002f, 73f, 90f, Containers), new Vector4(1002f, 79f, 90f, Containers), new Vector4(1002f, 92f, 90f, Containers),
            new Vector4(1002f, 98f, 90f, Containers), new Vector4(1011.6f, 58.6f, 0f, Crates), new Vector4(1008.6f, 61.4f, 25f, Crates), new Vector4(1012f, 54.4f, 80f, Crates),
            new Vector4(1013f, 84f, 0f, Crane)
        };

        private static readonly Color32[] Paints =
        {
            new Color32(44, 84, 132, 0), new Color32(150, 58, 44, 0), new Color32(58, 110, 78, 0), new Color32(190, 128, 44, 0), new Color32(118, 122, 126, 0), new Color32(98, 56, 84, 0)
        };
        private static readonly Color32 Wood = new Color32(164, 124, 78, 0);
        private static readonly Color32 WoodDark = new Color32(128, 94, 58, 0);
        private static readonly Color32 Yellow = new Color32(206, 160, 44, 0);
        private static readonly Color32 Dark = new Color32(46, 50, 56, 0);
        private static readonly Color32 White = new Color32(232, 234, 232, 0);

        public static void Build(CityMesh m, Vector4 thing)
        {
            m.Place(new Vector3(thing.x, MapLayout.SidewalkTop, thing.y), thing.z);
            m.Kind = SurfaceKind.Plain;
            int seed = (int)(thing.x * 7f + thing.y * 3f);
            switch ((int)thing.w)
            {
                case Containers:
                    int high = 1 + seed % 3;
                    for (int i = 0; i < high; i++)
                    {
                        Container(m, new Vector3((seed + i) % 2 * 0.12f, i * 2.6f, 0f), Paints[(seed + i * 5) % Paints.Length]);
                    }
                    m.Solid(new Vector3(-1.25f, 0f, -3.05f), new Vector3(1.35f, high * 2.6f, 3.05f));
                    break;
                case Crates:
                    Crate(m, new Vector3(-0.55f, 0f, 0f));
                    Crate(m, new Vector3(0.55f, 0f, 0.05f));
                    Crate(m, new Vector3(0.05f, 0.9f, 0f));
                    m.Solid(new Vector3(-1f, 0f, -0.5f), new Vector3(1f, 1.8f, 0.5f));
                    break;
                default:
                    CraneOf(m);
                    break;
            }
        }

        /// <summary>A container of six metres with ribs on its long sides and doors at one end.</summary>
        private static void Container(CityMesh m, Vector3 at, Color32 paint)
        {
            Color32 rib = Shade(paint, 0.86f);
            m.Box(at + new Vector3(-1.2f, 0.06f, -3f), at + new Vector3(1.2f, 2.56f, 3f), paint);
            for (int i = 0; i < 7; i++)
            {
                float z = -2.7f + i * 0.9f;
                m.Box(at + new Vector3(-1.24f, 0.2f, z - 0.12f), at + new Vector3(-1.2f, 2.44f, z + 0.12f), rib, false, Faces.Right);
                m.Box(at + new Vector3(1.2f, 0.2f, z - 0.12f), at + new Vector3(1.24f, 2.44f, z + 0.12f), rib, false, Faces.Left);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                m.Box(at + new Vector3(i * 0.6f - 0.03f, 0.2f, 3f), at + new Vector3(i * 0.6f + 0.03f, 2.4f, 3.05f), Dark, false, Faces.Back);
            }
        }

        private static void Crate(CityMesh m, Vector3 at)
        {
            m.Box(at + new Vector3(-0.42f, 0f, -0.42f), at + new Vector3(0.42f, 0.84f, 0.42f), Wood);
            for (int i = 0; i < 2; i++)
            {
                float y = i * 0.74f;
                m.Box(at + new Vector3(-0.45f, y, -0.45f), at + new Vector3(0.45f, y + 0.1f, 0.45f), WoodDark);
            }
        }

        private static void CraneOf(CityMesh m)
        {
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    m.Box(new Vector3(x * 3f - 0.25f, 0f, z * 4f - 0.25f), new Vector3(x * 3f + 0.25f, 11f, z * 4f + 0.25f), Yellow);
                    m.Solid(new Vector3(x * 3f - 0.3f, 0f, z * 4f - 0.3f), new Vector3(x * 3f + 0.3f, 11f, z * 4f + 0.3f));
                }
                m.Box(new Vector3(x * 3f - 0.2f, 10.6f, -4f), new Vector3(x * 3f + 0.2f, 11.2f, 4f), Yellow);
                m.Box(new Vector3(x * 3f - 0.15f, 5f, -4f), new Vector3(x * 3f + 0.15f, 5.3f, 4f), Yellow);
            }
            m.Box(new Vector3(-9f, 11.2f, -0.9f), new Vector3(20f, 12f, -0.5f), Yellow);
            m.Box(new Vector3(-9f, 11.2f, 0.5f), new Vector3(20f, 12f, 0.9f), Yellow);
            for (int i = 0; i < 10; i++)
            {
                m.Box(new Vector3(-8.6f + i * 3f, 11.4f, -0.5f), new Vector3(-8.4f + i * 3f, 11.6f, 0.5f), Yellow);
            }
            m.Box(new Vector3(-8.6f, 9.9f, -1.2f), new Vector3(-5.8f, 11.2f, 1.2f), new Color32(110, 114, 118, 0));
            m.Box(new Vector3(-0.3f, 12f, -0.3f), new Vector3(0.3f, 16f, 0.3f), Yellow);
            m.Box(new Vector3(8.2f, 9.6f, -0.9f), new Vector3(9.8f, 11.2f, 0.9f), White);
            m.Kind = SurfaceKind.Window;
            m.Box(new Vector3(9.8f, 10f, -0.7f), new Vector3(9.84f, 10.9f, 0.7f), Dark, false, Faces.Left);
            m.Kind = SurfaceKind.Plain;
            // The cables and the hook over the ship.
            m.Box(new Vector3(12.95f, 4.5f, -0.03f), new Vector3(13.05f, 11.2f, 0.03f), Dark);
            m.Box(new Vector3(12.6f, 4f, -0.4f), new Vector3(13.4f, 4.5f, 0.4f), Yellow);
        }

        private static Color32 Shade(Color32 c, float f)
        {
            return new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), c.a);
        }

        // ---------------------------------------------------------------- ships: their middle at the water line, the bow at +z

        /// <summary>A hull that gets narrow at the bow, with a deck.</summary>
        private static void Hull(CityMesh m, float length, float width, float height, float blunt, Color32 paint, Color32 band, Color32 deck)
        {
            float[] along = { -0.5f, -0.44f, 0.28f, 0.4f, 0.5f };
            float[] wide = { 0.82f, 1f, 1f, 0.78f, blunt };
            for (int i = 0; i + 1 < along.Length; i++)
            {
                float z0 = along[i] * length, z1 = along[i + 1] * length;
                float w0 = wide[i] * width * 0.5f, w1 = wide[i + 1] * width * 0.5f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 outward = new Vector3(s, 0f, (w0 - w1) / (z1 - z0));
                    Side(m, s, z0, z1, w0, w1, -0.6f, 0.7f, outward, band);
                    Side(m, s, z0, z1, w0, w1, 0.7f, height, outward, paint);
                    Side(m, s, z0, z1, w0 + 0.02f, w1 + 0.02f, height, height + 0.9f, outward, White);
                    Side(m, s, z0, z1, w0 - 0.1f, w1 - 0.1f, height, height + 0.9f, -outward, White);
                }
                m.Face(new Vector3(-w0, height, z0), new Vector3(w0, height, z0), new Vector3(w1, height, z1), new Vector3(-w1, height, z1), Vector3.up, deck);
            }
            for (int end = 0; end < along.Length; end += along.Length - 1)
            {
                float z = along[end] * length, w = wide[end] * width * 0.5f;
                Vector3 outward = end == 0 ? Vector3.back : Vector3.forward;
                m.Face(new Vector3(-w, -0.6f, z), new Vector3(w, -0.6f, z), new Vector3(w, height, z), new Vector3(-w, height, z), outward, paint);
            }
        }

        private static void Side(CityMesh m, int s, float z0, float z1, float w0, float w1, float y0, float y1, Vector3 outward, Color32 colour)
        {
            m.Face(new Vector3(s * w0, y0, z0), new Vector3(s * w1, y0, z1), new Vector3(s * w1, y1, z1), new Vector3(s * w0, y1, z0), outward, colour);
        }

        private static void Windows(CityMesh m, Vector3 min, Vector3 max, float y, float tall)
        {
            m.Kind = SurfaceKind.Window;
            int n = Mathf.Max(2, Mathf.RoundToInt((max.z - min.z) / 1.8f));
            for (int i = 0; i < n; i++)
            {
                float z = Mathf.Lerp(min.z, max.z, (i + 0.5f) / n);
                m.Value = 0.1f + i * 0.13f % 0.8f;
                m.Box(new Vector3(min.x - 0.03f, y, z - 0.55f), new Vector3(min.x, y + tall, z + 0.55f), Dark, false, Faces.Right);
                m.Box(new Vector3(max.x, y, z - 0.55f), new Vector3(max.x + 0.03f, y + tall, z + 0.55f), Dark, false, Faces.Left);
            }
            m.Kind = SurfaceKind.Plain;
            m.Value = 0f;
        }

        /// <summary>The height of the upper deck of the ferry, where the ride of a new player is seen from.</summary>
        public static readonly Vector3 FerryEye = new Vector3(2.2f, 7.55f, 11.2f);

        public static CityMesh Ferry()
        {
            CityMesh m = new CityMesh();
            m.Kind = SurfaceKind.Plain;
            Color32 blue = new Color32(38, 74, 118, 0);
            Hull(m, Harbour.FerryLength, 12f, 2.4f, 0.62f, White, blue, new Color32(96, 104, 104, 0));
            Vector3 a = new Vector3(-4.6f, 2.4f, -17f), b = new Vector3(4.6f, 5.8f, 12f);
            m.Box(a, b, White);
            Windows(m, a, b, 3.5f, 1.2f);
            m.Box(new Vector3(-4.7f, 2.9f, -17.05f), new Vector3(4.7f, 3.2f, 12.05f), blue);
            // The upper deck with a railing, the bridge, benches and the funnel.
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(s * 4.55f - 0.03f, 6.85f, -16.9f), new Vector3(s * 4.55f + 0.03f, 6.92f, 11.95f), White);
                for (int i = 0; i < 15; i++)
                {
                    float z = -16.8f + i * 2.05f;
                    m.Box(new Vector3(s * 4.55f - 0.025f, 5.8f, z - 0.025f), new Vector3(s * 4.55f + 0.025f, 6.85f, z + 0.025f), White);
                }
            }
            m.Box(new Vector3(-4.55f, 6.85f, 11.9f), new Vector3(4.55f, 6.92f, 11.96f), White);
            for (int i = 0; i < 6; i++)
            {
                float x = -4.4f + i * 1.76f;
                m.Box(new Vector3(x - 0.025f, 5.8f, 11.9f), new Vector3(x + 0.025f, 6.85f, 11.95f), White);
            }
            Vector3 c = new Vector3(-3f, 5.8f, -4f), d = new Vector3(3f, 8.6f, 3f);
            m.Box(c, d, White);
            Windows(m, c, d, 7.1f, 1f);
            m.Box(new Vector3(-3.4f, 8.6f, -4.4f), new Vector3(3.4f, 8.8f, 3.6f), blue);
            m.Box(new Vector3(-1.1f, 5.8f, -11f), new Vector3(1.1f, 10.2f, -8.4f), blue);
            m.Box(new Vector3(-1.15f, 9.4f, -11.05f), new Vector3(1.15f, 10.25f, -8.35f), Dark);
            for (int i = -1; i <= 1; i += 2)
            {
                m.Box(new Vector3(i * 2.4f - 0.9f, 6.2f, 7f), new Vector3(i * 2.4f + 0.9f, 6.28f, 7.5f), WoodDark);
                m.Box(new Vector3(i * 2.4f - 0.8f, 5.8f, 7.1f), new Vector3(i * 2.4f + 0.8f, 6.2f, 7.4f), Dark);
            }
            m.Post(new Vector3(0f, 8.8f, 0f), 0.08f, 3f, White, 5);
            // The ramp at the bow.
            m.Box(new Vector3(-2.6f, 2.4f, 21.6f), new Vector3(2.6f, 3.6f, 21.9f), new Color32(120, 126, 130, 0));
            return m;
        }

        public static CityMesh Cargo(bool big)
        {
            CityMesh m = new CityMesh();
            m.Kind = SurfaceKind.Plain;
            float length = CargoLength(big), width = CargoWidth(big), deck = big ? 5f : 3.6f;
            Hull(m, length, width, deck, 0.2f, big ? new Color32(36, 62, 74, 0) : new Color32(126, 44, 38, 0), new Color32(92, 40, 36, 0), new Color32(104, 88, 76, 0));
            float back = -length * 0.44f;
            Vector3 a = new Vector3(-width * 0.38f, deck, back), b = new Vector3(width * 0.38f, deck + (big ? 11f : 7f), back + (big ? 9f : 7f));
            m.Box(a, b, White);
            for (float y = deck + 1.2f; y < b.y - 1f; y += 2.6f)
            {
                Windows(m, a, b, y, 1.1f);
            }
            m.Kind = SurfaceKind.Window;
            m.Box(new Vector3(a.x + 0.3f, b.y - 1.9f, b.z), new Vector3(b.x - 0.3f, b.y - 0.8f, b.z + 0.03f), Dark, false, Faces.Back);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-1f, b.y, back + 1f), new Vector3(1f, b.y + 3f, back + 3.4f), Yellow);
            int rows = Mathf.FloorToInt((length * 0.72f - 8f) / 6.6f);
            int across = Mathf.FloorToInt((width - 1f) / 2.6f);
            for (int r = 0; r < rows; r++)
            {
                for (int k = 0; k < across; k++)
                {
                    int seed = r * 11 + k * 5 + (big ? 3 : 0);
                    int high = 1 + seed % (big ? 4 : 3);
                    for (int i = 0; i < high; i++)
                    {
                        Vector3 at = new Vector3((k - (across - 1) * 0.5f) * 2.6f, deck + i * 2.6f, b.z + 5f + r * 6.6f);
                        m.Box(at + new Vector3(-1.2f, 0f, -3f), at + new Vector3(1.2f, 2.55f, 3f), Paints[(seed + i * 5) % Paints.Length]);
                    }
                }
            }
            return m;
        }

        public static float CargoLength(bool big)
        {
            return big ? 92f : 56f;
        }

        public static float CargoWidth(bool big)
        {
            return big ? 15f : 10.5f;
        }
    }
}
