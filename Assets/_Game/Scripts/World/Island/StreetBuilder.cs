using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>Trees, lamps, bins, bike racks, parking bays and street signs. Runs on any thread.</summary>
    public static class StreetBuilder
    {
        private static readonly Color32 Trunk = new Color32(92, 70, 52, 0);
        private static readonly Color32 Metal = new Color32(58, 66, 64, 0);
        private static readonly Color32 SignBlue = new Color32(24, 66, 140, 0);

        public static void Tree(CityMesh m, float x, float z, float size, int seed)
        {
            m.Place(new Vector3(x, 0.1f, z), seed * 47 % 360);
            m.Kind = SurfaceKind.Plain;
            m.Post(Vector3.zero, 0.14f * size, 2.4f * size, Trunk, 5, false);
            m.Place(new Vector3(x, 0.1f, z), 0f);
            m.Solid(new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 2.6f * size, 0.2f));
            Color32 leaf = seed % 3 == 0 ? new Color32(98, 142, 62, 0) : seed % 3 == 1 ? new Color32(80, 126, 58, 0) : new Color32(120, 152, 70, 0);
            Color32 dark = new Color32((byte)(leaf.r * 0.82f), (byte)(leaf.g * 0.82f), (byte)(leaf.b * 0.82f), 0);
            Blob(m, new Vector3(0f, 3.5f * size, 0f), 1.55f * size, dark);
            Blob(m, new Vector3(0.45f * size, 4.6f * size, 0.2f * size), 1.15f * size, leaf);
        }

        /// <summary>A ball of leaves with few corners.</summary>
        private static void Blob(CityMesh m, Vector3 centre, float r, Color32 colour)
        {
            const int sides = 6;
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                float b = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 da = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 db = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                Vector3 outward = da + db;
                Vector3 low = Vector3.down * r * 0.45f;
                Vector3 high = Vector3.up * r * 0.5f;
                m.Face(centre + da * r + low, centre + db * r + low, centre + db * r * 0.85f + high, centre + da * r * 0.85f + high, outward, colour);
                m.Triangle(centre + da * r * 0.85f + high, centre + db * r * 0.85f + high, centre + Vector3.up * r, outward + Vector3.up, colour);
                m.Triangle(centre + da * r + low, centre + db * r + low, centre + Vector3.down * r * 0.85f, outward + Vector3.down, colour);
            }
        }

        /// <summary>A street lamp; <paramref name="yaw"/> is the way from the road to the lamp.</summary>
        public static void Lamp(CityMesh m, float x, float z, float yaw)
        {
            m.Place(new Vector3(x, MapLayout.SidewalkTop, z), yaw);
            m.Kind = SurfaceKind.Plain;
            m.Post(Vector3.zero, 0.09f, 0.7f, Metal, 6);
            m.Post(Vector3.zero, 0.05f, 4.4f, Metal, 5, false);
            m.Solid(new Vector3(-0.1f, 0f, -0.1f), new Vector3(0.1f, 4.4f, 0.1f));
            m.Box(new Vector3(-0.04f, 4.35f, -0.75f), new Vector3(0.04f, 4.43f, 0.04f), Metal);
            m.Box(new Vector3(-0.2f, 4.38f, -1.0f), new Vector3(0.2f, 4.5f, -0.55f), Metal, false, Faces.Bottom);
            m.Kind = SurfaceKind.Lamp;
            m.Box(new Vector3(-0.16f, 4.26f, -0.95f), new Vector3(0.16f, 4.38f, -0.6f), new Color32(250, 236, 206, 0), false, Faces.Top);
            m.Kind = SurfaceKind.Plain;
        }

        /// <summary>Where the light of a lamp hangs (for the pool of real lights).</summary>
        public static Vector3 LampLight(float x, float z, float yaw)
        {
            return new Vector3(x, MapLayout.SidewalkTop + 4.05f, z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -0.78f);
        }

        public static void Bin(CityMesh m, float x, float z)
        {
            m.Place(new Vector3(x, MapLayout.SidewalkTop, z), 0f);
            m.Kind = SurfaceKind.Plain;
            m.Post(new Vector3(0f, 0.12f, 0f), 0.24f, 0.75f, new Color32(48, 88, 62, 0), 7);
            m.Post(new Vector3(0f, 0.87f, 0f), 0.27f, 0.08f, Metal, 7);
            m.Post(Vector3.zero, 0.07f, 0.14f, Metal, 4, false);
            m.Solid(new Vector3(-0.22f, 0f, -0.22f), new Vector3(0.22f, 0.95f, 0.22f));
        }

        /// <summary>A rack with a few bikes in it.</summary>
        public static void Rack(CityMesh m, float x, float z, float yaw, int seed)
        {
            m.Place(new Vector3(x, MapLayout.SidewalkTop, z), yaw);
            System.Random random = new System.Random(seed);
            m.Kind = SurfaceKind.Plain;
            for (int i = 0; i < 6; i++)
            {
                float at = -1.75f + i * 0.7f;
                m.Box(new Vector3(at - 0.02f, 0f, -0.35f), new Vector3(at + 0.02f, 0.7f, -0.31f), Metal);
                m.Box(new Vector3(at - 0.02f, 0f, 0.31f), new Vector3(at + 0.02f, 0.7f, 0.35f), Metal);
                m.Box(new Vector3(at - 0.02f, 0.68f, -0.35f), new Vector3(at + 0.02f, 0.72f, 0.35f), Metal);
                if (random.Next(3) > 0)
                {
                    Color32 paint = random.Next(3) == 0 ? new Color32(36, 40, 46, 0) : random.Next(2) == 0 ? new Color32(40, 92, 120, 0) : new Color32(150, 44, 40, 0);
                    Bike(m, at + 0.14f, paint);
                }
            }
            m.Solid(new Vector3(-1.95f, 0f, -0.75f), new Vector3(2.05f, 0.95f, 0.75f));
        }

        private static void Bike(CityMesh m, float x, Color32 paint)
        {
            Color32 rubber = new Color32(30, 30, 32, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                float cz = s * 0.52f;
                const int sides = 8;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * 2f * Mathf.PI / sides;
                    float b = (i + 1) * 2f * Mathf.PI / sides;
                    Vector3 pa = new Vector3(x, 0.34f + 0.34f * Mathf.Sin(a), cz + 0.34f * Mathf.Cos(a));
                    Vector3 pb = new Vector3(x, 0.34f + 0.34f * Mathf.Sin(b), cz + 0.34f * Mathf.Cos(b));
                    Vector3 middle = new Vector3(x, 0.34f, cz);
                    Vector3 ia = Vector3.Lerp(pa, middle, 0.16f);
                    Vector3 ib = Vector3.Lerp(pb, middle, 0.16f);
                    m.Face(pa, pb, ib, ia, Vector3.right, rubber);
                    m.Face(pa, pb, ib, ia, Vector3.left, rubber);
                }
            }
            m.Box(new Vector3(x - 0.02f, 0.72f, -0.28f), new Vector3(x + 0.02f, 0.76f, 0.4f), paint);
            m.Box(new Vector3(x - 0.02f, 0.32f, -0.3f), new Vector3(x + 0.02f, 0.92f, -0.25f), paint);
            m.Box(new Vector3(x - 0.02f, 0.34f, 0.4f), new Vector3(x + 0.02f, 1.02f, 0.45f), paint);
            m.Box(new Vector3(x - 0.02f, 0.31f, -0.52f), new Vector3(x + 0.02f, 0.35f, 0.1f), paint);
            m.Box(new Vector3(x - 0.07f, 0.92f, -0.4f), new Vector3(x + 0.07f, 0.98f, -0.16f), rubber);
            m.Box(new Vector3(x - 0.27f, 1.0f, 0.36f), new Vector3(x + 0.27f, 1.04f, 0.4f), Metal);
        }

        /// <summary>White lines around a parking bay on the road.</summary>
        public static void Bay(CityMesh m, float x, float z, float yaw)
        {
            m.Place(new Vector3(x, MapLayout.RoadTop + 0.006f, z), yaw - 90f);
            m.Kind = SurfaceKind.Plain;
            Color32 paint = new Color32(216, 214, 206, 0);
            const float length = 2.7f;
            const float half = 1.05f;
            m.Face(new Vector3(-length, 0f, -half), new Vector3(-length + 0.1f, 0f, -half), new Vector3(-length + 0.1f, 0f, half), new Vector3(-length, 0f, half), Vector3.up, paint);
            m.Face(new Vector3(length - 0.1f, 0f, -half), new Vector3(length, 0f, -half), new Vector3(length, 0f, half), new Vector3(length - 0.1f, 0f, half), Vector3.up, paint);
        }

        /// <summary>A Dutch street sign: white letters on a blue plate with a white edge, readable from both sides, on a grey post.</summary>
        public static void Sign(CityMesh m, StreetSign s, string district)
        {
            m.Place(new Vector3(s.x, 0f, s.z), s.yaw);
            m.Kind = SurfaceKind.Plain;
            float w = Mathf.Clamp(0.1f * s.street.Length + 0.25f, 0.8f, 2.1f) * 0.5f;
            m.Post(Vector3.zero, 0.035f, 2.33f, new Color32(150, 154, 158, 0), 5);
            m.Solid(new Vector3(-0.05f, 0f, -0.05f), new Vector3(0.05f, 2.75f, 0.05f));
            m.Box(new Vector3(-w - 0.025f, 2.325f, -0.012f), new Vector3(w + 0.025f, 2.725f, 0.012f), HomeBuilder.White);
            m.Box(new Vector3(-w, 2.35f, -0.018f), new Vector3(w, 2.70f, 0.018f), SignBlue);
            Color32 white = new Color32(255, 255, 255, 255);
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? 0.024f : -0.024f;
                float turn = side == 0 ? 0f : 180f;
                m.Text(s.street, new Vector3(0f, 2.565f, z), turn, new Vector2(2f * w - 0.12f, 0.2f), white);
                m.Text(district, new Vector3(0f, 2.41f, z), turn, new Vector2(2f * w - 0.12f, 0.09f), white);
            }
        }
    }
}
