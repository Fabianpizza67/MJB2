using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>The ambulance: a yellow van out of boxes and slopes with stripes, blue lamps and dark windows. Made once, shared by all.</summary>
    public static class AmbulanceMesh
    {
        public const float WheelRadius = 0.36f;
        public const float FrontAxle = 1.8f;
        public const float RearAxle = -1.7f;
        public const float WheelX = 0.86f;
        private const float X = 0.98f;
        private const float Front = 2.8f;
        private const float Back = -2.8f;
        private const float Floor = 0.34f;
        private const float Belt = 1.32f;
        private const float Roof = 2.36f;

        private static readonly Color32 Yellow = new Color32(246, 206, 52, 0);
        private static readonly Color32 White = new Color32(238, 238, 234, 0);
        private static readonly Color32 Blue = new Color32(34, 84, 168, 0);
        private static readonly Color32 Red = new Color32(204, 52, 42, 0);
        private static readonly Color32 Black = new Color32(24, 26, 28, 0);
        private static readonly Color32 Window = new Color32(38, 48, 56, 0);
        private static readonly Color32 Grey = new Color32(148, 152, 156, 0);

        private static Mesh shell;
        private static Mesh wheel;
        private static readonly Mesh[] Lamps = new Mesh[VehicleModelMeshes.LampGroups];

        public static Mesh Shell => shell != null ? shell : shell = MakeShell().ToMesh("Ambulance_Shell");
        public static Mesh Wheel => wheel != null ? wheel : wheel = MakeWheel().ToMesh("Ambulance_Wheel");

        public static Mesh Lamp(LampGroup group)
        {
            int g = (int)group;
            if (Lamps[g] == null)
            {
                Lamps[g] = MakeLamp(group).ToMesh("Ambulance_" + group);
            }
            return Lamps[g];
        }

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

        /// <summary>A flat shape looked at from the side (z, y), as wide as the van: hood, windscreen and nose.</summary>
        private static void Wedge(CityMesh m, float half, Vector2 lowBack, Vector2 lowFront, Vector2 highFront, Vector2 highBack, Color32 sides, Color32 slope)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                m.Face(At(s * half, lowBack), At(s * half, lowFront), At(s * half, highFront), At(s * half, highBack), new Vector3(s, 0f, 0f), sides);
            }
            Vector2 way = highFront - highBack;
            m.Face(At(-half, highBack), At(-half, highFront), At(half, highFront), At(half, highBack), new Vector3(0f, Mathf.Abs(way.x), Mathf.Abs(way.y) + 0.01f), slope);
            m.Face(At(-half, lowFront), At(-half, highFront), At(half, highFront), At(half, lowFront), Vector3.forward, sides);
        }

        private static Vector3 At(float x, Vector2 zy)
        {
            return new Vector3(x, zy.y, zy.x);
        }

        private static CityMesh MakeShell()
        {
            CityMesh m = New();
            const float cab = 1.05f;
            // The box at the back, leaving room for the rear wheels.
            Box(m, -X, X, 0.8f, Roof, Back, cab, Yellow);
            Box(m, -X, X, Floor, 0.8f, Back, RearAxle - 0.46f, Yellow);
            Box(m, -X, X, Floor, 0.8f, RearAxle + 0.46f, FrontAxle - 0.46f, Yellow);
            Box(m, -X + 0.24f, X - 0.24f, Floor, 0.8f, RearAxle - 0.46f, RearAxle + 0.46f, Black);
            Box(m, -X + 0.24f, X - 0.24f, Floor, 0.8f, FrontAxle - 0.46f, FrontAxle + 0.46f, Black);
            Box(m, -X, X, Floor, 0.8f, FrontAxle + 0.46f, Front - 0.06f, Yellow);
            // The cab: windscreen, hood and nose.
            Wedge(m, X, new Vector2(cab, 0.8f), new Vector2(2.05f, 0.8f), new Vector2(2.05f, Belt), new Vector2(cab, Roof - 0.04f), Yellow, Window);
            Wedge(m, X, new Vector2(2.05f, 0.8f), new Vector2(Front - 0.06f, 0.8f), new Vector2(Front - 0.06f, 0.98f), new Vector2(2.05f, Belt), Yellow, Yellow);
            Box(m, -X - 0.01f, X + 0.01f, Floor - 0.06f, 0.56f, Front - 0.08f, Front, Black);
            Box(m, -0.62f, 0.62f, 0.62f, 0.8f, Front - 0.07f, Front - 0.03f, Black);
            Box(m, -X - 0.01f, X + 0.01f, Floor - 0.06f, 0.52f, Back - 0.04f, Back + 0.08f, Black);
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s > 0 ? X : -X - 0.012f;
                float b = s > 0 ? X + 0.012f : -X;
                // Side windows of the cab, a white field and the slanted stripes of Dutch rescue cars.
                Box(m, a, b, Belt, 1.96f, 0.35f, cab, Window);
                Box(m, a, b, 1.7f, 1.98f, -2.3f, -0.25f, White);
                Box(m, a, b, 0.98f, 1.1f, Back + 0.05f, 1.9f, Blue);
                for (float z = Back + 0.1f; z < 1.6f; z += 0.52f)
                {
                    float y0 = 1.1f;
                    float y1 = 1.42f;
                    float x = s * (X + 0.014f);
                    m.Face(new Vector3(x, y0, z), new Vector3(x, y0, z + 0.24f), new Vector3(x, y1, z + 0.44f), new Vector3(x, y1, z + 0.2f), new Vector3(s, 0f, 0f), Red);
                }
                Box(m, a, b, 1.18f, 1.22f, 0.45f, 0.62f, Black);
                // Mirrors.
                Box(m, s > 0 ? X : -X - 0.2f, s > 0 ? X + 0.2f : -X, 1.4f, 1.68f, 1.42f, 1.52f, Black);
            }
            // The back doors.
            Box(m, -0.8f, -0.05f, 1.35f, 2f, Back - 0.012f, Back, Window);
            Box(m, 0.05f, 0.8f, 1.35f, 2f, Back - 0.012f, Back, Window);
            Box(m, -0.012f, 0.012f, 0.55f, 2.25f, Back - 0.014f, Back, Black);
            Box(m, 0.08f, 0.2f, 1.05f, 1.1f, Back - 0.04f, Back, Grey);
            for (int i = 0; i < 6; i++)
            {
                Box(m, -0.9f + i * 0.31f, -0.75f + i * 0.31f, 0.58f, 0.92f, Back - 0.012f, Back, Red);
            }
            // The bar for the blue lamps and a hatch on the roof.
            Box(m, -0.72f, 0.72f, Roof, Roof + 0.05f, 0.55f, 0.85f, Black);
            Box(m, -0.72f, 0.72f, Roof, Roof + 0.05f, Back + 0.1f, Back + 0.3f, Black);
            Box(m, -0.35f, 0.35f, Roof, Roof + 0.06f, -1.5f, -0.8f, Grey);
            // A first aid cross on both sides (green and white: nobody's emblem).
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s > 0 ? X + 0.012f : -X - 0.024f;
                float b = a + 0.012f;
                Color32 green = new Color32(36, 136, 84, 0);
                Box(m, a, b, 1.75f, 1.93f, -0.66f, -0.6f, green);
                Box(m, a, b, 1.81f, 1.87f, -0.72f, -0.54f, green);
            }
            return m;
        }

        private static CityMesh MakeWheel()
        {
            CityMesh m = New();
            const int n = 14;
            const float half = 0.11f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float b = (i + 1) * Mathf.PI * 2f / n;
                Vector3 p = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                Vector3 q = new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b));
                Vector3 wide = new Vector3(half, 0f, 0f);
                m.Face(p * WheelRadius - wide, q * WheelRadius - wide, q * WheelRadius + wide, p * WheelRadius + wide, p + q, Black);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Face(p * WheelRadius + wide * s, q * WheelRadius + wide * s, q * 0.22f + wide * s, p * 0.22f + wide * s, new Vector3(s, 0f, 0f), Black);
                    m.Face(p * 0.22f + wide * (s * 0.8f), q * 0.22f + wide * (s * 0.8f), q * 0.04f + wide * (s * 0.8f), p * 0.04f + wide * (s * 0.8f), new Vector3(s, 0f, 0f), i % 2 == 0 ? Grey : White);
                }
            }
            return m;
        }

        private static CityMesh MakeLamp(LampGroup group)
        {
            CityMesh m = New();
            Color32 c = White;
            switch (group)
            {
                case LampGroup.Head:
                    Box(m, -0.92f, -0.66f, 0.66f, 0.84f, Front - 0.07f, Front - 0.04f, c);
                    Box(m, 0.66f, 0.92f, 0.66f, 0.84f, Front - 0.07f, Front - 0.04f, c);
                    break;
                case LampGroup.Tail:
                    Box(m, -0.96f, -0.86f, 0.95f, 1.15f, Back - 0.03f, Back, c);
                    Box(m, 0.86f, 0.96f, 0.95f, 1.15f, Back - 0.03f, Back, c);
                    break;
                case LampGroup.Brake:
                    Box(m, -0.96f, -0.86f, 1.16f, 1.3f, Back - 0.03f, Back, c);
                    Box(m, 0.86f, 0.96f, 1.16f, 1.3f, Back - 0.03f, Back, c);
                    break;
                case LampGroup.Reverse:
                    Box(m, -0.96f, -0.86f, 0.86f, 0.94f, Back - 0.03f, Back, c);
                    break;
                case LampGroup.IndicatorLeft:
                    Box(m, -0.96f, -0.86f, 1.31f, 1.4f, Back - 0.03f, Back, c);
                    Box(m, -0.96f, -0.86f, 0.85f, 0.92f, Front - 0.07f, Front - 0.03f, c);
                    break;
                case LampGroup.IndicatorRight:
                    Box(m, 0.86f, 0.96f, 1.31f, 1.4f, Back - 0.03f, Back, c);
                    Box(m, 0.86f, 0.96f, 0.85f, 0.92f, Front - 0.07f, Front - 0.03f, c);
                    break;
                case LampGroup.BeaconLeft:
                    Box(m, -0.7f, -0.2f, Roof + 0.05f, Roof + 0.17f, 0.58f, 0.82f, c);
                    Box(m, -0.7f, -0.3f, Roof + 0.05f, Roof + 0.15f, Back + 0.12f, Back + 0.28f, c);
                    break;
                default:
                    Box(m, 0.2f, 0.7f, Roof + 0.05f, Roof + 0.17f, 0.58f, 0.82f, c);
                    Box(m, 0.3f, 0.7f, Roof + 0.05f, Roof + 0.15f, Back + 0.12f, Back + 0.28f, c);
                    break;
            }
            return m;
        }
    }
}
