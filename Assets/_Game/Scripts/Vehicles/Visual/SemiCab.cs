using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What a truck for trailers has more than a car body: steel walls round the bed, a high roof, the plate for the pin, tanks and steps.</summary>
    public static class SemiCab
    {
        private static readonly Color32 Frame = new Color32(46, 48, 52, 60);
        private static readonly Color32 Dark = new Color32(24, 25, 28, 40);
        private static readonly Color32 Steel = new Color32(158, 162, 168, 190);
        private static readonly Color32 Grease = new Color32(36, 34, 32, 200);

        public static void Build(CarMeshBuilder b, CarBodyShape c, CarDetail detail, Color32 paint)
        {
            VehicleStyle s = c.s;
            Walls(b, s, paint);
            Roof(b, s, detail, paint);
            Plate(b, s, detail);
            if (detail == CarDetail.Far)
            {
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                // The round tank, a step to the door, and the air hoses behind the cab.
                float x = side * (s.halfWidth - 0.24f);
                float z0 = s.rearAxleZ + c.archRadius + 0.1f;
                float z1 = s.frontAxleZ - c.archRadius - 0.75f;
                if (z1 - z0 > 0.3f)
                {
                    b.Box(new Vector3(x - 0.22f, 0.4f, z0), new Vector3(x + 0.225f, 0.8f, z1), Steel);
                }
                float step = side * (s.halfWidth + 0.005f);
                b.Box(new Vector3(Mathf.Min(step, step - side * 0.2f), 0.5f, z1 + 0.06f), new Vector3(Mathf.Max(step, step - side * 0.2f), 0.54f, z1 + 0.62f), Dark);
                // Two upright exhausts behind the cab.
                float e = side * (s.halfWidth - 0.24f);
                b.Box(new Vector3(e - 0.055f, 1.05f, VehicleStyle.SleeperRear - 0.2f), new Vector3(e + 0.055f, s.height + 0.02f, VehicleStyle.SleeperRear - 0.09f), Steel);
            }
            b.Box(new Vector3(-0.35f, 1.3f, VehicleStyle.SleeperRear - 0.06f), new Vector3(0.35f, 1.62f, VehicleStyle.SleeperRear - 0.02f), Dark);
        }

        /// <summary>Beside and behind the bed there is steel instead of glass, seen from both sides.</summary>
        private static void Walls(CarMeshBuilder b, VehicleStyle s, Color32 paint)
        {
            float line = VehicleModelMeshes.DoorLine(s);
            float under = Mathf.Lerp(s.roofFrontZ, s.roofRearZ, Mathf.InverseLerp(s.windshieldBottomZ, s.rearGlassBottomZ, line));
            float bx = s.halfWidth - 0.048f;
            float tx = s.halfWidth - s.cabinInset + 0.002f;
            float y0 = s.beltY - 0.01f;
            float y1 = s.roofY - 0.05f;
            float z0 = s.rearGlassBottomZ;
            float z1 = s.roofRearZ;
            Color32 lining = new Color32(120, 118, 112, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 a = new Vector3(side * bx, y0, z0);
                Vector3 d = new Vector3(side * bx, y0, line);
                Vector3 e = new Vector3(side * tx, y1, under);
                Vector3 f = new Vector3(side * tx, y1, z1);
                b.Face(a, f, e, d, new Vector3(side, 0.1f, 0f), paint);
                Vector3 inward = new Vector3(-side * 0.02f, 0f, 0f);
                b.Face(a + inward, f + inward, e + inward, d + inward, new Vector3(-side, 0f, 0f), lining);
            }
            Vector3 p0 = new Vector3(-bx, y0, z0);
            Vector3 p1 = new Vector3(-tx, y1, z1);
            Vector3 p2 = new Vector3(tx, y1, z1);
            Vector3 p3 = new Vector3(bx, y0, z0);
            Vector3 off = new Vector3(0f, 0f, 0.02f);
            b.Face(p0, p1, p2, p3, new Vector3(0f, 0.1f, -1f), paint);
            b.Face(p0 + off, p1 + off, p2 + off, p3 + off, Vector3.forward, lining);
        }

        /// <summary>A high roof that leads the wind over the trailer, with a sun visor and lamps.</summary>
        private static void Roof(CarMeshBuilder b, VehicleStyle s, CarDetail detail, Color32 paint)
        {
            float x = s.halfWidth - s.cabinInset - 0.02f;
            float y0 = s.roofY - 0.03f;
            float y1 = s.height;
            float rear = s.roofRearZ - 0.04f;
            float front = s.roofFrontZ - 0.02f;
            WorkBodies.Block(b, new Vector3(-x, y0, rear), new Vector3(-x, y0, front), new Vector3(x, y0, front), new Vector3(x, y0, rear),
                new Vector3(-x + 0.08f, y1, rear), new Vector3(-x + 0.14f, y1 - 0.12f, front - 0.75f), new Vector3(x - 0.14f, y1 - 0.12f, front - 0.75f), new Vector3(x - 0.08f, y1, rear), paint, false);
            if (detail == CarDetail.Far)
            {
                return;
            }
            WorkBodies.Block(b, new Vector3(-x, s.roofY - 0.16f, front + 0.24f), new Vector3(-x, s.roofY - 0.15f, front + 0.3f), new Vector3(x, s.roofY - 0.15f, front + 0.3f), new Vector3(x, s.roofY - 0.16f, front + 0.24f),
                new Vector3(-x, s.roofY - 0.01f, front + 0.02f), new Vector3(-x, s.roofY + 0.01f, front + 0.06f), new Vector3(x, s.roofY + 0.01f, front + 0.06f), new Vector3(x, s.roofY - 0.01f, front + 0.02f), Dark);
            Color32 amber = new Color32(196, 118, 40, 160);
            for (int i = -2; i <= 2; i++)
            {
                b.Box(new Vector3(i * 0.36f - 0.05f, s.roofY + 0.06f, front - 0.1f), new Vector3(i * 0.36f + 0.05f, s.roofY + 0.1f, front - 0.02f), amber);
            }
        }

        /// <summary>The plate the pin of a trailer sits in, with its opening to the back.</summary>
        private static void Plate(CarMeshBuilder b, VehicleStyle s, CarDetail detail)
        {
            float z = TrailerShape.Plate((s.frontAxleZ - s.rearAxleZ));
            float y = TrailerShape.PlateY;
            b.Box(new Vector3(-0.46f, 0.9f, z - 0.3f), new Vector3(0.46f, y - 0.06f, z + 0.34f), Frame);
            b.Box(new Vector3(-0.44f, y - 0.06f, z - 0.02f), new Vector3(0.44f, y - 0.004f, z + 0.42f), Grease);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(side > 0 ? 0.07f : -0.44f, y - 0.06f, z - 0.46f), new Vector3(side > 0 ? 0.44f : -0.07f, y - 0.004f, z - 0.02f), Grease);
            }
        }
    }
}
