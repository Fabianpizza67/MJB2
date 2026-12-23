using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>Bikes made from code. One mesh for every kind and colour and one for the pedals, shared by all bikes like that.</summary>
    public static class BikeMesh
    {
        public const float SaddleY = 0.93f;
        public const float SaddleZ = -0.2f;
        public const float RackY = 0.76f;
        public const float RackZ = -0.62f;
        public const float WheelRadius = 0.34f;
        public const float PedalRadius = 0.16f;
        public static readonly Vector3 Crank = new Vector3(0f, 0.3f, 0.02f);

        private static readonly Color32 Rubber = new Color32(30, 30, 32, 0);
        private static readonly Color32 Metal = new Color32(158, 162, 166, 0);
        private static readonly Color32 Leather = new Color32(82, 56, 38, 0);
        private static readonly Color32 Wicker = new Color32(158, 120, 76, 0);
        private static readonly Color32 Dark = new Color32(38, 40, 44, 0);
        private static readonly Color32 White = new Color32(236, 236, 226, 0);
        private static readonly Color32 RedLamp = new Color32(176, 28, 24, 0);
        private static readonly Mesh[] Made = new Mesh[BikeSpec.All.Length * 8];
        private static Mesh pedals;
        private static Mesh lamps;

        public static Mesh Of(BikeSpec spec, int paint)
        {
            int key = BikeSpec.IndexOf(spec.id) * 8 + Mathf.Clamp(paint, 0, BikePaints.Colours.Length - 1);
            if (Made[key] == null)
            {
                Made[key] = Build(spec, spec.id == BikeSpec.Rental ? BikePaints.RentalColour : BikePaints.Colours[key % 8]).ToMesh("Bike_" + spec.id);
            }
            return Made[key];
        }

        private static CityMesh New()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            return m;
        }

        public static CityMesh Build(BikeSpec spec, Color32 paint)
        {
            CityMesh m = New();
            Vector3 back = new Vector3(0f, WheelRadius, -0.55f);
            Vector3 front = new Vector3(0f, WheelRadius, 0.55f);
            Wheel(m, back);
            Wheel(m, front);
            Vector3 saddle = new Vector3(0f, SaddleY - 0.06f, SaddleZ);
            Vector3 head = new Vector3(0f, 0.86f, 0.36f);
            Vector3 neck = new Vector3(0f, 0.62f, 0.42f);
            // The frame: a low step-through one, or a high bar for the sports bike.
            Tube(m, Crank, saddle, 0.018f, paint);
            Tube(m, Crank, neck, 0.02f, paint);
            Tube(m, spec.sporty ? new Vector3(0f, 0.8f, SaddleZ + 0.02f) : new Vector3(0f, 0.5f, -0.06f), head, 0.017f, paint);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 side = new Vector3(s * 0.045f, 0f, 0f);
                Tube(m, Crank + side, back + side, 0.01f, paint);
                Tube(m, saddle + side * 0.4f - Vector3.up * 0.1f, back + side, 0.01f, paint);
                Tube(m, neck + side * 0.6f, front + side, 0.012f, Metal);
                Tube(m, back + side * 1.6f, new Vector3(s * 0.07f, RackY - 0.02f, RackZ), 0.007f, Metal);
            }
            Tube(m, neck, head + new Vector3(0f, 0.14f, -0.05f), 0.016f, Metal);
            // Handlebars.
            float high = spec.sporty ? 0.97f : 1.06f;
            float reach = spec.sporty ? 0.36f : 0.16f;
            for (int s = -1; s <= 1; s += 2)
            {
                Tube(m, new Vector3(0f, high - 0.04f, 0.31f), new Vector3(s * 0.27f, high, reach + 0.1f), 0.012f, Metal);
                Tube(m, new Vector3(s * 0.27f, high, reach + 0.1f), new Vector3(s * 0.29f, high, reach - 0.05f), 0.017f, Dark);
            }
            m.Box(new Vector3(0.12f, high, 0.24f), new Vector3(0.17f, high + 0.045f, 0.29f), Metal);
            // Saddle, rack, mudguards, chain guard, stand.
            m.Box(new Vector3(-0.08f, SaddleY - 0.06f, SaddleZ - 0.13f), new Vector3(0.08f, SaddleY, SaddleZ + 0.02f), spec.sporty ? Dark : Leather);
            m.Box(new Vector3(-0.035f, SaddleY - 0.055f, SaddleZ + 0.02f), new Vector3(0.035f, SaddleY - 0.005f, SaddleZ + 0.14f), spec.sporty ? Dark : Leather);
            m.Box(new Vector3(-0.07f, RackY - 0.025f, RackZ - 0.2f), new Vector3(0.07f, RackY, RackZ + 0.24f), Dark);
            m.Box(new Vector3(0.05f, 0.27f, -0.5f), new Vector3(0.07f, 0.38f, 0.08f), spec.id == BikeSpec.Rental ? White : Dark);
            Guard(m, back, paint);
            Guard(m, front, paint);
            Tube(m, new Vector3(-0.05f, 0.27f, -0.16f), new Vector3(-0.19f, 0.01f, -0.24f), 0.01f, Metal);
            m.Box(new Vector3(-0.045f, 0.8f, 0.42f), new Vector3(0.045f, 0.89f, 0.5f), Dark);
            m.Box(new Vector3(-0.035f, 0.66f, RackZ - 0.23f), new Vector3(0.035f, 0.71f, RackZ - 0.2f), RedLamp);
            if (spec.basket)
            {
                Basket(m, spec.id == BikeSpec.Rental ? Dark : Wicker);
            }
            if (spec.battery)
            {
                m.Box(new Vector3(-0.045f, 0.36f, 0.08f), new Vector3(0.045f, 0.56f, 0.2f), Dark);
                m.Box(new Vector3(-0.06f, WheelRadius - 0.06f, 0.49f), new Vector3(0.06f, WheelRadius + 0.06f, 0.61f), Dark);
            }
            return m;
        }

        private static void Basket(CityMesh m, Color32 colour)
        {
            const float y0 = 0.84f;
            const float y1 = 1.03f;
            m.Box(new Vector3(-0.17f, y0, 0.52f), new Vector3(0.17f, y0 + 0.015f, 0.76f), colour);
            m.Box(new Vector3(-0.17f, y0, 0.52f), new Vector3(0.17f, y1, 0.535f), colour);
            m.Box(new Vector3(-0.17f, y0, 0.745f), new Vector3(0.17f, y1, 0.76f), colour);
            m.Box(new Vector3(-0.17f, y0, 0.52f), new Vector3(-0.155f, y1, 0.76f), colour);
            m.Box(new Vector3(0.155f, y0, 0.52f), new Vector3(0.17f, y1, 0.76f), colour);
        }

        private static void Wheel(CityMesh m, Vector3 middle)
        {
            const int parts = 12;
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = Round(middle, i * 360f / parts, WheelRadius);
                Vector3 b = Round(middle, (i + 1) * 360f / parts, WheelRadius);
                Vector3 ai = Round(middle, i * 360f / parts, WheelRadius - 0.045f);
                Vector3 bi = Round(middle, (i + 1) * 360f / parts, WheelRadius - 0.045f);
                Vector3 x = new Vector3(0.018f, 0f, 0f);
                Vector3 outward = (a + b) * 0.5f - middle;
                m.Face(a - x, b - x, b + x, a + x, outward, Rubber);
                m.Face(ai - x, bi - x, bi + x, ai + x, -outward, Metal);
                m.Face(a + x, b + x, bi + x, ai + x, Vector3.right, Rubber);
                m.Face(a - x, b - x, bi - x, ai - x, Vector3.left, Rubber);
            }
            for (int i = 0; i < 4; i++)
            {
                Tube(m, Round(middle, i * 45f, WheelRadius - 0.04f), Round(middle, i * 45f + 180f, WheelRadius - 0.04f), 0.003f, Metal);
            }
        }

        private static void Guard(CityMesh m, Vector3 middle, Color32 paint)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = Round(middle, -80f + i * 35f, WheelRadius + 0.03f);
                Vector3 b = Round(middle, -45f + i * 35f, WheelRadius + 0.03f);
                Vector3 x = new Vector3(0.03f, 0f, 0f);
                m.Face(a - x, b - x, b + x, a + x, a - middle, paint);
                m.Face(a - x, b - x, b + x, a + x, middle - a, paint);
            }
        }

        /// <summary>A point on a circle: 0 is the top, 90 the front.</summary>
        private static Vector3 Round(Vector3 middle, float degrees, float radius)
        {
            float a = degrees * Mathf.Deg2Rad;
            return middle + new Vector3(0f, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
        }

        public static void Tube(CityMesh m, Vector3 a, Vector3 b, float half, Color32 colour)
        {
            Vector3 along = (b - a).normalized;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up).normalized * half;
            Vector3 up = Vector3.Cross(side, along).normalized * half;
            m.Face(a + up - side, b + up - side, b + up + side, a + up + side, up, colour);
            m.Face(a - up - side, b - up - side, b - up + side, a - up + side, -up, colour);
            m.Face(a - up + side, b - up + side, b + up + side, a + up + side, side, colour);
            m.Face(a - up - side, b - up - side, b + up - side, a + up - side, -side, colour);
        }

        /// <summary>Cranks and pedals around their own axle, the right one down.</summary>
        public static Mesh Pedals
        {
            get
            {
                if (pedals == null)
                {
                    CityMesh m = New();
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 end = new Vector3(s * 0.09f, -s * PedalRadius, 0f);
                        Tube(m, new Vector3(s * 0.08f, 0f, 0f), end, 0.012f, Metal);
                        m.Box(end + new Vector3(s > 0 ? 0f : -0.1f, -0.012f, -0.04f), end + new Vector3(s > 0 ? 0.1f : 0f, 0.012f, 0.04f), Dark);
                    }
                    pedals = m.ToMesh("Bike_Pedals");
                }
                return pedals;
            }
        }

        /// <summary>The two lamps when they shine.</summary>
        public static Mesh Lamps
        {
            get
            {
                if (lamps == null)
                {
                    CityMesh m = New();
                    m.Kind = SurfaceKind.Lit;
                    m.Box(new Vector3(-0.04f, 0.805f, 0.5f), new Vector3(0.04f, 0.885f, 0.51f), White);
                    m.Box(new Vector3(-0.036f, 0.655f, RackZ - 0.24f), new Vector3(0.036f, 0.715f, RackZ - 0.23f), new Color32(255, 40, 30, 0));
                    lamps = m.ToMesh("Bike_Lamps");
                }
                return lamps;
            }
        }
    }
}
