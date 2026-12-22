using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The rooms of the town hall, the bank, the cafe and the locksmith. x along the front, z 0 at the front and negative inside.</summary>
    public static class PublicRooms
    {
        public const float CouncilWallX = 3.6f;
        public const float CafeToiletZ = -8.6f;
        private const float In = HomeBuilder.Wall + 0.012f;

        private static readonly Color32 Cream = new Color32(240, 226, 196, 0);
        private static readonly Color32 Tile = new Color32(206, 200, 188, 0);
        private static readonly Color32 Ceiling = new Color32(246, 242, 232, 0);
        private static readonly Color32 Ink = new Color32(40, 44, 60, 255);

        public static void TownHall(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.52f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 3.5f;
            Color32 red = new Color32(132, 44, 42, 0);
            for (int i = 0; i < 6; i++)
            {
                k.LightFrom(new Vector3(-12f + i * 4.9f, top - 0.6f, -4.4f), 0.75f);
            }
            k.Room(-half, half, back, -In, 0f, top, Tile, Cream, Ceiling, false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), 2.4f, Cream);
            m.Solid(new Vector3(-half, top, back), new Vector3(half, top + 0.2f, -In));
            for (int i = 0; i < 6; i++)
            {
                k.Panel(-12f + i * 4.9f, top, -4.4f, 0.5f, 1.8f);
            }
            // The council room in the east (left when you look at the front from the square).
            k.WallAlongZ(back, -In, 0f, top, CouncilWallX, 0.16f, Cream, 1.0f, 2.1f, -4.5f);
            k.Box(CouncilWallX + 0.09f, half, 0.013f, 0.02f, back, -In, new Color32(118, 46, 44, 0), false, Faces.Sides | Faces.Bottom);
            float mid = (CouncilWallX + half) * 0.5f;
            k.Table(mid, 0f, -4.4f, 7.6f, 1.7f, 0.76f, RoomKit.Oak);
            for (int i = 0; i < 6; i++)
            {
                float x = mid - 3.2f + i * 1.28f;
                k.Chair(x, 0f, -5.65f, 0, 1, red);
                k.Chair(x, 0f, -3.15f, 0, -1, red);
                k.Box(x - 0.14f, x + 0.14f, 0.765f, 0.77f, -4.95f, -4.7f, RoomKit.White);
                k.Box(x - 0.14f, x + 0.14f, 0.765f, 0.77f, -4.1f, -3.85f, RoomKit.White);
            }
            k.Chair(mid + 4.4f, 0f, -4.4f, -1, 0, new Color32(60, 46, 90, 0));
            k.Picture(mid, 2.1f, back, 2.6f, 1.3f, 1f, new Color32(74, 122, 150, 0), new Color32(222, 198, 150, 0));
            k.Picture(mid - 3.6f, 2.0f, back, 0.9f, 1.2f, 1f, new Color32(60, 44, 40, 0), new Color32(150, 110, 80, 0));
            k.Picture(mid + 3.6f, 2.0f, back, 0.9f, 1.2f, 1f, new Color32(44, 60, 52, 0), new Color32(180, 150, 110, 0));
            Flag(k, half - 0.5f, back + 0.4f);
            m.Text("Council room", new Vector3(CouncilWallX - 0.1f, 2.35f, -4.5f), 270f, new Vector2(1.6f, 0.2f), Ink);

            // Reception opposite the door.
            k.Counter(-1.9f, 1.9f, 0f, -6.6f, -5.9f, 1.08f, RoomKit.Oak, RoomKit.White);
            k.Box(-1.9f, 1.9f, 0f, top - 0.3f, back, back + 0.06f, new Color32(44, 84, 128, 0));
            m.Text("Gemeente  -  Town hall", new Vector3(0f, 2.5f, back + 0.08f), 0f, new Vector2(3.4f, 0.4f), new Color32(255, 255, 255, 255));
            m.Text("Reception", new Vector3(0f, 0.6f, -5.86f), 0f, new Vector2(1.6f, 0.26f), new Color32(255, 250, 235, 255));
            Screen(k, 0.9f, 1.08f, -6.3f, -1f);
            k.Plant(2.5f, 0f, back + 0.5f, 1.3f);
            // The ID desk in the west half.
            k.Counter(-11.6f, -6.2f, 0f, -6.4f, -5.7f, 1.05f, new Color32(70, 108, 140, 0), RoomKit.White);
            for (int i = 0; i < 3; i++)
            {
                float x = -10.7f + i * 1.8f;
                Screen(k, x + 0.4f, 1.05f, -6.15f, -1f);
                k.Box(x - 0.9f, x - 0.86f, 1.05f, 1.75f, -6.4f, -5.7f, new Color32(190, 214, 226, 0));
            }
            m.Text("ID desk  -  ID card, name, look, gender, lost keys", new Vector3(-8.9f, 2.55f, back + 0.08f), 0f, new Vector2(5f, 0.34f), Ink);
            desks.Add(new DeskSpec { kind = DeskKind.IdDesk, min = new Vector3(-11.6f, 0f, -6.4f), max = new Vector3(-6.2f, 1.05f, -5.7f) });
            // The photo corner for a new look, and a waiting bench.
            k.Box(-half + 0.02f, -half + 0.06f, 0.6f, 2.4f, -4.8f, -3.2f, new Color32(210, 222, 232, 0));
            k.Chair(-half + 0.6f, 0f, -4.0f, 1, 0, RoomKit.Black);
            m.Text("Photo", new Vector3(-half + 0.07f, 2.6f, -4.0f), 90f, new Vector2(0.9f, 0.2f), Ink);
            for (int i = 0; i < 5; i++)
            {
                k.Chair(-7.4f + i * 0.62f, 0f, -0.85f, 0, -1, new Color32(60, 110, 104, 0));
            }
            k.Plant(-4.0f, 0f, -0.8f, 1.1f);
            for (int i = 0; i < 9; i++)
            {
                float x = -half + 1.5f + i * 3.3f;
                if (Mathf.Abs(x - b.door) > 2.1f && Mathf.Abs(x - CouncilWallX) > 1.1f)
                {
                    k.Window(x, 0.95f, -In, 1.3f, 1.7f, false, -1f, x > CouncilWallX);
                }
            }
        }

        private static void Flag(RoomKit k, float x, float z)
        {
            k.Box(x - 0.02f, x + 0.02f, 0f, 2.6f, z - 0.02f, z + 0.02f, RoomKit.DarkWood);
            Color32[] colours = { new Color32(174, 28, 40, 0), RoomKit.White, new Color32(33, 70, 139, 0) };
            for (int i = 0; i < 3; i++)
            {
                k.Box(x - 0.28f + i * 0.02f, x - 0.02f, 1.3f + (2 - i) * 0.4f, 1.3f + (3 - i) * 0.4f, z - 0.03f, z + 0.03f, colours[i]);
            }
        }

        private static void Screen(RoomKit k, float x, float y, float z, float look)
        {
            k.Box(x - 0.1f, x + 0.1f, y, y + 0.02f, z - 0.08f, z + 0.08f, RoomKit.Black);
            k.Box(x - 0.02f, x + 0.02f, y, y + 0.2f, z - 0.02f, z + 0.02f, RoomKit.Black);
            k.Box(x - 0.27f, x + 0.27f, y + 0.14f, y + 0.48f, z - 0.02f, z + 0.02f, RoomKit.Black);
            float f = z + look * 0.025f;
            k.Glow(x - 0.25f, x + 0.25f, y + 0.16f, y + 0.46f, Mathf.Min(f, f + look * 0.005f), Mathf.Max(f, f + look * 0.005f), new Color32(120, 170, 200, 0));
        }

        public static void Bank(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.54f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 3.1f;
            Color32 blue = new Color32(38, 80, 136, 0);
            for (int i = 0; i < 4; i++)
            {
                k.LightFrom(new Vector3(i % 2 == 0 ? -2.6f : 2.6f, top - 0.5f, i < 2 ? -2.8f : -6.4f), 0.8f);
                k.Panel(i % 2 == 0 ? -2.6f : 2.6f, top, i < 2 ? -2.8f : -6.4f, 0.6f, 1.6f);
            }
            k.Room(-half, half, back, -In, 0f, top, new Color32(196, 190, 178, 0), new Color32(232, 232, 226, 0), Ceiling, false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, new Color32(232, 232, 226, 0));
            m.Solid(new Vector3(-half, top, back), new Vector3(half, top + 0.2f, -In));
            k.Box(-1.1f, 1.1f, 0.013f, 0.02f, -5.4f, -0.5f, blue, false, Faces.Sides | Faces.Bottom);
            // The counter with glass, right across the room.
            k.Counter(-half, half, 0f, -6.6f, -5.9f, 1.06f, RoomKit.Oak, RoomKit.White);
            for (int i = 0; i < 4; i++)
            {
                float x = -3.9f + i * 2.6f;
                Screen(k, x + 0.5f, 1.06f, -6.35f, -1f);
                k.Box(x - 1.32f, x - 1.26f, 1.06f, 2.1f, -6.3f, -6.2f, RoomKit.Steel);
                k.Chair(x, 0f, -7.5f, 0, 1, blue);
            }
            m.Solid(new Vector3(-half, 1.06f, -6.3f), new Vector3(half, 2.1f, -6.2f));
            k.Box(-half, half, 2.1f, 2.18f, -6.33f, -6.17f, RoomKit.Steel);
            m.Text("Bank", new Vector3(0f, 2.6f, back + 0.03f), 0f, new Vector2(2.4f, 0.6f), new Color32(38, 80, 136, 255));
            desks.Add(new DeskSpec { kind = DeskKind.BankCounter, min = new Vector3(-half, 0f, -6.6f), max = new Vector3(half, 1.06f, -5.9f) });
            // Two machines on the west wall side, made against the counter end of the hall.
            Machine(k, desks, -4.2f, -5.88f);
            Machine(k, desks, -2.9f, -5.88f);
            k.Counter(3.0f, 4.6f, 0f, -3.4f, -3.0f, 1.0f, RoomKit.Oak, RoomKit.White);
            k.Plant(4.7f, 0f, -0.8f, 1.2f);
            k.Plant(-4.7f, 0f, -0.8f, 1.2f);
            for (int i = 0; i < 3; i++)
            {
                k.Chair(4.75f, 0f, -4.3f - i * 0.6f, -1, 0, blue);
            }
            k.Window(-3.6f, 0.9f, -In, 1.3f, 1.35f, false, -1f, false);
            k.Window(3.6f, 0.9f, -In, 1.3f, 1.35f, false, -1f, false);
        }

        /// <summary>The cash machine next to the front door, on the pavement. It is part of the outside, so it is there when the rooms are not.</summary>
        public static readonly DeskSpec OutsideMachine = new DeskSpec { kind = DeskKind.Atm, min = new Vector3(1.98f, 0f, 0f), max = new Vector3(2.82f, 1.95f, 0.5f) };

        private static void Machine(RoomKit k, List<DeskSpec> desks, float x, float z)
        {
            k.Atm(x, 0f, z, 1f);
            desks.Add(new DeskSpec { kind = DeskKind.Atm, min = new Vector3(x - 0.42f, 0f, z), max = new Vector3(x + 0.42f, 1.95f, z + 0.5f) });
        }

        public static void Cafe(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.40f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 3.1f;
            Color32 wall = new Color32(226, 184, 126, 0);
            Color32 panel = new Color32(116, 74, 48, 0);
            Color32 shade = new Color32(190, 70, 44, 0);
            Vector2[] tables =
            {
                new Vector2(-5.6f, -2.0f), new Vector2(-3.0f, -2.0f), new Vector2(3.0f, -2.0f), new Vector2(5.6f, -2.0f), new Vector2(-5.6f, -4.7f), new Vector2(-3.0f, -4.7f),
                new Vector2(-2.3f, -7.1f)
            };
            for (int i = 0; i < tables.Length; i++)
            {
                k.LightFrom(new Vector3(tables[i].x, 1.9f, tables[i].y), 0.62f);
            }
            k.LightFrom(new Vector3(2.4f, 2.3f, -5.4f), 0.7f);
            k.LightFrom(new Vector3(5.4f, 2.3f, -5.4f), 0.7f);
            k.LightFrom(new Vector3(3.6f, 2.6f, -9.8f), 0.9f);
            k.LightFrom(new Vector3(-5.2f, 2.6f, -10.2f), 0.7f);
            k.Room(-half, half, back, -In, 0f, top, new Color32(150, 100, 62, 0), wall, new Color32(214, 188, 150, 0), false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, wall);
            m.Solid(new Vector3(-half, top, back), new Vector3(half, top + 0.2f, -In));
            // Wood on the lower half of the walls.
            k.Box(-half, -half + 0.03f, 0f, 1.05f, CafeToiletZ, -In, panel, false, Faces.Bottom | Faces.Left);
            k.Box(half - 0.03f, half, 0f, 1.05f, -8f, -In, panel, false, Faces.Bottom | Faces.Right);
            for (int i = 0; i < tables.Length; i++)
            {
                Color32 seat = i % 2 == 0 ? new Color32(168, 58, 44, 0) : new Color32(58, 100, 84, 0);
                k.RoundTable(tables[i].x, 0f, tables[i].y, 0.48f, RoomKit.Oak);
                k.Chair(tables[i].x - 0.8f, 0f, tables[i].y, 1, 0, seat);
                k.Chair(tables[i].x + 0.8f, 0f, tables[i].y, -1, 0, seat);
                k.Pendant(tables[i].x, top, tables[i].y, 0.95f, shade);
                k.Box(tables[i].x - 0.04f, tables[i].x + 0.04f, 0.75f, 0.87f, tables[i].y - 0.04f, tables[i].y + 0.04f, new Color32(244, 226, 170, 0));
            }
            // The bar with stools, and the kitchen behind it.
            k.Counter(1.0f, 6.6f, 0f, -5.7f, -5.0f, 1.12f, panel, RoomKit.Oak);
            desks.Add(new DeskSpec { kind = DeskKind.CafeCounter, min = new Vector3(1.0f, 0f, -5.7f), max = new Vector3(6.6f, 1.12f, -5.0f) });
            for (int i = 0; i < 5; i++)
            {
                float x = 1.6f + i * 1.1f;
                m.Kind = SurfaceKind.Room;
                m.Post(new Vector3(x, 0.74f, -4.45f), 0.18f, 0.06f, new Color32(168, 58, 44, 0), 8);
                m.Post(new Vector3(x, 0f, -4.45f), 0.03f, 0.74f, RoomKit.Black, 5, false);
                m.Solid(new Vector3(x - 0.16f, 0f, -4.61f), new Vector3(x + 0.16f, 0.8f, -4.29f));
            }
            k.Pendant(2.4f, top, -5.3f, 0.6f, shade);
            k.Pendant(5.4f, top, -5.3f, 0.6f, shade);
            CoffeeMachine(k, 5.6f, 1.12f, -5.4f);
            k.WallAlongX(-0.6f, half, 0f, top, -7.6f, 0.14f, wall, 1.1f, 2.1f, 0.4f);
            k.Shelf(1.6f, 6.4f, 1.15f, -7.52f, 0.28f, 1.5f, 3, 1f, 77, panel);
            k.WallAlongZ(back, -7.6f, 0f, top, -0.6f, 0.14f, wall, 1f, 2.1f);
            // Kitchen: stoves, sink and a long steel table.
            k.Counter(1.6f, 6.8f, 0f, back, back + 0.65f, 0.92f, RoomKit.Steel, new Color32(196, 202, 204, 0));
            for (int i = 0; i < 4; i++)
            {
                m.Kind = SurfaceKind.Room;
                m.Post(new Vector3(2.2f + i * 0.55f, 0.92f, back + 0.33f), 0.16f, 0.02f, RoomKit.Black, 8);
            }
            k.Box(2.0f, 4.1f, 1.9f, 2.5f, back, back + 0.6f, RoomKit.Steel);
            k.Table(3.6f, 0f, -9.55f, 2.6f, 0.8f, 0.9f, RoomKit.Steel);
            k.Box(-0.45f, 0.35f, 0f, 1.95f, back, back + 0.7f, RoomKit.White, true);
            k.Panel(3.6f, top, -9.8f, 0.5f, 1.8f);
            // The toilets: two doors, a wall between.
            k.WallAlongX(-half, -3.4f, 0f, top, CafeToiletZ, 0.12f, wall, 0.86f, 2.1f, -6.05f, -4.35f);
            k.WallAlongZ(back, CafeToiletZ, 0f, top, -3.4f, 0.12f, wall, 1f, 2.1f);
            k.WallAlongZ(back, CafeToiletZ - 0.06f, 0f, top, -5.2f, 0.1f, RoomKit.White, 1f, 2.1f);
            Toilet(k, -6.05f, back);
            Toilet(k, -4.35f, back);
            k.Panel(-5.2f, top, -10.2f, 1.6f, 0.3f);
            m.Text("Toilets", new Vector3(-5.2f, 2.42f, CafeToiletZ + 0.08f), 0f, new Vector2(1.3f, 0.2f), new Color32(255, 246, 220, 255));
            m.Text("Cafe De Linde", new Vector3(4.2f, 2.8f, -7.5f), 0f, new Vector2(3f, 0.26f), new Color32(255, 246, 220, 255));
            k.Picture(-1.9f, 1.9f, CafeToiletZ + 0.02f, 0.01f, 0.01f, 1f, wall, wall);
            k.Plant(-half + 0.5f, 0f, -0.75f, 1.2f);
            k.Plant(half - 0.5f, 0f, -0.75f, 1.2f);
            Speaker(k, -half + 0.2f, 2.6f, -0.6f);
            Speaker(k, half - 0.2f, 2.6f, -0.6f);
            int columns = Mathf.RoundToInt(b.width / 2.6f);
            for (int c = 0; c < columns; c++)
            {
                float x = -b.width * 0.5f + (c + 0.5f) * b.width / columns;
                if (Mathf.Abs(x - b.door) > 2.1f)
                {
                    k.Window(x, 0.55f, -In, 1.9f, 2.0f, false, -1f, false);
                }
            }
        }

        private static void Speaker(RoomKit k, float x, float y, float z)
        {
            k.Box(x - 0.12f, x + 0.12f, y - 0.2f, y + 0.2f, z - 0.12f, z + 0.12f, RoomKit.Black);
        }

        private static void CoffeeMachine(RoomKit k, float x, float y, float z)
        {
            k.Box(x - 0.4f, x + 0.4f, y, y + 0.5f, z - 0.22f, z + 0.22f, RoomKit.Steel);
            k.Box(x - 0.42f, x + 0.42f, y + 0.5f, y + 0.55f, z - 0.24f, z + 0.24f, new Color32(168, 58, 44, 0));
            for (int i = 0; i < 4; i++)
            {
                k.Box(x - 0.32f + i * 0.17f, x - 0.24f + i * 0.17f, y + 0.55f, y + 0.63f, z - 0.05f, z + 0.03f, RoomKit.White);
            }
        }

        private static void Toilet(RoomKit k, float x, float back)
        {
            k.Box(x - 0.18f, x + 0.18f, 0f, 0.42f, back + 0.15f, back + 0.7f, RoomKit.White, true);
            k.Box(x - 0.2f, x + 0.2f, 0.42f, 0.46f, back + 0.13f, back + 0.72f, RoomKit.Black);
            k.Box(x - 0.2f, x + 0.2f, 0.4f, 0.85f, back, back + 0.16f, RoomKit.White);
            k.Box(x + 0.4f, x + 0.72f, 0.75f, 0.88f, back + 1.4f, back + 1.8f, RoomKit.White);
        }

        public static void KeyShop(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.44f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 2.9f;
            Color32 wall = new Color32(218, 206, 168, 0);
            Color32 orange = new Color32(214, 142, 38, 0);
            k.LightFrom(new Vector3(-1.8f, 2.2f, -3f), 0.85f);
            k.LightFrom(new Vector3(1.8f, 2.2f, -3f), 0.85f);
            k.LightFrom(new Vector3(0f, 2.2f, -6.6f), 0.85f);
            k.Room(-half, half, back, -In, 0f, top, new Color32(148, 138, 120, 0), wall, Ceiling, false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, wall);
            m.Solid(new Vector3(-half, top, back), new Vector3(half, top + 0.2f, -In));
            k.Pendant(-1.8f, top, -3f, 0.5f, orange);
            k.Pendant(1.8f, top, -3f, 0.5f, orange);
            k.Pendant(0f, top, -6.6f, 0.5f, orange);
            k.Counter(-2.6f, half, 0f, -5.6f, -4.9f, 1.05f, RoomKit.DarkWood, RoomKit.Oak);
            desks.Add(new DeskSpec { kind = DeskKind.KeyCounter, min = new Vector3(-2.6f, 0f, -5.6f), max = new Vector3(half, 1.05f, -4.9f) });
            m.Text("Key copies while you wait", new Vector3(0.7f, 0.6f, -4.86f), 0f, new Vector2(2.6f, 0.24f), new Color32(255, 240, 205, 255));
            // The key wall: rows of small brass keys on a green board.
            k.Box(-2.2f, 2.8f, 1.2f, 2.5f, back, back + 0.04f, new Color32(48, 86, 70, 0));
            for (int row = 0; row < 4; row++)
            {
                for (int i = 0; i < 18; i++)
                {
                    float x = -2.05f + i * 0.275f;
                    float y = 1.33f + row * 0.29f;
                    k.Box(x - 0.012f, x + 0.012f, y, y + 0.12f, back + 0.04f, back + 0.055f, new Color32(214, 176, 82, 0));
                    k.Box(x - 0.035f, x + 0.035f, y + 0.1f, y + 0.165f, back + 0.04f, back + 0.055f, new Color32(222, 186, 96, 0));
                }
            }
            k.Shelf(-2.2f, 2.8f, 0f, back, 0.35f, 1.1f, 2, 1f, 31, RoomKit.DarkWood);
            // The key machine and tool shelves for the shop.
            k.Box(2.9f, 3.6f, 1.05f, 1.42f, -5.5f, -5.05f, new Color32(60, 96, 140, 0));
            k.Box(3.0f, 3.2f, 1.42f, 1.55f, -5.4f, -5.2f, RoomKit.Steel);
            for (int i = 0; i < 2; i++)
            {
                float x0 = 0.2f + i * 1.9f;
                k.Shelf(x0, x0 + 1.6f, 0f, -2.6f, 0.4f, 1.6f, 4, 1f, 50 + i, RoomKit.Steel);
                k.Shelf(x0, x0 + 1.6f, 0f, -2.64f, 0.4f, 1.6f, 4, -1f, 60 + i, RoomKit.Steel);
            }
            k.Window(2.2f, 0.55f, -In, 1.9f, 1.9f, false, -1f, false);
            k.Plant(-half + 0.4f, 0f, -5.2f, 0.9f);
        }
    }
}
