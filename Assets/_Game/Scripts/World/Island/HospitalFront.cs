using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>
    /// What makes the outside of the hospital: light panels, bands in teal, a wide glass-and-steel roof over the entrance with big letters, and a roof over the
    /// bays of the ambulances. The walls and windows themselves come from <see cref="TownBuilder"/>. Any thread.
    /// </summary>
    public static class HospitalFront
    {
        public static readonly Color32 WallColour = new Color32(226, 229, 227, 0);
        public static readonly Color32 Teal = new Color32(34, 118, 124, 0);
        private static readonly Color32 Panel = new Color32(204, 211, 210, 0);
        private static readonly Color32 Wood = new Color32(158, 122, 88, 0);
        private static readonly Color32 Steel = new Color32(92, 100, 106, 0);
        private static readonly Color32 White = new Color32(240, 242, 240, 0);
        private static readonly Color32 Lamp = new Color32(255, 246, 220, 0);
        private static readonly Color32 Yellow = new Color32(226, 186, 52, 0);
        private static readonly Color32 Letters = new Color32(255, 252, 244, 255);

        // The roof over the entrance (from the middle of the door) and the one over the ambulances: also where it stays dry (RainRoofs).
        public const float PorchWide = 6.2f;
        public const float PorchDeep = 5.4f;
        public const float PorchLow = 3.35f;
        public const float BayLeft = 10.2f;
        public const float BayRight = 23.0f;
        public const float BayDeep = 9.9f;
        public const float BayLow = 3.75f;

        public static void Build(CityMesh m, IslandBuilding b, float half, float h)
        {
            m.Kind = SurfaceKind.Plain;
            const Faces flat = Faces.Back;
            for (int f = 1; f < b.floors; f++)
            {
                // Bands between the floors, all around.
                float y = f * b.floorHeight + 0.05f;
                m.Box(new Vector3(-half - 0.05f, y, 0f), new Vector3(half + 0.05f, y + 0.42f, 0.05f), f == 1 ? Teal : Panel, false, flat);
                m.Box(new Vector3(-half - 0.05f, y, -b.depth - 0.05f), new Vector3(half + 0.05f, y + 0.42f, -b.depth), f == 1 ? Teal : Panel, false, Faces.Front);
                m.Box(new Vector3(-half - 0.05f, y, -b.depth), new Vector3(-half, y + 0.42f, 0f), f == 1 ? Teal : Panel, false, Faces.Right | Faces.Front | Faces.Back);
                m.Box(new Vector3(half, y, -b.depth), new Vector3(half + 0.05f, y + 0.42f, 0f), f == 1 ? Teal : Panel, false, Faces.Left | Faces.Front | Faces.Back);
            }
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / 2.6f));
            for (int c = 1; c < columns; c++)
            {
                // Upright ribs between the windows of the upper floors; warm wood beside some of them.
                float x = -half + c * 2f * half / columns;
                bool wood = c % 4 == 0;
                float w = wood ? 0.42f : 0.05f;
                for (int f = 1; f < b.floors; f++)
                {
                    float y = f * b.floorHeight;
                    m.Box(new Vector3(x - w, y + 0.47f, 0f), new Vector3(x + w, y + b.floorHeight + 0.05f, 0.045f), wood ? Wood : Panel, false, flat | Faces.Top | Faces.Bottom);
                }
            }
            // The side walls: the same ribs, with one broad strip of wood.
            for (int f = 1; f < b.floors; f++)
            {
                float y = f * b.floorHeight;
                for (int i = 1; i < 8; i++)
                {
                    bool wood = i == 2 || i == 6;
                    float w = wood ? 0.75f : 0.05f;
                    float z = -b.depth * i / 8f;
                    m.Box(new Vector3(-half - 0.045f, y + 0.47f, z - w), new Vector3(-half, y + b.floorHeight + 0.05f, z + w), wood ? Wood : Panel, false, Faces.Right | Faces.Top | Faces.Bottom);
                    m.Box(new Vector3(half, y + 0.47f, z - w), new Vector3(half + 0.045f, y + b.floorHeight + 0.05f, z + w), wood ? Wood : Panel, false, Faces.Left | Faces.Top | Faces.Bottom);
                }
            }
            // A dark foot along the wall.
            float open = DoorPlan.EntranceWidth(b) * 0.5f + 0.12f;
            m.Box(new Vector3(-half - 0.03f, 0f, 0f), new Vector3(b.door - open, 0.35f, 0.035f), Steel, false, flat | Faces.Bottom);
            m.Box(new Vector3(b.door + open, 0f, 0f), new Vector3(half + 0.03f, 0.35f, 0.035f), Steel, false, flat | Faces.Bottom);
            Entrance(m, b);
            Ambulances(m);
            TopSign(m, half, h);
        }

        private static void Entrance(CityMesh m, IslandBuilding b)
        {
            const float wide = PorchWide;
            const float deep = PorchDeep;
            const float low = PorchLow;
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(b.door - wide, low, 0.05f), new Vector3(b.door + wide, low + 0.5f, deep), White, false, Faces.Back);
            m.Box(new Vector3(b.door - wide - 0.02f, low + 0.06f, 0.06f), new Vector3(b.door + wide + 0.02f, low + 0.44f, deep + 0.03f), Teal, false, Faces.Back | Faces.Top | Faces.Bottom);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Post(new Vector3(b.door + s * (wide - 0.6f), 0f, deep - 0.6f), 0.11f, low, Steel, 10);
                m.Solid(new Vector3(b.door + s * (wide - 0.6f) - 0.1f, 0f, deep - 0.7f), new Vector3(b.door + s * (wide - 0.6f) + 0.1f, low, deep - 0.5f));
                // Planters with green beside the door, and a bench.
                float x = b.door + s * 3.3f;
                m.Box(new Vector3(x - 1.2f, 0f, 0.35f), new Vector3(x + 1.2f, 0.55f, 1.05f), Steel, true, Faces.Bottom);
                m.Box(new Vector3(x - 1.12f, 0.55f, 0.43f), new Vector3(x + 1.12f, 0.6f, 0.97f), new Color32(70, 54, 42, 0), false, Faces.Bottom | Faces.Sides);
                for (int i = 0; i < 5; i++)
                {
                    float at = x - 0.9f + i * 0.45f;
                    float size = 0.2f + (i * 7 % 3) * 0.04f;
                    m.Box(new Vector3(at - size, 0.58f, 0.7f - size * 0.9f), new Vector3(at + size, 0.62f + size * 1.7f, 0.7f + size * 0.9f), i % 2 == 0 ? new Color32(74, 112, 62, 0) : new Color32(92, 128, 70, 0), false, Faces.Bottom);
                }
                m.Kind = SurfaceKind.Wood;
                m.Box(new Vector3(x - 0.9f, 0.4f, 1.5f), new Vector3(x + 0.9f, 0.47f, 1.95f), Wood, true);
                m.Kind = SurfaceKind.Plain;
                m.Box(new Vector3(x - 0.75f, 0f, 1.55f), new Vector3(x - 0.67f, 0.4f, 1.9f), Steel, false, Faces.Top | Faces.Bottom);
                m.Box(new Vector3(x + 0.67f, 0f, 1.55f), new Vector3(x + 0.75f, 0.4f, 1.9f), Steel, false, Faces.Top | Faces.Bottom);
            }
            m.Kind = SurfaceKind.Lit;
            for (int i = 0; i < 4; i++)
            {
                float x = b.door - 3.6f + i * 2.4f;
                m.Box(new Vector3(x - 0.5f, low - 0.02f, 2.5f), new Vector3(x + 0.5f, low, 2.75f), Lamp, false, Faces.Top);
            }
            m.Kind = SurfaceKind.Plain;
            m.Text(b.name, new Vector3(b.door + 0.35f, low + 0.25f, deep + 0.05f), 0f, new Vector2(4.6f, 0.36f), Letters);
            Cross(m, b.door - 2.5f, low + 0.25f, deep + 0.03f, 0.32f, White);
        }

        /// <summary>A roof over the three bays, with yellow marks on the ground and a board above each bay.</summary>
        private static void Ambulances(CityMesh m)
        {
            const float left = BayLeft;
            const float right = BayRight;
            const float deep = BayDeep;
            const float low = BayLow;
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(left, low, 0.05f), new Vector3(right, low + 0.32f, deep), White, false, Faces.Back);
            m.Box(new Vector3(left - 0.02f, low + 0.05f, 0.06f), new Vector3(right + 0.02f, low + 0.27f, deep + 0.03f), Yellow, false, Faces.Back | Faces.Top | Faces.Bottom);
            float[] posts = { left + 0.25f, 14.6f, 18.6f, right - 0.25f };
            for (int i = 0; i < posts.Length; i++)
            {
                m.Post(new Vector3(posts[i], 0f, deep - 0.4f), 0.09f, low, Steel, 8);
                m.Solid(new Vector3(posts[i] - 0.09f, 0f, deep - 0.49f), new Vector3(posts[i] + 0.09f, low, deep - 0.31f));
            }
            for (int i = 0; i < HospitalPlaces.Bays; i++)
            {
                float x = 12.6f + i * 4f;
                m.Kind = SurfaceKind.Lit;
                m.Box(new Vector3(x - 0.7f, low - 0.02f, 4.6f), new Vector3(x + 0.7f, low, 4.85f), Lamp, false, Faces.Top);
                m.Kind = SurfaceKind.Plain;
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Face(new Vector3(x + s * 1.85f - 0.06f, 0.045f, 2.2f), new Vector3(x + s * 1.85f + 0.06f, 0.045f, 2.2f), new Vector3(x + s * 1.85f + 0.06f, 0.045f, 9.4f), new Vector3(x + s * 1.85f - 0.06f, 0.045f, 9.4f), Vector3.up, Yellow);
                }
            }
            m.Text("Ambulance", new Vector3((left + right) * 0.5f, low + 0.16f, deep + 0.045f), 0f, new Vector2(2.6f, 0.2f), new Color32(30, 34, 38, 255));
        }

        private static void TopSign(CityMesh m, float half, float h)
        {
            // A lit sign on the edge of the roof, to be seen from the street.
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(-half + 1.2f, h - 1.75f, 0.05f), new Vector3(-half + 2.9f, h - 0.05f, 0.2f), Teal, false, Faces.Back);
            Cross(m, -half + 2.05f, h - 0.9f, 0.2f, 1.15f, White);
            m.Kind = SurfaceKind.Plain;
        }

        private static void Cross(CityMesh m, float x, float y, float z, float size, Color32 colour)
        {
            m.Kind = SurfaceKind.Lit;
            float a = size * 0.5f;
            float b = size * 0.17f;
            m.Box(new Vector3(x - a, y - b, z), new Vector3(x + a, y + b, z + 0.03f), colour, false, Faces.Back);
            m.Box(new Vector3(x - b, y - a, z), new Vector3(x + b, y + a, z + 0.03f), colour, false, Faces.Back);
            m.Kind = SurfaceKind.Plain;
        }
    }
}
