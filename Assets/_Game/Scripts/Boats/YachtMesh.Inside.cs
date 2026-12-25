using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>The inside of the yacht: lounge, kitchen, steering stand, the stairs and the bedroom.</summary>
    public static partial class YachtMesh
    {
        private static readonly Color32 Wall1 = new Color32(222, 218, 208, 0);
        private static readonly Color32 Oak = new Color32(170, 134, 92, 0);
        private static readonly Color32 Walnut = new Color32(104, 74, 50, 0);
        private static readonly Color32 Sofa = new Color32(70, 92, 112, 0);
        private static readonly Color32 SofaLight = new Color32(92, 116, 138, 0);
        private static readonly Color32 Stone = new Color32(58, 60, 64, 0);
        private static readonly Color32 Linen = new Color32(232, 230, 224, 0);
        private static readonly Color32 Blanket = new Color32(48, 78, 106, 0);
        private static readonly Color32 Warm = new Color32(255, 236, 204, 0);

        public static CityMesh Inside()
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            Floors(m);
            Lounge(m);
            Kitchen(m);
            HelmStand(m);
            Bedroom(m);
            return m;
        }

        private static void Floors(CityMesh m)
        {
            const float w = YachtPlan.WallIn;
            const float d = YachtPlan.Deck;
            m.Kind = SurfaceKind.Wood;
            m.Face(new Vector3(-w, d, YachtPlan.SalonBack - 0.06f), new Vector3(-w, d, YachtPlan.StairsStart), new Vector3(w, d, YachtPlan.StairsStart), new Vector3(w, d, YachtPlan.SalonBack - 0.06f), Vector3.up, Oak);
            m.Face(new Vector3(-w, d, YachtPlan.StairsStart), new Vector3(-w, d, 2.2f), new Vector3(YachtPlan.StairsLeft, d, 2.2f), new Vector3(YachtPlan.StairsLeft, d, YachtPlan.StairsStart), Vector3.up, Oak);
            for (int i = 0; i < 4; i++)
            {
                float top = d - 0.305f * (i + 1);
                float z = YachtPlan.StairsStart + YachtPlan.Tread * i;
                float end = i < 3 ? z + YachtPlan.Tread : 2.3f;
                m.Kind = SurfaceKind.Wood;
                m.Face(new Vector3(YachtPlan.StairsLeft, top, z), new Vector3(YachtPlan.StairsLeft, top, end), new Vector3(w, top, end), new Vector3(w, top, z), Vector3.up, Walnut);
                m.Kind = SurfaceKind.Plain;
                m.Face(new Vector3(YachtPlan.StairsLeft, top, z), new Vector3(YachtPlan.StairsLeft, top + 0.305f, z), new Vector3(w, top + 0.305f, z), new Vector3(w, top, z), Vector3.forward, Wall1);
            }
            // The walls of the stairwell and its rail.
            m.Face(new Vector3(YachtPlan.StairsLeft, YachtPlan.Cabin, YachtPlan.StairsStart), new Vector3(YachtPlan.StairsLeft, d, YachtPlan.StairsStart), new Vector3(YachtPlan.StairsLeft, d, 2.3f), new Vector3(YachtPlan.StairsLeft, YachtPlan.Cabin, 2.3f), Vector3.right, Wall1);
            m.Face(new Vector3(w, YachtPlan.Cabin, YachtPlan.StairsStart), new Vector3(w, 1.6f, YachtPlan.StairsStart), new Vector3(w, 1.6f, 2.3f), new Vector3(w, YachtPlan.Cabin, 2.3f), Vector3.left, Wall1);
            m.Box(new Vector3(YachtPlan.StairsLeft - 0.05f, 1.66f, YachtPlan.StairsStart), new Vector3(YachtPlan.StairsLeft, 1.72f, 2.15f), Walnut);
            for (int i = 0; i < 4; i++)
            {
                float z = Mathf.Lerp(YachtPlan.StairsStart, 2.1f, i / 3f);
                m.Box(new Vector3(YachtPlan.StairsLeft - 0.04f, d, z), new Vector3(YachtPlan.StairsLeft - 0.01f, 1.66f, z + 0.03f), Steel);
            }
            // Under the window at the front, and the wall above the opening of the stairs.
            m.Face(new Vector3(-w, d, 2.15f), new Vector3(-w, 1.72f, 2.15f), new Vector3(YachtPlan.StairsLeft, 1.72f, 2.15f), new Vector3(YachtPlan.StairsLeft, d, 2.15f), Vector3.back, Wall1);
            m.Face(new Vector3(YachtPlan.StairsLeft, 1.5f, 2.15f), new Vector3(YachtPlan.StairsLeft, 1.72f, 2.15f), new Vector3(w, 1.72f, 2.15f), new Vector3(w, 1.5f, 2.15f), Vector3.back, Wall1);
            m.Face(new Vector3(-w, 1.72f, 2.15f), new Vector3(-w, 1.72f, 2.42f), new Vector3(w, 1.72f, 2.42f), new Vector3(w, 1.72f, 2.15f), Vector3.up, Walnut);
            // Two strips of light on the ceiling.
            m.Kind = SurfaceKind.Lit;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(s * 0.55f - 0.03f, 2.885f, -2.2f), new Vector3(s * 0.55f + 0.03f, 2.9f, 1.8f), Warm);
            }
            m.Kind = SurfaceKind.Plain;
        }

        private static void Lounge(CityMesh m)
        {
            const float d = YachtPlan.Deck;
            m.Box(new Vector3(-1.3f, d, -2.5f), new Vector3(-0.76f, 1.12f, -0.1f), Walnut);
            for (int i = 0; i < 3; i++)
            {
                float z = -2.48f + i * 0.79f;
                m.Box(new Vector3(-1.2f, 1.12f, z), new Vector3(-0.72f, 1.27f, z + 0.77f), i == 1 ? SofaLight : Sofa);
                m.Box(new Vector3(-1.3f, 1.2f, z), new Vector3(-1.16f, 1.68f, z + 0.77f), i == 1 ? SofaLight : Sofa);
            }
            m.Kind = SurfaceKind.Wood;
            m.Box(new Vector3(-0.5f, 1.44f, -1.75f), new Vector3(-0.12f, 1.48f, -0.75f), Oak);
            m.Kind = SurfaceKind.Plain;
            m.Post(new Vector3(-0.31f, d, -1.25f), 0.045f, 0.64f, Steel, 8);
            m.Box(new Vector3(-0.44f, 1.48f, -1.5f), new Vector3(-0.24f, 1.5f, -1.22f), new Color32(196, 90, 60, 0));
            m.Post(new Vector3(-0.25f, 1.48f, -0.95f), 0.035f, 0.09f, White, 8);
        }

        private static void Kitchen(CityMesh m)
        {
            const float d = YachtPlan.Deck;
            m.Box(new Vector3(0.79f, d, -2.5f), new Vector3(1.3f, 0.9f, -0.45f), Dark);
            m.Box(new Vector3(0.76f, 0.9f, -2.5f), new Vector3(1.3f, 1.66f, -0.45f), Cream);
            m.Box(new Vector3(0.74f, 1.66f, -2.52f), new Vector3(1.3f, 1.71f, -0.45f), Stone);
            for (int i = 0; i < 4; i++)
            {
                float z = -2.45f + i * 0.5f;
                m.Box(new Vector3(0.745f, 1.5f, z + 0.1f), new Vector3(0.76f, 1.53f, z + 0.36f), Steel);
                m.Box(new Vector3(0.755f, 0.95f, z + 0.485f), new Vector3(0.762f, 1.62f, z + 0.495f), Walnut);
            }
            // The sink with its tap, and the stove.
            m.Box(new Vector3(0.86f, 1.712f, -1.75f), new Vector3(1.16f, 1.716f, -1.35f), Steel);
            m.Box(new Vector3(0.9f, 1.717f, -1.71f), new Vector3(1.12f, 1.719f, -1.39f), Dark);
            m.Post(new Vector3(1.2f, 1.71f, -1.55f), 0.014f, 0.24f, Steel, 6);
            BoatMesh.Beam(m, new Vector3(1.2f, 1.95f, -1.55f), new Vector3(1.03f, 1.93f, -1.55f), 0.012f, Steel);
            m.Box(new Vector3(0.84f, 1.712f, -1.08f), new Vector3(1.22f, 1.718f, -0.55f), Dark);
            Ring(m, new Vector3(1.03f, 1.72f, -0.94f), 0.06f, 0.085f, Steel);
            Ring(m, new Vector3(1.03f, 1.72f, -0.69f), 0.045f, 0.07f, Steel);
            // The radio.
            m.Box(new Vector3(0.86f, 1.71f, -2.5f), new Vector3(1.18f, 1.9f, -2.36f), Dark);
            m.Kind = SurfaceKind.Lit;
            m.Face(new Vector3(0.95f, 1.8f, -2.355f), new Vector3(0.95f, 1.86f, -2.355f), new Vector3(1.09f, 1.86f, -2.355f), new Vector3(1.09f, 1.8f, -2.355f), Vector3.forward, new Color32(120, 200, 230, 0));
            m.Kind = SurfaceKind.Plain;
            // The fridge.
            m.Box(new Vector3(0.76f, d, -0.45f), new Vector3(1.3f, 2.56f, 0.05f), Steel);
            m.Box(new Vector3(0.75f, 1.72f, -0.44f), new Vector3(0.761f, 1.735f, 0.04f), Dark);
            m.Box(new Vector3(0.735f, 1.8f, -0.38f), new Vector3(0.76f, 2.2f, -0.355f), Dark);
        }

        private static void HelmStand(CityMesh m)
        {
            const float d = YachtPlan.Deck;
            m.Box(new Vector3(-1.3f, d, 1.62f), new Vector3(-0.2f, 1.62f, 2.15f), Walnut);
            m.Face(new Vector3(-1.3f, 1.62f, 1.6f), new Vector3(-1.3f, 1.86f, 2.02f), new Vector3(-0.2f, 1.86f, 2.02f), new Vector3(-0.2f, 1.62f, 1.6f), new Vector3(0f, 1f, -0.6f), Dark);
            m.Face(new Vector3(-1.3f, 1.86f, 2.02f), new Vector3(-1.3f, 1.8f, 2.15f), new Vector3(-0.2f, 1.8f, 2.15f), new Vector3(-0.2f, 1.86f, 2.02f), Vector3.up, Dark);
            m.Triangle(new Vector3(-0.2f, 1.62f, 1.6f), new Vector3(-0.2f, 1.86f, 2.02f), new Vector3(-0.2f, 1.62f, 2.15f), Vector3.right, Walnut);
            // The chair on its foot.
            m.Post(new Vector3(-0.75f, d, 0.86f), 0.06f, 0.55f, Steel, 8);
            m.Box(new Vector3(-1.0f, 1.35f, 0.62f), new Vector3(-0.5f, 1.45f, 1.02f), Sofa);
            m.Box(new Vector3(-0.98f, 1.45f, 0.58f), new Vector3(-0.52f, 2.0f, 0.68f), Sofa);
            m.Box(new Vector3(-0.95f, 0.94f, 1.0f), new Vector3(-0.55f, 0.98f, 1.2f), Steel);
        }

        private static void Bedroom(CityMesh m)
        {
            const float y0 = YachtPlan.Cabin;
            const float y1 = 1.51f;
            float[] at = { 2.2f, 3.3f, 3.3f, 4.3f, 4.3f, 5.2f };
            float[] half = { 1.45f, 1.45f, 1.2f, 1.2f, 0.8f, 0.8f };
            for (int i = 0; i < 3; i++)
            {
                float a = at[i * 2];
                float b = at[i * 2 + 1];
                float x = half[i * 2];
                if (i < 2)
                {
                    // Under the head of the bed there is nothing to see.
                    m.Kind = SurfaceKind.Wood;
                    m.Face(new Vector3(-x, y0, a), new Vector3(-x, y0, b), new Vector3(x, y0, b), new Vector3(x, y0, a), Vector3.up, Oak);
                    m.Kind = SurfaceKind.Plain;
                }
                m.Face(new Vector3(-x, y1, a), new Vector3(-x, y1, b), new Vector3(x, y1, b), new Vector3(x, y1, a), Vector3.down, White);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Face(new Vector3(s * x, y0, a), new Vector3(s * x, 0.62f, a), new Vector3(s * x, 0.62f, b), new Vector3(s * x, y0, b), new Vector3(-s, 0f, 0f), Walnut);
                    m.Face(new Vector3(s * x, 0.62f, a), new Vector3(s * x, y1, a), new Vector3(s * x, y1, b), new Vector3(s * x, 0.62f, b), new Vector3(-s, 0f, 0f), Wall1);
                    if (i < 2)
                    {
                        m.Kind = SurfaceKind.InsideWindow;
                        float mid = (a + b) * 0.5f;
                        m.Face(new Vector3(s * (x - 0.01f), 1.06f, mid - 0.2f), new Vector3(s * (x - 0.01f), 1.28f, mid - 0.2f), new Vector3(s * (x - 0.01f), 1.28f, mid + 0.2f), new Vector3(s * (x - 0.01f), 1.06f, mid + 0.2f), new Vector3(-s, 0f, 0f), new Color32(150, 190, 214, 0));
                        m.Kind = SurfaceKind.Plain;
                    }
                    if (i > 0)
                    {
                        float wide = half[i * 2 - 1];
                        m.Face(new Vector3(s * x, y0, a), new Vector3(s * x, y1, a), new Vector3(s * wide, y1, a), new Vector3(s * wide, y0, a), Vector3.back, Wall1);
                    }
                }
            }
            m.Face(new Vector3(-0.8f, y0, 5.2f), new Vector3(-0.8f, y1, 5.2f), new Vector3(0.8f, y1, 5.2f), new Vector3(0.8f, y0, 5.2f), Vector3.back, Walnut);
            // Back towards the stairs.
            m.Face(new Vector3(-1.45f, y0, 2.2f), new Vector3(-1.45f, y1, 2.2f), new Vector3(YachtPlan.StairsLeft, y1, 2.2f), new Vector3(YachtPlan.StairsLeft, y0, 2.2f), Vector3.forward, Wall1);
            m.Face(new Vector3(YachtPlan.WallIn, y0, 2.2f), new Vector3(YachtPlan.WallIn, y1, 2.2f), new Vector3(1.45f, y1, 2.2f), new Vector3(1.45f, y0, 2.2f), Vector3.forward, Wall1);
            // The bed, two pillows, a lamp on each side and the wardrobe.
            // The head end lies between the walls of the bow, where the hull is narrow: only its top, or it would show from outside.
            const Faces hidden = Faces.Bottom | Faces.Front;
            m.Box(new Vector3(-0.75f, y0, 3.4f), new Vector3(0.75f, -0.1f, 4.3f), Walnut, false, hidden);
            m.Box(new Vector3(-0.72f, -0.1f, 3.44f), new Vector3(0.72f, 0.1f, 4.3f), Linen, false, hidden);
            m.Box(new Vector3(-0.78f, -0.1f, 4.3f), new Vector3(0.78f, 0.1f, 5.18f), Linen, false, Faces.Sides | Faces.Bottom);
            m.Box(new Vector3(-0.74f, -0.02f, 3.42f), new Vector3(0.74f, 0.125f, 4.5f), Blanket, false, hidden);
            m.Box(new Vector3(-0.64f, 0.1f, 4.68f), new Vector3(-0.08f, 0.22f, 5.08f), White);
            m.Box(new Vector3(0.08f, 0.1f, 4.68f), new Vector3(0.64f, 0.22f, 5.08f), White);
            m.Box(new Vector3(-1.45f, y0, 2.3f), new Vector3(-0.95f, 1.5f, 3.2f), Oak);
            m.Box(new Vector3(-0.955f, y0 + 0.05f, 2.745f), new Vector3(-0.945f, 1.46f, 2.755f), Walnut);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(-0.94f, 0.5f, 2.75f + s * 0.06f - 0.01f), new Vector3(-0.92f, 0.75f, 2.75f + s * 0.06f + 0.01f), Steel);
                m.Kind = SurfaceKind.Lit;
                m.Box(new Vector3(s * 0.55f - 0.05f, 0.7f, 5.12f), new Vector3(s * 0.55f + 0.05f, 0.84f, 5.2f), Warm);
                m.Kind = SurfaceKind.Plain;
            }
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(-0.5f, 1.495f, 2.9f), new Vector3(0.5f, 1.51f, 2.96f), Warm);
            m.Kind = SurfaceKind.Plain;
        }
    }
}
