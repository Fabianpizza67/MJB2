using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The invented signs of the invented brands, as a few small raised plates: Lindro an L with a dot, Corvane an open ring with six sides, Astrel a roof over a line.</summary>
    public static class CarBadges
    {
        private static readonly Color32 Metal = new Color32(196, 200, 206, 240);
        private static readonly Color32 Ground = new Color32(20, 21, 24, 200);
        private const float Size = 0.045f;

        public static void Add(CarMeshBuilder b, CarBodyShape c, int dir)
        {
            float v = dir > 0 ? c.face == CarFace.Split || c.face == CarFace.Closed ? 0.82f : 0.93f : 0.8f;
            if (dir < 0 && c.tailBar)
            {
                v = 0.68f;
            }
            Vector3 centre = CarLampMeshes.On(c, dir, 0f, v, 0.007f);
            Vector3 up = (CarLampMeshes.On(c, dir, 0f, v + 0.03f, 0.007f) - CarLampMeshes.On(c, dir, 0f, v - 0.03f, 0.007f)).normalized;
            // As somebody in front of the sign reads it.
            Vector3 right = new Vector3(-dir, 0f, 0f);
            Vector3 outward = new Vector3(0f, 0.2f, dir);
            Vector3 off = Vector3.Cross(up, right).normalized * 0.003f;
            if (Vector3.Dot(off, outward) < 0f)
            {
                off = -off;
            }
            Pen pen = new Pen { b = b, centre = centre + off, right = right * Size, up = up * Size, outward = outward };
            for (int i = 0; i < 10; i++)
            {
                float a0 = i * Mathf.PI * 0.2f;
                float a1 = (i + 1) * Mathf.PI * 0.2f;
                b.Tri(centre, centre + (right * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * Size * 1.25f, centre + (right * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * Size * 1.25f, outward, Ground);
            }
            switch (c.brand)
            {
                case "Corvane":
                    for (int i = 0; i < 5; i++)
                    {
                        // One side of the six is open, to the right.
                        float a0 = (i + 0.5f) * Mathf.PI / 3f;
                        float a1 = a0 + Mathf.PI / 3f;
                        pen.Line(Mathf.Cos(a0) * 0.8f, Mathf.Sin(a0) * 0.8f, Mathf.Cos(a1) * 0.8f, Mathf.Sin(a1) * 0.8f, 0.2f);
                    }
                    break;
                case "Astrel":
                    pen.Line(-0.75f, -0.05f, 0f, 0.75f, 0.2f);
                    pen.Line(0.75f, -0.05f, 0f, 0.75f, 0.2f);
                    pen.Line(-0.6f, -0.5f, 0.6f, -0.5f, 0.2f);
                    break;
                default:
                    pen.Line(-0.35f, 0.75f, -0.35f, -0.6f, 0.24f);
                    pen.Line(-0.35f, -0.5f, 0.55f, -0.5f, 0.24f);
                    pen.Line(0.3f, 0.2f, 0.56f, 0.2f, 0.26f);
                    break;
            }
        }

        private struct Pen
        {
            public CarMeshBuilder b;
            public Vector3 centre;
            public Vector3 right;
            public Vector3 up;
            public Vector3 outward;

            public void Line(float x0, float y0, float x1, float y1, float wide)
            {
                Vector2 way = new Vector2(x1 - x0, y1 - y0).normalized * wide * 0.5f;
                Vector2 across = new Vector2(-way.y, way.x);
                b.Face(At(x0 + across.x, y0 + across.y), At(x1 + across.x, y1 + across.y), At(x1 - across.x, y1 - across.y), At(x0 - across.x, y0 - across.y), outward, Metal);
            }

            private Vector3 At(float x, float y)
            {
                return centre + right * x + up * y;
            }
        }
    }
}
