using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>
    /// The outsides of the big part: shops, offices, blocks with apartments, warehouses, barns, farmhouses and the public buildings. Every
    /// building with a door that opens has a hollow ground floor; what is above it is one closed block. Runs on any thread.
    /// </summary>
    public static class TownBuilder
    {
        private const float Wall = HomeBuilder.Wall;

        /// <summary>How high the rooms on the ground floor reach.</summary>
        public static float RoomHeight(IslandBuilding b)
        {
            return b.floorHeight - (b.floors > 1 ? 0.25f : 0.1f);
        }

        /// <summary>
        /// The brick body. A house that cannot be entered is one closed box; the others get walls with a hole for the door on the ground floor.
        /// </summary>
        public static void Body(CityMesh m, IslandBuilding b, float half, float h, Color32 colour)
        {
            if (!b.CanEnter)
            {
                m.Box(new Vector3(-half, 0f, -b.depth), new Vector3(half, h, 0f), colour, true, Faces.Bottom | Faces.Top);
                return;
            }
            float open = DoorPlan.EntranceWidth(b) * 0.5f;
            float top = DoorPlan.EntranceTop(b);
            const Faces sides = Faces.Bottom | Faces.Top;
            m.Box(new Vector3(-half, 0f, -Wall), new Vector3(b.door - open, h, 0f), colour, true, sides | Faces.Back);
            m.Box(new Vector3(b.door + open, 0f, -Wall), new Vector3(half, h, 0f), colour, true, sides | Faces.Back);
            m.Box(new Vector3(b.door - open, top, -Wall), new Vector3(b.door + open, h, 0f), colour, true, Faces.Top | Faces.Left | Faces.Right | Faces.Back);
            if (b.kind == "prison")
            {
                // A second hole, for the door to the yard.
                float yard = LawRooms.YardDoorWidth * 0.5f;
                m.Box(new Vector3(-half, 0f, -b.depth), new Vector3(-yard, h, -b.depth + Wall), colour, true, sides);
                m.Box(new Vector3(yard, 0f, -b.depth), new Vector3(half, h, -b.depth + Wall), colour, true, sides);
                m.Box(new Vector3(-yard, 2.12f, -b.depth), new Vector3(yard, h, -b.depth + Wall), colour, true, Faces.Top | Faces.Left | Faces.Right);
            }
            else
            {
                m.Box(new Vector3(-half, 0f, -b.depth), new Vector3(half, h, -b.depth + Wall), colour, true, sides | Faces.Front);
            }
            m.Box(new Vector3(-half, 0f, -b.depth + Wall), new Vector3(-half + Wall, h, -Wall), colour, true, sides | Faces.Right | Faces.Front | Faces.Back);
            m.Box(new Vector3(half - Wall, 0f, -b.depth + Wall), new Vector3(half, h, -Wall), colour, true, sides | Faces.Left | Faces.Front | Faces.Back);
            // The floor plate is always there, so nobody can fall through a room that is not made yet; above the rooms it is closed.
            m.Solid(new Vector3(-half, -0.6f, -b.depth), new Vector3(half, 0f, 0f));
            float roof = RoomHeight(b);
            if (b.kind == HospitalPlaces.Kind)
            {
                // Rooms on every floor. The floors are always there too, with a hole for the stairs.
                for (int f = 1; f < b.floors; f++)
                {
                    float y = f * b.floorHeight;
                    float low = y - 0.25f;
                    m.Solid(new Vector3(-half + Wall, low, -b.depth + Wall), new Vector3(HospitalPlaces.StairLeft, y, -Wall));
                    m.Solid(new Vector3(HospitalPlaces.StairRight, low, -b.depth + Wall), new Vector3(half - Wall, y, -Wall));
                    m.Solid(new Vector3(HospitalPlaces.StairLeft, low, -b.depth + Wall), new Vector3(HospitalPlaces.StairRight, y, HospitalPlaces.StairHead));
                    m.Solid(new Vector3(HospitalPlaces.StairLeft, low, HospitalPlaces.StairFoot), new Vector3(HospitalPlaces.StairRight, y, -Wall));
                }
                roof += (b.floors - 1) * b.floorHeight;
            }
            m.Solid(new Vector3(-half + Wall, roof, -b.depth + Wall), new Vector3(half - Wall, Mathf.Max(h, roof + 0.2f), -Wall));
        }

        /// <summary>White posts around the opening of a real door, and its step.</summary>
        public static void Frame(CityMesh m, IslandBuilding b)
        {
            float open = DoorPlan.EntranceWidth(b) * 0.5f;
            float top = DoorPlan.EntranceTop(b);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(b.door - open - 0.1f, 0f, -0.02f), new Vector3(b.door - open, top + 0.1f, 0.05f), HomeBuilder.White, false, Faces.Bottom);
            m.Box(new Vector3(b.door + open, 0f, -0.02f), new Vector3(b.door + open + 0.1f, top + 0.1f, 0.05f), HomeBuilder.White, false, Faces.Bottom);
            m.Box(new Vector3(b.door - open, top, -0.02f), new Vector3(b.door + open, top + 0.1f, 0.05f), HomeBuilder.White, false, Faces.Left | Faces.Right);
            // From far away a painted door stands in the opening; near by the shader takes it away and the real door is shown (DoorView).
            m.Kind = SurfaceKind.FarDoor;
            m.Face(new Vector3(b.door - open, 0f, -0.16f), new Vector3(b.door + open, 0f, -0.16f), new Vector3(b.door + open, top, -0.16f), new Vector3(b.door - open, top, -0.16f), Vector3.forward, DoorView.Colour(b));
            m.Kind = SurfaceKind.Plain;
        }

        public static void Build(CityMesh m, IslandBuilding b, System.Random random)
        {
            switch (b.kind)
            {
                case "farm":
                    Farm(m, b, random);
                    break;
                case "warehouse":
                    Hall(m, b, random, new[] { new Color32(120, 140, 152, 0), new Color32(150, 96, 74, 0), new Color32(132, 146, 122, 0), new Color32(170, 160, 138, 0) }[b.colour % 4]);
                    break;
                case "barn":
                    Hall(m, b, random, new[] { new Color32(112, 48, 40, 0), new Color32(74, 84, 64, 0), new Color32(96, 74, 54, 0) }[b.colour % 3]);
                    break;
                case "prison":
                    Prison(m, b, random);
                    break;
                default:
                    Block(m, b, random);
                    break;
            }
            ClimbPlan.Draw(m, b);
            m.Kind = SurfaceKind.Plain;
        }

        private static Color32 BoardColour(IslandBuilding b)
        {
            switch (b.kind)
            {
                case "police": return new Color32(20, 52, 120, 0);
                case "post": return new Color32(226, 116, 28, 0);
                case "foodbank": return new Color32(58, 128, 74, 0);
                case "harbour":
                case "ferry": return new Color32(22, 84, 110, 0);
                case "market": return new Color32(40, 120, 60, 0);
                case "units":
                case "office": return new Color32(66, 74, 84, 0);
                default:
                    return new[] { new Color32(124, 40, 36, 0), new Color32(30, 82, 72, 0), new Color32(196, 128, 30, 0), new Color32(54, 62, 108, 0), new Color32(98, 58, 92, 0) }[b.seed % 5];
            }
        }

        /// <summary>A plain building with a flat roof: shops, offices, blocks and the public buildings.</summary>
        private static void Block(CityMesh m, IslandBuilding b, System.Random random)
        {
            float half = b.width * 0.5f - (b.kind == "shop" ? 0.01f : 0f);
            float h = b.Height + 0.2f;
            Color32 wall = WallColour(b);
            bool modern = b.kind == "office" || b.kind == "police" || b.kind == "market" || b.kind == "ferry" || b.kind == "harbour" || b.kind == HospitalPlaces.Kind;
            m.Kind = modern && b.kind != "office" ? SurfaceKind.Plain : SurfaceKind.Brick;
            Body(m, b, half, h, wall);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-half + 0.02f, h - 0.2f, -b.depth + 0.02f), new Vector3(half - 0.02f, h + 0.02f, -0.02f), HomeBuilder.DarkRoof, false, Faces.Sides | Faces.Bottom);
            Rim(m, b, half, h, b.kind == "shop" && b.gable % 2 == 0 ? HomeBuilder.White : modern ? new Color32(70, 78, 86, 0) : HomeBuilder.Stone);
            if (b.CanEnter)
            {
                Frame(m, b);
            }
            else
            {
                HomeBuilder.Door(m, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, random);
            }
            bool shop = b.kind == "shop" || b.kind == "market" || b.kind == "post" || b.kind == "foodbank" || b.kind == "ferry";
            float open = DoorPlan.EntranceWidth(b) * 0.5f;
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / (shop ? 2.9f : 2.6f)));
            for (int f = 0; f < b.floors; f++)
            {
                bool big = shop && f == 0;
                float y = f * b.floorHeight;
                for (int c = 0; c < columns; c++)
                {
                    float x = -half + (c + 0.5f) * 2f * half / columns;
                    float w = big ? 2.2f : b.kind == "office" ? 1.9f : 1.3f;
                    if (f > 0 || Mathf.Abs(x - b.door) > open + w * 0.5f + 0.25f)
                    {
                        HomeBuilder.Window(m, x, y + (big ? 0.55f : 0.9f), w, big ? Mathf.Min(2.2f, b.floorHeight - 1.3f) : b.kind == "office" ? 1.7f : 1.4f, 0f, random, true, big);
                    }
                    HomeBuilder.Window(m, x, y + 0.95f, 1.1f, 1.25f, -b.depth, random, false);
                }
                if (b.kind == "units" && f > 0)
                {
                    Balconies(m, half, y, columns);
                }
            }
            if (b.kind == HospitalPlaces.Kind)
            {
                HospitalFront.Build(m, b, half, h);
                return;
            }
            SignBoard(m, b, half);
            if (b.kind == "shop" || b.kind == "market")
            {
                Awning(m, b, half, BoardColour(b));
            }
            if (b.kind == "police")
            {
                PoliceLights(m, b);
            }
        }

        private static Color32 WallColour(IslandBuilding b)
        {
            switch (b.kind)
            {
                case "police": return new Color32(206, 210, 212, 0);
                case HospitalPlaces.Kind: return HospitalFront.WallColour;
                case "market": return new Color32(222, 216, 200, 0);
                case "ferry": return new Color32(214, 224, 226, 0);
                case "harbour": return new Color32(196, 206, 208, 0);
                case "office": return new[] { new Color32(168, 156, 142, 0), new Color32(134, 96, 78, 0), new Color32(190, 178, 156, 0), new Color32(120, 116, 116, 0) }[b.colour % 4];
                case "units": return new[] { new Color32(204, 168, 126, 0), new Color32(178, 118, 88, 0), new Color32(214, 204, 184, 0), new Color32(160, 132, 112, 0) }[b.colour % 4];
                default: return HomeBuilder.Brick(b);
            }
        }

        /// <summary>The edge of a flat roof, and a few things that stand on it.</summary>
        private static void Rim(CityMesh m, IslandBuilding b, float half, float h, Color32 colour)
        {
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-half, h, -0.3f), new Vector3(half, h + 0.45f, 0.12f), colour);
            m.Box(new Vector3(-half, h, -b.depth), new Vector3(half, h + 0.3f, -b.depth + 0.25f), colour);
            if (b.width > 13f)
            {
                Color32 metal = new Color32(150, 154, 158, 0);
                m.Box(new Vector3(half * 0.3f, h, -b.depth * 0.6f), new Vector3(half * 0.3f + 2.2f, h + 1.3f, -b.depth * 0.6f + 1.6f), metal, false, Faces.Bottom);
                m.Post(new Vector3(-half * 0.4f, h, -b.depth * 0.5f), 0.3f, 1.1f, metal, 8);
            }
        }

        private static void Balconies(CityMesh m, float half, float y, int columns)
        {
            Color32 metal = new Color32(72, 80, 86, 0);
            for (int c = 1; c < columns; c += 3)
            {
                float x = -half + (c + 0.5f) * 2f * half / columns;
                m.Kind = SurfaceKind.Plain;
                m.Box(new Vector3(x - 1.3f, y - 0.05f, 0f), new Vector3(x + 1.3f, y + 0.07f, 1.15f), HomeBuilder.Stone, false, Faces.Back);
                m.Box(new Vector3(x - 1.3f, y + 0.95f, 1.08f), new Vector3(x + 1.3f, y + 1.02f, 1.15f), metal);
                for (int i = 0; i <= 8; i++)
                {
                    float at = x - 1.28f + i * 0.32f;
                    m.Box(new Vector3(at - 0.015f, y + 0.07f, 1.1f), new Vector3(at + 0.015f, y + 0.95f, 1.13f), metal, false, Faces.Top | Faces.Bottom);
                }
            }
        }

        private static void SignBoard(CityMesh m, IslandBuilding b, float half)
        {
            if (string.IsNullOrEmpty(b.name))
            {
                return;
            }
            float w = Mathf.Min(half - 0.3f, 0.35f + b.name.Length * 0.17f);
            float middle = Mathf.Clamp(b.door, -half + w + 0.2f, half - w - 0.2f);
            float y = Mathf.Max(DoorPlan.EntranceTop(b) + 0.2f, b.floorHeight - 0.45f);
            m.Kind = SurfaceKind.Lit;
            m.Box(new Vector3(middle - w, y, 0.02f), new Vector3(middle + w, y + 0.55f, 0.14f), BoardColour(b), false, Faces.Back);
            m.Text(b.name, new Vector3(middle, y + 0.275f, 0.155f), 0f, new Vector2(2f * w - 0.3f, 0.42f), new Color32(255, 250, 235, 255));
        }

        private static void Awning(CityMesh m, IslandBuilding b, float half, Color32 colour)
        {
            m.Kind = SurfaceKind.Plain;
            int stripes = Mathf.RoundToInt((b.width - 1f) / 0.6f);
            float at = Mathf.Max(DoorPlan.EntranceTop(b) + 0.15f, b.floorHeight - 0.5f);
            for (int i = 0; i < stripes; i++)
            {
                float x0 = -half + 0.5f + i * 0.6f;
                Color32 c = i % 2 == 0 ? colour : HomeBuilder.White;
                m.Face(new Vector3(x0, at - 0.4f, 1.2f), new Vector3(x0 + 0.6f, at - 0.4f, 1.2f), new Vector3(x0 + 0.6f, at, 0.05f), new Vector3(x0, at, 0.05f), new Vector3(0f, 1f, 1f), c);
                m.Face(new Vector3(x0, at - 0.42f, 1.2f), new Vector3(x0 + 0.6f, at - 0.42f, 1.2f), new Vector3(x0 + 0.6f, at - 0.02f, 0.05f), new Vector3(x0, at - 0.02f, 0.05f), new Vector3(0f, -1f, -1f), c);
            }
            HomeBuilder.AwningRim(m, -half + 0.5f, stripes * 0.6f, at, 0.4f, 1.2f, colour);
        }

        private static void PoliceLights(CityMesh m, IslandBuilding b)
        {
            m.Kind = SurfaceKind.Lit;
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(b.door + s * 1.5f - 0.13f, 1.95f, 0.02f), new Vector3(b.door + s * 1.5f + 0.13f, 2.35f, 0.24f), new Color32(40, 96, 220, 0), false, Faces.Back);
            }
            m.Kind = SurfaceKind.Plain;
            Color32 blue = new Color32(24, 58, 130, 0);
            float half = b.width * 0.5f;
            m.Box(new Vector3(-half, b.floorHeight + 0.35f, 0f), new Vector3(half, b.floorHeight + 0.6f, 0.03f), blue, false, Faces.Back);
        }

        /// <summary>Warehouses and barns: metal or wooden walls, a low gable roof and one wide door.</summary>
        private static void Hall(CityMesh m, IslandBuilding b, System.Random random, Color32 colour)
        {
            float half = b.width * 0.5f;
            float h = b.Height;
            bool barn = b.kind == "barn";
            m.Kind = barn ? SurfaceKind.Wood : SurfaceKind.Plain;
            Body(m, b, half, h, colour);
            float rise = b.width * (barn ? 0.3f : 0.12f);
            Vector3 front = new Vector3(0f, h + rise, 0f);
            Vector3 back = new Vector3(0f, h + rise, -b.depth);
            m.Triangle(new Vector3(-half, h, 0f), new Vector3(half, h, 0f), front, Vector3.forward, colour);
            m.Triangle(new Vector3(-half, h, -b.depth), new Vector3(half, h, -b.depth), back, Vector3.back, colour);
            m.Kind = barn ? SurfaceKind.RoofTile : SurfaceKind.Plain;
            Color32 roof = barn ? HomeBuilder.Roof : new Color32(92, 98, 104, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Slope(new Vector3(s * (half + 0.3f), h - 0.1f, 0.3f), new Vector3(s * (half + 0.3f), h - 0.1f, -b.depth - 0.3f), back + Vector3.back * 0.3f, front + Vector3.forward * 0.3f, new Vector3(s, 1f, 0f), roof);
            }
            m.Kind = SurfaceKind.Plain;
            if (!barn)
            {
                // Ribs in the metal walls.
                Color32 dark = new Color32((byte)(colour.r * 0.8f), (byte)(colour.g * 0.8f), (byte)(colour.b * 0.8f), 0);
                float open = DoorPlan.EntranceWidth(b) * 0.5f + 0.2f;
                for (float x = -half + 1f; x < half - 0.5f; x += 1.6f)
                {
                    if (Mathf.Abs(x - b.door) > open)
                    {
                        m.Box(new Vector3(x - 0.05f, 0f, 0f), new Vector3(x + 0.05f, h, 0.05f), dark, false, Faces.Back | Faces.Top | Faces.Bottom);
                    }
                }
                for (float z = -b.depth + 1f; z < -0.5f; z += 2.2f)
                {
                    m.Box(new Vector3(-half - 0.05f, 0f, z - 0.05f), new Vector3(-half, h, z + 0.05f), dark, false, Faces.Right | Faces.Top | Faces.Bottom);
                    m.Box(new Vector3(half, 0f, z - 0.05f), new Vector3(half + 0.05f, h, z + 0.05f), dark, false, Faces.Left | Faces.Top | Faces.Bottom);
                }
            }
            if (b.CanEnter)
            {
                Frame(m, b);
            }
            else
            {
                m.Kind = SurfaceKind.Wood;
                m.Box(new Vector3(b.door - 1.6f, 0f, 0f), new Vector3(b.door + 1.6f, 3.1f, 0.08f), new Color32(84, 60, 44, 0), false, Faces.Back | Faces.Bottom);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                HomeBuilder.Window(m, s * half * 0.66f, barn ? 1.2f : 3.6f, 1.5f, 0.9f, 0f, random, true);
            }
            SignBoard(m, b, half);
        }

        private static void Farm(CityMesh m, IslandBuilding b, System.Random random)
        {
            float half = b.width * 0.5f;
            const float h = 3.1f;
            Color32 brick = HomeBuilder.Brick(b);
            m.Kind = SurfaceKind.Brick;
            m.Box(new Vector3(-half, 0f, -b.depth), new Vector3(half, h, 0f), brick, true, Faces.Bottom | Faces.Top);
            const float rise = 4.6f;
            Vector3 left = new Vector3(-half + 1.6f, h + rise, -b.depth * 0.5f);
            Vector3 right = new Vector3(half - 1.6f, h + rise, -b.depth * 0.5f);
            Vector3 fl = new Vector3(-half - 0.4f, h - 0.25f, 0.4f);
            Vector3 fr = new Vector3(half + 0.4f, h - 0.25f, 0.4f);
            Vector3 bl = new Vector3(-half - 0.4f, h - 0.25f, -b.depth - 0.4f);
            Vector3 br = new Vector3(half + 0.4f, h - 0.25f, -b.depth - 0.4f);
            m.Kind = SurfaceKind.RoofTile;
            Color32 roof = b.colour % 2 == 0 ? HomeBuilder.Roof : new Color32(126, 96, 62, 0);
            m.Slope(fl, fr, right, left, new Vector3(0f, 1f, 1f), roof);
            m.Slope(bl, br, right, left, new Vector3(0f, 1f, -1f), roof);
            m.Triangle(fl, bl, left, new Vector3(-1f, 1f, 0f), roof);
            m.Triangle(fr, br, right, new Vector3(1f, 1f, 0f), roof);
            m.Kind = SurfaceKind.Plain;
            m.Triangle(fl, bl, left, new Vector3(1f, -1f, 0f), CityMesh.Boards);
            m.Triangle(fr, br, right, new Vector3(-1f, -1f, 0f), CityMesh.Boards);
            m.Solid(new Vector3(-half + 1.5f, h, -b.depth + 2f), new Vector3(half - 1.5f, h + rise * 0.6f, -2f));
            m.Kind = SurfaceKind.Brick;
            m.Box(new Vector3(half - 3f, h + rise - 1.2f, -b.depth * 0.5f - 0.4f), new Vector3(half - 2.2f, h + rise + 0.8f, -b.depth * 0.5f + 0.4f), brick, false, Faces.Bottom);
            for (int i = -2; i <= 2; i++)
            {
                if (i != 0)
                {
                    HomeBuilder.Window(m, i * 2.2f, 0.8f, 1.2f, 1.5f, 0f, random, true);
                }
                HomeBuilder.Window(m, i * 2.2f, 0.9f, 1.1f, 1.3f, -b.depth, random, false);
            }
            HomeBuilder.Door(m, 0f, 1.1f, 2.2f, random);
        }

        /// <summary>The prison: a low grey building with a fenced yard on its right side.</summary>
        private static void Prison(CityMesh m, IslandBuilding b, System.Random random)
        {
            float half = b.width * 0.5f;
            float h = b.Height;
            Color32 wall = new Color32(170, 170, 164, 0);
            m.Kind = SurfaceKind.Plain;
            Body(m, b, half, h, wall);
            m.Box(new Vector3(-half + 0.02f, h - 0.1f, -b.depth + 0.02f), new Vector3(half - 0.02f, h + 0.02f, -0.02f), HomeBuilder.DarkRoof, false, Faces.Sides | Faces.Bottom);
            Rim(m, b, half, h, new Color32(110, 114, 118, 0));
            if (b.CanEnter)
            {
                Frame(m, b);
            }
            else
            {
                HomeBuilder.Door(m, b.door, 1.7f, 2.3f, random);
            }
            Yard(m, b);
            for (int i = 0; i < 6; i++)
            {
                float x = -half + 3f + i * (b.width - 6f) / 5f;
                if (Mathf.Abs(x - b.door) > 2f)
                {
                    HomeBuilder.Window(m, x, 2.2f, 1.1f, 0.7f, 0f, random, true);
                    m.Kind = SurfaceKind.Plain;
                    for (int k = -2; k <= 2; k++)
                    {
                        m.Box(new Vector3(x + k * 0.22f - 0.02f, 2.15f, 0.06f), new Vector3(x + k * 0.22f + 0.02f, 2.95f, 0.1f), new Color32(60, 64, 68, 0), false, Faces.Top | Faces.Bottom);
                    }
                }
            }
            SignBoard(m, b, half);
        }

        /// <summary>The yard behind the prison: a high fence with a top that leans in, benches and a basket.</summary>
        private static void Yard(CityMesh m, IslandBuilding b)
        {
            const float w = LawRooms.YardHalf;
            const float high = 4.2f;
            float z0 = -b.depth;
            float z1 = -b.depth - LawRooms.YardDepth;
            Color32 metal = new Color32(112, 120, 126, 0);
            Color32 floor = new Color32(156, 158, 152, 0);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-w, -0.1f, z1), new Vector3(w, 0.012f, z0), floor, false, Faces.Bottom);
            m.Solid(new Vector3(-w, -0.5f, z1), new Vector3(w, 0f, z0));
            Fence(m, new Vector3(-w, 0f, z0), new Vector3(-w, 0f, z1), high, metal);
            Fence(m, new Vector3(w, 0f, z0), new Vector3(w, 0f, z1), high, metal);
            Fence(m, new Vector3(-w, 0f, z1), new Vector3(w, 0f, z1), high, metal);
            m.Solid(new Vector3(-w - 0.1f, 0f, z1), new Vector3(-w + 0.1f, high + 4f, z0));
            m.Solid(new Vector3(w - 0.1f, 0f, z1), new Vector3(w + 0.1f, high + 4f, z0));
            m.Solid(new Vector3(-w, 0f, z1 - 0.1f), new Vector3(w, high + 4f, z1 + 0.1f));
            m.Box(new Vector3(6.5f, 0f, z1 + 0.5f), new Vector3(6.65f, 3.2f, z1 + 0.65f), metal, true, Faces.Bottom);
            m.Box(new Vector3(5.8f, 2.7f, z1 + 0.65f), new Vector3(7.35f, 3.7f, z1 + 0.72f), HomeBuilder.White);
            m.Box(new Vector3(6.35f, 2.95f, z1 + 0.72f), new Vector3(6.8f, 2.98f, z1 + 1.15f), new Color32(214, 90, 40, 0));
            for (int i = 0; i < 2; i++)
            {
                float x = -7.5f + i * 5f;
                m.Kind = SurfaceKind.Wood;
                m.Box(new Vector3(x - 0.9f, 0.4f, z1 + 1.2f), new Vector3(x + 0.9f, 0.47f, z1 + 1.65f), new Color32(150, 110, 74, 0), true);
                m.Kind = SurfaceKind.Plain;
                m.Box(new Vector3(x - 0.75f, 0f, z1 + 1.3f), new Vector3(x - 0.65f, 0.4f, z1 + 1.55f), metal, false, Faces.Bottom | Faces.Top);
                m.Box(new Vector3(x + 0.65f, 0f, z1 + 1.3f), new Vector3(x + 0.75f, 0.4f, z1 + 1.55f), metal, false, Faces.Bottom | Faces.Top);
            }
        }

        private static void Fence(CityMesh m, Vector3 from, Vector3 to, float high, Color32 metal)
        {
            Vector3 way = (to - from).normalized;
            float length = (to - from).magnitude;
            Vector3 thick = new Vector3(Mathf.Abs(way.z), 0f, Mathf.Abs(way.x)) * 0.02f;
            for (int i = 0; i <= 5; i++)
            {
                float y = 0.1f + i * (high - 0.15f) / 5f;
                m.Box(Vector3.Min(from, to) - thick + Vector3.up * y, Vector3.Max(from, to) + thick + Vector3.up * (y + 0.04f), metal);
            }
            int posts = Mathf.RoundToInt(length / 0.5f);
            for (int i = 0; i <= posts; i++)
            {
                Vector3 p = from + way * (length * i / posts);
                float r = i % 5 == 0 ? 0.045f : 0.012f;
                m.Box(new Vector3(p.x - r, 0f, p.z - r), new Vector3(p.x + r, high + (i % 5 == 0 ? 0.3f : 0f), p.z + r), metal, false, Faces.Bottom);
            }
        }
    }
}
