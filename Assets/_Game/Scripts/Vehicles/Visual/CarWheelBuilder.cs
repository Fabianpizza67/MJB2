using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Wheels made by code. The axle is the X axis and the side with the rim points to +X. Close by on High the spokes have depth and the
    /// brakes are seen between them; simple wheels have flat spokes on a dark rim; far wheels are part of the body and do not turn.
    /// </summary>
    public static class CarWheelBuilder
    {
        private static readonly Color32 Tyre = new Color32(24, 24, 25, 12);
        private static readonly Color32 Wall = new Color32(31, 31, 32, 20);
        private static readonly Color32 Hollow = new Color32(14, 14, 15, 10);
        private static readonly Color32 Alloy = new Color32(172, 175, 180, 210);
        private static readonly Color32 Steel = new Color32(142, 145, 149, 120);
        private static readonly Color32 DarkAlloy = new Color32(66, 68, 73, 200);
        private static readonly Color32 Disc = new Color32(120, 122, 126, 170);
        private static readonly Color32 Caliper = new Color32(70, 72, 76, 140);
        private static readonly Color32 SportCaliper = new Color32(176, 30, 24, 210);
        private const int FarSides = 8;

        private static float RimRadius(VehicleStyle s)
        {
            return s.wheelRadius * (s.shape == VehicleShape.Coupe ? 0.76f : s.shape == VehicleShape.Hatchback ? 0.66f : 0.71f);
        }

        public static void Wheel(CarMeshBuilder b, VehicleStyle s, RimKind kind, CarDetail detail)
        {
            bool high = detail == CarDetail.High;
            int sides = high ? 28 : 14;
            float r = s.wheelRadius;
            float h = s.wheelWidth * 0.5f;
            float shoulder = CarBodyShape.TyreShoulder;
            float rim = RimRadius(s);
            Color32 face = kind == RimKind.Cover ? Steel : s.shape == VehicleShape.Coupe || s.shape == VehicleShape.Suv ? DarkAlloy : Alloy;

            Band(b, -h + shoulder, r, h - shoulder, r, sides, Tyre, 0f, 1f);
            Band(b, h - shoulder, r, h, r - shoulder, sides, Tyre, 1f, 1f);
            Band(b, h, r - shoulder, h - 0.006f, rim, sides, Wall, 1f, 0f);
            Band(b, -h + shoulder, r, -h, r - shoulder, sides, Tyre, -1f, 1f);
            Plate(b, -h, r - shoulder, sides, Hollow, -1f);
            if (high)
            {
                Band(b, h - 0.006f, rim, h - 0.01f, rim - 0.012f, sides, face, 1f, 0f);
                Band(b, h - 0.01f, rim - 0.012f, -h + 0.03f, rim - 0.03f, sides, Hollow, 0f, -1f);
                Plate(b, -h + 0.03f, rim - 0.03f, sides, Hollow, 1f);
            }
            else
            {
                Plate(b, h - 0.03f, rim + 0.004f, sides, Hollow, 1f);
            }
            Spokes(b, kind, rim - 0.006f, h - 0.012f, high, face);
            Plate(b, h - 0.016f, rim * 0.24f, high ? 12 : 6, face, 1f);
            if (high)
            {
                Plate(b, h - 0.013f, rim * 0.13f, 10, DarkAlloy, 1f);
            }
            b.Smooth(0, 32f);
        }

        private static void Spokes(CarMeshBuilder b, RimKind kind, float rim, float x, bool high, Color32 colour)
        {
            int count;
            float atHub;
            float atRim;
            switch (kind)
            {
                case RimKind.Cover: count = high ? 12 : 8; atHub = 0.1f; atRim = high ? 0.36f : 0.56f; break;
                case RimKind.DoubleSpoke: count = 10; atHub = 0.12f; atRim = 0.1f; break;
                case RimKind.Aero: count = 5; atHub = 0.3f; atRim = 0.96f; break;
                case RimKind.TenSpoke: count = 10; atHub = 0.1f; atRim = 0.13f; break;
                default: count = 5; atHub = 0.26f; atRim = 0.3f; break;
            }
            float hub = rim * 0.18f;
            float dish = high ? 0.016f : 0f;
            for (int i = 0; i < count; i++)
            {
                float step = Mathf.PI * 2f / count;
                float angle = i * step;
                float lean = 0f;
                if (kind == RimKind.DoubleSpoke)
                {
                    // Pairs: two thin ones that start together and stand apart at the rim.
                    float pair = Mathf.PI * 2f / 5f;
                    angle = i / 2 * pair;
                    lean = (i & 1) == 0 ? -0.2f : 0.2f;
                }
                Vector3 a = Spot(x - dish, hub, angle + lean * 0.4f, -atHub * rim * 0.5f);
                Vector3 d = Spot(x - dish, hub, angle + lean * 0.4f, atHub * rim * 0.5f);
                Vector3 e = Spot(x, rim, angle + lean, -atRim * rim * 0.5f);
                Vector3 f = Spot(x, rim, angle + lean, atRim * rim * 0.5f);
                b.Face(a, e, f, d, Vector3.right, colour);
                if (high)
                {
                    Vector3 deep = new Vector3(-0.034f, 0f, 0f);
                    Vector3 sideways = f - e;
                    b.Face(a, e, e + deep, a + deep, -sideways, colour);
                    b.Face(d, f, f + deep, d + deep, sideways, colour);
                }
            }
        }

        /// <summary>A point at a radius and an angle, moved sideways; never outside that radius.</summary>
        private static Vector3 Spot(float x, float radius, float angle, float sideways)
        {
            float along = Mathf.Sqrt(Mathf.Max(0f, radius * radius - sideways * sideways));
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            return new Vector3(x, cos * along - sin * sideways, sin * along + cos * sideways);
        }

        /// <summary>Disc and caliper of one wheel. They steer along but do not turn round.</summary>
        public static void Brake(CarMeshBuilder b, VehicleStyle s)
        {
            float rim = RimRadius(s);
            float radius = rim * 0.78f;
            float x = s.wheelWidth * 0.5f - 0.075f;
            Plate(b, x, radius, 24, Disc, 1f);
            Plate(b, x + 0.004f, radius * 0.5f, 12, DarkAlloy, 1f);
            Color32 colour = s.shape == VehicleShape.Coupe ? SportCaliper : Caliper;
            // On the rear side of the disc, a little above the axle.
            for (int i = 0; i < 3; i++)
            {
                float a0 = Mathf.PI * 1.36f + i * 0.28f;
                float a1 = a0 + 0.28f;
                float low = radius * 0.62f;
                float high = radius * 1.06f;
                float front = x + 0.022f;
                b.Face(Spot(front, low, a0, 0f), Spot(front, high, a0, 0f), Spot(front, high, a1, 0f), Spot(front, low, a1, 0f), Vector3.right, colour);
                b.Face(Spot(front, high, a0, 0f), Spot(x, high, a0, 0f), Spot(x, high, a1, 0f), Spot(front, high, a1, 0f), Spot(0f, 1f, (a0 + a1) * 0.5f, 0f), colour);
                b.Face(Spot(front, low, a0, 0f), Spot(x, low, a0, 0f), Spot(x, low, a1, 0f), Spot(front, low, a1, 0f), -Spot(0f, 1f, (a0 + a1) * 0.5f, 0f), colour);
            }
        }

        /// <summary>Four simple wheels that stand still, added to the body of a far car.</summary>
        public static void AddFar(CarMeshBuilder b, VehicleStyle s)
        {
            float h = s.wheelWidth * 0.5f;
            float rim = RimRadius(s);
            Color32 face = s.shape == VehicleShape.Coupe || s.shape == VehicleShape.Suv ? DarkAlloy : Steel;
            for (int i = 0; i < 4; i++)
            {
                float side = (i & 1) == 0 ? -1f : 1f;
                Vector3 at = new Vector3(side * s.wheelX, s.wheelRadius, i < 2 ? s.frontAxleZ : s.rearAxleZ);
                for (int k = 0; k < FarSides; k++)
                {
                    float a0 = k * Mathf.PI * 2f / FarSides;
                    float a1 = (k + 1) * Mathf.PI * 2f / FarSides;
                    Vector3 p0 = at + Spot(side * h, s.wheelRadius, a0, 0f);
                    Vector3 p1 = at + Spot(side * h, s.wheelRadius, a1, 0f);
                    Vector3 inward = new Vector3(-side * 2f * h, 0f, 0f);
                    b.Face(p0, p1, p1 + inward, p0 + inward, p0 + p1 - 2f * at, Tyre);
                    b.Tri(at + new Vector3(side * h, 0f, 0f), p0, p1, new Vector3(side, 0f, 0f), Tyre);
                    Vector3 q0 = at + Spot(side * (h + 0.004f), rim, a0, 0f);
                    Vector3 q1 = at + Spot(side * (h + 0.004f), rim, a1, 0f);
                    b.Tri(at + new Vector3(side * (h + 0.004f), 0f, 0f), q0, q1, new Vector3(side, 0f, 0f), (k & 1) == 0 ? face : Hollow);
                }
            }
        }

        private static void Band(CarMeshBuilder b, float x0, float r0, float x1, float r1, int sides, Color32 colour, float outX, float outRadius)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 outward = Spot(0f, outRadius, (a0 + a1) * 0.5f, 0f);
                outward.x = outX;
                b.Face(Spot(x0, r0, a0, 0f), Spot(x0, r0, a1, 0f), Spot(x1, r1, a1, 0f), Spot(x1, r1, a0, 0f), outward, colour);
            }
        }

        private static void Plate(CarMeshBuilder b, float x, float radius, int sides, Color32 colour, float outX)
        {
            for (int i = 0; i < sides; i++)
            {
                b.Tri(new Vector3(x, 0f, 0f), Spot(x, radius, i * Mathf.PI * 2f / sides, 0f), Spot(x, radius, (i + 1) * Mathf.PI * 2f / sides, 0f), new Vector3(outX, 0f, 0f), colour);
            }
        }
    }
}
