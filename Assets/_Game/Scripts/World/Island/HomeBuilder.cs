using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>The outsides of the houses: canal houses with their gables, family houses in a row, the small church, and the shells of the
    /// buildings that can be entered. Runs on any thread.</summary>
    public static class HomeBuilder
    {
        public const float Wall = 0.3f;

        private static readonly Color32[] Bricks =
        {
            new Color32(150, 74, 56, 0), new Color32(122, 62, 50, 0), new Color32(176, 104, 74, 0), new Color32(96, 60, 52, 0),
            new Color32(196, 152, 112, 0), new Color32(138, 88, 70, 0), new Color32(168, 88, 60, 0), new Color32(206, 178, 146, 0)
        };

        /// <summary>The new town is lighter: pale yellow, cream, soft red and grey-blue fronts.</summary>
        private static readonly Color32[] Bright =
        {
            new Color32(226, 196, 140, 0), new Color32(214, 142, 104, 0), new Color32(232, 222, 200, 0), new Color32(176, 190, 196, 0),
            new Color32(208, 168, 134, 0), new Color32(188, 116, 88, 0), new Color32(222, 208, 172, 0), new Color32(168, 178, 150, 0)
        };

        private static readonly Color32[] Doors =
        {
            new Color32(30, 74, 58, 0), new Color32(38, 58, 96, 0), new Color32(120, 34, 34, 0), new Color32(46, 46, 50, 0),
            new Color32(214, 170, 60, 0), new Color32(84, 120, 130, 0)
        };

        public static readonly Color32 White = new Color32(236, 234, 226, 0);
        internal static readonly Color32 Roof = new Color32(88, 60, 54, 0);
        internal static readonly Color32 DarkRoof = new Color32(62, 64, 72, 0);
        internal static readonly Color32 Glass = new Color32(44, 58, 70, 0);
        internal static readonly Color32 Stone = new Color32(178, 172, 160, 0);

        public static Color32 Brick(IslandBuilding b)
        {
            switch (b.kind)
            {
                case "flats":
                    return new Color32(158, 150, 136, 0);
                case "rowhome":
                case "villa":
                    return Bright[b.colour % Bright.Length];
                case "canalhome":
                    return b.colour % 3 == 0 ? Bright[b.colour % Bright.Length] : Bricks[b.colour % Bricks.Length];
                default:
                    return Bricks[b.colour % Bricks.Length];
            }
        }

        public static void Build(CityMesh m, IslandBuilding b)
        {
            System.Random random = new System.Random(b.seed);
            m.Place(new Vector3(b.x, MapLayout.SidewalkTop, b.z), b.yaw);
            m.RoomTop = !b.CanEnter ? 0f : b.kind == "flats" || b.kind == HospitalPlaces.Kind ? b.Height : b.floorHeight;
            switch (b.kind)
            {
                case "canal":
                case "canalhome":
                    Canal(m, b, random);
                    break;
                case "row":
                case "rowhome":
                    Row(m, b, random);
                    break;
                case "villa":
                    VillaBuilder.Build(m, b, random);
                    break;
                case "church":
                    Church(m, b);
                    break;
                case "hall":
                    // Its outside is in DistrictsPart; here only the floor above the plinth.
                    m.Place(b.Origin, b.yaw);
                    m.Solid(new Vector3(-b.width * 0.5f + Wall, -0.2f, -b.depth + Wall), new Vector3(b.width * 0.5f - Wall, 0f, 0f));
                    break;
                case "flats":
                case "bank":
                case "cafe":
                case "keys":
                    Shell(m, b, random);
                    break;
                default:
                    TownBuilder.Build(m, b, random);
                    break;
            }
            Plate(m, b);
            m.Kind = SurfaceKind.Plain;
            m.RoomTop = 0f;
        }

        /// <summary>House number: a small blue plate next to the door.</summary>
        private static void Plate(CityMesh m, IslandBuilding b)
        {
            if (b.kind == "hall" || b.kind == "bank")
            {
                return; // these have a plate in the list of the old city
            }
            float side = b.door > 0f ? -1f : 1f;
            float x = b.door + side * (b.CanEnter ? DoorPlan.EntranceWidth(b) * 0.5f + (b.InTown ? 0.35f : 0.7f) : 0.85f);
            NumberPlate(m, new Vector3(x, 1.75f, 0.0f), b.number);
        }

        public static void NumberPlate(CityMesh m, Vector3 at, string number)
        {
            m.Kind = SurfaceKind.Plain;
            m.Box(at + new Vector3(-0.17f, -0.12f, 0f), at + new Vector3(0.17f, 0.12f, 0.025f), White, false, Faces.Back);
            m.Box(at + new Vector3(-0.155f, -0.105f, 0.02f), at + new Vector3(0.155f, 0.105f, 0.03f), new Color32(26, 62, 128, 0), false, Faces.Back);
            m.Text(number, at + new Vector3(0f, 0f, 0.035f), 0f, new Vector2(0.28f, 0.19f), new Color32(255, 255, 255, 255));
        }

        private static void Canal(CityMesh m, IslandBuilding b, System.Random random)
        {
            float half = b.width * 0.5f - 0.02f;
            float h = b.Height;
            Color32 brick = Brick(b);
            m.Kind = SurfaceKind.Brick;
            TownBuilder.Body(m, b, half, h, brick);
            float peak = b.gable == 3 ? 0.9f : b.width * 0.62f;
            Gable(m, b, half, h, peak, brick);

            // The roof runs from the front to the back.
            m.Kind = SurfaceKind.RoofTile;
            float ridge = b.gable == 3 ? 0.25f : peak * 0.86f;
            Vector3 ridgeFront = new Vector3(0f, h + ridge, -0.3f);
            Vector3 ridgeBack = new Vector3(0f, h + ridge, -b.depth);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Face(new Vector3(s * half, h, -0.3f), new Vector3(s * half, h, -b.depth), ridgeBack, ridgeFront, new Vector3(s, 1f, 0f), DarkRoof);
            }
            m.Kind = SurfaceKind.Brick;
            m.Triangle(new Vector3(-half, h, -b.depth), new Vector3(half, h, -b.depth), ridgeBack, Vector3.back, brick);

            int columns = b.width > 6.8f ? 3 : 2;
            for (int f = 0; f < b.floors; f++)
            {
                float y = f * b.floorHeight;
                for (int c = 0; c < columns; c++)
                {
                    float x = -half + (c + 0.5f) * 2f * half / columns;
                    float w = f == 0 ? 1.15f : 1.0f;
                    if (f > 0 || Mathf.Abs(x - b.door) > 1.25f)
                    {
                        Window(m, x, y + 0.75f, w, f == 0 ? 1.75f : 1.65f, 0f, random, true);
                    }
                    Window(m, x, y + 0.8f, 1.0f, 1.5f, -b.depth, random, false);
                }
            }
            FrontDoor(m, b, 1.0f, 2.3f, random);
            // Two stone steps, the hoisting beam and a stone line under the first floor.
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-half, b.floorHeight - 0.14f, 0f), new Vector3(half, b.floorHeight - 0.02f, 0.07f), White, false, Faces.Back);
            m.Box(new Vector3(-0.08f, h + 0.15f, 0f), new Vector3(0.08f, h + 0.33f, 0.75f), new Color32(70, 52, 40, 0), false, Faces.Back);
            m.Box(new Vector3(half - 1f, h + ridge * 0.4f, -b.depth * 0.6f), new Vector3(half - 0.45f, h + ridge + 0.7f, -b.depth * 0.6f + 0.6f), brick, false, Faces.Bottom);
        }

        private static void Gable(CityMesh m, IslandBuilding b, float half, float h, float peak, Color32 brick)
        {
            const float thick = 0.35f;
            switch (b.gable)
            {
                case 0:
                    // Steps.
                    const int steps = 4;
                    for (int i = 0; i < steps; i++)
                    {
                        float w = half * (1f - (float)i / steps);
                        float y0 = h + peak * i / steps;
                        float y1 = h + peak * (i + 1) / steps;
                        m.Kind = SurfaceKind.Brick;
                        m.Box(new Vector3(-w, y0, -thick), new Vector3(w, y1, 0f), brick, false, Faces.Bottom);
                        m.Kind = SurfaceKind.Plain;
                        m.Box(new Vector3(-w - 0.03f, y1, -thick - 0.03f), new Vector3(w + 0.03f, y1 + 0.08f, 0.04f), White, false, Faces.Bottom);
                    }
                    break;
                case 1:
                    // A neck with white shoulders.
                    m.Kind = SurfaceKind.Brick;
                    m.Box(new Vector3(-half * 0.45f, h, -thick), new Vector3(half * 0.45f, h + peak, 0f), brick, false, Faces.Bottom);
                    m.Kind = SurfaceKind.Plain;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.Triangle(new Vector3(s * half * 0.45f, h, 0.01f), new Vector3(s * half, h, 0.01f), new Vector3(s * half * 0.45f, h + peak * 0.75f, 0.01f), Vector3.forward, White);
                    }
                    m.Box(new Vector3(-half * 0.52f, h + peak, -thick), new Vector3(half * 0.52f, h + peak + 0.16f, 0.08f), White);
                    m.Triangle(new Vector3(-half * 0.45f, h + peak + 0.16f, 0f), new Vector3(half * 0.45f, h + peak + 0.16f, 0f), new Vector3(0f, h + peak + 0.75f, 0f), Vector3.forward, White);
                    break;
                case 2:
                    // A plain point with white edges.
                    m.Kind = SurfaceKind.Brick;
                    m.Triangle(new Vector3(-half, h, 0f), new Vector3(half, h, 0f), new Vector3(0f, h + peak, 0f), Vector3.forward, brick);
                    m.Triangle(new Vector3(-half, h, -thick), new Vector3(half, h, -thick), new Vector3(0f, h + peak, -thick), Vector3.back, brick);
                    m.Kind = SurfaceKind.Plain;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 low = new Vector3(s * half, h, 0f);
                        Vector3 top = new Vector3(0f, h + peak, 0f);
                        Vector3 up = Vector3.up * 0.16f;
                        m.Face(low, top, top + up, low + up, Vector3.forward, White);
                        m.Face(low + up, top + up, top + up + Vector3.back * thick, low + up + Vector3.back * thick, new Vector3(s, 1f, 0f), White);
                    }
                    break;
                default:
                    // Straight with a heavy cornice.
                    m.Kind = SurfaceKind.Brick;
                    m.Box(new Vector3(-half, h, -thick), new Vector3(half, h + 0.6f, 0f), brick, false, Faces.Bottom);
                    m.Kind = SurfaceKind.Plain;
                    m.Box(new Vector3(-half - 0.04f, h + 0.6f, -thick), new Vector3(half + 0.04f, h + 0.95f, 0.22f), White);
                    break;
            }
        }

        private static void Row(CityMesh m, IslandBuilding b, System.Random random)
        {
            float half = b.width * 0.5f;
            float h = b.Height;
            Color32 brick = Brick(b);
            m.Kind = SurfaceKind.Brick;
            TownBuilder.Body(m, b, half, h, brick);
            const float rise = 3.1f;
            const float over = 0.35f;
            Vector3 left = new Vector3(-half, h + rise, -b.depth * 0.5f);
            Vector3 right = new Vector3(half, h + rise, -b.depth * 0.5f);
            m.Triangle(new Vector3(-half, h, 0f), new Vector3(-half, h, -b.depth), left, Vector3.left, brick);
            m.Triangle(new Vector3(half, h, 0f), new Vector3(half, h, -b.depth), right, Vector3.right, brick);
            Color32 tiles = b.colour % 2 == 0 ? Roof : DarkRoof;
            float drop = rise * over / (b.depth * 0.5f);
            m.Kind = SurfaceKind.RoofTile;
            m.Face(new Vector3(-half, h - drop, over), new Vector3(half, h - drop, over), right, left, new Vector3(0f, 1f, 1f), tiles);
            m.Face(new Vector3(-half, h - drop, -b.depth - over), new Vector3(half, h - drop, -b.depth - over), right, left, new Vector3(0f, 1f, -1f), tiles);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-half, h - drop - 0.12f, over - 0.02f), new Vector3(half, h - drop + 0.04f, over + 0.1f), White);

            float wide = -Mathf.Sign(b.door) * 1.0f;
            Window(m, wide, 0.55f, 2.4f, 1.75f, 0f, random, true);
            Window(m, wide, b.floorHeight + 0.8f, 1.9f, 1.35f, 0f, random, true);
            Window(m, b.door, b.floorHeight + 0.8f, 0.95f, 1.35f, 0f, random, true);
            Window(m, wide * 0.6f, 0.5f, 2.6f, 1.9f, -b.depth, random, false);
            Window(m, -1.4f, b.floorHeight + 0.8f, 1.4f, 1.3f, -b.depth, random, false);
            Window(m, 1.4f, b.floorHeight + 0.8f, 1.4f, 1.3f, -b.depth, random, false);
            FrontDoor(m, b, 0.98f, 2.2f, random);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(b.door - 0.75f, 2.42f, 0f), new Vector3(b.door + 0.75f, 2.52f, 0.8f), White, false, Faces.Back);
            if (random.Next(3) == 0)
            {
                // A dormer.
                m.Kind = SurfaceKind.Plain;
                m.Box(new Vector3(-1.2f, h + 0.45f, -3.2f), new Vector3(1.2f, h + 2.0f, -0.9f), White, false, Faces.Bottom | Faces.Back);
                Window(m, 0f, h + 0.7f, 1.9f, 1.05f, -0.9f, random, true);
            }
            if (b.gable == 0)
            {
                m.Kind = SurfaceKind.Brick;
                m.Box(new Vector3(half - 0.75f, h + rise - 0.8f, -b.depth * 0.5f - 0.35f), new Vector3(half - 0.05f, h + rise + 0.8f, -b.depth * 0.5f + 0.35f), brick, false, Faces.Bottom);
            }
            // A low hedge in front of the big window: the smallest front garden there is.
            m.Kind = SurfaceKind.Leaves;
            m.Box(new Vector3(wide - 1.2f, 0f, 0.12f), new Vector3(wide + 1.2f, 0.5f, 0.55f), new Color32(66, 112, 58, 0), true, Faces.Bottom | Faces.Back);
            m.Kind = SurfaceKind.Plain;
        }

        private static void Church(CityMesh m, IslandBuilding b)
        {
            Color32 brick = new Color32(158, 92, 66, 0);
            float half = b.width * 0.5f;
            float h = b.Height;
            m.Kind = SurfaceKind.Brick;
            m.Box(new Vector3(-half, 0f, -b.depth), new Vector3(half, h, -4f), brick, true, Faces.Bottom | Faces.Top);
            const float rise = 5.5f;
            Vector3 front = new Vector3(0f, h + rise, -4f);
            Vector3 back = new Vector3(0f, h + rise, -b.depth);
            m.Triangle(new Vector3(-half, h, -4f), new Vector3(half, h, -4f), front, Vector3.forward, brick);
            m.Triangle(new Vector3(-half, h, -b.depth), new Vector3(half, h, -b.depth), back, Vector3.back, brick);
            m.Kind = SurfaceKind.RoofTile;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Face(new Vector3(s * (half + 0.3f), h - 0.3f, -3.8f), new Vector3(s * (half + 0.3f), h - 0.3f, -b.depth - 0.2f), back, front, new Vector3(s, 1f, 0f), DarkRoof);
            }
            // The tower with its clock, the open bell floor and the spire.
            const float t = 2.3f;
            const float top = 19f;
            m.Kind = SurfaceKind.Brick;
            m.Box(new Vector3(-t, 0f, -4.6f), new Vector3(t, top - 3f, 0f), brick, true, Faces.Bottom);
            m.Kind = SurfaceKind.Plain;
            for (int s = 0; s < 4; s++)
            {
                float x = s % 2 == 0 ? -t : t - 0.7f;
                float z = s < 2 ? -4.6f : -0.7f;
                m.Box(new Vector3(x, top - 3f, z), new Vector3(x + 0.7f, top, z + 0.7f), Stone, false, Faces.Bottom | Faces.Top);
            }
            m.Post(new Vector3(0f, top - 2.2f, -2.3f), 0.75f, 1.2f, new Color32(150, 116, 52, 0), 8);
            m.Box(new Vector3(-t - 0.2f, top - 3.15f, -4.8f), new Vector3(t + 0.2f, top - 2.95f, 0.2f), White);
            m.Box(new Vector3(-t - 0.2f, top, -4.8f), new Vector3(t + 0.2f, top + 0.25f, 0.2f), White);
            m.Kind = SurfaceKind.RoofTile;
            Vector3 point = new Vector3(0f, top + 9f, -2.3f);
            Vector3 a = new Vector3(-t, top + 0.25f, 0f);
            Vector3 c = new Vector3(t, top + 0.25f, 0f);
            Vector3 d = new Vector3(t, top + 0.25f, -4.6f);
            Vector3 e = new Vector3(-t, top + 0.25f, -4.6f);
            Color32 copper = new Color32(96, 142, 122, 0);
            m.Triangle(a, c, point, Vector3.forward, copper);
            m.Triangle(c, d, point, Vector3.right, copper);
            m.Triangle(d, e, point, Vector3.back, copper);
            m.Triangle(e, a, point, Vector3.left, copper);
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(-0.95f, top - 5.6f, 0f), new Vector3(0.95f, top - 3.7f, 0.06f), White, false, Faces.Back);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-0.05f, top - 4.65f, 0.06f), new Vector3(0.05f, top - 3.95f, 0.09f), Glass);
            m.Box(new Vector3(-0.05f, top - 4.7f, 0.06f), new Vector3(0.5f, top - 4.6f, 0.09f), Glass);
            m.Box(new Vector3(-0.04f, top + 8.8f, -2.34f), new Vector3(0.04f, top + 10.4f, -2.26f), new Color32(214, 180, 80, 0));
            // Tall windows, and big doors that stay shut.
            for (int i = 0; i < 4; i++)
            {
                float z = -5.8f - i * 3.1f;
                m.Kind = SurfaceKind.Window;
                m.Value = 0.3f;
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Box(new Vector3(s * half - 0.03f, 1.8f, z - 0.6f), new Vector3(s * half + 0.03f, 5.8f, z + 0.6f), new Color32(70, 74, 110, 0));
                }
            }
            m.Kind = SurfaceKind.Wood;
            m.Box(new Vector3(-1.1f, 0f, 0f), new Vector3(1.1f, 2.9f, 0.08f), new Color32(88, 58, 38, 0), false, Faces.Back);
            m.Value = 0f;
        }

        /// <summary>The outside of a building that can be entered: real walls with a hole for the door; the rooms are made when somebody is near.</summary>
        private static void Shell(CityMesh m, IslandBuilding b, System.Random random)
        {
            float half = b.width * 0.5f;
            float h = b.Height + 0.25f;
            Color32 wall = Brick(b);
            float open = DoorPlan.EntranceWidth(b) * 0.5f;
            float top = DoorPlan.EntranceHeight;
            m.Kind = SurfaceKind.Brick;
            m.Box(new Vector3(-half, 0f, -Wall), new Vector3(b.door - open, h, 0f), wall, true, Faces.Bottom | Faces.Top | Faces.Back);
            m.Box(new Vector3(b.door + open, 0f, -Wall), new Vector3(half, h, 0f), wall, true, Faces.Bottom | Faces.Top | Faces.Back);
            m.Box(new Vector3(b.door - open, top, -Wall), new Vector3(b.door + open, h, 0f), wall, true, Faces.Top | Faces.Left | Faces.Right);
            m.Box(new Vector3(-half, 0f, -b.depth), new Vector3(half, h, -b.depth + Wall), wall, true, Faces.Bottom | Faces.Top | Faces.Front);
            m.Box(new Vector3(-half, 0f, -b.depth + Wall), new Vector3(-half + Wall, h, -Wall), wall, true, Faces.Bottom | Faces.Top);
            m.Box(new Vector3(half - Wall, 0f, -b.depth + Wall), new Vector3(half, h, -Wall), wall, true, Faces.Bottom | Faces.Top);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-half + 0.02f, h - 0.2f, -b.depth + 0.02f), new Vector3(half - 0.02f, h + 0.02f, -0.02f), DarkRoof, true, Faces.Sides | Faces.Bottom);
            m.Box(new Vector3(-half - 0.06f, h, -0.3f), new Vector3(half + 0.06f, h + 0.45f, 0.14f), b.kind == "flats" ? Stone : White);
            // The floor plate is always there, so nobody can ever fall through a room that is not made yet.
            m.Solid(new Vector3(-half, -0.6f, -b.depth), new Vector3(half, 0f, 0f));
            // Door posts.
            m.Box(new Vector3(b.door - open - 0.1f, 0f, -0.02f), new Vector3(b.door - open, top + 0.1f, 0.05f), White);
            m.Box(new Vector3(b.door + open, 0f, -0.02f), new Vector3(b.door + open + 0.1f, top + 0.1f, 0.05f), White);
            m.Box(new Vector3(b.door - open, top, -0.02f), new Vector3(b.door + open, top + 0.1f, 0.05f), White);

            bool shop = b.kind == "cafe" || b.kind == "keys";
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / (b.kind == "flats" ? 3.6f : 2.6f)));
            for (int f = 0; f < b.floors; f++)
            {
                for (int c = 0; c < columns; c++)
                {
                    float x = -half + (c + 0.5f) * b.width / columns;
                    float y = f * b.floorHeight;
                    bool big = shop && f == 0;
                    float w = big ? 2.0f : 1.3f;
                    if (f > 0 || Mathf.Abs(x - b.door) > open + w * 0.5f + 0.25f)
                    {
                        Window(m, x, y + (big ? 0.55f : 0.9f), w, big ? 2.1f : 1.35f, 0f, random, true, big);
                    }
                    Window(m, x, y + 0.9f, 1.1f, 1.3f, -b.depth, random, false);
                }
            }
            SignBoard(m, b, half);
            if (b.kind == "bank")
            {
                DeskSpec machine = PublicRooms.OutsideMachine;
                float cut = m.Cut;
                System.Func<Vector3, Vector3, float> light = m.Light;
                new RoomKit(m, b, 0.75f).Atm((machine.min.x + machine.max.x) * 0.5f, 0f, 0f, 1f);
                m.Cut = cut;
                m.Light = light;
            }
            if (b.kind == "flats")
            {
                Tired(m, b, half, random);
            }
            m.Kind = SurfaceKind.Plain;
        }

        private static void SignBoard(CityMesh m, IslandBuilding b, float half)
        {
            Color32 colour = b.kind == "bank" ? new Color32(24, 60, 110, 0) : b.kind == "cafe" ? new Color32(120, 36, 32, 0)
                : b.kind == "keys" ? new Color32(210, 140, 30, 0) : new Color32(70, 76, 84, 0);
            float w = Mathf.Min(half - 0.4f, b.kind == "flats" ? 3.2f : 3.6f);
            float y = b.kind == "flats" ? 2.55f : b.floorHeight - 0.32f;
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(b.door - w > -half ? b.door - w : -half + 0.3f, y, 0.02f), new Vector3(b.door - w > -half ? b.door + w : -half + 0.3f + 2f * w, y + 0.55f, 0.14f), colour, false, Faces.Back);
            float middle = b.door - w > -half ? b.door : -half + 0.3f + w;
            m.Text(b.name, new Vector3(middle, y + 0.275f, 0.155f), 0f, new Vector2(2f * w - 0.3f, 0.42f), new Color32(255, 250, 235, 255));
            if (b.kind == "cafe" || b.kind == "keys")
            {
                // An awning in stripes.
                m.Kind = SurfaceKind.Plain;
                int stripes = Mathf.RoundToInt((b.width - 1f) / 0.6f);
                for (int i = 0; i < stripes; i++)
                {
                    float x0 = -half + 0.5f + i * 0.6f;
                    Color32 c = i % 2 == 0 ? colour : White;
                    float at = b.floorHeight - 0.4f;
                    m.Face(new Vector3(x0, at - 0.45f, 1.3f), new Vector3(x0 + 0.6f, at - 0.45f, 1.3f), new Vector3(x0 + 0.6f, at, 0.05f), new Vector3(x0, at, 0.05f), new Vector3(0f, 1f, 1f), c);
                    m.Face(new Vector3(x0, at - 0.47f, 1.3f), new Vector3(x0 + 0.6f, at - 0.47f, 1.3f), new Vector3(x0 + 0.6f, at - 0.02f, 0.05f), new Vector3(x0, at - 0.02f, 0.05f), new Vector3(0f, -1f, -1f), c);
                }
            }
        }

        /// <summary>The apartment block has seen better days: cracks, damp under the gutters and boarded windows.</summary>
        private static void Tired(CityMesh m, IslandBuilding b, float half, System.Random random)
        {
            m.Kind = SurfaceKind.Plain;
            Color32 damp = new Color32(116, 110, 94, 0);
            Color32 crack = new Color32(60, 56, 50, 0);
            for (int i = 0; i < 14; i++)
            {
                float x = -half + 1f + (float)random.NextDouble() * (b.width - 2f);
                float y = 0.3f + (float)random.NextDouble() * (b.Height - 2f);
                if (i % 2 == 0)
                {
                    float w = 0.15f + (float)random.NextDouble() * 0.35f;
                    float high = b.Height - 0.05f;
                    m.Face(new Vector3(x - w, high - 1.6f, 0.012f), new Vector3(x + w * 0.4f, high - 1.2f, 0.012f), new Vector3(x + w, high, 0.012f), new Vector3(x - w, high, 0.012f), Vector3.forward, damp);
                }
                else
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float nx = x + ((float)random.NextDouble() - 0.5f) * 0.4f;
                        m.Face(new Vector3(x - 0.02f, y, 0.013f), new Vector3(x + 0.02f, y, 0.013f), new Vector3(nx + 0.02f, y + 0.35f, 0.013f), new Vector3(nx - 0.02f, y + 0.35f, 0.013f), Vector3.forward, crack);
                        x = nx;
                        y += 0.35f;
                    }
                }
            }
        }

        /// <summary>A painted door, or only its frame when a real door hangs in it.</summary>
        private static void FrontDoor(CityMesh m, IslandBuilding b, float width, float height, System.Random random)
        {
            if (b.CanEnter)
            {
                TownBuilder.Frame(m, b);
                return;
            }
            Door(m, b.door, width, height, random);
        }

        internal static void Door(CityMesh m, float x, float width, float height, System.Random random)
        {
            float w = width * 0.5f;
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(x - w - 0.09f, 0f, 0f), new Vector3(x + w + 0.09f, height + 0.45f, 0.05f), White, false, Faces.Back | Faces.Bottom);
            Color32 colour = Doors[random.Next(Doors.Length)];
            // Painted, so no planks.
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(x - w, 0f, 0.04f), new Vector3(x + w, height, 0.08f), colour, false, Faces.Back | Faces.Bottom);
            m.Kind = SurfaceKind.Window;
            m.Value = (float)random.NextDouble();
            m.Box(new Vector3(x - w + 0.05f, height + 0.08f, 0.04f), new Vector3(x + w - 0.05f, height + 0.38f, 0.07f), Glass, false, Faces.Back);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(x + w - 0.16f, 1.0f, 0.08f), new Vector3(x + w - 0.08f, 1.12f, 0.12f), new Color32(200, 178, 110, 0));
            m.Box(new Vector3(x - w - 0.1f, -0.02f, 0f), new Vector3(x + w + 0.1f, 0.04f, 0.35f), Stone, false, Faces.Back | Faces.Bottom);
            m.Value = 0f;
        }

        /// <summary>A white frame with dark glass, on the front (z 0) or on the back wall.</summary>
        internal static void Window(CityMesh m, float x, float y, float width, float height, float wallZ, System.Random random, bool front, bool alwaysLit = false)
        {
            float w = width * 0.5f;
            float s = front ? 1f : -1f;
            Faces hide = (front ? Faces.Back : Faces.Front);
            m.Kind = SurfaceKind.Plain;
            Vector3 a = new Vector3(x - w - 0.07f, y - 0.07f, Mathf.Min(wallZ, wallZ + s * 0.05f));
            Vector3 b = new Vector3(x + w + 0.07f, y + height + 0.07f, Mathf.Max(wallZ, wallZ + s * 0.05f));
            m.Box(a, b, White, false, hide);
            m.Kind = SurfaceKind.Window;
            m.Value = alwaysLit ? 0.1f : (float)random.NextDouble();
            m.Pane = new Rect(x - w, y, width, height);
            m.Open = y + height * 0.5f < m.RoomTop;
            float z = wallZ + s * 0.056f;
            Vector3 outward = new Vector3(0f, 0f, s);
            float middle = y + height * 0.62f;
            m.Face(new Vector3(x - w, y, z), new Vector3(x + w, y, z), new Vector3(x + w, middle - 0.03f, z), new Vector3(x - w, middle - 0.03f, z), outward, Glass);
            m.Face(new Vector3(x - w, middle + 0.03f, z), new Vector3(x + w, middle + 0.03f, z), new Vector3(x + w, y + height, z), new Vector3(x - w, y + height, z), outward, Glass);
            m.panes.Add(new WindowPlan.Spot { x = x, y = y, width = width, height = height, front = front });
            if (m.Open)
            {
                m.Jamb(x - w, x + w, y, y + height, wallZ + s * 0.05f, wallZ - s * (Wall + 0.035f), White);
                m.windows.Add(new WindowPlan.Spot { x = x, y = y, width = width, height = height, front = front });
            }
            m.Pane = default;
            m.Open = false;
            m.Kind = SurfaceKind.Plain;
            m.Value = 0f;
            if (front)
            {
                m.Box(new Vector3(x - w - 0.12f, y - 0.13f, 0f + wallZ), new Vector3(x + w + 0.12f, y - 0.07f, wallZ + 0.14f), Stone, false, Faces.Back);
            }
        }
    }
}
