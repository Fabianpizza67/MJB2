using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The police station (front desk, office, briefing room, locker room, interview room and two cells) and the prison (reception, visitors' room,
    /// four cells around a day room, and a door to the yard). The places where the server puts people are here too. Any thread.
    /// </summary>
    public static partial class LawRooms
    {
        private const float In = HomeBuilder.Wall + 0.012f;
        private const float Thin = 0.14f;

        // The police station.
        private const float WingX = 5f;
        public const float DeskZ = -6.25f;
        private const float CellX = 8.4f;
        private static readonly float[] CellZ = { -11.0f, -15.4f };

        // The prison.
        private const float WallZ = -7.2f;
        private const float BlockX = 12.4f;
        private static readonly float[] BlockZ = { -9.8f, -15.0f };
        public const float YardDoorWidth = 1.4f;
        public const float YardHalf = 10f;
        public const float YardDepth = 15f;

        private static readonly Look Ceiling = new Look(240, 240, 234, RoomSkin.Plaster);
        private static readonly Look Concrete = new Look(186, 188, 182, RoomSkin.Concrete);
        private static readonly Color32 Ink = new Color32(40, 48, 66, 255);
        private static readonly Color32 Light = new Color32(255, 250, 235, 255);

        public static IslandBuilding Station => IslandData.Current.Find("police");
        public static IslandBuilding Prison => IslandData.Current.Find("prison");

        public static void Doors(IslandBuilding b, List<DoorSpec> list)
        {
            if (b.kind == "police")
            {
                list.Add(InteriorPlans.Inner(b, new Vector3(-3.8f, 0f, DeskZ), 0f, 1.0f, DoorKind.Staff));
                list.Add(InteriorPlans.Inner(b, new Vector3(-WingX, 0f, -7.6f), 90f, 1.0f));
                list.Add(InteriorPlans.Inner(b, new Vector3(-WingX, 0f, -12.4f), 90f, 1.0f));
                list.Add(InteriorPlans.Inner(b, new Vector3(WingX, 0f, -7.6f), 270f, 1.0f));
                for (int i = 0; i < CellZ.Length; i++)
                {
                    list.Add(InteriorPlans.Inner(b, new Vector3(CellX, 0f, CellZ[i]), 270f, 1.0f, DoorKind.Cell, 11 + i));
                }
                return;
            }
            list.Add(InteriorPlans.Inner(b, new Vector3(-6f, 0f, WallZ), 0f, 1.1f, DoorKind.Staff));
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                list.Add(InteriorPlans.Inner(b, new Vector3(side * BlockX, 0f, BlockZ[i / 2]), side < 0f ? 90f : 270f, 1.0f, DoorKind.Cell, 1 + i));
            }
            list.Add(InteriorPlans.Inner(b, new Vector3(0f, 0f, -b.depth + 0.15f), 0f, YardDoorWidth));
        }

        // ---------------------------------------------------------------- places for the server

        /// <summary>The middle of a cell: 1 to 4 in the prison, 11 and 12 at the police station.</summary>
        public static Vector3 Cell(int number)
        {
            if (number > 10)
            {
                return Station.World(new Vector3(CellX + 2.6f, 0.05f, CellZ[(number - 11) % CellZ.Length]));
            }
            float side = (number - 1) % 2 == 0 ? -1f : 1f;
            return Prison.World(new Vector3(side * (BlockX + 2.4f), 0.05f, BlockZ[(number - 1) / 2 % BlockZ.Length]));
        }

        /// <summary>Outside the front door of the prison, where somebody stands who is let go.</summary>
        public static Vector3 PrisonGate => Prison.World(new Vector3(2.4f, 0.1f, 4f));

        public static Vector3 StationFront => Station.World(new Vector3(2.4f, 0.1f, 4f));

        /// <summary>The part of the prison a prisoner may walk in: behind the staff door, and the yard.</summary>
        public static bool InPrisonBlock(Vector3 world)
        {
            Vector3 p = Prison.Local(world);
            bool inside = p.z < WallZ + 0.1f && p.z > -Prison.depth - 0.5f && Mathf.Abs(p.x) < Prison.width * 0.5f;
            bool yard = p.z <= -Prison.depth + 0.5f && p.z > -Prison.depth - YardDepth - 0.3f && Mathf.Abs(p.x) < YardHalf + 0.3f;
            return (inside || yard) && p.y > -1f && p.y < 5f;
        }

        /// <summary>Which cell of the police station a place is in (11, 12), or 0.</summary>
        public static int StationCellAt(Vector3 world)
        {
            Vector3 p = Station.Local(world);
            if (p.x < CellX - 0.2f || p.x > Station.width * 0.5f || p.y < -1f || p.y > 3.5f)
            {
                return 0;
            }
            return p.z < -8.7f && p.z > -13.2f ? 11 : p.z <= -13.2f && p.z > -Station.depth ? 12 : 0;
        }

        public static bool InStation(Vector3 world)
        {
            Vector3 p = Station.Local(world);
            return p.z < 0f && p.z > -Station.depth && Mathf.Abs(p.x) < Station.width * 0.5f && p.y > -1f && p.y < 3.5f;
        }

        /// <summary>True when somebody at this place is on the inner side of a staff door, so it lets them out.</summary>
        public static bool BehindStaffDoor(DoorSpec door, Vector3 world)
        {
            return door.building.Local(world).z < door.local.z;
        }

        // ---------------------------------------------------------------- rooms

        public static void Build(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.5f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            float top = TownBuilder.RoomHeight(b);
            if (b.kind == "police")
            {
                Police(k, b, desks, half, back, top);
            }
            else
            {
                Jail(k, b, desks, half, back, top);
            }
        }

        private static void Lamps(RoomKit k, float top, params float[] at)
        {
            for (int i = 0; i + 1 < at.Length; i += 2)
            {
                k.LightFrom(new Vector3(at[i], top - 0.5f, at[i + 1]), 1.15f);
            }
        }

        private static void Panels(RoomKit k, float top, params float[] at)
        {
            for (int i = 0; i + 1 < at.Length; i += 2)
            {
                k.Panel(at[i], top, at[i + 1], 0.6f, 1.2f);
            }
        }

        private static void Police(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look wall = new Look(230, 234, 232, RoomSkin.Plaster);
            Look navy = new Look(48, 78, 126, RoomSkin.Plaster);
            Look cloth = new Look(56, 82, 128, RoomSkin.Fabric);
            Look steel = new Look(84, 108, 142, RoomSkin.Metal);
            float[] lamps = { -2.5f, -3f, 2.5f, -3f, -2.4f, -9f, 2.4f, -9f, -2.4f, -14f, 2.4f, -14f, -9.8f, -3f, -9.8f, -6.5f, -9.8f, -11f, -9.8f, -15f, 9.8f, -4.4f, 6.7f, -11f, 6.7f, -15.5f, 11.5f, -11f, 11.5f, -15.4f };
            Lamps(k, top, lamps);
            k.Room(-half, half, back, -In, 0f, top, new Look(148, 164, 178, RoomSkin.Linoleum), wall, new Look(236, 238, 234, RoomSkin.CeilingTiles), false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, wall);
            Panels(k, top, lamps);
            k.WallAlongZ(back, -In, 0f, top, -WingX, Thin, wall, 1.0f, 2.1f, -12.4f, -7.6f);
            k.WallAlongZ(back, -In, 0f, top, WingX, Thin, wall, 1.0f, 2.1f, -10.2f, -7.6f);
            // The lobby with the front desk behind glass.
            k.WallAlongX(-WingX + 0.07f, -2.7f, 0f, top, DeskZ, Thin, wall, 1.0f, 2.1f, -3.8f);
            k.Counter(-2.7f, WingX - 0.07f, 0f, DeskZ - 0.35f, DeskZ + 0.35f, 1.1f, new Look(66, 96, 138, RoomSkin.WoodGrain), RoomKit.White);
            desks.Add(new DeskSpec { kind = DeskKind.PoliceDesk, min = new Vector3(-2.7f, 0f, DeskZ - 0.35f), max = new Vector3(WingX - 0.07f, 1.1f, DeskZ + 0.35f) });
            m.Solid(new Vector3(-2.7f, 1.1f, DeskZ - 0.05f), new Vector3(WingX, top, DeskZ + 0.05f));
            for (int i = 0; i <= 4; i++)
            {
                float x = Mathf.Lerp(-2.68f, WingX - 0.1f, i / 4f);
                k.Box(x - 0.03f, x + 0.03f, 1.1f, 2.4f, DeskZ - 0.04f, DeskZ + 0.04f, RoomKit.Chrome);
            }
            k.Box(-2.7f, WingX - 0.07f, 2.4f, top, DeskZ - 0.05f, DeskZ + 0.05f, navy);
            m.Text("Politie", new Vector3(1.1f, 2.85f, DeskZ + 0.06f), 0f, new Vector2(2.6f, 0.5f), Light);
            k.Computer(0f, 1.1f, DeskZ - 0.1f, 180f);
            k.Computer(3f, 1.1f, DeskZ - 0.1f, 180f);
            k.OfficeChair(0f, 0f, -7.3f, 0f, cloth);
            k.OfficeChair(3f, 0f, -7.3f, 0f, cloth);
            k.Papers(1.4f, 1.1f, DeskZ + 0.12f, 15f);
            for (int i = 0; i < 4; i++)
            {
                k.Chair(-WingX + 0.35f, 0f, -1.4f - i * 0.65f, 1, 0, cloth);
                k.Chair(WingX - 0.35f, 0f, -1.4f - i * 0.65f, -1, 0, cloth);
            }
            k.Plant(-WingX + 0.5f, 0f, -4.6f, 1.2f);
            k.PinBoard(WingX - 0.07f, 1.35f, -2.6f, 270f, 1.8f, 1.0f, 3);
            k.PictureAt(-WingX + 0.07f, 1.8f, -2.4f, 90f, 1.5f, 0.9f, new Look(70, 100, 140), new Look(200, 212, 224));
            k.Rug(0f, 0f, -2.6f, 2.6f, 2.6f, new Look(48, 78, 126), new Look(196, 200, 206));
            // The office behind it.
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -2.4f : 2.4f;
                float z = i < 2 ? -10.4f : -14.4f;
                k.Desk(x, 0f, z, 180f, 1.7f, RoomKit.Oak);
                k.OfficeChair(x, 0f, z - 1.15f, 0f, cloth);
                k.Bin(x + 1.1f, 0f, z - 0.5f, RoomKit.Black);
            }
            k.Box(-2.2f, 2.2f, 1.0f, 2.4f, back, back + 0.04f, RoomKit.Oak);
            k.Box(-2.12f, 2.12f, 1.08f, 2.32f, back + 0.04f, back + 0.045f, new Look(206, 218, 190));
            for (int i = 0; i < 5; i++)
            {
                k.Box(-2.12f, 2.12f, 1.2f + i * 0.24f, 1.225f + i * 0.24f, back + 0.045f, back + 0.047f, i == 2 ? new Look(140, 190, 214) : RoomKit.White);
                k.Box(-1.7f + i * 0.8f, -1.67f + i * 0.8f, 1.08f, 2.32f, back + 0.045f, back + 0.047f, RoomKit.White);
                k.Box(-1.5f + i * 0.7f, -1.44f + i * 0.7f, 1.3f + i % 3 * 0.3f, 1.36f + i % 3 * 0.3f, back + 0.047f, back + 0.06f, new Look(204, 54, 46));
            }
            for (int i = 0; i < 3; i++)
            {
                k.Filing(-WingX + 0.07f, 0f, -14.6f - i * 0.5f, 90f, steel);
            }
            k.Counter(3.2f, WingX - 0.07f, 0f, back, back + 0.6f, 0.92f, RoomKit.White, RoomKit.Oak);
            k.CoffeeMachine(4.1f, 0.92f, back + 0.28f, 0f);
            k.Clock(0f, 2.75f, back + 0.004f, 0f);
            // The briefing room in the west, at the street.
            k.WallAlongX(-half, -WingX, 0f, top, -9.2f, Thin, wall, 1f, 2.1f);
            k.Box(-half, -half + 0.05f, 1.0f, 2.3f, -6.4f, -3.2f, RoomKit.White);
            k.Box(-half + 0.05f, -half + 0.056f, 1.3f, 1.34f, -5.8f, -4.0f, new Look(60, 90, 150));
            k.Box(-half + 0.05f, -half + 0.056f, 1.6f, 1.64f, -5.9f, -4.4f, new Look(190, 60, 50));
            k.Box(-half + 0.05f, -half + 0.056f, 1.9f, 1.94f, -5.6f, -3.8f, new Look(60, 90, 150));
            for (int i = 0; i < 9; i++)
            {
                k.ChairAt(-11.4f + i / 3 * 1.3f, 0f, -3.6f - i % 3 * 1.1f, 270f, cloth, true, RoomKit.Chrome);
            }
            k.Table(-13.2f, 0f, -7.6f, 1.6f, 0.7f, 0.76f, RoomKit.Oak);
            k.Papers(-13.2f, 0.76f, -7.6f, 20f);
            k.Plant(-half + 0.5f, 0f, -0.9f, 1.2f);
            // The locker room.
            k.Lockers(-half, 0f, -12.2f, 90f, 9, steel);
            k.Lockers(-9.9f, 0f, back, 0f, 11, steel);
            k.Bench(-10.8f, 0f, -13.4f, 90f, 2.6f, RoomKit.Oak);
            k.Bench(-8.6f, 0f, -13.4f, 90f, 2.6f, RoomKit.Oak);
            k.Mirror(-WingX - 0.07f, 0.4f, -15.2f, 270f, 0.8f, 1.6f);
            // The gun safe with the radios on top.
            k.Begin(-6.6f, 0f, -9.27f, 180f);
            k.Soft(-0.7f, 0.7f, 0f, 1.75f, 0f, 0.55f, 0.03f, new Look(70, 78, 88, RoomSkin.Metal));
            k.Box(-0.62f, -0.02f, 0.1f, 1.66f, 0.55f, 0.58f, new Look(92, 102, 114, RoomSkin.Metal), false, Faces.Back);
            k.Box(0.02f, 0.62f, 0.1f, 1.66f, 0.55f, 0.58f, new Look(92, 102, 114, RoomSkin.Metal), false, Faces.Back);
            k.Glow(-0.2f, -0.08f, 1.0f, 1.08f, 0.58f, 0.585f, new Look(120, 230, 130));
            k.Block(-0.7f, 0.7f, 0f, 1.75f, 0f, 0.6f);
            k.End();
            m.Text("Kluis", new Vector3(-6.6f, 1.95f, -9.29f), 180f, new Vector2(0.8f, 0.16f), Ink);
            desks.Add(new DeskSpec { kind = DeskKind.PoliceLocker, min = new Vector3(-7.3f, 0f, -9.87f), max = new Vector3(-5.9f, 1.75f, -9.27f) });
            desks.Add(new DeskSpec { kind = DeskKind.PoliceLocker, min = new Vector3(-half, 0f, -14f), max = new Vector3(-half + 0.5f, 1.9f, -10.4f) });
            // The interview room in the east, at the street.
            k.WallAlongX(WingX, half, 0f, top, -8.7f, Thin, wall, 1f, 2.1f);
            k.Table(9.8f, 0f, -4.4f, 1.6f, 0.9f, 0.76f, RoomKit.Steel);
            k.ChairAt(9.8f, 0f, -3.4f, 180f, RoomKit.Black, true, RoomKit.Steel);
            k.ChairAt(9.3f, 0f, -5.4f, 0f, cloth, true, RoomKit.Steel);
            k.ChairAt(10.3f, 0f, -5.4f, 0f, cloth, true, RoomKit.Steel);
            k.TableLamp(10.4f, 0.76f, -4.5f, RoomKit.Black, new Look(255, 236, 190));
            k.Papers(9.5f, 0.76f, -4.7f, 4f);
            k.Box(half - 0.05f, half, 1.0f, 2.0f, -5.8f, -3.0f, RoomKit.Black);
            k.Box(half - 0.055f, half - 0.05f, 1.06f, 1.94f, -5.74f, -3.06f, new Look(84, 104, 116, RoomSkin.Metal));
            // The corridor with two cells; the front of a cell is thick and grey.
            k.FloorOn(WingX + 0.07f, half, back, -8.77f, Concrete);
            k.WallAlongZ(back, -8.77f, 0f, top, CellX, 0.2f, Concrete, 1.0f, 2.1f, CellZ[1], CellZ[0]);
            k.WallAlongX(CellX, half, 0f, top, -13.2f, 0.2f, Concrete, 1f, 2.1f);
            for (int i = 0; i < CellZ.Length; i++)
            {
                m.Text("Cel " + (i + 1), new Vector3(CellX - 0.12f, 2.4f, CellZ[i]), 270f, new Vector2(0.7f, 0.2f), Ink);
                CellInside(k, half, i == 0 ? -8.77f : back, i == 0 ? -1f : 1f, 1f);
            }
            k.Bench(WingX + 0.07f, 0f, -13.4f, 90f, 1.8f, RoomKit.Oak);
            k.FloorAgain();
            OfficeWindows(k, b, half);
            StationDecor(k, half, back, top);
        }

        /// <summary>A bed on the outer wall, a steel toilet and a small high window. The corner is at the given x and z; the cell goes on in the direction of the signs.</summary>
        private static void CellInside(RoomKit k, float wallX, float wallZ, float alongZ, float side)
        {
            Look steel = RoomKit.Steel;
            float turn = side > 0f ? 270f : 90f;
            float z = wallZ + alongZ * 1.5f;
            k.Begin(wallX, 0f, z, turn);
            k.Box(-1.0f, 1.0f, 0.36f, 0.42f, 0f, 0.8f, steel);
            k.Box(-0.95f, -0.87f, 0f, 0.36f, 0.65f, 0.73f, steel, false, Faces.Bottom);
            k.Box(0.87f, 0.95f, 0f, 0.36f, 0.65f, 0.73f, steel, false, Faces.Bottom);
            k.Shadow(-0.95f, 0.95f, 0.05f, 0.75f, 0.15f, 0.4f);
            k.Soft(-0.97f, 0.97f, 0.42f, 0.53f, 0.02f, 0.78f, 0.03f, new Look(98, 118, 138, RoomSkin.Fabric));
            k.Soft(-0.92f, -0.55f, 0.53f, 0.61f, 0.1f, 0.7f, 0.04f, RoomKit.White);
            k.Box(-0.3f, 0.9f, 0.53f, 0.56f, 0.04f, 0.76f, new Look(150, 132, 104, RoomSkin.Fabric));
            k.Block(-1f, 1f, 0f, 0.5f, 0f, 0.8f);
            k.End();
            float far = wallZ + alongZ * 3.4f;
            k.Begin(wallX, 0f, far, turn);
            k.Soft(-0.2f, 0.2f, 0f, 0.42f, 0.02f, 0.55f, 0.06f, steel);
            k.Box(-0.13f, 0.13f, 0.42f, 0.424f, 0.16f, 0.48f, RoomKit.Black, false, Faces.Bottom);
            k.Soft(-0.22f, 0.22f, 0.42f, 1.0f, 0f, 0.14f, 0.03f, steel);
            k.Box(-0.05f, 0.05f, 0.86f, 0.9f, 0.14f, 0.16f, RoomKit.Black);
            k.Block(-0.2f, 0.2f, 0f, 0.9f, 0f, 0.55f);
            k.End();
            k.Window(wallX, 2.1f, z, 0.9f, 0.5f, true, -side, false);
            for (int i = -3; i <= 3; i++)
            {
                float a = wallX - side * 0.09f;
                k.Box(Mathf.Min(a, a - side * 0.02f), Mathf.Max(a, a - side * 0.02f), 2.08f, 2.62f, z + i * 0.13f - 0.01f, z + i * 0.13f + 0.01f, RoomKit.Black);
            }
        }

        private static void OfficeWindows(RoomKit k, IslandBuilding b, float half)
        {
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / 2.6f));
            for (int c = 0; c < columns; c++)
            {
                float x = -b.width * 0.5f + (c + 0.5f) * b.width / columns;
                if (Mathf.Abs(x - b.door) > 1.9f && Mathf.Abs(x) < half - 0.9f && Mathf.Abs(Mathf.Abs(x) - WingX) > 0.9f)
                {
                    k.Window(x, 0.9f, -In, 1.3f, 1.4f, false, -1f, false, null, true);
                    k.Radiator(x, 0f, -In, 180f, 1.0f);
                }
            }
        }

        // ---------------------------------------------------------------- prison

        private static void Jail(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look wall = new Look(222, 224, 212, RoomSkin.Brick);
            Look green = new Look(126, 156, 140, RoomSkin.Plaster);
            Look steel = new Look(110, 124, 132, RoomSkin.Metal);
            Look cloth = new Look(84, 110, 124, RoomSkin.Fabric);
            float[] lamps = { -4f, -3.4f, 4f, -3.4f, -13f, -3.4f, 13f, -3.4f, -6f, -11f, 0f, -11f, 6f, -11f, -6f, -16.5f, 0f, -16.5f, 6f, -16.5f, -6f, -22f, 6f, -22f, -15f, -9.8f, 15f, -9.8f, -15f, -15f, 15f, -15f, -15f, -21.5f, 15f, -21.5f };
            Lamps(k, top, lamps);
            k.Room(-half, half, back, -In, 0f, top, new Look(150, 158, 152, RoomSkin.Linoleum), wall, new Look(206, 210, 204, RoomSkin.Concrete), false, back: false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, wall);
            // The back wall with the hole for the door to the yard.
            float w = YardDoorWidth * 0.5f;
            k.Use(wall);
            m.Face(new Vector3(-half, 0f, back), new Vector3(-w, 0f, back), new Vector3(-w, top, back), new Vector3(-half, top, back), Vector3.forward, wall.colour);
            m.Face(new Vector3(w, 0f, back), new Vector3(half, 0f, back), new Vector3(half, top, back), new Vector3(w, top, back), Vector3.forward, wall.colour);
            m.Face(new Vector3(-w, 2.1f, back), new Vector3(w, 2.1f, back), new Vector3(w, top, back), new Vector3(-w, top, back), Vector3.forward, wall.colour);
            Panels(k, top, lamps);
            k.WallAlongX(-half, half, 0f, top, WallZ, 0.2f, wall, 1.1f, 2.1f, -6f);
            // Reception, the visitors' room on the right, the staff room on the left.
            k.WallAlongZ(WallZ, -In, 0f, top, -8f, Thin, wall, 1.0f, 2.1f);
            k.WallAlongZ(WallZ, -In, 0f, top, 8f, Thin, wall, 1.6f, 2.2f, -3.4f);
            k.Counter(-3f, 3.6f, 0f, -6.0f, -5.3f, 1.08f, new Look(96, 130, 126, RoomSkin.WoodGrain), RoomKit.White);
            desks.Add(new DeskSpec { kind = DeskKind.PrisonDesk, min = new Vector3(-3f, 0f, -6.0f), max = new Vector3(3.6f, 1.08f, -5.3f) });
            k.Computer(0.4f, 1.08f, -5.6f, 180f);
            k.OfficeChair(0.4f, 0f, -6.55f, 0f, cloth);
            m.Text("Receptie", new Vector3(0.3f, 0.6f, -5.26f), 0f, new Vector2(1.6f, 0.26f), Light);
            m.Text("Penitentiaire Inrichting", new Vector3(1f, 3.0f, WallZ + 0.11f), 0f, new Vector2(5.4f, 0.4f), Ink);
            for (int i = 0; i < 4; i++)
            {
                k.Chair(7.6f, 0f, -0.9f - i * 0.3f - (i > 1 ? 3.6f : 0.35f * i), -1, 0, cloth);
                k.Chair(-7.6f, 0f, -1.2f - i * 0.65f, 1, 0, cloth);
            }
            k.Plant(-7.4f, 0f, -4.6f, 1.2f);
            k.PinBoard(-7.93f, 1.3f, -2.2f, 90f, 1.6f, 0.9f, 9);
            for (int i = 0; i < 3; i++)
            {
                float x = 10.4f + i * 2.5f;
                k.Table(x, 0f, -3.6f, 1.0f, 0.8f, 0.75f, RoomKit.Oak);
                k.ChairAt(x, 0f, -2.8f, 180f, cloth, true, RoomKit.Steel);
                k.ChairAt(x, 0f, -4.4f, 0f, cloth, true, RoomKit.Steel);
            }
            m.Text("Bezoek", new Vector3(7.9f, 2.45f, -3.4f), 270f, new Vector2(1f, 0.2f), Ink);
            k.PictureAt(half - 0.004f, 1.8f, -3.6f, 270f, 1.6f, 1f, new Look(100, 144, 96), new Look(176, 208, 226));
            k.Desk(-13f, 0f, WallZ + 0.1f, 0f, 1.6f, RoomKit.Oak);
            k.Lockers(-half, 0f, -3.4f, 90f, 7, steel);
            // The block: cells on both sides of the day room.
            for (int s = -1; s <= 1; s += 2)
            {
                k.WallAlongZ(-17.6f, WallZ - 0.1f, 0f, top, s * BlockX, 0.2f, Concrete, 1.0f, 2.1f, BlockZ[1], BlockZ[0]);
                float a = Mathf.Min(s * BlockX, s * half);
                float c = Mathf.Max(s * BlockX, s * half);
                k.WallAlongX(a, c, 0f, top, -12.4f, 0.2f, Concrete, 1f, 2.1f);
                k.WallAlongX(a, c, 0f, top, -17.6f, 0.2f, Concrete, 1f, 2.1f);
                CellInside(k, s * half, WallZ - 0.1f, -1f, s);
                CellInside(k, s * half, -12.5f, -1f, s);
                for (int i = 0; i < 2; i++)
                {
                    int number = 1 + (s < 0 ? 0 : 1) + i * 2;
                    k.Box(s * BlockX - 0.11f, s * BlockX + 0.11f, 2.3f, 2.7f, BlockZ[i] - 0.4f, BlockZ[i] + 0.4f, green);
                    m.Text("Cel " + number, new Vector3(s * (BlockX - 0.12f), 2.5f, BlockZ[i]), s < 0 ? 90f : 270f, new Vector2(0.7f, 0.2f), Ink);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.LowerX(s < 0 ? -BlockX + 0.1f : 1.1f, s < 0 ? -1.1f : BlockX - 0.1f, 0f, 1.2f, back, 1f, green, false);
            }
            // The day room: tables with benches, a television, books and a table for table tennis.
            for (int i = 0; i < 2; i++)
            {
                float x = -5.6f + i * 3.6f;
                k.Table(x, 0f, -12.2f, 1.6f, 0.8f, 0.75f, RoomKit.Steel);
                k.Bench(x, 0f, -11.55f, 0f, 1.6f, RoomKit.Oak);
                k.Bench(x, 0f, -12.85f, 180f, 1.6f, RoomKit.Oak);
                k.Mug(x + 0.3f, 0.75f, -12.1f, RoomKit.White);
            }
            k.Sofa(5.6f, 0f, -14.6f, 0f, 2.1f, cloth, new Look(196, 140, 80, RoomSkin.Fabric));
            k.Television(5.6f, 0f, WallZ - 0.1f, 180f, 1.4f, RoomKit.Oak);
            k.Bookcase(10.6f, 0f, WallZ - 0.1f, 180f, 1.6f, 1.9f, 5, 12, RoomKit.Oak);
            k.Table(-4.6f, 0f, -19.4f, 2.74f, 1.52f, 0.76f, new Look(52, 104, 120));
            k.Box(-4.61f, -4.59f, 0.76f, 0.91f, -20.2f, -18.6f, RoomKit.White);
            k.Plant(9.8f, 0f, -21.4f, 1.3f);
            k.Clock(0f, 3.0f, back + 0.004f, 0f);
            m.Text("Luchtplaats", new Vector3(0f, 2.4f, back + 0.02f), 0f, new Vector2(1.6f, 0.2f), Ink);
            // Washrooms in the west, a small library in the east; both are open to the day room.
            for (int i = 0; i < 3; i++)
            {
                k.Toilet(-half, 0f, -19.2f - i * 1.5f, 90f);
                k.Box(-half, -half + 1.1f, 0.2f, 1.9f, -19.98f - i * 1.5f, -19.92f - i * 1.5f, green);
                k.Basin(-13.2f - i * 1.1f, 0f, back, 0f);
            }
            k.WallAlongZ(back, -17.6f, 0f, top, -BlockX, Thin, wall, 1.1f, 2.1f, -19.4f);
            k.ShelfAt(half, 0f, -21.6f, 270f, 4.4f, 0.4f, 2.0f, 5, 45, RoomKit.Oak, 3);
            k.Table(14.2f, 0f, -21.6f, 0.9f, 1.8f, 0.75f, RoomKit.Oak);
            k.ChairAt(13.4f, 0f, -21.2f, 90f, cloth, true, RoomKit.Oak);
            k.ChairAt(13.4f, 0f, -22.1f, 90f, cloth, true, RoomKit.Oak);
            JailDecor(k, half, back, top, green, steel);
        }
    }
}
