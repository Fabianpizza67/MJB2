using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The rooms of the town hall and the bank (the cafe and the locksmith are in the other file). x along the front, z 0 at the front and
    /// negative inside. The counters keep their places: players and the server's reach checks depend on them.
    /// </summary>
    public static partial class PublicRooms
    {
        public const float CouncilWallX = 3.6f;
        public const float CafeToiletZ = -8.6f;
        private const float In = HomeBuilder.Wall + 0.012f;

        private static readonly Look Cream = new Look(240, 226, 196, RoomSkin.Plaster);
        private static readonly Look Ceiling = new Look(246, 242, 232, RoomSkin.Plaster);
        private static readonly Color32 Ink = new Color32(40, 44, 60, 255);
        private static readonly Color32 Gold = new Color32(255, 232, 178, 255);

        /// <summary>The board with the jobs in the hall of the town hall, on the wall next to the council room.</summary>
        public static readonly Vector3 JobBoard = new Vector3(CouncilWallX - 0.09f, 0f, -2.6f);

        public static void TownHall(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.52f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 3.5f;
            Look red = new Look(142, 46, 44, RoomSkin.Fabric);
            Look panel = new Look(150, 106, 70, RoomSkin.WoodGrain);
            for (int i = 0; i < 4; i++)
            {
                k.LightFrom(new Vector3(HallLamp(i, half), top - 0.75f, -4.4f), 0.95f);
            }
            const float east = CouncilWallX - 0.08f;
            k.Room(-half, east, back, -In, 0f, top, new Look(222, 212, 196, RoomSkin.Marble), Cream, Ceiling, false, right: false, front: false);
            k.FrontInside(-half, east, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), 2.4f, Cream);
            m.Solid(new Vector3(-half, top, back), new Vector3(east, top + 0.2f, -In));
            k.LowerX(-half, -2.1f, 0f, 1.0f, back, 1f, panel);
            k.LowerZ(back, -In, 0f, 1.0f, -half, 1f, panel);
            for (int i = 0; i < 4; i++)
            {
                k.Chandelier(HallLamp(i, half), top - 0.1f, -4.4f, 0.55f, 0.42f, 8);
            }
            // The council chamber in the east (left when you look at the front from the square) is made at the end.
            k.WallAlongZ(back, -In, 0f, top, CouncilWallX, 0.16f, Cream, 1.0f, 2.1f, -4.5f);
            m.Text("Council room", new Vector3(CouncilWallX - 0.1f, 2.35f, -4.5f), 270f, new Vector2(1.6f, 0.2f), Ink);

            // Reception opposite the door.
            k.Counter(-1.9f, 1.9f, 0f, -6.6f, -5.9f, 1.08f, panel, RoomKit.White);
            k.Box(-1.9f, 1.9f, 0f, top - 0.3f, back, back + 0.06f, new Look(50, 92, 138, RoomSkin.Plaster));
            k.Box(-1.98f, 1.98f, top - 0.34f, top - 0.26f, back, back + 0.1f, RoomKit.Brass);
            m.Text("Gemeente  -  Town hall", new Vector3(0f, 2.5f, back + 0.08f), 0f, new Vector2(3.4f, 0.4f), new Color32(255, 255, 255, 255));
            m.Text("Companies and buildings to rent", new Vector3(0f, 0.6f, -5.86f), 0f, new Vector2(3.2f, 0.24f), Gold);
            desks.Add(new DeskSpec { kind = DeskKind.CompanyDesk, min = new Vector3(-1.9f, 0f, -6.6f), max = new Vector3(1.9f, 1.08f, -5.9f) });
            k.Computer(0.9f, 1.08f, -6.25f, 180f);
            k.OfficeChair(0.4f, 0f, -7.3f, 0f, new Look(60, 74, 96, RoomSkin.Fabric));
            k.Vase(-1.3f, 1.08f, -6.2f, new Look(70, 116, 150), new Look(236, 120, 60));
            k.Papers(-0.4f, 1.08f, -6.15f, 8f);
            k.Plant(2.5f, 0f, back + 0.5f, 1.4f);
            k.Rug(0f, 0f, -3.3f, 2.6f, 3.4f, new Look(150, 56, 48), new Look(206, 170, 100));
            // The ID desk in the west half.
            Look blue = new Look(78, 118, 150, RoomSkin.WoodGrain);
            k.Counter(-11.6f, -6.2f, 0f, -6.4f, -5.7f, 1.05f, blue, RoomKit.White);
            for (int i = 0; i < 3; i++)
            {
                float x = -10.7f + i * 1.8f;
                k.Computer(x + 0.4f, 1.05f, -6.1f, 180f);
                k.Box(x - 0.9f, x - 0.88f, 1.05f, 1.62f, -6.4f, -5.7f, new Look(196, 218, 228));
                k.Box(x - 0.91f, x - 0.87f, 1.62f, 1.65f, -6.42f, -5.68f, RoomKit.Chrome);
                k.OfficeChair(x + 0.3f, 0f, -7.1f, 0f, new Look(60, 74, 96, RoomSkin.Fabric));
                k.Papers(x - 0.2f, 1.05f, -5.9f, 6f + i * 9f);
            }
            for (int i = 0; i < 4; i++)
            {
                k.Filing(-11.3f + i * 0.5f, 0f, back, 0f, new Look(150, 160, 164, RoomSkin.Metal));
            }
            m.Text("ID desk  -  ID card, name, look, gender, lost keys", new Vector3(-8.9f, 2.55f, back + 0.08f), 0f, new Vector2(5f, 0.34f), Ink);
            desks.Add(new DeskSpec { kind = DeskKind.IdDesk, min = new Vector3(-11.6f, 0f, -6.4f), max = new Vector3(-6.2f, 1.05f, -5.7f) });
            // The archive, next to it.
            Look steel = new Look(150, 160, 164, RoomSkin.Metal);
            k.Counter(-5.85f, -4.65f, 0f, -6.4f, -5.7f, 1.05f, blue, RoomKit.White);
            for (int i = 0; i < 3; i++)
            {
                k.Filing(-5.6f + i * 0.5f, 0f, back, 0f, steel);
            }
            k.Papers(-5.5f, 1.05f, -6.05f, 12f);
            k.Books(-4.85f, 1.05f, -6.2f, 180f, 3, 5);
            k.HangingSign(-5.25f, top - 0.2f, -5.2f, 0f, 1.3f, "Archief", new Look(50, 92, 138), 0.25f);
            desks.Add(new DeskSpec { kind = DeskKind.Archive, min = new Vector3(-5.85f, 0f, -6.4f), max = new Vector3(-4.65f, 1.05f, -5.7f) });
            // The photo corner for a new look, and a waiting corner.
            k.Box(-half + 0.045f, -half + 0.07f, 0.6f, 2.4f, -4.8f, -3.2f, new Look(214, 226, 236, RoomSkin.Fabric));
            k.Stool(-half + 0.75f, 0f, -4.0f, 0.55f, RoomKit.Black);
            k.FloorLamp(-half + 0.45f, 0f, -2.7f, RoomKit.White);
            m.Text("Photo", new Vector3(-half + 0.08f, 2.6f, -4.0f), 90f, new Vector2(0.9f, 0.2f), Ink);
            for (int i = 0; i < 5; i++)
            {
                k.Chair(-7.4f + i * 0.62f, 0f, -0.85f, 0, -1, new Look(66, 118, 110, RoomSkin.Fabric));
            }
            k.CoffeeTable(-6.2f, 0f, -2.1f, 1.2f, 0.6f, RoomKit.Oak);
            k.Plant(-4.0f, 0f, -0.8f, 1.1f);
            k.Plant(-half + 0.5f, 0f, -0.8f, 1.2f);
            // The job board, and the queue posts in front of the desk.
            k.PinBoard(JobBoard.x, 1.1f, JobBoard.z, 270f, 1.8f, 1.15f, 12);
            m.Text("Jobs", new Vector3(JobBoard.x - 0.04f, 2.42f, JobBoard.z), 270f, new Vector2(0.9f, 0.24f), Ink);
            desks.Add(new DeskSpec { kind = DeskKind.JobBoard, min = new Vector3(JobBoard.x - 0.05f, 1.1f, JobBoard.z - 0.9f), max = new Vector3(JobBoard.x, 2.25f, JobBoard.z + 0.9f) });
            for (int i = 0; i < 3; i++)
            {
                float x = -10.6f + i * 1.7f;
                k.Round(x, 0.01f, -4.5f, 0.15f, 0.12f, 0.03f, RoomKit.Brass, 10);
                k.Round(x, 0.03f, -4.5f, 0.02f, 0.02f, 0.92f, RoomKit.Brass, 8);
                if (i < 2)
                {
                    k.Box(x, x + 1.7f, 0.84f, 0.9f, -4.51f, -4.49f, red);
                }
            }
            for (int i = 0; i < 5; i++)
            {
                float x = -half + 1.5f + i * 3.3f;
                if (Mathf.Abs(x - b.door) > 2.1f)
                {
                    k.Window(x, 0.95f, -In, 1.3f, 1.7f, false, -1f, true, new Look(208, 188, 140, RoomSkin.Fabric));
                    k.Radiator(x, 0f, -In, 180f, 1.2f);
                }
            }
            HallDecor(k, half, back, top, east);
            CouncilRoom(m, b);
        }

        private static float HallLamp(int i, float half)
        {
            return Mathf.Lerp(-half, CouncilWallX - 0.08f, (i + 0.5f) / 4f);
        }

        private static void Flag(RoomKit k, float x, float z)
        {
            k.Round(x, 0f, z, 0.16f, 0.12f, 0.05f, RoomKit.DarkWood, 10);
            k.Round(x, 0f, z, 0.018f, 0.018f, 2.6f, RoomKit.DarkWood, 8);
            Look[] colours = { new Look(184, 34, 46, RoomSkin.Fabric), new Look(240, 238, 232, RoomSkin.Fabric), new Look(38, 78, 152, RoomSkin.Fabric) };
            for (int i = 0; i < 3; i++)
            {
                for (int f = 0; f < 3; f++)
                {
                    float d = f % 2 == 0 ? 0.03f : 0.015f;
                    k.Box(x - 0.1f - f * 0.09f, x - 0.02f - f * 0.09f, 1.3f + (2 - i) * 0.4f, 1.3f + (3 - i) * 0.4f, z - d, z + d, colours[i]);
                }
            }
        }

        /// <summary>The opening in the counter of the bank.</summary>
        private const float StaffFrom = 2.65f;
        private const float StaffTo = 3.85f;

        public static void Bank(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.54f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 3.1f;
            Look blue = new Look(44, 88, 148, RoomSkin.Fabric);
            Look wall = new Look(234, 232, 222, RoomSkin.Plaster);
            Look panel = new Look(158, 114, 76, RoomSkin.WoodGrain);
            for (int i = 0; i < 4; i++)
            {
                k.LightFrom(new Vector3(i % 2 == 0 ? -2.6f : 2.6f, top - 0.5f, i < 2 ? -2.6f : -7.4f), 0.95f);
                k.Chandelier(i % 2 == 0 ? -2.6f : 2.6f, top - 0.1f, i < 2 ? -2.6f : -7.4f, 0.42f, 0.34f, 6);
            }
            k.Room(-half, half, back, -In, 0f, top, new Look(214, 208, 200, RoomSkin.Marble), wall, Ceiling, false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, wall);
            m.Solid(new Vector3(-half, top, back), new Vector3(half, top + 0.2f, -In));
            k.LowerZ(-5.8f, -In, 0f, 0.95f, -half, 1f, panel);
            k.LowerZ(-5.8f, -In, 0f, 0.95f, half, -1f, panel);
            k.Box(-1.1f, 1.1f, 0.013f, 0.022f, -5.4f, -1.2f, new Look(44, 88, 148, RoomSkin.Carpet), false, Faces.Bottom);
            // The counter with glass, across the room, with an opening for the staff: that is also the way to the vault.
            k.Counter(-half, StaffFrom, 0f, -6.6f, -5.9f, 1.06f, panel, RoomKit.White);
            k.Counter(StaffTo, half, 0f, -6.6f, -5.9f, 1.06f, panel, RoomKit.White);
            for (int i = 0; i < 3; i++)
            {
                float x = -3.9f + i * 2.6f;
                k.Computer(x + 0.5f, 1.06f, -6.42f, 180f);
                k.Box(x - 1.32f, x - 1.26f, 1.06f, 2.1f, -6.3f, -6.2f, RoomKit.Steel);
                k.Box(x - 0.3f, x + 0.2f, 1.06f, 1.075f, -6.18f, -5.98f, RoomKit.Steel);
                k.OfficeChair(x, 0f, -7.4f, 0f, blue);
                m.Text((i + 1).ToString(), new Vector3(x, 2.3f, -6.15f), 0f, new Vector2(0.3f, 0.2f), Ink);
            }
            m.Solid(new Vector3(-half, 1.06f, -6.3f), new Vector3(StaffFrom, 2.1f, -6.2f));
            m.Solid(new Vector3(StaffTo, 1.06f, -6.3f), new Vector3(half, 2.1f, -6.2f));
            k.Box(-half, half, 2.1f, 2.18f, -6.33f, -6.17f, RoomKit.Steel);
            m.Text("Bank", new Vector3(0f, 2.62f, back + 0.08f), 0f, new Vector2(2.4f, 0.4f), Gold);
            desks.Add(new DeskSpec { kind = DeskKind.BankCounter, min = new Vector3(-half, 0f, -6.6f), max = new Vector3(StaffFrom, 1.06f, -5.9f) });
            // Behind the counter: the safe and the files.
            k.VaultDoor(-half + 1.45f, back, 0f, 1.0f);
            k.DepositBoxes(half - 1.3f, back, 0f, 2.4f, 1.95f, new Look(176, 166, 140, RoomSkin.Metal));
            k.Clock(0f, 2.05f, back + 0.06f, 0f);
            BankDecor(k, half, back, top, panel);
            // Two machines on the west wall side, made against the counter end of the hall.
            Machine(k, desks, -4.2f, -5.88f);
            Machine(k, desks, -2.9f, -5.88f);
            // A table to write at, with leaflets.
            k.Counter(3.0f, 4.6f, 0f, -3.4f, -3.0f, 1.0f, panel, RoomKit.White);
            k.Papers(3.4f, 1.0f, -3.2f, 0f);
            k.Papers(4.1f, 1.0f, -3.2f, 14f);
            k.Rug(3.5f, 0f, -4.6f, 1.6f, 1.7f, new Look(54, 88, 130), new Look(200, 176, 120));
            k.Plant(4.7f, 0f, -0.8f, 1.3f);
            k.Plant(-4.7f, 0f, -0.8f, 1.3f);
            for (int i = 0; i < 3; i++)
            {
                k.Chair(4.75f, 0f, -4.3f - i * 0.6f, -1, 0, new Look(112, 58, 40, RoomSkin.Leather));
            }
            k.PictureAt(-half + 0.045f, 1.9f, -2.6f, 90f, 1.4f, 0.9f, new Look(84, 128, 96), new Look(176, 208, 224));
            k.PictureAt(half - 0.045f, 1.9f, -4.9f, 270f, 1.2f, 0.8f, new Look(196, 160, 90), new Look(226, 214, 180));
            k.Window(-3.6f, 0.9f, -In, 1.3f, 1.35f, false, -1f, false, null, true);
            k.Window(3.6f, 0.9f, -In, 1.3f, 1.35f, false, -1f, false, null, true);
            k.Radiator(-3.6f, 0f, -In, 180f, 1.2f);
        }

        /// <summary>The cash machine next to the front door, on the pavement. It is part of the outside, so it is there when the rooms are not.</summary>
        public static readonly DeskSpec OutsideMachine = new DeskSpec { kind = DeskKind.Atm, min = new Vector3(1.98f, 0f, 0f), max = new Vector3(2.82f, 1.95f, 0.5f) };

        private static void Machine(RoomKit k, List<DeskSpec> desks, float x, float z)
        {
            k.Atm(x, 0f, z, 1f);
            desks.Add(new DeskSpec { kind = DeskKind.Atm, min = new Vector3(x - 0.42f, 0f, z), max = new Vector3(x + 0.42f, 1.95f, z + 0.5f) });
        }
    }
}
