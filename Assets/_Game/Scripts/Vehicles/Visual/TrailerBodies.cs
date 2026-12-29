using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The four trailers: one frame with two axles, and on it a closed box, a fridge, an open floor or a tank. The legs are a mesh of their own.</summary>
    public static class TrailerBodies
    {
        private static readonly Color32 Frame = new Color32(52, 54, 58, 60);
        private static readonly Color32 Dark = new Color32(26, 27, 30, 40);
        private static readonly Color32 White = new Color32(224, 226, 226, 130);
        private static readonly Color32 Steel = new Color32(168, 172, 176, 170);
        private static readonly Color32 Wood = new Color32(116, 90, 60, 10);
        private static readonly Color32 Red = new Color32(170, 34, 30, 90);

        public static void Build(CarMeshBuilder b, CarBodyShape c, CarDetail detail, Color32 paint)
        {
            VehicleStyle s = c.s;
            Chassis(b, s, detail);
            switch (s.body)
            {
                case "flat":
                    Flat(b, s, detail, paint);
                    break;
                case "tank":
                    Tank(b, s, detail, paint);
                    break;
                default:
                    CargoBox.Build(b, s.room, s, detail, White, paint);
                    if (s.body == "fridge")
                    {
                        Cooler(b, s, detail);
                    }
                    break;
            }
            Tail(b, c, detail);
            if (detail == CarDetail.Far)
            {
                Color32 tyre = new Color32(24, 24, 25, 12);
                Color32 rim = new Color32(150, 152, 156, 90);
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Cylinder(new Vector3(side * s.wheelX, s.wheelRadius, s.frontAxleZ), s.wheelRadius, s.wheelWidth, 8, tyre, tyre, rim);
                    b.Cylinder(new Vector3(side * s.wheelX, s.wheelRadius, s.rearAxleZ), s.wheelRadius, s.wheelWidth, 8, tyre, tyre, rim);
                }
            }
        }

        /// <summary>Two long beams, the plate with the pin, the axles, mudguards and a bar against cars that drive under it.</summary>
        private static void Chassis(CarMeshBuilder b, VehicleStyle s, CarDetail detail)
        {
            float under = TrailerShape.FloorY - 0.09f;
            float rear = -s.halfLength + 0.06f;
            float neck = TrailerShape.Pin(s.length) - 1.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.46f;
                b.Box(new Vector3(x - 0.05f, 0.82f, rear), new Vector3(x + 0.05f, under, neck), Frame);
                float g = side * s.wheelX;
                float wide = s.wheelWidth * 0.5f + 0.03f;
                if (detail != CarDetail.Far)
                {
                    b.Box(new Vector3(g - wide, s.wheelRadius * 2f + 0.06f, s.rearAxleZ - 0.5f), new Vector3(g + wide, s.wheelRadius * 2f + 0.08f, s.frontAxleZ + 0.5f), Dark);
                    b.Box(new Vector3(g - wide, 0.62f, s.rearAxleZ - 0.56f), new Vector3(g + wide, 1.08f, s.rearAxleZ - 0.54f), Dark);
                    // The guard along the side, between the legs and the wheels.
                    float r = side * (s.halfWidth - 0.05f);
                    float z0 = s.frontAxleZ + 0.75f;
                    float z1 = TrailerShape.Legs(s.length) - 0.4f;
                    for (int i = 0; i < 2; i++)
                    {
                        float y = 0.58f + i * 0.26f;
                        b.Box(new Vector3(r - 0.02f, y, z0), new Vector3(r + 0.02f, y + 0.1f, z1), Steel);
                    }
                    for (float z = z0 + 0.1f; z <= z1; z += (z1 - z0 - 0.2f) * 0.5f)
                    {
                        b.Box(new Vector3(r - 0.045f, 0.56f, z - 0.03f), new Vector3(r - 0.02f, under, z + 0.03f), Frame);
                    }
                }
            }
            b.Box(new Vector3(-0.75f, TrailerShape.PlateY, neck - 0.1f), new Vector3(0.75f, under, s.halfLength - 0.1f), Frame);
            for (int axle = 0; axle < 2; axle++)
            {
                float z = axle == 0 ? s.frontAxleZ : s.rearAxleZ;
                b.Box(new Vector3(-s.wheelX, s.wheelRadius - 0.07f, z - 0.07f), new Vector3(s.wheelX, s.wheelRadius + 0.07f, z + 0.07f), Dark);
            }
            if (detail != CarDetail.Far)
            {
                b.Box(new Vector3(-0.04f, TrailerShape.PlateY - 0.1f, TrailerShape.Pin(s.length) - 0.04f), new Vector3(0.04f, TrailerShape.PlateY, TrailerShape.Pin(s.length) + 0.04f), Steel);
                // A spare wheel's box and the air tanks under the frame.
                b.Box(new Vector3(-0.4f, 0.55f, -0.7f), new Vector3(0.4f, 0.82f, -0.2f), Dark);
            }
        }

        /// <summary>The bar at the back with the lamps and the number plate.</summary>
        private static void Tail(CarMeshBuilder b, CarBodyShape c, CarDetail detail)
        {
            VehicleStyle s = c.s;
            Vector3 lamp = c.End(-1, 0.78f, 0.62f);
            float z = lamp.z + 0.004f;
            b.Box(new Vector3(-s.halfWidth + 0.04f, s.bottomY - 0.02f, z), new Vector3(s.halfWidth - 0.04f, TrailerShape.FloorY - 0.09f, z + 0.07f), Dark);
            b.Region = 2;
            CarLampMeshes.AddUnlit(b, c, detail, -1);
            b.Region = 0;
            if (detail == CarDetail.Far)
            {
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                // Red and white stripes for whoever comes from behind.
                float x = side * 0.42f;
                b.Box(new Vector3(x - 0.11f, s.bottomY + 0.42f, z - 0.008f), new Vector3(x + 0.11f, s.bottomY + 0.5f, z), Red);
            }
        }

        private static void Flat(CarMeshBuilder b, VehicleStyle s, CarDetail detail, Color32 paint)
        {
            float x = s.halfWidth - 0.01f;
            float front = s.halfLength - 0.04f;
            float rear = -s.halfLength + 0.03f;
            float y = TrailerShape.FloorY;
            b.Box(new Vector3(-x, y - 0.09f, rear), new Vector3(x, y - 0.02f, front), paint);
            b.Box(new Vector3(-x + 0.07f, y - 0.03f, rear + 0.05f), new Vector3(x - 0.07f, y, front - 0.05f), Wood);
            if (detail == CarDetail.Far)
            {
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 6; i++)
                {
                    // Where the straps are hooked on.
                    float z = Mathf.Lerp(rear + 0.5f, front - 0.5f, i / 5f);
                    float o = side * x;
                    b.Box(new Vector3(Mathf.Min(o, o + side * 0.008f), y - 0.085f, z - 0.05f), new Vector3(Mathf.Max(o, o + side * 0.008f), y - 0.035f, z + 0.05f), Dark);
                }
            }
        }

        private static void Tank(CarMeshBuilder b, VehicleStyle s, CarDetail detail, Color32 paint)
        {
            int sides = detail == CarDetail.High ? 20 : detail == CarDetail.Simple ? 14 : 8;
            float rx = s.halfWidth - 0.015f;
            float ry = (s.height - 0.07f - TrailerShape.FloorY) * 0.5f;
            float y = TrailerShape.FloorY - 0.03f + ry;
            float front = s.halfLength - 0.08f;
            float rear = -s.halfLength + 0.08f;
            float[] z = { rear, rear + 0.24f, rear + 1.3f, rear + 1.36f, front - 1.36f, front - 1.3f, front - 0.24f, front };
            float[] r = { 0.72f, 1f, 1f, 1f, 1f, 1f, 1f, 0.72f };
            int from = b.VertexCount;
            for (int i = 0; i + 1 < z.Length; i++)
            {
                Color32 colour = i == 2 || i == 4 ? paint : White;
                for (int k = 0; k < sides; k++)
                {
                    Vector3 p0 = OnTank(k, sides, rx * r[i], ry * r[i], y, z[i]);
                    Vector3 p1 = OnTank(k + 1, sides, rx * r[i], ry * r[i], y, z[i]);
                    Vector3 q0 = OnTank(k, sides, rx * r[i + 1], ry * r[i + 1], y, z[i + 1]);
                    Vector3 q1 = OnTank(k + 1, sides, rx * r[i + 1], ry * r[i + 1], y, z[i + 1]);
                    b.Face(p0, q0, q1, p1, (p0 + q1) * 0.5f - new Vector3(0f, y, (z[i] + z[i + 1]) * 0.5f), colour);
                }
            }
            b.Smooth(from, 40f);
            for (int end = -1; end <= 1; end += 2)
            {
                float at = end > 0 ? front : rear;
                for (int k = 0; k < sides; k++)
                {
                    b.Tri(new Vector3(0f, y, at), OnTank(k, sides, rx * 0.72f, ry * 0.72f, y, at), OnTank(k + 1, sides, rx * 0.72f, ry * 0.72f, y, at), new Vector3(0f, 0f, end), White);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                float at = Mathf.Lerp(rear + 1.2f, front - 1.2f, i * 0.5f);
                b.Box(new Vector3(-0.8f, TrailerShape.FloorY - 0.09f, at - 0.1f), new Vector3(0.8f, y - ry * 0.7f, at + 0.1f), Frame);
                b.Box(new Vector3(-0.24f, y + ry - 0.02f, at - 0.24f), new Vector3(0.24f, y + ry + 0.1f, at + 0.24f), Steel);
            }
            if (detail == CarDetail.Far)
            {
                return;
            }
            // The box with the taps on the right side, and a ladder at the back.
            b.Box(new Vector3(s.halfWidth - 0.5f, 0.55f, 0.1f), new Vector3(s.halfWidth - 0.06f, 1.12f, 1.1f), Steel);
            for (int i = 0; i < 3; i++)
            {
                b.Box(new Vector3(s.halfWidth - 0.07f, 0.68f, 0.24f + i * 0.28f), new Vector3(s.halfWidth - 0.01f, 0.82f, 0.38f + i * 0.28f), i == 0 ? Red : Dark);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(0.5f + side * 0.18f - 0.015f, 1.1f, rear - 0.05f), new Vector3(0.5f + side * 0.18f + 0.015f, y + ry * 0.8f, rear - 0.02f), Steel);
            }
            for (float h = 1.3f; h < y + ry * 0.75f; h += 0.3f)
            {
                b.Box(new Vector3(0.32f, h, rear - 0.045f), new Vector3(0.68f, h + 0.025f, rear - 0.025f), Steel);
            }
        }

        private static Vector3 OnTank(int k, int sides, float rx, float ry, float y, float z)
        {
            float a = k * Mathf.PI * 2f / sides;
            // Between round and square, like a road tanker.
            float c = Mathf.Cos(a);
            float s = Mathf.Sin(a);
            return new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.75f) * rx, y + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.75f) * ry, z);
        }

        /// <summary>The unit that cools it, on the front above the cab of the truck's roof line.</summary>
        private static void Cooler(CarMeshBuilder b, VehicleStyle s, CarDetail detail)
        {
            float z = s.halfLength - CargoRoom.CoolerDepth;
            b.Box(new Vector3(-0.85f, 2.35f, z), new Vector3(0.85f, 3.35f, z + 0.34f), White);
            if (detail == CarDetail.Far)
            {
                return;
            }
            for (int i = 0; i < 6; i++)
            {
                b.Box(new Vector3(-0.7f, 2.45f + i * 0.09f, z + 0.33f), new Vector3(0.7f, 2.49f + i * 0.09f, z + 0.35f), Dark);
            }
            b.Box(new Vector3(0.42f, 3.08f, z + 0.33f), new Vector3(0.72f, 3.25f, z + 0.35f), Dark);
        }

        /// <summary>The two legs, for while it stands on its own.</summary>
        public static Mesh Legs(VehicleStyle s)
        {
            CarMeshBuilder b = new CarMeshBuilder();
            float z = TrailerShape.Legs(s.length);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.75f;
                b.Box(new Vector3(x - 0.06f, 0.4f, z - 0.06f), new Vector3(x + 0.06f, TrailerShape.FloorY - 0.09f, z + 0.06f), Frame);
                b.Box(new Vector3(x - 0.045f, 0.05f, z - 0.045f), new Vector3(x + 0.045f, 0.4f, z + 0.045f), Steel);
                b.Box(new Vector3(x - 0.14f, 0f, z - 0.14f), new Vector3(x + 0.14f, 0.05f, z + 0.14f), Dark);
            }
            b.Box(new Vector3(-0.72f, 0.72f, z - 0.03f), new Vector3(0.72f, 0.78f, z + 0.03f), Frame);
            return b.ToMesh("trailer legs");
        }
    }
}
