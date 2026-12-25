using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The outside of vehicles for work. A van and a truck are a car body with a cab for two and a closed box behind it; a tractor has a body of its
    /// own: a hood, a seat under a roof on four posts, mudguards over the big rear wheels and a box for crates behind the seat.
    /// </summary>
    public static class WorkBodies
    {
        private static readonly Color32 BoxWhite = new Color32(222, 224, 222, 120);
        private static readonly Color32 Frame = new Color32(44, 46, 50, 60);
        private static readonly Color32 Seam = new Color32(92, 94, 98, 60);
        private static readonly Color32 Wood = new Color32(150, 112, 70, 20);
        private static readonly Color32 SeatBlack = new Color32(32, 32, 34, 40);

        public static void Build(CarMeshBuilder b, CarBodyShape c, CarDetail detail, Color32 paint)
        {
            if (c.s.Open)
            {
                Tractor(b, c, detail, paint);
                return;
            }
            new CarBodyBuilder(b, c, detail, paint).Build();
            if (c.s.boxTop > 0f && c.s.shape == VehicleShape.Van)
            {
                VanBox.Build(b, c.s, detail, paint);
            }
            else if (c.s.boxTop > 0f)
            {
                LoadBox(b, c, detail, paint);
            }
        }

        /// <summary>The sizes with which the wheel builder makes a rear wheel.</summary>
        public static VehicleStyle RearStyle(VehicleStyle s)
        {
            return new VehicleStyle { shape = s.shape, wheelRadius = s.rearRadius, wheelWidth = s.rearWidth };
        }

        /// <summary>A block with any corners, seen from outside. The corners go left rear, left front, right front, right rear, below and then above.</summary>
        private static void Block(CarMeshBuilder b, Vector3 b0, Vector3 b1, Vector3 b2, Vector3 b3, Vector3 t0, Vector3 t1, Vector3 t2, Vector3 t3, Color32 color, bool bottom = true)
        {
            b.Hexahedron(b3, b2, b1, b0, t3, t2, t1, t0, color, bottom);
        }

        // ---------------------------------------------------------------- the box of a van or a truck

        private static void LoadBox(CarMeshBuilder b, CarBodyShape c, CarDetail detail, Color32 paint)
        {
            VehicleStyle s = c.s;
            bool truck = s.shape == VehicleShape.Truck;
            Color32 colour = truck ? BoxWhite : paint;
            float half = s.halfWidth - (truck ? 0.01f : 0.045f);
            float front = s.rearGlassBottomZ - (truck ? 0.12f : 0.02f);
            float rear = -s.halfLength + 0.03f;
            float low = s.beltY - (truck ? 0.3f : 0.05f);
            float top = s.boxTop;
            // The edges along the roof are cut off a little, so it does not look like a brick.
            float edge = truck ? 0.04f : 0.12f;
            b.Box(new Vector3(-half, low, rear), new Vector3(half, top - edge, front), colour);
            Block(b, new Vector3(-half, top - edge, rear), new Vector3(-half, top - edge, front), new Vector3(half, top - edge, front), new Vector3(half, top - edge, rear),
                new Vector3(-half + edge, top, rear + 0.03f), new Vector3(-half + edge, top, front - 0.03f), new Vector3(half - edge, top, front - 0.03f), new Vector3(half - edge, top, rear + 0.03f), colour, false);
            if (detail == CarDetail.Far)
            {
                return;
            }
            // Two doors at the back with a handle, and a stripe in the colour of the cab on a truck.
            float z = rear - 0.012f;
            b.Box(new Vector3(-0.012f, low + 0.04f, z), new Vector3(0.012f, top - edge, rear), Seam);
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side * (half - 0.05f);
                b.Box(new Vector3(Mathf.Min(a, a - side * 0.02f), low + 0.04f, z), new Vector3(Mathf.Max(a, a - side * 0.02f), top - edge, rear), Seam);
                b.Box(new Vector3(side * 0.09f - 0.02f, (low + top) * 0.5f - 0.12f, z - 0.012f), new Vector3(side * 0.09f + 0.02f, (low + top) * 0.5f + 0.12f, rear), Frame);
                if (truck)
                {
                    float x = side * half;
                    b.Box(new Vector3(Mathf.Min(x, x + side * 0.008f), top - 0.5f, rear + 0.1f), new Vector3(Mathf.Max(x, x + side * 0.008f), top - 0.3f, front - 0.1f), paint);
                }
            }
            if (truck)
            {
                b.Box(new Vector3(-half + 0.1f, s.bottomY + 0.1f, front), new Vector3(half - 0.1f, s.beltY, s.rearGlassBottomZ + 0.02f), Frame);
            }
        }

        // ---------------------------------------------------------------- the tractor

        private static void Tractor(CarMeshBuilder b, CarBodyShape c, CarDetail detail, Color32 paint)
        {
            VehicleStyle s = c.s;
            Color32 dark = CarMeshBuilder.Shade(paint, 0.72f, paint.a);
            float nose = c.End(1, 0.2f, 0.8f).z - 0.015f;
            float hoodTop = s.beltY - 0.12f;
            float hoodRear = 0.12f;
            // Frame, front axle, hood and grille.
            b.Box(new Vector3(-0.2f, 0.42f, s.rearAxleZ - 0.2f), new Vector3(0.2f, 0.78f, nose - 0.1f), Frame);
            b.Box(new Vector3(-s.wheelX, s.wheelRadius - 0.06f, s.frontAxleZ - 0.07f), new Vector3(s.wheelX, s.wheelRadius + 0.06f, s.frontAxleZ + 0.07f), Frame);
            b.Box(new Vector3(-s.rearX, s.rearRadius - 0.1f, s.rearAxleZ - 0.12f), new Vector3(s.rearX, s.rearRadius + 0.1f, s.rearAxleZ + 0.12f), Frame);
            Block(b, new Vector3(-0.31f, 0.74f, hoodRear), new Vector3(-0.29f, 0.74f, nose), new Vector3(0.29f, 0.74f, nose), new Vector3(0.31f, 0.74f, hoodRear),
                new Vector3(-0.27f, hoodTop + 0.06f, hoodRear), new Vector3(-0.24f, hoodTop - 0.05f, nose - 0.05f), new Vector3(0.24f, hoodTop - 0.05f, nose - 0.05f), new Vector3(0.27f, hoodTop + 0.06f, hoodRear), paint);
            b.Box(new Vector3(-0.22f, 0.8f, nose - 0.01f), new Vector3(0.22f, hoodTop - 0.12f, nose + 0.006f), CarBodyBuilder.Dark);
            // Weights at the nose, up to the front bumper line.
            b.Box(new Vector3(-0.26f, 0.4f, nose - 0.08f), new Vector3(0.26f, 0.72f, s.halfLength), Frame);
            // The floor, the seat, the column under the steering wheel and the dashboard.
            float floor = s.beltY - 0.63f;
            float seat = s.roofRearZ + 0.45f;
            b.Box(new Vector3(-0.46f, floor - 0.05f, seat - 0.35f), new Vector3(0.46f, floor, hoodRear + 0.02f), Frame);
            b.Box(new Vector3(-0.23f, floor, seat - 0.24f), new Vector3(0.23f, s.beltY - 0.4f, seat + 0.22f), SeatBlack);
            b.Box(new Vector3(-0.22f, s.beltY - 0.4f, seat - 0.3f), new Vector3(0.22f, s.beltY + 0.06f, seat - 0.2f), SeatBlack);
            b.Box(new Vector3(-0.26f, hoodTop - 0.05f, hoodRear - 0.1f), new Vector3(0.26f, hoodTop + 0.12f, hoodRear + 0.02f), CarBodyBuilder.Dark);
            // Mudguards over the rear wheels.
            float inner = s.rearX - s.rearWidth * 0.5f - 0.03f;
            float outer = s.halfWidth;
            float over = s.rearRadius * 2f + 0.07f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x0 = Mathf.Min(side * inner, side * outer);
                float x1 = Mathf.Max(side * inner, side * outer);
                float z = s.rearAxleZ;
                float r = s.rearRadius;
                b.Box(new Vector3(x0, over, z - r * 0.45f), new Vector3(x1, over + 0.03f, z + r * 0.45f), paint);
                Block(b, new Vector3(x0, over - 0.38f, z + r * 0.95f), new Vector3(x0, over - 0.35f, z + r * 0.98f), new Vector3(x1, over - 0.35f, z + r * 0.98f), new Vector3(x1, over - 0.38f, z + r * 0.95f),
                    new Vector3(x0, over, z + r * 0.42f), new Vector3(x0, over + 0.03f, z + r * 0.45f), new Vector3(x1, over + 0.03f, z + r * 0.45f), new Vector3(x1, over, z + r * 0.42f), paint);
                float w = side * inner;
                b.Box(new Vector3(Mathf.Min(w, w - side * 0.02f), floor, z - r * 0.45f), new Vector3(Mathf.Max(w, w - side * 0.02f), over + 0.03f, z + r * 0.6f), dark);
                // The bar with the tail lamps.
                float lampZ = c.End(-1, 0.76f, 0.66f).z;
                float lampY = c.End(-1, 0.76f, 0.66f).y;
                b.Box(new Vector3(Mathf.Min(side * 0.5f, side * outer), lampY - 0.1f, lampZ + 0.004f), new Vector3(Mathf.Max(side * 0.5f, side * outer), lampY + 0.1f, lampZ + 0.04f), Frame);
            }
            LoadBed(b, s, inner);
            Roof(b, s, seat, dark);
            if (detail == CarDetail.Far)
            {
                Far(b, s);
                return;
            }
            // The exhaust stands up beside the hood.
            b.Cylinder(new Vector3(0.36f, hoodTop - 0.1f, 0.7f), 0.05f, 0.06f, 8, Frame, Frame, Frame);
            b.Box(new Vector3(0.33f, hoodTop - 0.1f, 0.67f), new Vector3(0.39f, hoodTop + 0.75f, 0.73f), Frame);
            CarLampMeshes.AddUnlit(b, c, detail, 1);
            CarLampMeshes.AddUnlit(b, c, detail, -1);
        }

        /// <summary>A wooden box for crates between the rear wheels, behind the seat.</summary>
        private static void LoadBed(CarMeshBuilder b, VehicleStyle s, float inner)
        {
            float x = inner - 0.03f;
            float front = s.roofRearZ - 0.08f;
            float rear = -s.halfLength + 0.05f;
            float y = s.beltY - 0.36f;
            b.Box(new Vector3(-x, y, rear), new Vector3(x, y + 0.05f, front), Wood);
            b.Box(new Vector3(-x, y, rear), new Vector3(x, y + 0.42f, rear + 0.04f), Wood);
            b.Box(new Vector3(-x, y, front - 0.04f), new Vector3(x, y + 0.42f, front), Wood);
            b.Box(new Vector3(-x, y, rear), new Vector3(-x + 0.04f, y + 0.42f, front), Wood);
            b.Box(new Vector3(x - 0.04f, y, rear), new Vector3(x, y + 0.42f, front), Wood);
        }

        private static void Roof(CarMeshBuilder b, VehicleStyle s, float seat, Color32 colour)
        {
            float x = 0.5f;
            float front = seat + 0.75f;
            float rear = seat - 0.42f;
            b.Box(new Vector3(-x - 0.08f, s.roofY - 0.08f, rear - 0.1f), new Vector3(x + 0.08f, s.roofY, front + 0.12f), colour);
            float low = s.beltY - 0.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * x;
                b.Box(new Vector3(px - 0.022f, low, rear - 0.022f), new Vector3(px + 0.022f, s.roofY - 0.08f, rear + 0.022f), Frame);
                b.Box(new Vector3(px - 0.022f, low, front - 0.022f), new Vector3(px + 0.022f, s.roofY - 0.08f, front + 0.022f), Frame);
            }
        }

        /// <summary>Far away the wheels are a part of the body.</summary>
        private static void Far(CarMeshBuilder b, VehicleStyle s)
        {
            Color32 tyre = new Color32(24, 24, 25, 12);
            Color32 rim = new Color32(196, 164, 60, 90);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Cylinder(new Vector3(side * s.wheelX, s.wheelRadius, s.frontAxleZ), s.wheelRadius, s.wheelWidth, 8, tyre, tyre, rim);
                b.Cylinder(new Vector3(side * s.rearX, s.rearRadius, s.rearAxleZ), s.rearRadius, s.rearWidth, 10, tyre, tyre, rim);
            }
        }
    }
}
