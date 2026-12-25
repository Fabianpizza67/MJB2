using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>The rowing boat and the small motorboat, made from code: the still parts. What moves is in BoatOars, BoatDash and the engine of BoatNet.</summary>
    public static class SmallBoatMesh
    {
        public const float RowRim = 0.36f;
        public const float MotorRim = 0.6f;
        private const float MotorDeckAt = 0.95f;
        private const float MotorWallTo = 1.36f;

        /// <summary>How much narrower the floor is than the edge.</summary>
        private const float RowFoot = 0.66f;
        private const float MotorFoot = 0.78f;

        /// <summary>Around this point the outboard engine turns.</summary>
        public static readonly Vector3 Engine = new Vector3(0f, 0.52f, -2.86f);

        private static readonly Color32 Wood = new Color32(158, 112, 66, 0);
        private static readonly Color32 WoodDark = new Color32(112, 76, 44, 0);
        private static readonly Color32 WoodPale = new Color32(186, 144, 92, 0);
        private static readonly Color32 White = new Color32(232, 233, 230, 0);
        private static readonly Color32 Grey = new Color32(178, 180, 180, 0);
        private static readonly Color32 Dark = new Color32(34, 37, 42, 0);
        private static readonly Color32 Glass = new Color32(40, 58, 68, 0);
        private static readonly Color32 Steel = new Color32(170, 174, 178, 0);
        private static readonly Color32 Seat = new Color32(196, 178, 148, 0);
        private static readonly Color32 SeatSide = new Color32(96, 74, 56, 0);

        /// <summary>Half the width of a small boat along its length: a flat stern, widest behind the middle, round to the bow.</summary>
        public static float HalfAt(float z, float half, float end)
        {
            float widest = -end * 0.2f;
            if (z < widest)
            {
                return half * Mathf.Lerp(0.84f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-end, widest, z)));
            }
            float t = Mathf.InverseLerp(widest, end, z);
            return half * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, 2.3f)), 0.72f);
        }

        private static float RowHalf(float z)
        {
            return HalfAt(z, 0.7f, 1.8f);
        }

        private static float MotorHalf(float z)
        {
            return HalfAt(z, 1.05f, 2.8f);
        }

        private static float RowRimAt(float z)
        {
            float t = z / 1.8f;
            return RowRim + 0.13f * t * t * (z > 0f ? 1f : 0.45f);
        }

        /// <summary>The floor comes up in the bow, where the keel does.</summary>
        private static float RowFloorAt(float z)
        {
            return Mathf.Lerp(-0.12f, 0.27f, Mathf.InverseLerp(1.15f, 1.75f, z));
        }

        private static float MotorRimAt(float z)
        {
            return MotorRim + 0.2f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.5f, 2.8f, z));
        }

        public static GameObject Lid(Transform root, BoatSpec spec)
        {
            return spec.UsesFuel ? BoatLid.Make(root, "Lid", z => MotorHalf(z) * 0.96f - 0.07f, -2.72f, 1.3f, 0.44f) : BoatLid.Make(root, "Lid", z => RowHalf(z) * 0.95f - 0.04f, -1.74f, 1.7f, 0.25f);
        }

        // ---------------------------------------------------------------- rowing boat

        public static CityMesh Row(Color32 paint, bool plain)
        {
            CityMesh m = New();
            Color32 outer = plain ? Wood : paint;
            m.Kind = plain ? SurfaceKind.Wood : SurfaceKind.Plain;
            BoatHull hull = new BoatHull
            {
                half = RowHalf, rim = RowRimAt, back = -1.8f, front = 1.8f, bottom = -0.2f, rake = 0.45f, waist = 0.8f, slices = 20, paint = outer, stripe = plain ? WoodDark : White,
                below = plain ? WoodDark : new Color32(88, 40, 34, 0)
            };
            hull.Build(m);
            m.Kind = SurfaceKind.Wood;
            hull.Edge(m, 0.055f, RowFloorAt, WoodDark, WoodPale, RowFoot);
            Floor(m, z => RowHalf(z) * RowFoot, -1.75f, 1.66f, RowFloorAt, 0.03f, Wood);
            // Ribs, a keel board and the three benches.
            for (int i = 0; i < 7; i++)
            {
                float z = -1.45f + i * 0.42f;
                float w = RowHalf(z) - 0.055f;
                float low = w * RowFoot - 0.03f;
                m.Box(new Vector3(-low, -0.12f, z - 0.02f), new Vector3(low, -0.09f, z + 0.02f), WoodDark, false, Faces.Bottom);
                for (int s = -1; s <= 1; s += 2)
                {
                    BoatMesh.Beam(m, new Vector3(s * low, -0.1f, z), new Vector3(s * (w - 0.012f), RowRimAt(z) - 0.03f, z), 0.016f, WoodDark);
                }
            }
            m.Box(new Vector3(-0.06f, -0.12f, -1.7f), new Vector3(0.06f, -0.075f, 1.3f), WoodDark);
            foreach (Vector3 seat in BoatSpec.Of("rowboat").seats)
            {
                float z = seat.z - 0.05f;
                float w = Mathf.Min(RowHalf(z - 0.14f), RowHalf(z + 0.14f)) * 0.93f - 0.04f;
                m.Box(new Vector3(-w, 0.24f, z - 0.15f), new Vector3(w, 0.285f, z + 0.15f), WoodPale);
                m.Box(new Vector3(-0.03f, -0.1f, z - 0.03f), new Vector3(0.03f, 0.24f, z + 0.03f), WoodDark, false, Faces.Top | Faces.Bottom);
            }
            // The stem in front, a ring with a rope, the board at the stern and the blocks under the oars.
            m.Box(new Vector3(-0.025f, 0.3f, 1.7f), new Vector3(0.025f, 0.56f, 1.82f), WoodDark);
            m.Box(new Vector3(-0.56f, RowRimAt(-1.8f) - 0.02f, -1.8f), new Vector3(0.56f, RowRimAt(-1.8f) + 0.03f, -1.74f), WoodDark);
            m.Kind = SurfaceKind.Plain;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 lockAt = BoatOars.Lock(s);
                m.Box(lockAt + new Vector3(-0.05f, -0.1f, -0.07f), lockAt + new Vector3(0.05f, -0.045f, 0.07f), WoodDark);
                m.Post(lockAt + new Vector3(0f, -0.05f, -0.045f), 0.012f, 0.1f, Steel, 6);
                m.Post(lockAt + new Vector3(0f, -0.05f, 0.045f), 0.012f, 0.1f, Steel, 6);
            }
            BoatMesh.Beam(m, new Vector3(0f, 0.44f, 1.62f), new Vector3(0.1f, -0.08f, 1.32f), 0.012f, Seat);
            return m;
        }

        // ---------------------------------------------------------------- motorboat

        public static CityMesh Motor(BoatSpec spec, Color32 paint)
        {
            CityMesh m = New();
            BoatHull hull = new BoatHull
            {
                half = MotorHalf, rim = MotorRimAt, back = -2.8f, front = 2.8f, bottom = -0.42f, rake = 0.95f, waist = 0.8f, slices = 24, paint = paint,
                stripe = paint.r > 180 ? new Color32(34, 62, 96, 0) : White
            };
            hull.Build(m);
            hull.Edge(m, 0.1f, z => z > MotorWallTo ? MotorRimAt(z) : 0.02f, White, Grey, MotorFoot);
            Floor(m, z => MotorHalf(z) * MotorFoot, -2.75f, 1.1f, z => 0.02f, 0.06f, Grey);
            FrontDeck(m);
            for (int i = 0; i < spec.seats.Length; i++)
            {
                Chair(m, spec.seats[i]);
            }
            Console(m);
            // A stainless rail on the bow, cleats, the well for the engine and a hatch for the tank.
            Vector3 last = Vector3.zero;
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-1f, 1f, i / 8f);
                float z = 2.58f - Mathf.Abs(a) * 1.3f;
                Vector3 foot = new Vector3(Mathf.Sign(a) * (MotorHalf(z) - 0.08f) * (Mathf.Abs(a) < 0.01f ? 0f : 1f), MotorRimAt(z), z);
                Vector3 top = foot + Vector3.up * 0.2f;
                if (i > 0)
                {
                    BoatMesh.Beam(m, last, top, 0.013f, Steel);
                }
                if (i % 2 == 0)
                {
                    m.Box(foot - new Vector3(0.01f, 0.02f, 0.01f), top + new Vector3(0.01f, 0f, 0.01f), Steel);
                }
                last = top;
            }
            m.Box(new Vector3(-0.66f, 0.02f, -2.7f), new Vector3(0.66f, 0.36f, -2.2f), White);
            m.Box(new Vector3(-0.22f, 0.36f, -2.62f), new Vector3(0.22f, 0.375f, -2.3f), Grey);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(s * 0.94f - 0.03f, 0.6f, -2.4f), new Vector3(s * 0.94f + 0.03f, 0.65f, -2.2f), Steel);
                // A fender on each side.
                m.Post(new Vector3(s * 1.1f, 0.12f, -0.9f), 0.075f, 0.42f, White, 8);
                BoatMesh.Beam(m, new Vector3(s * 1.1f, 0.54f, -0.9f), new Vector3(s * 0.98f, 0.62f, -0.9f), 0.01f, Dark);
            }
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(-0.1f, 0.79f, 2.42f), new Vector3(-0.01f, 0.84f, 2.52f), new Color32(214, 40, 36, 0));
            m.Box(new Vector3(0.01f, 0.79f, 2.42f), new Vector3(0.1f, 0.84f, 2.52f), new Color32(40, 190, 90, 0));
            m.Kind = SurfaceKind.Plain;
            return m;
        }

        private static void FrontDeck(CityMesh m)
        {
            const int parts = 9;
            for (int i = 0; i < parts; i++)
            {
                float a = Mathf.Lerp(MotorDeckAt, 2.66f, i / (float)parts);
                float b = Mathf.Lerp(MotorDeckAt, 2.66f, (i + 1) / (float)parts);
                float wa = MotorHalf(a) - 0.09f;
                float wb = Mathf.Max(0f, MotorHalf(b) - 0.09f);
                float ya = MotorRimAt(a);
                float yb = MotorRimAt(b);
                Vector3 ca = new Vector3(0f, ya + 0.07f * wa, a);
                Vector3 cb = new Vector3(0f, yb + 0.07f * wb, b);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Face(ca, cb, new Vector3(s * wb, yb, b), new Vector3(s * wa, ya, a), Vector3.up, White);
                }
            }
            m.Box(new Vector3(-0.28f, 0.8f, 1.55f), new Vector3(0.28f, 0.83f, 2.0f), Glass);
        }

        private static void Console(CityMesh m)
        {
            // Over the whole width, with a passage for the feet, and a windscreen of three panes that one looks through from inside.
            m.Box(new Vector3(-0.86f, 0.5f, 0.78f), new Vector3(0.86f, 0.72f, 1.1f), Grey);
            m.Box(new Vector3(-0.72f, 0.02f, 1.0f), new Vector3(0.72f, 0.5f, 1.1f), Grey);
            m.Face(new Vector3(-0.73f, 0.02f, 1.1f), new Vector3(-0.93f, 0.62f, 1.1f), new Vector3(0.93f, 0.62f, 1.1f), new Vector3(0.73f, 0.02f, 1.1f), Vector3.back, Grey);
            Vector3[] low = { new Vector3(-0.95f, 0.7f, 0.72f), new Vector3(-0.62f, 0.72f, 1.1f), new Vector3(0.62f, 0.72f, 1.1f), new Vector3(0.95f, 0.7f, 0.72f) };
            Vector3 up = new Vector3(0f, 0.34f, -0.24f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = low[i];
                Vector3 b = low[i + 1];
                Vector3 outward = new Vector3((a.x + b.x) * 0.5f, 0.3f, 0.6f);
                m.Face(a, a + up, b + up, b, outward, Glass);
                BoatMesh.Beam(m, a + up, b + up, 0.014f, Steel);
            }
            for (int i = 0; i < 4; i++)
            {
                BoatMesh.Beam(m, low[i], low[i] + up, 0.012f, Steel);
            }
        }

        private static void Chair(CityMesh m, Vector3 feet)
        {
            m.Box(feet + new Vector3(-0.24f, 0.02f, -0.34f), feet + new Vector3(0.24f, 0.34f, 0.04f), White);
            m.Box(feet + new Vector3(-0.3f, 0.34f, -0.4f), feet + new Vector3(0.3f, 0.47f, 0.14f), Seat);
            m.Box(feet + new Vector3(-0.3f, 0.47f, -0.5f), feet + new Vector3(0.3f, 0.92f, -0.38f), Seat);
            m.Box(feet + new Vector3(-0.31f, 0.6f, -0.51f), feet + new Vector3(0.31f, 0.66f, -0.37f), SeatSide);
        }

        /// <summary>The outboard engine around its hinge; it turns with the wheel.</summary>
        public static CityMesh Outboard()
        {
            CityMesh m = New();
            m.Box(new Vector3(-0.21f, 0.12f, -0.38f), new Vector3(0.21f, 0.5f, 0.12f), Dark);
            m.Box(new Vector3(-0.17f, 0.5f, -0.33f), new Vector3(0.17f, 0.57f, 0.07f), Dark);
            m.Box(new Vector3(-0.215f, 0.26f, -0.3f), new Vector3(0.215f, 0.32f, 0.02f), Steel);
            m.Box(new Vector3(-0.12f, -0.05f, -0.26f), new Vector3(0.12f, 0.12f, 0.02f), Steel);
            m.Box(new Vector3(-0.055f, -0.95f, -0.24f), new Vector3(0.055f, -0.05f, -0.04f), Dark);
            m.Box(new Vector3(-0.15f, -0.72f, -0.36f), new Vector3(0.15f, -0.69f, 0.0f), Dark);
            m.Box(new Vector3(-0.07f, -0.98f, -0.34f), new Vector3(0.07f, -0.84f, 0.02f), Dark);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                Vector3 way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 side = new Vector3(-way.y, way.x, 0f) * 0.055f;
                Vector3 c = new Vector3(0f, -0.91f, -0.36f);
                m.Face(c - side, c + way * 0.18f - side, c + way * 0.18f + side, c + side, Vector3.back, Steel);
                m.Face(c - side, c + way * 0.18f - side, c + way * 0.18f + side, c + side, Vector3.forward, Steel);
            }
            m.Box(new Vector3(-0.1f, -0.12f, -0.02f), new Vector3(0.1f, 0.1f, 0.16f), Steel);
            return m;
        }

        // ----------------------------------------------------------------

        private static CityMesh New()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            return m;
        }

        private static void Floor(CityMesh m, System.Func<float, float> half, float from, float to, System.Func<float, float> y, float inset, Color32 colour)
        {
            const int parts = 10;
            for (int i = 0; i < parts; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)parts);
                float b = Mathf.Lerp(from, to, (i + 1) / (float)parts);
                float wa = Mathf.Max(0f, half(a) - inset);
                float wb = Mathf.Max(0f, half(b) - inset);
                m.Face(new Vector3(-wa, y(a), a), new Vector3(-wb, y(b), b), new Vector3(wb, y(b), b), new Vector3(wa, y(a), a), Vector3.up, colour);
            }
        }
    }
}
