using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>The outside of a detached house: one storey under a big roof, a garage under the same roof, a drive, a terrace and a garden with a
    /// hedge around it. The rooms are in HomeRooms.Villa.cs. Any thread.</summary>
    public static class VillaBuilder
    {
        /// <summary>The wall between the house and the garage, and the middle of the garage door, in the building's space.</summary>
        public const float GarageWall = 3.1f;
        public const float GarageDoor = 5.05f;
        public const float GarageDoorWidth = 3.0f;
        public const float GarageDoorHeight = 2.3f;

        /// <summary>Half the width of the plot, how far it goes before the house and behind it.</summary>
        public const float Plot = 10.2f;
        public const float FrontGarden = 7.3f;
        public const float BackGarden = 14.5f;

        private const float Wall = HomeBuilder.Wall;
        private const Faces NoEnds = Faces.Bottom | Faces.Top;
        private static readonly Color32 Hedge = new Color32(62, 106, 54, 0);
        private static readonly Color32 Paving = new Color32(168, 162, 150, 0);

        public static void Build(CityMesh m, IslandBuilding b, System.Random random)
        {
            float half = b.width * 0.5f;
            float h = b.Height;
            Color32 brick = HomeBuilder.Brick(b);
            Walls(m, b, half, h, brick);
            Roof(m, b, half, h, brick);
            HomeBuilder.Window(m, -4.6f, 0.6f, 2.4f, 1.7f, 0f, random, true);
            HomeBuilder.Window(m, -1.2f, 0.6f, 1.6f, 1.7f, 0f, random, true);
            HomeBuilder.Window(m, -4.6f, 0.6f, 2.4f, 1.7f, -b.depth, random, false);
            HomeBuilder.Window(m, -0.7f, 0.9f, 1.4f, 1.3f, -b.depth, random, false);
            TownBuilder.Frame(m, b);
            GarageFrame(m);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(b.door - 0.95f, 2.42f, 0f), new Vector3(b.door + 0.95f, 2.54f, 1.1f), HomeBuilder.White, false, Faces.Back);
            Garden(m, b, random);
        }

        private static void Walls(CityMesh m, IslandBuilding b, float half, float h, Color32 brick)
        {
            float open = DoorPlan.EntranceWidth(b) * 0.5f;
            float top = DoorPlan.EntranceHeight;
            float g0 = GarageDoor - GarageDoorWidth * 0.5f;
            float g1 = GarageDoor + GarageDoorWidth * 0.5f;
            m.Kind = SurfaceKind.Brick;
            m.Box(new Vector3(-half, 0f, -Wall), new Vector3(b.door - open, h, 0f), brick, true, NoEnds | Faces.Back);
            m.Box(new Vector3(b.door - open, top, -Wall), new Vector3(b.door + open, h, 0f), brick, true, Faces.Top | Faces.Left | Faces.Right | Faces.Back);
            m.Box(new Vector3(b.door + open, 0f, -Wall), new Vector3(g0, h, 0f), brick, true, NoEnds | Faces.Back);
            m.Box(new Vector3(g0, GarageDoorHeight, -Wall), new Vector3(g1, h, 0f), brick, true, Faces.Top | Faces.Left | Faces.Right | Faces.Back);
            m.Box(new Vector3(g1, 0f, -Wall), new Vector3(half, h, 0f), brick, true, NoEnds | Faces.Back);
            m.Box(new Vector3(-half, 0f, -b.depth), new Vector3(half, h, -b.depth + Wall), brick, true, NoEnds | Faces.Front);
            m.Box(new Vector3(-half, 0f, -b.depth + Wall), new Vector3(-half + Wall, h, -Wall), brick, true, NoEnds | Faces.Right | Faces.Front | Faces.Back);
            m.Box(new Vector3(half - Wall, 0f, -b.depth + Wall), new Vector3(half, h, -Wall), brick, true, NoEnds | Faces.Left | Faces.Front | Faces.Back);
            // The floor plate is always there; above the rooms it is closed.
            m.Solid(new Vector3(-half, -0.6f, -b.depth), new Vector3(half, 0f, 0f));
            m.Solid(new Vector3(-half + Wall, TownBuilder.RoomHeight(b), -b.depth + Wall), new Vector3(half - Wall, h + 0.2f, -Wall));
        }

        private static void Roof(CityMesh m, IslandBuilding b, float half, float h, Color32 brick)
        {
            const float rise = 3.6f;
            const float over = 0.5f;
            float mid = -b.depth * 0.5f;
            Vector3 left = new Vector3(-half - 0.25f, h + rise, mid);
            Vector3 right = new Vector3(half + 0.25f, h + rise, mid);
            float drop = rise * over / (b.depth * 0.5f);
            Color32 tiles = b.colour % 2 == 0 ? HomeBuilder.Roof : HomeBuilder.DarkRoof;
            m.Kind = SurfaceKind.Brick;
            m.Triangle(new Vector3(-half, h, 0f), new Vector3(-half, h, -b.depth), new Vector3(-half, h + rise, mid), Vector3.left, brick);
            m.Triangle(new Vector3(half, h, 0f), new Vector3(half, h, -b.depth), new Vector3(half, h + rise, mid), Vector3.right, brick);
            m.Kind = SurfaceKind.RoofTile;
            m.Slope(new Vector3(-half - 0.25f, h - drop, over), new Vector3(half + 0.25f, h - drop, over), right, left, new Vector3(0f, 1f, 1f), tiles);
            m.Slope(new Vector3(-half - 0.25f, h - drop, -b.depth - over), new Vector3(half + 0.25f, h - drop, -b.depth - over), right, left, new Vector3(0f, 1f, -1f), tiles);
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(-half - 0.25f, h - drop - 0.14f, over - 0.04f), new Vector3(half + 0.25f, h - drop + 0.04f, over + 0.08f), HomeBuilder.White);
            m.Box(new Vector3(-half - 0.25f, h - drop - 0.14f, -b.depth - over - 0.08f), new Vector3(half + 0.25f, h - drop + 0.04f, -b.depth - over + 0.04f), HomeBuilder.White);
            m.Kind = SurfaceKind.Brick;
            float c = b.gable == 0 ? -half + 1.4f : 0.6f;
            m.Box(new Vector3(c, h + rise - 1.2f, mid - 0.45f), new Vector3(c + 0.8f, h + rise + 0.9f, mid + 0.35f), brick, false, Faces.Bottom);
        }

        private static void GarageFrame(CityMesh m)
        {
            float g0 = GarageDoor - GarageDoorWidth * 0.5f;
            float g1 = GarageDoor + GarageDoorWidth * 0.5f;
            m.Kind = SurfaceKind.Plain;
            m.Box(new Vector3(g0 - 0.1f, 0f, -0.02f), new Vector3(g0, GarageDoorHeight + 0.1f, 0.05f), HomeBuilder.White, false, Faces.Bottom);
            m.Box(new Vector3(g1, 0f, -0.02f), new Vector3(g1 + 0.1f, GarageDoorHeight + 0.1f, 0.05f), HomeBuilder.White, false, Faces.Bottom);
            m.Box(new Vector3(g0, GarageDoorHeight, -0.02f), new Vector3(g1, GarageDoorHeight + 0.1f, 0.05f), HomeBuilder.White, false, Faces.Left | Faces.Right);
            m.Kind = SurfaceKind.FarDoor;
            m.Face(new Vector3(g0, 0f, -0.16f), new Vector3(g1, 0f, -0.16f), new Vector3(g1, GarageDoorHeight, -0.16f), new Vector3(g0, GarageDoorHeight, -0.16f), Vector3.forward, DoorView.GarageColour);
        }

        private static void Garden(CityMesh m, IslandBuilding b, System.Random random)
        {
            // The ground is a kerb lower than the floor of the house.
            const float up = -0.01f;
            float back = -b.depth - BackGarden;
            float gate0 = GarageDoor - 1.9f;
            float gate1 = GarageDoor + 1.9f;
            m.Kind = SurfaceKind.Plain;
            // The drive goes down to the road, the path to the front door leaves it.
            m.Box(new Vector3(GarageDoor - 1.6f, -0.5f, 0f), new Vector3(GarageDoor + 1.6f, up, FrontGarden + 0.3f), Paving, true, Faces.Bottom);
            m.SolidSlope(new Vector3(GarageDoor, -0.13f, FrontGarden + 1.95f), new Vector3(3.2f, 0.12f, 3.35f), 0f, 2.1f);
            m.Face(new Vector3(GarageDoor - 1.6f, up, FrontGarden + 0.3f), new Vector3(GarageDoor + 1.6f, up, FrontGarden + 0.3f), new Vector3(GarageDoor + 1.6f, -0.12f, FrontGarden + 3.6f),
                new Vector3(GarageDoor - 1.6f, -0.12f, FrontGarden + 3.6f), Vector3.up, Paving);
            m.Box(new Vector3(b.door - 0.7f, -0.5f, 0f), new Vector3(b.door + 0.7f, up, 2.6f), Paving, true, Faces.Bottom);
            m.Box(new Vector3(b.door + 0.7f, -0.5f, 1.4f), new Vector3(GarageDoor - 1.6f, up, 2.6f), Paving, true, Faces.Bottom);
            // A terrace behind the house.
            m.Box(new Vector3(-6.4f, -0.5f, -b.depth - 3.4f), new Vector3(1.6f, up, -b.depth), new Color32(182, 150, 122, 0), true, Faces.Bottom);
            Row(m, -Plot, gate0, FrontGarden - 0.6f, FrontGarden, 0.85f);
            Row(m, gate1, Plot, FrontGarden - 0.6f, FrontGarden, 0.85f);
            Row(m, -Plot, -Plot + 0.6f, back, FrontGarden - 0.6f, 1.5f);
            Row(m, Plot - 0.6f, Plot, back, FrontGarden - 0.6f, 1.5f);
            Row(m, -Plot + 0.6f, Plot - 0.6f, back, back + 0.6f, 1.5f);
            Flowers(m, random, -6.4f, -2.2f, 0.25f, 0.8f);
            Flowers(m, random, -8.6f, -3.0f, back + 1.0f, back + 1.8f);
            // A small apple tree.
            float x = 4.5f + (float)random.NextDouble() * 2f;
            float z = back + 4.5f;
            m.Post(new Vector3(x, -0.2f, z), 0.12f, 1.8f, new Color32(94, 70, 50, 0));
            m.Solid(new Vector3(x - 0.15f, 0f, z - 0.15f), new Vector3(x + 0.15f, 1.8f, z + 0.15f));
            SurfaceKind before = m.Kind;
            m.Kind = SurfaceKind.Leaves;
            m.Box(new Vector3(x - 1.0f, 1.5f, z - 1.0f), new Vector3(x + 1.0f, 2.9f, z + 1.0f), new Color32(84, 128, 62, 0));
            m.Box(new Vector3(x - 0.65f, 2.9f, z - 0.65f), new Vector3(x + 0.65f, 3.5f, z + 0.65f), new Color32(96, 140, 70, 0), false, Faces.Bottom);
            m.Kind = before;
        }

        private static void Row(CityMesh m, float x0, float x1, float z0, float z1, float high)
        {
            SurfaceKind before = m.Kind;
            m.Kind = SurfaceKind.Leaves;
            m.Box(new Vector3(x0, -0.2f, z0), new Vector3(x1, high, z1), Hedge, true, Faces.Bottom);
            m.Kind = before;
        }

        private static void Flowers(CityMesh m, System.Random random, float x0, float x1, float z0, float z1)
        {
            m.Box(new Vector3(x0, -0.2f, z0), new Vector3(x1, -0.08f, z1), new Color32(84, 62, 46, 0), false, Faces.Bottom);
            Color32[] colours = { new Color32(214, 80, 74, 0), new Color32(232, 188, 70, 0), new Color32(178, 110, 170, 0), new Color32(236, 232, 222, 0) };
            for (float x = x0 + 0.25f; x < x1 - 0.2f; x += 0.45f)
            {
                float z = Mathf.Lerp(z0 + 0.15f, z1 - 0.15f, (float)random.NextDouble());
                float high = 0.25f + (float)random.NextDouble() * 0.2f;
                m.Box(new Vector3(x - 0.02f, -0.1f, z - 0.02f), new Vector3(x + 0.02f, high, z + 0.02f), Hedge, false, Faces.Bottom | Faces.Top);
                m.Box(new Vector3(x - 0.09f, high, z - 0.09f), new Vector3(x + 0.09f, high + 0.12f, z + 0.09f), colours[random.Next(colours.Length)]);
            }
        }
    }
}
