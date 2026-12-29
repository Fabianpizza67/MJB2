using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The high box of a truck or a trailer, outside and inside, with two doors over the whole back. Like on the van the doors are the loose part "boot":
    /// left out of the body while they stand open.
    /// </summary>
    public static class CargoBox
    {
        private const float Edge = 0.05f;
        private static readonly Color32 Frame = new Color32(44, 46, 50, 60);
        private static readonly Color32 Seam = new Color32(92, 94, 98, 60);
        private static readonly Color32 Lining = new Color32(158, 160, 158, 20);
        private static readonly Color32 Cold = new Color32(214, 220, 224, 60);
        private static readonly Color32 Board = new Color32(122, 96, 66, 10);
        private static readonly Color32 Metal = new Color32(142, 146, 150, 90);
        private static readonly Color32 Rib = new Color32(112, 114, 114, 30);
        private static readonly Color32 Lamp = new Color32(236, 238, 232, 40);

        public static void Build(CarMeshBuilder b, CargoRoom room, VehicleStyle s, CarDetail detail, Color32 skin, Color32 stripe)
        {
            float half = s.halfWidth - 0.01f;
            float front = room.front + (half - room.wall);
            float rear = room.rear;
            float low = room.floor - 0.09f;
            float top = s.height;
            float shoulder = top - Edge;
            float h = half - Edge;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * half;
                float r = side * h;
                float d = side * room.doorHalf;
                b.Face(new Vector3(x, low, rear), new Vector3(x, shoulder, rear), new Vector3(x, shoulder, front), new Vector3(x, low, front), new Vector3(side, 0f, 0f), skin);
                b.Face(new Vector3(x, shoulder, rear), new Vector3(r, top, rear), new Vector3(r, top, front), new Vector3(x, shoulder, front), new Vector3(side, 1f, 0f), skin);
                b.Face(new Vector3(d, low, rear), new Vector3(d, shoulder, rear), new Vector3(x, shoulder, rear), new Vector3(x, low, rear), Vector3.back, Frame);
                if (detail != CarDetail.Far)
                {
                    float o = side * (half + 0.006f);
                    b.Box(new Vector3(Mathf.Min(x, o), low, rear + 0.02f), new Vector3(Mathf.Max(x, o), low + 0.12f, front - 0.02f), Frame);
                    b.Box(new Vector3(Mathf.Min(x, o), top - 0.62f, rear + 0.1f), new Vector3(Mathf.Max(x, o), top - 0.36f, front - 0.1f), stripe);
                }
            }
            b.Face(new Vector3(-h, top, rear), new Vector3(-h, top, front), new Vector3(h, top, front), new Vector3(h, top, rear), Vector3.up, skin);
            b.Face(new Vector3(-half, low, front), new Vector3(-half, top, front), new Vector3(half, top, front), new Vector3(half, low, front), Vector3.forward, skin);
            b.Face(new Vector3(-half, low, rear), new Vector3(-half, low, front), new Vector3(half, low, front), new Vector3(half, low, rear), Vector3.down, Frame);
            b.Face(new Vector3(-half, room.doorTop, rear), new Vector3(-half, top, rear), new Vector3(half, top, rear), new Vector3(half, room.doorTop, rear), Vector3.back, Frame);
            b.Face(new Vector3(-half, low, rear - 0.001f), new Vector3(-half, room.floor, rear - 0.001f), new Vector3(half, room.floor, rear - 0.001f), new Vector3(half, low, rear - 0.001f), Vector3.back, Frame);
            Doors(b, room, detail, skin);
            Inside(b, room, s, detail, s.body == "fridge");
        }

        private static void Doors(CarMeshBuilder b, CargoRoom room, CarDetail detail, Color32 skin)
        {
            float rear = room.rear;
            float d1 = room.doorHalf;
            b.SetPart(VehicleLooseParts.Boot);
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side * 0.006f;
                float d = side * d1;
                b.Face(new Vector3(a, room.floor, rear), new Vector3(a, room.doorTop, rear), new Vector3(d, room.doorTop, rear), new Vector3(d, room.floor, rear), Vector3.back, skin);
                b.Face(new Vector3(a, room.floor, rear + 0.04f), new Vector3(a, room.doorTop, rear + 0.04f), new Vector3(d, room.doorTop, rear + 0.04f), new Vector3(d, room.floor, rear + 0.04f), Vector3.forward, Lining);
                b.Face(new Vector3(a, room.floor, rear), new Vector3(a, room.doorTop, rear), new Vector3(a, room.doorTop, rear + 0.04f), new Vector3(a, room.floor, rear + 0.04f), new Vector3(-side, 0f, 0f), Seam);
                if (detail == CarDetail.Far)
                {
                    continue;
                }
                // The long rods that lock it, with a handle at the height of a hand.
                for (int rod = 0; rod < 2; rod++)
                {
                    float x = side * (0.16f + rod * d1 * 0.5f);
                    b.Box(new Vector3(x - 0.016f, room.floor + 0.03f, rear - 0.03f), new Vector3(x + 0.016f, room.doorTop - 0.03f, rear - 0.004f), Metal);
                    b.Box(new Vector3(Mathf.Min(x, x + side * 0.24f), room.floor + 0.32f, rear - 0.045f), new Vector3(Mathf.Max(x, x + side * 0.24f), room.floor + 0.36f, rear - 0.02f), Frame);
                }
                for (int hinge = 0; detail == CarDetail.High && hinge < 4; hinge++)
                {
                    float y = Mathf.Lerp(room.floor + 0.14f, room.doorTop - 0.24f, hinge / 3f);
                    b.Box(new Vector3(Mathf.Min(d, d - side * 0.14f), y, rear - 0.014f), new Vector3(Mathf.Max(d, d - side * 0.14f), y + 0.07f, rear), Frame);
                }
            }
            b.SetPart(-1);
        }

        private static void Inside(CarMeshBuilder b, CargoRoom room, VehicleStyle s, CarDetail detail, bool cold)
        {
            float w = room.wall;
            float y0 = room.floor;
            float y1 = room.ceiling;
            float z1 = room.front;
            float rear = room.rear;
            float z0 = rear + 0.04f;
            float d = room.doorHalf;
            float t = room.doorTop;
            Color32 wall = cold ? Cold : Lining;
            b.Face(new Vector3(-w, y0, rear), new Vector3(-w, y0, z1), new Vector3(w, y0, z1), new Vector3(w, y0, rear), Vector3.up, cold ? Metal : Board);
            b.Face(new Vector3(-w, y1, z0), new Vector3(-w, y1, z1), new Vector3(w, y1, z1), new Vector3(w, y1, z0), Vector3.down, wall);
            b.Face(new Vector3(-w, y0, z1), new Vector3(-w, y1, z1), new Vector3(w, y1, z1), new Vector3(w, y0, z1), Vector3.back, wall);
            b.Face(new Vector3(-w, t, z0), new Vector3(-w, y1, z0), new Vector3(w, y1, z0), new Vector3(w, t, z0), Vector3.forward, wall);
            b.Face(new Vector3(-w, t, rear), new Vector3(-w, t, z0), new Vector3(w, t, z0), new Vector3(w, t, rear), Vector3.down, Frame);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * w;
                Vector3 inward = new Vector3(-side, 0f, 0f);
                b.Face(new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(x, y0, z1), inward, wall);
                b.Face(new Vector3(side * d, y0, rear), new Vector3(side * d, t, rear), new Vector3(side * d, t, z0), new Vector3(side * d, y0, z0), inward, Frame);
                if (detail == CarDetail.Far)
                {
                    continue;
                }
                if (!cold)
                {
                    int ribs = Mathf.Max(3, Mathf.RoundToInt((z1 - z0) / 1.1f));
                    for (int i = 0; i < ribs; i++)
                    {
                        float z = Mathf.Lerp(z0 + 0.3f, z1 - 0.2f, i / (ribs - 1f));
                        b.Box(new Vector3(Mathf.Min(x, x - side * 0.022f), y0, z - 0.03f), new Vector3(Mathf.Max(x, x - side * 0.022f), y1, z + 0.03f), Rib);
                    }
                }
                b.Box(new Vector3(Mathf.Min(x, x - side * 0.03f), y0 + 0.9f, z0 + 0.1f), new Vector3(Mathf.Max(x, x - side * 0.03f), y0 + 1.02f, z1 - 0.05f), Metal);
            }
            if (detail == CarDetail.Far)
            {
                return;
            }
            // Lamps along the roof, and in a fridge the blower high at the front.
            for (float z = z0 + 1f; z < z1 - 0.6f; z += 2.2f)
            {
                b.Box(new Vector3(-0.09f, y1 - 0.03f, z - 0.3f), new Vector3(0.09f, y1, z + 0.3f), Lamp);
            }
            if (cold)
            {
                b.Box(new Vector3(-0.8f, y1 - 0.34f, z1 - 0.36f), new Vector3(0.8f, y1 - 0.05f, z1), Metal);
                for (int i = -1; i <= 1; i++)
                {
                    b.Box(new Vector3(i * 0.5f - 0.18f, y1 - 0.31f, z1 - 0.37f), new Vector3(i * 0.5f + 0.18f, y1 - 0.09f, z1 - 0.36f), CarBodyBuilder.Dark);
                }
            }
        }
    }
}
