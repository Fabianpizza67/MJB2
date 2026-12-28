using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// What makes a delivery van an ambulance: the stripes, a white field with a green cross, windows in the back doors, a second row of blue lamps at the
    /// back, and inside a stretcher on the floor, a bench, cupboards and a drip.
    /// </summary>
    public static class AmbulanceBox
    {
        public static readonly Color32 Yellow = new Color32(244, 200, 44, 200);
        public static readonly Color32 Blue = new Color32(30, 76, 158, 200);
        public static readonly Color32 Red = new Color32(204, 48, 40, 200);
        private static readonly Color32 White = new Color32(238, 240, 238, 180);
        private static readonly Color32 Green = new Color32(36, 136, 84, 180);
        private static readonly Color32 Window = new Color32(36, 46, 54, 230);
        private static readonly Color32 Steel = new Color32(168, 174, 178, 160);
        private static readonly Color32 Orange = new Color32(230, 118, 36, 60);
        private static readonly Color32 Sheet = new Color32(232, 236, 238, 20);
        private static readonly Color32 Cupboard = new Color32(214, 222, 224, 80);
        private static readonly Color32 Black = new Color32(32, 34, 38, 40);
        private static readonly Color32 Beacon = new Color32(30, 52, 120, 255);

        /// <summary>On the outside of the box. <paramref name="half"/>: the side wall; the box goes from rear to front and from low to shoulder.</summary>
        public static void Outside(CarMeshBuilder b, float half, float rear, float front, float low, float shoulder, float top, CarDetail detail)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (half + 0.005f);
                Vector3 to = new Vector3(side, 0f, 0f);
                Quad(b, x, rear + 0.02f, front - 0.02f, low + 0.1f, low + 0.2f, to, Blue);
                int count = Mathf.Max(3, Mathf.RoundToInt((front - rear) / 0.34f));
                float step = (front - rear - 0.24f) / count;
                for (int i = 0; detail != CarDetail.Far && i < count; i += 2)
                {
                    float z = rear + 0.04f + i * step;
                    b.Face(new Vector3(x, low + 0.2f, z), new Vector3(x, low + 0.52f, z + 0.18f), new Vector3(x, low + 0.52f, z + 0.18f + step), new Vector3(x, low + 0.2f, z + step), to, Red);
                }
                Quad(b, x, rear + 0.16f, front - 0.2f, low + 0.62f, shoulder - 0.06f, to, White);
                if (detail != CarDetail.Far)
                {
                    float middle = (rear + front) * 0.5f;
                    float y = (low + 0.62f + shoulder - 0.06f) * 0.5f;
                    float x2 = side * (half + 0.009f);
                    Quad(b, x2, middle - 0.16f, middle + 0.16f, y - 0.05f, y + 0.05f, to, Green);
                    Quad(b, x2, middle - 0.05f, middle + 0.05f, y - 0.16f, y + 0.16f, to, Green);
                }
                // Lamps at the back of the roof.
                b.Box(new Vector3(side > 0 ? 0.36f : -0.78f, top - 0.01f, rear + 0.06f), new Vector3(side > 0 ? 0.78f : -0.36f, top + 0.09f, rear + 0.26f), Beacon, false);
            }
            if (detail == CarDetail.High)
            {
                b.Box(new Vector3(-0.82f, top - 0.02f, rear + 0.04f), new Vector3(0.82f, top + 0.012f, rear + 0.28f), Black, false);
                b.Box(new Vector3(-0.3f, top - 0.02f, front - 1.3f), new Vector3(0.3f, top + 0.05f, front - 0.8f), Steel, false);
            }
        }

        /// <summary>On one back door: a window and slanted red marks. Part of the loose door.</summary>
        public static void Door(CarMeshBuilder b, int side, float low, float rear)
        {
            float z = rear - 0.005f;
            float x0 = side > 0 ? 0.12f : -VanCargo.DoorHalf + 0.08f;
            float x1 = side > 0 ? VanCargo.DoorHalf - 0.08f : -0.12f;
            b.Face(new Vector3(x0, 1.62f, z), new Vector3(x0, 2.02f, z), new Vector3(x1, 2.02f, z), new Vector3(x1, 1.62f, z), Vector3.back, Window);
            for (int i = 0; i < 3; i++)
            {
                float a = side * (0.03f + i * 0.19f);
                float c = side * (0.03f + i * 0.19f + 0.1f);
                float shift = side * 0.08f;
                b.Face(new Vector3(a, low + 0.05f, z), new Vector3(a + shift, low + 0.3f, z), new Vector3(c + shift, low + 0.3f, z), new Vector3(c, low + 0.05f, z), Vector3.back, Red);
            }
        }

        public static void Inside(CarMeshBuilder b, float rear, CarDetail detail)
        {
            const float floor = VanCargo.Floor;
            const float wall = VanCargo.Wall;
            const float front = VanCargo.Front;
            // The stretcher lies on its rail, so whoever is on it is no higher than the floor of the deck.
            b.Box(new Vector3(-0.72f, floor + 0.004f, -2.3f), new Vector3(-0.12f, floor + 0.05f, -0.3f), Steel);
            b.Box(new Vector3(-0.69f, floor + 0.05f, -2.27f), new Vector3(-0.15f, floor + 0.09f, -0.33f), Orange);
            b.Box(new Vector3(-0.62f, floor + 0.09f, -2.22f), new Vector3(-0.22f, floor + 0.15f, -1.92f), Sheet);
            if (detail != CarDetail.High)
            {
                return;
            }
            // A bench on the other side, cupboards at the front and along the roof.
            b.Box(new Vector3(wall - 0.4f, floor + 0.38f, -1.6f), new Vector3(wall, floor + 0.46f, -0.5f), Black);
            b.Box(new Vector3(wall - 0.34f, floor, -1.5f), new Vector3(wall, floor + 0.38f, -0.6f), Cupboard);
            b.Box(new Vector3(-wall, floor + 0.95f, -1.9f), new Vector3(-wall + 0.24f, floor + 1.4f, front - 0.05f), Cupboard);
            b.Box(new Vector3(-wall, floor, front - 0.32f), new Vector3(wall, floor + 0.85f, front - 0.01f), Cupboard);
            for (int i = 0; i < 4; i++)
            {
                float x = -wall + 0.2f + i * 0.44f;
                b.Box(new Vector3(x, floor + 0.1f, front - 0.33f), new Vector3(x + 0.38f, floor + 0.75f, front - 0.315f), i % 2 == 0 ? White : Blue);
            }
            b.Box(new Vector3(-0.66f, floor + 1.42f, -1.5f), new Vector3(-0.54f, floor + 1.5f, -1.38f), Steel);
            b.Box(new Vector3(-0.64f, floor + 1.12f, -1.47f), new Vector3(-0.56f, floor + 1.4f, -1.41f), White);
            b.Box(new Vector3(-0.3f, VanCargo.Ceiling - 0.03f, rear + 0.5f), new Vector3(0.3f, VanCargo.Ceiling - 0.005f, front - 0.5f), new Color32(255, 252, 240, 60));
        }

        private static void Quad(CarMeshBuilder b, float x, float z0, float z1, float y0, float y1, Vector3 to, Color32 colour)
        {
            b.Face(new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(x, y0, z1), to, colour);
        }
    }
}
