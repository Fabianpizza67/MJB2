using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>Boats made from code, like the ferry. One mesh for every kind and colour, shared by all boats like that.</summary>
    public static class BoatMesh
    {
        private static readonly Color32 Wood = new Color32(150, 108, 66, 0);
        private static readonly Color32 WoodDark = new Color32(112, 78, 46, 0);
        private static readonly Color32 White = new Color32(228, 230, 226, 0);
        private static readonly Color32 Dark = new Color32(38, 42, 48, 0);
        private static readonly Color32 GlassTint = new Color32(56, 78, 90, 0);
        private static readonly Color32 Seat = new Color32(178, 160, 132, 0);
        private static readonly Color32 Metal = new Color32(150, 154, 158, 0);
        private static readonly Mesh[] Made = new Mesh[BoatSpec.All.Length * 8];

        public static void Show(Transform root, BoatSpec spec, int paint)
        {
            int key = BoatSpec.IndexOf(spec.id) * 8 + Mathf.Clamp(paint, 0, BoatPaints.Colours.Length - 1);
            if (Made[key] == null)
            {
                Made[key] = Build(spec, BoatPaints.Colours[key % 8]).ToMesh("Boat_" + spec.id);
            }
            IslandWorld.MeshObject(root, "Hull", Made[key], IslandWorld.Material, true);
        }

        public static CityMesh Build(BoatSpec spec, Color32 paint)
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            float w = spec.width * 0.5f;
            float l = spec.length * 0.5f;
            switch (spec.id)
            {
                case "rowboat":
                    Hull(m, w, l, -0.2f, 0.36f, -0.1f, 0.09f, 0.34f, Same(paint, 0) ? Wood : paint, WoodDark, 0.6f);
                    for (int i = 0; i < spec.seats.Length; i++)
                    {
                        float z = spec.seats[i].z - 0.05f;
                        float half = w * (i == 2 ? 0.62f : 0.9f);
                        m.Box(new Vector3(-half, 0.28f, z - 0.14f), new Vector3(half, 0.34f, z + 0.14f), WoodDark);
                    }
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Beam(m, new Vector3(s * 0.35f, 0.5f, 0.5f), new Vector3(s * 1.75f, 0.12f, 0.75f), 0.03f, Wood);
                        m.Box(new Vector3(s * 1.75f - 0.22f, 0.02f, 0.68f), new Vector3(s * 1.75f + 0.22f, 0.06f, 0.84f), Wood);
                    }
                    break;
                case "motorboat":
                    Hull(m, w, l, -0.35f, 0.62f, 0.02f, 0.12f, 0.3f, paint, White, 1.5f);
                    for (int i = 0; i < 4; i++)
                    {
                        Chair(m, spec.seats[i], 0.36f);
                    }
                    m.Box(new Vector3(-0.92f, 0.02f, 0.75f), new Vector3(0.92f, 0.72f, 1.05f), White);
                    m.Face(new Vector3(-0.9f, 0.72f, 0.95f), new Vector3(0.9f, 0.72f, 0.95f), new Vector3(0.84f, 0.96f, 0.72f), new Vector3(-0.84f, 0.96f, 0.72f), Vector3.back, GlassTint);
                    m.Face(new Vector3(-0.9f, 0.72f, 0.96f), new Vector3(0.9f, 0.72f, 0.96f), new Vector3(0.84f, 0.96f, 0.73f), new Vector3(-0.84f, 0.96f, 0.73f), Vector3.forward, GlassTint);
                    m.Box(new Vector3(-0.62f, 0.66f, 0.62f), new Vector3(-0.28f, 0.86f, 0.68f), Dark);
                    m.Box(new Vector3(-0.24f, 0.3f, -l - 0.32f), new Vector3(0.24f, 0.95f, -l + 0.12f), Dark);
                    m.Box(new Vector3(-0.08f, -0.6f, -l - 0.22f), new Vector3(0.08f, 0.3f, -l - 0.02f), Metal);
                    break;
                default:
                    Yacht(m, spec, w, l, paint);
                    break;
            }
            return m;
        }

        private static bool Same(Color32 a, int paint)
        {
            Color32 b = BoatPaints.Colours[paint];
            return a.r == b.r && a.g == b.g && a.b == b.b;
        }

        /// <summary>An open hull: the sides run together at the bow and lean outwards; inside are a floor and the inner sides.</summary>
        private static void Hull(CityMesh m, float w, float l, float bottom, float top, float floor, float thick, float lean, Color32 outer, Color32 inner, float bow)
        {
            const int steps = 7;
            float front = l - bow;
            Vector2[] line = new Vector2[steps + 2];
            line[0] = new Vector2(w * 0.86f, -l);
            line[1] = new Vector2(w, -l * 0.45f);
            for (int i = 0; i < steps; i++)
            {
                float t = i / (steps - 1f);
                line[i + 2] = new Vector2(w * Mathf.Cos(t * Mathf.PI * 0.5f), front * (1f - t) * 0.25f + t * l + (front - front * 0.25f) * (1f - t) * Mathf.Sin(t * Mathf.PI * 0.5f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    Vector3 a = new Vector3(s * line[i].x, top, line[i].y);
                    Vector3 b = new Vector3(s * line[i + 1].x, top, line[i + 1].y);
                    Vector3 c = new Vector3(s * line[i + 1].x * (1f - lean), bottom, line[i + 1].y - (i + 2 == line.Length ? bow * 0.35f : 0f));
                    Vector3 d = new Vector3(s * line[i].x * (1f - lean), bottom, line[i].y);
                    Vector3 side = new Vector3(s, 0f, 0.3f);
                    m.Face(a, b, c, d, side, outer);
                    Vector3 ai = In(a, thick);
                    Vector3 bi = In(b, thick);
                    m.Face(a, b, bi, ai, Vector3.up, inner);
                    Vector3 ci = new Vector3(bi.x * (1f - lean * 0.6f), floor, bi.z);
                    Vector3 di = new Vector3(ai.x * (1f - lean * 0.6f), floor, ai.z);
                    m.Face(ai, bi, ci, di, -side, inner);
                    m.Face(di, ci, new Vector3(0f, floor, ci.z), new Vector3(0f, floor, di.z), Vector3.up, inner);
                    m.Face(d, c, new Vector3(0f, bottom, c.z), new Vector3(0f, bottom, d.z), Vector3.down, outer);
                }
            }
            float back = line[0].x;
            m.Box(new Vector3(-back, floor, -l), new Vector3(back, top, -l + thick), inner);
            m.Face(new Vector3(-back, top, -l), new Vector3(back, top, -l), new Vector3(back * (1f - lean), bottom, -l), new Vector3(-back * (1f - lean), bottom, -l), Vector3.back, outer);
        }

        private static Vector3 In(Vector3 p, float by)
        {
            return new Vector3(Mathf.Sign(p.x) * Mathf.Max(0f, Mathf.Abs(p.x) - by), p.y, p.z - by * 0.5f);
        }

        private static void Chair(CityMesh m, Vector3 feet, float half)
        {
            m.Box(feet + new Vector3(-half * 0.6f, 0f, -0.3f), feet + new Vector3(half * 0.6f, 0.36f, 0.05f), Dark);
            m.Box(feet + new Vector3(-half, 0.36f, -0.4f), feet + new Vector3(half, 0.47f, 0.14f), Seat);
            m.Box(feet + new Vector3(-half, 0.47f, -0.48f), feet + new Vector3(half, 1.0f, -0.38f), Seat);
        }

        private static void Beam(CityMesh m, Vector3 a, Vector3 b, float half, Color32 colour)
        {
            Vector3 up = Vector3.up * half;
            Vector3 side = Vector3.Cross((b - a).normalized, Vector3.up).normalized * half;
            m.Face(a + up - side, b + up - side, b + up + side, a + up + side, Vector3.up, colour);
            m.Face(a - up - side, b - up - side, b - up + side, a - up + side, Vector3.down, colour);
            m.Face(a - up + side, b - up + side, b + up + side, a + up + side, side, colour);
            m.Face(a - up - side, b - up - side, b + up - side, a + up - side, -side, colour);
        }

        private static void Yacht(CityMesh m, BoatSpec spec, float w, float l, Color32 paint)
        {
            const float deck = 0.75f;
            Hull(m, w, l, -0.55f, 1.15f, deck, 0.16f, 0.24f, paint, White, 3.4f);
            // The deck of the bow.
            m.Box(new Vector3(-w * 0.62f, deck, 2.6f), new Vector3(w * 0.62f, 1.2f, 3.6f), White);
            // The cabin: posts, a low wall, windows all around and a roof; open at the back.
            const float z0 = -1.7f;
            const float z1 = 2.6f;
            const float roof = 2.95f;
            float x = w * 0.78f;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(s * x - 0.05f, deck, z0), new Vector3(s * x + 0.05f, 1.62f, z1), White);
                m.Box(new Vector3(s * x - 0.05f, 2.6f, z0), new Vector3(s * x + 0.05f, roof, z1), White);
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(z0, z1 - 0.1f, i / 3f);
                    m.Box(new Vector3(s * x - 0.05f, 1.62f, z), new Vector3(s * x + 0.05f, 2.6f, z + 0.1f), White);
                }
                m.Box(new Vector3(s * 0.55f - (s > 0 ? 0f : x - 0.6f), deck, z0), new Vector3(s * 0.55f + (s > 0 ? x - 0.6f : 0f), roof, z0 + 0.08f), White);
                // A rail along the deck.
                m.Box(new Vector3(s * w * 0.93f - 0.02f, 1.75f, -l + 0.3f), new Vector3(s * w * 0.93f + 0.02f, 1.79f, z0), Metal);
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(-l + 0.3f, z0, i / 3f);
                    m.Box(new Vector3(s * w * 0.93f - 0.02f, 1.15f, z - 0.02f), new Vector3(s * w * 0.93f + 0.02f, 1.75f, z + 0.02f), Metal);
                }
            }
            m.Box(new Vector3(-x, deck, z1 - 0.06f), new Vector3(x, 1.62f, z1 + 0.04f), White);
            for (int i = -1; i <= 1; i++)
            {
                m.Box(new Vector3(i * x - 0.04f, 1.62f, z1 - 0.05f), new Vector3(i * x + 0.04f, 2.6f, z1 + 0.03f), White);
            }
            m.Box(new Vector3(-x - 0.15f, roof, z0 - 0.5f), new Vector3(x + 0.15f, roof + 0.1f, z1 + 0.25f), White);
            m.Box(new Vector3(-0.06f, roof + 0.1f, 0f), new Vector3(0.06f, roof + 1.3f, 0.12f), Metal);
            // The helm, a table and the chairs.
            m.Box(new Vector3(-1.35f, deck, 1.85f), new Vector3(-0.25f, 1.6f, 2.4f), Dark);
            m.Box(new Vector3(-0.98f, 1.48f, 1.76f), new Vector3(-0.62f, 1.74f, 1.8f), Metal);
            m.Box(new Vector3(-0.35f, 1.4f, -1.0f), new Vector3(0.35f, 1.47f, 0.2f), Wood);
            m.Box(new Vector3(-0.05f, deck, -0.45f), new Vector3(0.05f, 1.4f, -0.35f), Metal);
            for (int i = 0; i < 4; i++)
            {
                Chair(m, spec.seats[i], 0.3f);
            }
            m.Box(new Vector3(-1.2f, deck, -4.75f), new Vector3(1.2f, 1.2f, -4.2f), Seat);
        }
    }
}
