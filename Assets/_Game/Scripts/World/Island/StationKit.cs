using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>A petrol station of the town: a roof on four posts, pumps, chargers, a booth and a sign at the road. At a car park only the chargers. Any thread.</summary>
    public static class StationKit
    {
        private static readonly Color32 White = new Color32(236, 236, 230, 0);
        private static readonly Color32 Blue = new Color32(30, 78, 128, 0);
        private static readonly Color32 Green = new Color32(58, 132, 82, 0);
        private static readonly Color32 Steel = new Color32(150, 154, 158, 0);
        private static readonly Color32 Dark = new Color32(42, 46, 52, 0);
        private static readonly Color32 Kerb = new Color32(178, 176, 168, 0);
        private static readonly Color32 Glow = new Color32(255, 246, 224, 0);
        private static readonly Color32 Letters = new Color32(255, 255, 255, 255);

        private const float RoofLow = 4.3f;
        private const float RoofTop = 4.85f;

        /// <summary>The ground under the roof in the station's own space (x, z), and how high the roof is.</summary>
        public static Rect RoofArea => Rect.MinMaxRect(-7.4f, -12.2f, 7.4f, -2.8f);
        public static float RoofHeight => RoofLow;

        /// <summary>Where the light under the roof comes from, on one side of the pumps.</summary>
        public static Vector3 LampLight(FillingStation s, float side)
        {
            return new Vector3(s.x, 0f, s.z) + Quaternion.Euler(0f, s.yaw, 0f) * new Vector3(side * 3.6f, RoofLow - 0.5f, -7.5f + side * 2.4f);
        }

        public static void Build(CityMesh m, FillingStation s)
        {
            if (s.HasRoof)
            {
                m.Place(new Vector3(s.x, 0.03f, s.z), s.yaw);
                Roof(m);
                Booth(m, s);
                Sign(m);
            }
            for (int i = 0; i < s.Posts; i++)
            {
                m.Place(s.PostAt(i), s.PostYaw(i));
                if (s.IsCharger(i))
                {
                    Charger(m);
                }
                else
                {
                    Pump(m, i + 1);
                }
            }
        }

        // Own space: x along the road, z negative away from it, like a building.
        private static void Roof(CityMesh m)
        {
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-7.4f, RoofLow, -12.2f), new Vector3(7.4f, RoofTop, -2.8f), White);
            m.Box(new Vector3(-7.45f, RoofLow + 0.12f, -12.25f), new Vector3(7.45f, RoofTop - 0.12f, -2.75f), Blue, false, Faces.Top | Faces.Bottom);
            for (int side = -1; side <= 1; side += 2)
            {
                // The posts stand on the island of the pumps, out of the way of cars.
                Vector3 at = new Vector3(side * 5.6f, 0f, -7.5f);
                m.Box(at + new Vector3(-0.16f, 0f, -0.16f), at + new Vector3(0.16f, RoofLow, 0.16f), Steel, true, Faces.Top | Faces.Bottom);
            }
            m.Box(new Vector3(-6.3f, 0f, -7.95f), new Vector3(6.3f, 0.12f, -7.05f), Kerb, true, Faces.Bottom);
            m.Kind = SurfaceKind.Lamp;
            for (int i = 0; i < 6; i++)
            {
                float x = -4.6f + i % 3 * 4.6f;
                float z = i < 3 ? -4.9f : -10.1f;
                m.Box(new Vector3(x - 0.6f, RoofLow - 0.05f, z - 0.16f), new Vector3(x + 0.6f, RoofLow, z + 0.16f), Glow, false, Faces.Top);
            }
            m.Kind = SurfaceKind.Plain;
            m.Text("Petrol", new Vector3(0f, (RoofLow + RoofTop) * 0.5f, -2.73f), 0f, new Vector2(2.6f, 0.26f), Letters);
        }

        private static void Booth(CityMesh m, FillingStation s)
        {
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-3.2f, 0f, -16.6f), new Vector3(3.2f, 2.9f, -14f), White, true, Faces.Bottom);
            m.Box(new Vector3(-3.35f, 2.8f, -16.7f), new Vector3(3.35f, 3.05f, -13.8f), Blue);
            m.Box(new Vector3(-3.22f, 0f, -14.02f), new Vector3(3.22f, 0.35f, -13.97f), Dark, false, Faces.Back | Faces.Bottom);
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(-2.6f, 0.95f, -14.01f), new Vector3(0.6f, 2.3f, -13.96f), new Color32(150, 178, 186, 0), false, Faces.Back);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(1.2f, 0f, -14.01f), new Vector3(2.2f, 2.2f, -13.94f), Dark, false, Faces.Back | Faces.Bottom);
            m.Text("Pay at the pump", new Vector3(-1f, 2.55f, -13.95f), 0f, new Vector2(2.6f, 0.2f), new Color32(40, 52, 66, 255));
            HomeBuilder.NumberPlate(m, new Vector3(2.7f, 1.75f, -14f), s.number);
        }

        private static void Sign(CityMesh m)
        {
            m.Kind = SurfaceKind.Plain;
            Vector3 at = new Vector3(0f, 0f, -0.7f);
            m.Box(at + new Vector3(-0.75f, 0f, -0.12f), at + new Vector3(0.75f, 3.2f, 0.12f), Blue, true, Faces.Bottom);
            m.Box(at + new Vector3(-0.77f, 2.0f, -0.13f), at + new Vector3(0.77f, 2.05f, 0.13f), White, false, Faces.Top | Faces.Bottom);
            // Read from the road, where cars come from both sides: the letters are on the front and on the back.
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? 0.135f : -0.135f;
                float turn = side == 0 ? 0f : 180f;
                m.Text("Petrol", at + new Vector3(0f, 2.65f, z), turn, new Vector2(1.3f, 0.34f), Letters);
                m.Text("Charging", at + new Vector3(0f, 1.6f, z), turn, new Vector2(1.3f, 0.26f), Letters);
            }
        }

        private static void Pump(CityMesh m, int number)
        {
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-0.42f, 0.1f, -0.27f), new Vector3(0.42f, 1.75f, 0.27f), White, false, Faces.Bottom);
            m.Box(new Vector3(-0.44f, 1.72f, -0.29f), new Vector3(0.44f, 1.95f, 0.29f), Blue);
            m.Solid(new Vector3(-0.44f, 0f, -0.29f), new Vector3(0.44f, 1.95f, 0.29f));
            for (int side = -1; side <= 1; side += 2)
            {
                Faces hide = side > 0 ? Faces.Back : Faces.Front;
                float a = side > 0 ? 0.27f : -0.3f;
                m.Kind = SurfaceKind.Lit;
                m.Box(new Vector3(-0.3f, 1.25f, a), new Vector3(0.3f, 1.55f, a + 0.03f), new Color32(120, 170, 150, 0), false, hide);
                m.Kind = SurfaceKind.Plain;
                m.Box(new Vector3(0.12f, 0.75f, a), new Vector3(0.32f, 1.1f, a + 0.03f), Dark, false, hide);
                m.Box(new Vector3(0.17f, 0.8f, side * 0.36f - 0.06f), new Vector3(0.24f, 1.05f, side * 0.36f + 0.06f), Green);
                m.Text(number.ToString(), new Vector3(-0.2f, 0.92f, side * 0.305f), side > 0 ? 0f : 180f, new Vector2(0.25f, 0.25f), new Color32(40, 52, 66, 255));
            }
        }

        private static void Charger(CityMesh m)
        {
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-0.24f, 0f, -0.16f), new Vector3(0.24f, 1.6f, 0.16f), White, false, Faces.Bottom);
            m.Box(new Vector3(-0.25f, 1.45f, -0.17f), new Vector3(0.25f, 1.68f, 0.17f), Green);
            m.Box(new Vector3(-0.09f, 0.75f, 0.16f), new Vector3(0.09f, 0.95f, 0.24f), Dark, false, Faces.Back);
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(-0.15f, 1.1f, 0.16f), new Vector3(0.15f, 1.32f, 0.175f), new Color32(120, 190, 150, 0), false, Faces.Back);
            m.Kind = SurfaceKind.Plain;
            m.Solid(new Vector3(-0.25f, 0f, -0.17f), new Vector3(0.25f, 1.68f, 0.17f));
        }
    }
}
