using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The box of the delivery van, outside and inside. The two back doors are the loose part "boot", from the bumper to the roof: they are left out of
    /// the body while they stand open and then hang on their hinges as two pieces of their own.
    /// </summary>
    public static class VanBox
    {
        private const float Edge = 0.12f;
        private static readonly Color32 Frame = new Color32(44, 46, 50, 60);
        private static readonly Color32 Seam = new Color32(92, 94, 98, 60);
        private static readonly Color32 Lining = new Color32(150, 152, 150, 20);
        private static readonly Color32 Board = new Color32(126, 98, 66, 10);
        private static readonly Color32 Rib = new Color32(108, 110, 110, 30);
        private static readonly Color32 Yellow = new Color32(226, 178, 40, 40);

        public static void Build(CarMeshBuilder b, VehicleStyle s, CarDetail detail, Color32 paint)
        {
            float half = s.halfWidth - 0.045f;
            float front = s.rearGlassBottomZ - 0.02f;
            float rear = -s.halfLength + 0.03f;
            float low = s.beltY - 0.05f;
            float top = s.boxTop;
            float shoulder = top - Edge;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * half;
                float roof = side * (half - Edge);
                Vector3 out1 = new Vector3(side, 0f, 0f);
                b.Face(new Vector3(x, low, rear), new Vector3(x, shoulder, rear), new Vector3(x, shoulder, front), new Vector3(x, low, front), out1, paint);
                b.Face(new Vector3(x, shoulder, rear), new Vector3(roof, top, rear + 0.03f), new Vector3(roof, top, front - 0.03f), new Vector3(x, shoulder, front), new Vector3(side, 1f, 0f), paint);
                // The posts beside the doors.
                float d = side * VanCargo.DoorHalf;
                b.Face(new Vector3(d, low, rear), new Vector3(d, shoulder, rear), new Vector3(x, shoulder, rear), new Vector3(x, low, rear), Vector3.back, paint);
            }
            float h = half - Edge;
            b.Face(new Vector3(-h, top, rear + 0.03f), new Vector3(-h, top, front - 0.03f), new Vector3(h, top, front - 0.03f), new Vector3(h, top, rear + 0.03f), Vector3.up, paint);
            b.Face(new Vector3(-half, low, front), new Vector3(-half, shoulder, front), new Vector3(half, shoulder, front), new Vector3(half, low, front), Vector3.forward, paint);
            b.Face(new Vector3(-half, shoulder, front), new Vector3(-h, top, front - 0.03f), new Vector3(h, top, front - 0.03f), new Vector3(half, shoulder, front), new Vector3(0f, 1f, 1f), paint);
            b.Face(new Vector3(-half, shoulder, rear), new Vector3(-h, top, rear + 0.03f), new Vector3(h, top, rear + 0.03f), new Vector3(half, shoulder, rear), new Vector3(0f, 1f, -1f), paint);
            b.Face(new Vector3(-VanCargo.DoorHalf, VanCargo.DoorTop, rear), new Vector3(-VanCargo.DoorHalf, shoulder, rear), new Vector3(VanCargo.DoorHalf, shoulder, rear),
                new Vector3(VanCargo.DoorHalf, VanCargo.DoorTop, rear), Vector3.back, paint);
            Doors(b, low, rear, detail, paint);
            Inside(b, s, rear, detail);
            if (s.ambulance)
            {
                b.SetPart(VehicleLooseParts.Boot);
                AmbulanceBox.Door(b, -1, low, rear);
                AmbulanceBox.Door(b, 1, low, rear);
                b.SetPart(-1);
                AmbulanceBox.Outside(b, half, rear, front, low, shoulder, top, detail);
                if (detail != CarDetail.Far)
                {
                    AmbulanceBox.Inside(b, rear, detail);
                }
            }
        }

        private static void Doors(CarMeshBuilder b, float low, float rear, CarDetail detail, Color32 paint)
        {
            b.SetPart(VehicleLooseParts.Boot);
            const float top = VanCargo.DoorTop;
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side * 0.006f;
                float d = side * VanCargo.DoorHalf;
                b.Face(new Vector3(a, low, rear), new Vector3(a, top, rear), new Vector3(d, top, rear), new Vector3(d, low, rear), Vector3.back, paint);
                b.Face(new Vector3(a, VanCargo.Floor, rear + 0.04f), new Vector3(a, top, rear + 0.04f), new Vector3(d, top, rear + 0.04f), new Vector3(d, VanCargo.Floor, rear + 0.04f), Vector3.forward, Lining);
                if (detail == CarDetail.Far)
                {
                    continue;
                }
                b.Box(new Vector3(Mathf.Min(0f, a), VanCargo.Floor + 0.02f, rear - 0.008f), new Vector3(Mathf.Max(0f, a), top, rear), Seam);
                b.Box(new Vector3(Mathf.Min(d, d - side * 0.014f), low + 0.04f, rear - 0.008f), new Vector3(Mathf.Max(d, d - side * 0.014f), top, rear), Seam);
                b.Box(new Vector3(side * 0.08f - 0.02f, 1.36f, rear - 0.03f), new Vector3(side * 0.08f + 0.02f, 1.6f, rear), Frame);
                for (int hinge = 0; hinge < 3; hinge++)
                {
                    float y = 1.3f + hinge * 0.36f;
                    b.Box(new Vector3(Mathf.Min(d, d + side * 0.03f), y, rear - 0.018f), new Vector3(Mathf.Max(d, d + side * 0.03f), y + 0.09f, rear), Frame);
                }
            }
            b.SetPart(-1);
        }

        private static void Inside(CarMeshBuilder b, VehicleStyle s, float rear, CarDetail detail)
        {
            const float w = VanCargo.Wall;
            const float y0 = VanCargo.Floor;
            const float y1 = VanCargo.Ceiling;
            const float z1 = VanCargo.Front;
            float z0 = rear + 0.04f;
            b.Face(new Vector3(-w, y0, rear), new Vector3(-w, y0, z1), new Vector3(w, y0, z1), new Vector3(w, y0, rear), Vector3.up, Board);
            b.Face(new Vector3(-w, y1, z0), new Vector3(-w, y1, z1), new Vector3(w, y1, z1), new Vector3(w, y1, z0), Vector3.down, Lining);
            b.Face(new Vector3(-w, y0, z1), new Vector3(-w, y1, z1), new Vector3(w, y1, z1), new Vector3(w, y0, z1), Vector3.back, Lining);
            const float d = VanCargo.DoorHalf;
            const float t = VanCargo.DoorTop;
            b.Face(new Vector3(-d, t, z0), new Vector3(-d, y1, z0), new Vector3(d, y1, z0), new Vector3(d, t, z0), Vector3.forward, Lining);
            b.Face(new Vector3(-d, t, rear), new Vector3(-d, t, z0), new Vector3(d, t, z0), new Vector3(d, t, rear), Vector3.down, Frame);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * w;
                Vector3 inward = new Vector3(-side, 0f, 0f);
                b.Face(new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(x, y0, z1), inward, Lining);
                b.Face(new Vector3(side * d, y0, z0), new Vector3(side * d, y1, z0), new Vector3(x, y1, z0), new Vector3(x, y0, z0), Vector3.forward, Lining);
                b.Face(new Vector3(side * d, y0, rear), new Vector3(side * d, t, rear), new Vector3(side * d, t, z0), new Vector3(side * d, y0, z0), inward, Frame);
                // Over the wheel, which comes a little through the floor.
                float r = s.wheelRadius + 0.09f;
                float a = side * (w - 0.24f);
                b.Box(new Vector3(Mathf.Min(a, x), y0, s.rearAxleZ - r), new Vector3(Mathf.Max(a, x), y0 + 0.07f, s.rearAxleZ + r), Frame, false);
                if (detail == CarDetail.Far)
                {
                    continue;
                }
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(z0 + 0.3f, z1 - 0.2f, i / 3f);
                    b.Box(new Vector3(Mathf.Min(x, x - side * 0.025f), y0 + 0.08f, z - 0.03f), new Vector3(Mathf.Max(x, x - side * 0.025f), y1, z + 0.03f), Rib);
                }
                b.Box(new Vector3(Mathf.Min(x, x - side * 0.045f), 1.5f, z0 + 0.15f), new Vector3(Mathf.Max(x, x - side * 0.045f), 1.54f, z1 - 0.1f), Yellow);
            }
        }
    }
}
