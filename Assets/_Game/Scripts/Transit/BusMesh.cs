using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>The bus from boxes, with an inside. Every part is made once and shared by all buses; all of it uses the one material of the island.</summary>
    public static class BusMesh
    {
        private const float X = BusBody.HalfWidth;
        private const float Front = 4.6f;
        private const float Back = -4.4f;
        private const float Sill = 1.2f;
        private const float Head = 2.32f;
        public const float WheelRadius = 0.47f;

        private static readonly Color32 Body = new Color32(28, 128, 134, 0);
        private static readonly Color32 Band = new Color32(238, 238, 232, 0);
        private static readonly Color32 Black = new Color32(24, 26, 28, 0);
        private static readonly Color32 FloorGrey = new Color32(84, 88, 92, 0);
        private static readonly Color32 Wall = new Color32(206, 210, 206, 0);
        private static readonly Color32 Cloth = new Color32(38, 70, 118, 0);
        private static readonly Color32 Yellow = new Color32(240, 190, 40, 0);
        private static readonly Color32 Metal = new Color32(150, 154, 158, 0);

        private static Mesh shell;
        private static Mesh inside;
        private static Mesh lamps;
        private static Mesh wheel;
        private static Mesh frontDoor;
        private static Mesh middleDoor;

        public static Mesh Shell => shell != null ? shell : shell = MakeShell().ToMesh("Bus_Shell");
        public static Mesh Inside => inside != null ? inside : inside = MakeInside().ToMesh("Bus_Inside");
        public static Mesh Lamps => lamps != null ? lamps : lamps = MakeLamps().ToMesh("Bus_Lamps");
        public static Mesh Wheel => wheel != null ? wheel : wheel = MakeWheel().ToMesh("Bus_Wheel");
        public static Mesh FrontDoor => frontDoor != null ? frontDoor : frontDoor = MakeDoor(BusBody.FrontDoor).ToMesh("Bus_FrontDoor");
        public static Mesh MiddleDoor => middleDoor != null ? middleDoor : middleDoor = MakeDoor(BusBody.MiddleDoor).ToMesh("Bus_MiddleDoor");

        private static CityMesh New()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            return m;
        }

        private static void Box(CityMesh m, float x0, float x1, float y0, float y1, float z0, float z1, Color32 colour)
        {
            m.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), colour);
        }

        public static CityMesh MakeShell()
        {
            CityMesh m = New();
            Vector2 a = BusBody.MiddleDoor;
            Vector2 b = BusBody.FrontDoor;
            const float t = 0.06f;
            // The sides: under the windows, above them, and the posts between. No glass: that saves a see-through layer over the whole bus.
            Side(m, -X, -X + t, Back, Front);
            Side(m, X - t, X, Back, a.x);
            Side(m, X - t, X, a.y, b.x);
            Side(m, X - t, X, b.y, Front);
            foreach (float x in new[] { -X, X - t })
            {
                Box(m, x, x + t, Head, BusBody.Roof, Back, Front, Body);
                Box(m, x, x + t, Sill, Head, Back, Back + 0.12f, Black);
                Box(m, x, x + t, Sill, Head, Front - 0.12f, Front, Black);
            }
            foreach (float z in new[] { -2.7f, -1f, 0.9f, 2.55f })
            {
                Box(m, -X, -X + t, Sill, Head, z, z + 0.09f, Black);
            }
            foreach (float z in new[] { -2.7f, a.x - 0.09f, a.y, b.x - 0.09f, b.y })
            {
                Box(m, X - t, X, Sill, Head, z, z + 0.09f, Black);
            }
            Box(m, -X, X, 0.3f, 1.08f, Front - t, Front, Body);
            Box(m, -X, X, 1.08f, 1.14f, Front - t, Front, Band);
            Box(m, -X, X, 2.4f, BusBody.Roof, Front - t, Front, Black);
            Box(m, -X, X, 0.3f, 1.35f, Back, Back + t, Body);
            Box(m, -X, X, 2.2f, BusBody.Roof, Back, Back + t, Body);
            Box(m, -X, X, BusBody.Roof - 0.07f, BusBody.Roof, Back, Front, Band);
            Box(m, -0.8f, 0.8f, BusBody.Roof, BusBody.Roof + 0.2f, -3.4f, -0.6f, Wall);
            Box(m, -X + t, X - t, 0.26f, BusBody.Floor, Back + t, Front - t, FloorGrey);
            // Bumpers, mirrors, and dark arches for the wheels.
            Box(m, -X, X, 0.28f, 0.5f, Front, Front + 0.05f, Black);
            Box(m, -X, X, 0.28f, 0.5f, Back - 0.05f, Back, Black);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(m, s * 1.36f - 0.09f, s * 1.36f + 0.09f, 1.75f, 2.15f, Front + 0.02f, Front + 0.1f, Black);
                Box(m, Mathf.Min(s * X, s * 1.36f), Mathf.Max(s * X, s * 1.36f), 2.13f, 2.17f, Front + 0.02f, Front + 0.06f, Black);
                foreach (float z in new[] { BusBody.Spec.front, BusBody.Spec.rear })
                {
                    Box(m, s * (X + 0.004f) - 0.004f, s * (X + 0.004f) + 0.004f, 0.3f, 1.04f, z - 0.58f, z + 0.58f, Black);
                }
            }
            return m;
        }

        private static void Side(CityMesh m, float x0, float x1, float z0, float z1)
        {
            Box(m, x0, x1, 0.3f, Sill - 0.12f, z0, z1, Body);
            Box(m, x0, x1, Sill - 0.12f, Sill, z0, z1, Band);
        }

        public static CityMesh MakeInside()
        {
            CityMesh m = New();
            foreach (Vector3 seat in BusBody.Seats)
            {
                Chair(m, seat.x, seat.y, seat.z, Cloth);
            }
            Vector3 d = BusBody.Driver;
            Chair(m, d.x, d.y, d.z, Black);
            Box(m, -1.14f, -0.1f, BusBody.Floor, BusBody.Floor + 0.12f, 2.75f, 4.5f, FloorGrey);
            Box(m, -1.14f, -0.12f, BusBody.Floor, 1.5f, 2.62f, 2.68f, Wall);
            // The dashboard, the wheel and the timetable screen.
            Box(m, -1.14f, 0.9f, 0.6f, 1.16f, 4.1f, 4.52f, Black);
            Box(m, -0.15f, 0.2f, 1.16f, 1.42f, 4.02f, 4.06f, new Color32(20, 60, 84, 0));
            for (int i = 0; i < 10; i++)
            {
                float a0 = i * 36f * Mathf.Deg2Rad;
                Vector3 c = new Vector3(d.x + Mathf.Sin(a0) * 0.22f, 1.2f + Mathf.Cos(a0) * 0.1f, 3.93f + Mathf.Cos(a0) * 0.19f);
                m.Box(c - new Vector3(0.07f, 0.015f, 0.04f), c + new Vector3(0.07f, 0.015f, 0.04f), Black);
            }
            // Poles, bars and straps to hold.
            foreach (Vector2 at in BusDeck.Poles)
            {
                m.Post(new Vector3(at.x, BusBody.Floor, at.y), 0.018f, BusBody.Roof - 0.07f - BusBody.Floor, Yellow, 6, false);
            }
            // At every second row a pole on the corner of the seat, beside the aisle.
            for (int i = 1; i < BusBody.Seats.Length; i += 4)
            {
                Vector3 seat = BusBody.Seats[i];
                float x = Mathf.Sign(seat.x) * (Mathf.Abs(seat.x) - BusBody.SeatHalf + 0.02f);
                m.Post(new Vector3(x, BusBody.Floor + 1.1f, seat.z - 0.28f), 0.018f, BusBody.Roof - 1.17f - BusBody.Floor, Yellow, 6, false);
            }
            Box(m, -0.24f, -0.21f, 2.2f, 2.23f, -4.2f, 2.4f, Yellow);
            Box(m, 0.21f, 0.24f, 2.2f, 2.23f, -4.2f, 2.4f, Yellow);
            // Card readers at the doors.
            Box(m, 0.62f, 0.72f, 1.25f, 1.5f, 2.86f, 2.92f, Yellow);
            Box(m, -1.13f, -1.07f, 1.25f, 1.5f, 0.05f, 0.17f, Yellow);
            return m;
        }

        private static void Chair(CityMesh m, float x, float y, float z, Color32 cloth)
        {
            // The seat top is 0.48 above the feet, like every seat in the game.
            Box(m, x - BusBody.SeatHalf, x + BusBody.SeatHalf, y + 0.36f, y + 0.47f, z - 0.24f, z + 0.2f, cloth);
            Box(m, x - BusBody.SeatHalf, x + BusBody.SeatHalf, y + 0.47f, y + 1.12f, z - 0.32f, z - 0.24f, cloth);
            Box(m, x - 0.05f, x + 0.05f, y, y + 0.36f, z - 0.1f, z, Metal);
        }

        public static CityMesh MakeLamps()
        {
            CityMesh m = New();
            m.Kind = SurfaceKind.Lit;
            Color32 white = new Color32(255, 248, 230, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(m, s * 0.88f - 0.17f, s * 0.88f + 0.17f, 0.62f, 0.8f, Front, Front + 0.02f, white);
                Box(m, s * 1.02f - 0.1f, s * 1.02f + 0.1f, 0.7f, 1.05f, Back - 0.02f, Back, new Color32(255, 40, 30, 0));
                Box(m, s * 0.62f - 0.05f, s * 0.62f + 0.05f, BusBody.Roof - 0.1f, BusBody.Roof - 0.075f, -4f, 2.5f, white);
            }
            return m;
        }

        /// <summary>Around its own axle, for both sides.</summary>
        public static CityMesh MakeWheel()
        {
            CityMesh m = New();
            const int parts = 14;
            for (int i = 0; i < parts; i++)
            {
                float a = i * 2f * Mathf.PI / parts;
                float b = (i + 1) * 2f * Mathf.PI / parts;
                Vector3 pa = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                Vector3 pb = new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b));
                Vector3 x = new Vector3(0.13f, 0f, 0f);
                m.Face(pa * WheelRadius - x, pb * WheelRadius - x, pb * WheelRadius + x, pa * WheelRadius + x, pa + pb, Black);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Face(pa * WheelRadius + x * s, pb * WheelRadius + x * s, pb * 0.28f + x * s, pa * 0.28f + x * s, Vector3.right * s, Black);
                    m.Triangle(pa * 0.28f + x * s, pb * 0.28f + x * s, x * (s * 0.8f), Vector3.right * s, i % 2 == 0 ? Metal : Wall);
                }
            }
            return m;
        }

        /// <summary>A door in its closed place, half a hand outside the wall. It slides back along the side.</summary>
        private static CityMesh MakeDoor(Vector2 along)
        {
            CityMesh m = New();
            const float x0 = X + 0.005f;
            const float x1 = X + 0.04f;
            float middle = (along.x + along.y) * 0.5f;
            Box(m, x0, x1, 0.34f, 0.62f, along.x, along.y, Body);
            Box(m, x0, x1, 2.24f, 2.4f, along.x, along.y, Body);
            foreach (float z in new[] { along.x, middle - 0.03f, along.y - 0.06f })
            {
                Box(m, x0, x1, 0.62f, 2.24f, z, z + 0.06f, Black);
            }
            return m;
        }
    }
}
