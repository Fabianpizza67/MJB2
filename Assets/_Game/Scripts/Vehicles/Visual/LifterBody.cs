using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The forklift of the harbour: a heavy tail, a seat under a cage, a mast and two forks.</summary>
    public static class LifterBody
    {
        private static readonly Color32 Frame = new Color32(44, 46, 50, 60);
        private static readonly Color32 Dark = new Color32(26, 27, 30, 40);
        private static readonly Color32 Steel = new Color32(120, 122, 126, 140);
        private static readonly Color32 SeatBlack = new Color32(32, 32, 34, 40);

        public static void Build(CarMeshBuilder b, CarBodyShape c, CarDetail detail, Color32 paint)
        {
            VehicleStyle s = c.s;
            float half = s.halfWidth;
            float rear = -s.halfLength;
            float mast = MastZ(s);
            float seat = s.beltY - 0.38f;
            // The weight at the back, the body and the hood under the seat.
            WorkBodies.Block(b, new Vector3(-half + 0.06f, 0.24f, rear + 0.08f), new Vector3(-half, 0.24f, rear + 0.72f), new Vector3(half, 0.24f, rear + 0.72f), new Vector3(half - 0.06f, 0.24f, rear + 0.08f),
                new Vector3(-half + 0.1f, seat + 0.12f, rear + 0.02f), new Vector3(-half + 0.02f, seat + 0.12f, rear + 0.62f), new Vector3(half - 0.02f, seat + 0.12f, rear + 0.62f), new Vector3(half - 0.1f, seat + 0.12f, rear + 0.02f), paint);
            b.Box(new Vector3(-half + 0.2f, 0.3f, rear + 0.6f), new Vector3(half - 0.2f, seat - 0.1f, 0.12f), paint);
            b.Box(new Vector3(-half + 0.08f, 0.24f, 0.05f), new Vector3(half - 0.08f, 0.36f, mast - 0.1f), Frame);
            b.Box(new Vector3(-0.24f, seat - 0.1f, -0.4f), new Vector3(0.24f, seat, 0.08f), SeatBlack);
            b.Box(new Vector3(-0.23f, seat, -0.46f), new Vector3(0.23f, seat + 0.5f, -0.36f), SeatBlack);
            b.Box(new Vector3(-0.3f, 0.36f, mast - 0.36f), new Vector3(0.3f, seat + 0.1f, mast - 0.18f), Dark);
            // The cage over the driver.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (half - 0.12f);
                b.Box(new Vector3(x - 0.03f, 0.4f, mast - 0.3f), new Vector3(x + 0.03f, s.height - 0.05f, mast - 0.24f), Frame);
                b.Box(new Vector3(x - 0.03f, seat, rear + 0.5f), new Vector3(x + 0.03f, s.height - 0.05f, rear + 0.56f), Frame);
                b.Box(new Vector3(x - 0.03f, s.height - 0.08f, rear + 0.44f), new Vector3(x + 0.03f, s.height, mast - 0.22f), Frame);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = Mathf.Lerp(rear + 0.5f, mast - 0.28f, i / 5f);
                b.Box(new Vector3(-half + 0.12f, s.height - 0.06f, z - 0.02f), new Vector3(half - 0.12f, s.height - 0.02f, z + 0.02f), Frame);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.36f;
                b.Box(new Vector3(x - 0.05f, 0.14f, mast - 0.06f), new Vector3(x + 0.05f, s.height - 0.02f, mast + 0.06f), Steel);
            }
            b.Box(new Vector3(-0.4f, s.height - 0.1f, mast - 0.05f), new Vector3(0.4f, s.height - 0.02f, mast + 0.05f), Steel);
            if (detail == CarDetail.Far)
            {
                Color32 tyre = new Color32(24, 24, 25, 12);
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Cylinder(new Vector3(side * s.wheelX, s.wheelRadius, s.frontAxleZ), s.wheelRadius, s.wheelWidth, 8, tyre, tyre, Steel);
                    b.Cylinder(new Vector3(side * s.wheelX, s.wheelRadius, s.rearAxleZ), s.wheelRadius, s.wheelWidth, 8, tyre, tyre, Steel);
                }
                return;
            }
            // Striped like everything that drives between people.
            Color32 yellow = new Color32(226, 178, 40, 60);
            for (int i = 0; i < 4; i++)
            {
                b.Box(new Vector3(-half + 0.14f + i * 0.28f, 0.5f, rear + 0.035f), new Vector3(-half + 0.26f + i * 0.28f, 0.62f, rear + 0.05f), yellow);
            }
        }

        public static float MastZ(VehicleStyle s)
        {
            return s.halfLength - 0.12f;
        }

        /// <summary>The forks and what holds them, with the forks at height 0. They go up when something lies on them.</summary>
        public static Mesh Forks(VehicleStyle s)
        {
            CarMeshBuilder b = new CarMeshBuilder();
            float z = MastZ(s) + 0.07f;
            b.Box(new Vector3(-0.42f, 0.05f, z), new Vector3(0.42f, 0.5f, z + 0.05f), Steel);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(side * 0.24f - 0.06f, 0f, z), new Vector3(side * 0.24f + 0.06f, 0.05f, z + 1.1f), Steel);
            }
            return b.ToMesh("forks");
        }
    }
}
