using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The hospital: a light hall with the reception, the pharmacy, two treatment rooms, the office of the chief, a ward with six beds, a room with a scanner,
    /// the lockers of the staff and a store. The beds and walls are where <see cref="HospitalPlaces"/> says. Any thread.
    /// </summary>
    public static partial class HospitalRooms
    {
        private const float In = HomeBuilder.Wall + 0.012f;
        private const float Thin = 0.14f;
        private const float DoorWidth = 1.3f;

        private const float OfficeDoor = -18.4f;
        private const float Passage = 5.2f;
        private const float WardDoor = -6.0f;
        private const float ScanDoor = 1.2f;
        private const float LockerDoor = 9.4f;
        private const float StoreDoor = 17.5f;
        private const float PharmacyDoorZ = -4.6f;
        private const float DeskZ = -6.15f;

        private static readonly float[] RoomDoors = { 11.2f, 18.4f };
        private static readonly float[] Walls = { HospitalPlaces.PharmacyX, -HospitalPlaces.HallX, HospitalPlaces.HallX, HospitalPlaces.TreatX };

        private static readonly Look Floor = new Look(196, 208, 204, RoomSkin.Linoleum);
        private static readonly Look Wall = new Look(240, 241, 237, RoomSkin.Plaster);
        private static readonly Look Ceiling = new Look(242, 243, 240, RoomSkin.CeilingTiles);
        private static readonly Look Teal = new Look(46, 138, 142);
        private static readonly Look Mint = new Look(178, 214, 206, RoomSkin.Plaster);
        private static readonly Look Birch = new Look(222, 196, 156, RoomSkin.WoodGrain);
        private static readonly Look Sheet = new Look(232, 238, 240, RoomSkin.Fabric);
        private static readonly Look Blanket = new Look(74, 146, 156, RoomSkin.Fabric);
        private static readonly Look Seat = new Look(58, 128, 136, RoomSkin.Leather);
        private static readonly Look Enamel = new Look(236, 239, 240);
        private static readonly Look Screen = new Look(20, 34, 40);
        private static readonly Color32 Ink = new Color32(28, 66, 74, 255);
        private static readonly Color32 Light = new Color32(255, 252, 244, 255);

        public static void Doors(IslandBuilding b, List<DoorSpec> list)
        {
            list.Add(InteriorPlans.Inner(b, new Vector3(OfficeDoor, 0f, HospitalPlaces.HallZ), 180f, DoorWidth, DoorKind.Staff));
            for (int i = 0; i < RoomDoors.Length; i++)
            {
                list.Add(InteriorPlans.Inner(b, new Vector3(RoomDoors[i], 0f, HospitalPlaces.HallZ), 180f, DoorWidth));
            }
            list.Add(InteriorPlans.Inner(b, new Vector3(WardDoor, 0f, HospitalPlaces.BackZ), 0f, DoorWidth));
            list.Add(InteriorPlans.Inner(b, new Vector3(ScanDoor, 0f, HospitalPlaces.BackZ), 0f, DoorWidth));
            list.Add(InteriorPlans.Inner(b, new Vector3(LockerDoor, 0f, HospitalPlaces.BackZ), 0f, DoorWidth, DoorKind.Staff));
            list.Add(InteriorPlans.Inner(b, new Vector3(StoreDoor, 0f, HospitalPlaces.BackZ), 0f, DoorWidth, DoorKind.Staff));
        }

        /// <summary>On the inner side of a staff door: that always lets somebody out.</summary>
        public static bool BehindDoor(DoorSpec door, Vector3 world)
        {
            float z = door.building.Local(world).z;
            return door.turn > 90f ? z > door.local.z : z < door.local.z;
        }

        public static void Build(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.56f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            float top = TownBuilder.RoomHeight(b);
            float[] lamps =
            {
                -4f, -3f, 0f, -3f, 4f, -3f, 0f, -7.4f, -11.2f, -2.6f, -11.2f, -6.6f, -18.4f, -4.4f, 11.2f, -3.2f, 11.2f, -7f, 18.4f, -3.2f, 18.4f, -7f,
                -18f, -10.5f, -12f, -10.5f, -6f, -10.5f, 0f, -10.5f, 6f, -10.5f, 12f, -10.5f, 18f, -10.5f,
                -17.5f, -15.4f, -11f, -15.4f, -6f, -17f, -17.5f, -22.4f, -11f, -22.4f, -6f, -22.6f, 1.2f, -15f, 1.2f, -19f, 9.4f, -15.4f, 9.4f, -21.6f, 17.5f, -15.4f, 17.5f, -21.6f
            };
            for (int i = 0; i < lamps.Length; i += 2)
            {
                k.LightFrom(new Vector3(lamps[i], top - 0.5f, lamps[i + 1]), 1.1f);
            }
            k.Room(-half, half, back, -In, 0f, top, Floor, Wall, Ceiling, false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, Wall);
            for (int i = 0; i < lamps.Length; i += 2)
            {
                k.Panel(lamps[i], top, lamps[i + 1], 0.6f, 1.2f);
            }
            k.WallAlongX(-half, half, 0f, top, HospitalPlaces.HallZ, Thin, Wall, DoorWidth, 2.1f, OfficeDoor, -Passage, Passage, RoomDoors[0], RoomDoors[1]);
            k.WallAlongX(-half, half, 0f, top, HospitalPlaces.BackZ, Thin, Wall, DoorWidth, 2.1f, WardDoor, ScanDoor, LockerDoor, StoreDoor);
            for (int i = 0; i < Walls.Length; i++)
            {
                if (i == 1)
                {
                    k.WallAlongZ(HospitalPlaces.HallZ, -In, 0f, top, Walls[i], Thin, Wall, 1.9f, 2.3f, PharmacyDoorZ);
                }
                else
                {
                    k.WallAlongZ(HospitalPlaces.HallZ, -In, 0f, top, Walls[i], Thin, Wall, 1f, 2.1f);
                }
            }
            k.WallAlongZ(back, HospitalPlaces.BackZ, 0f, top, HospitalPlaces.WardX, Thin, Wall, 1f, 2.1f);
            k.WallAlongZ(back, HospitalPlaces.BackZ, 0f, top, HospitalPlaces.ScanX, Thin, Wall, 1f, 2.1f);
            k.WallAlongZ(back, HospitalPlaces.BackZ, 0f, top, HospitalPlaces.LockerX, Thin, Wall, 1f, 2.1f);
            Windows(k, b, half, back);
            Hall(k, desks, top);
            Corridor(k, half, top);
            Pharmacy(k, desks, top);
            Office(k, desks, half);
            for (int i = 0; i < 2; i++)
            {
                TreatmentRoom(k, desks, HospitalPlaces.WardBeds + i, i == 0 ? HospitalPlaces.HallX : HospitalPlaces.TreatX, i == 0 ? HospitalPlaces.TreatX : half, top);
            }
            Ward(k, desks, half, back, top);
            ScanRoom(k, desks, back, top);
            LockerRoom(k, desks, back);
            Store(k, half, back);
        }

        private static void Windows(RoomKit k, IslandBuilding b, float half, float back)
        {
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / 2.6f));
            for (int c = 0; c < columns; c++)
            {
                float x = -b.width * 0.5f + (c + 0.5f) * b.width / columns;
                if (Mathf.Abs(x) > half - 0.9f)
                {
                    continue;
                }
                bool clear = Mathf.Abs(x - b.door) > DoorPlan.EntranceWidth(b) * 0.5f + 0.9f;
                for (int i = 0; i < Walls.Length; i++)
                {
                    clear &= Mathf.Abs(x - Walls[i]) > 0.8f;
                }
                if (clear)
                {
                    k.Window(x, 0.9f, -In, 1.3f, 1.4f, false, -1f, false, null, true);
                }
                if (x < HospitalPlaces.WardX - 0.8f)
                {
                    k.Window(x, 0.95f, back, 1.1f, 1.25f, false, 1f, false, null, true);
                }
            }
        }

        // ---------------------------------------------------------------- the street side

        private static void Hall(RoomKit k, List<DeskSpec> desks, float top)
        {
            CityMesh m = k.mesh;
            const float half = HospitalPlaces.HallX - 0.07f;
            k.Counter(-3.2f, 3.2f, 0f, DeskZ - 0.35f, DeskZ + 0.35f, 1.08f, Birch, Enamel);
            desks.Add(new DeskSpec { kind = DeskKind.HospitalDesk, min = new Vector3(-3.2f, 0f, DeskZ - 0.35f), max = new Vector3(3.2f, 1.08f, DeskZ + 0.35f) });
            k.Box(-3.2f, 3.2f, 0.42f, 0.6f, DeskZ + 0.37f, DeskZ + 0.385f, Teal, false, Faces.Back);
            m.Text("Receptie", new Vector3(0f, 0.8f, DeskZ + 0.4f), 0f, new Vector2(1.7f, 0.28f), Ink);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Computer(s * 1.6f, 1.08f, DeskZ - 0.1f, 180f);
                k.OfficeChair(s * 1.6f, 0f, -7.15f, 0f, Seat);
                k.Papers(s * 0.6f, 1.08f, DeskZ + 0.1f, s * 14f);
                // Rows of seats under the windows and along the walls.
                for (int i = 0; i < 4; i++)
                {
                    k.Chair(s * (half - 0.34f), 0f, -0.95f - i * 0.62f, -s, 0, Seat);
                }
                for (int i = 0; i < 3; i++)
                {
                    k.Chair(s * (3.0f + i * 0.62f), 0f, -2.9f, 0, 1, Seat);
                    k.Chair(s * (3.0f + i * 0.62f), 0f, -3.55f, 0, -1, Seat);
                }
                k.Plant(s * (half - 0.45f), 0f, -0.55f - 3f * 1.02f, 1.25f);
                k.Plant(s * 2.1f, 0f, -0.75f, 1.0f);
            }
            // The wall behind the reception: wood, the name and a clock.
            k.Box(-3.6f, 3.6f, 0.1f, top - 0.35f, HospitalPlaces.HallZ + 0.07f, HospitalPlaces.HallZ + 0.11f, Birch, false, Faces.Back);
            for (int i = 1; i < 6; i++)
            {
                k.Box(-3.6f + i * 1.2f - 0.012f, -3.6f + i * 1.2f + 0.012f, 0.1f, top - 0.35f, HospitalPlaces.HallZ + 0.11f, HospitalPlaces.HallZ + 0.114f, Birch.Shade(0.7f), false, Faces.Back);
            }
            m.Text("Ziekenhuis", new Vector3(0f, 2.75f, HospitalPlaces.HallZ + 0.13f), 0f, new Vector2(3.4f, 0.42f), Ink);
            Cross(k, -2.75f, 2.75f, HospitalPlaces.HallZ + 0.12f, 0f, 0.34f);
            k.Clock(2.9f, 2.45f, HospitalPlaces.HallZ + 0.114f, 0f);
            for (int i = 0; i < 3; i++)
            {
                k.Filing(-2.6f + i * 0.5f, 0f, HospitalPlaces.HallZ + 0.114f, 0f, Enamel);
            }
            k.Bookcase(2.2f, 0f, HospitalPlaces.HallZ + 0.114f, 0f, 1.4f, 1.3f, 3, 21, Birch);
            // Signs above the ways out of the hall.
            k.HangingSign(-Passage, top, HospitalPlaces.HallZ + 0.5f, 0f, 2.3f, "Verpleegzaal", Teal);
            k.HangingSign(Passage, top, HospitalPlaces.HallZ + 0.5f, 0f, 2.3f, "Behandelkamers", Teal);
            m.Text("Apotheek", new Vector3(-half + 0.01f, 2.62f, PharmacyDoorZ), 90f, new Vector2(1.7f, 0.32f), Ink);
            Cross(k, -half + 0.01f, 2.62f, PharmacyDoorZ + 1.15f, 90f, 0.26f);
            Stripe(k, half, HospitalPlaces.HallZ + 0.07f, 270f, 8.7f, 1.0f);
            Stripe(k, -half, -In, 90f, -In - PharmacyDoorZ - 1.05f, 1.0f);
            k.Vending(half, -5.6f, 270f, Teal, 4);
            k.WaterCooler(half, -6.7f, 270f);
            k.LeafletRack(-half, -7.7f, 90f, 5);
            k.Poster(half - 0.005f, 1.45f, -1.9f, 270f, 0.7f, 1.0f, "Was je handen", new Look(236, 244, 242), Teal, 3);
            k.Poster(half - 0.005f, 1.45f, -3.1f, 270f, 0.7f, 1.0f, "Rust is goed", new Look(248, 240, 222), new Look(214, 140, 66), 8);
            k.Extinguisher(-half, -8.5f, 90f);
            k.Rug(0f, 0f, -1.5f, 3.0f, 1.9f, new Look(66, 84, 88), new Look(96, 116, 120));
            // Lines on the floor show the way: green to the pharmacy, blue to the beds, orange to the treatment rooms.
            k.FloorLine(-Passage - 0.16f, -Passage - 0.06f, -10.4f, -4.3f, new Look(66, 124, 178));
            k.FloorLine(Passage + 0.06f, Passage + 0.16f, -10.4f, -4.3f, new Look(222, 134, 58));
        }

        private static void Corridor(RoomKit k, float half, float top)
        {
            CityMesh m = k.mesh;
            const float front = HospitalPlaces.HallZ - 0.07f;
            const float behind = HospitalPlaces.BackZ + 0.07f;
            Sign(m, "Kantoor", OfficeDoor, front, 180f);
            Sign(m, "Kamer 1", RoomDoors[0], front, 180f);
            Sign(m, "Kamer 2", RoomDoors[1], front, 180f);
            Sign(m, "Verpleegzaal", WardDoor, behind, 0f);
            Sign(m, "Scan", ScanDoor, behind, 0f);
            Sign(m, "Personeel", LockerDoor, behind, 0f);
            Sign(m, "Magazijn", StoreDoor, behind, 0f);
            // A rail to hold on to, on both sides between the doors.
            float[] free = { -half + 0.4f, OfficeDoor - 1f, OfficeDoor + 1f, -Passage - 1f, -Passage + 1f, Passage - 1f, Passage + 1f, RoomDoors[0] - 1f, RoomDoors[0] + 1f, RoomDoors[1] - 1f, RoomDoors[1] + 1f, half - 0.4f };
            Rails(k, free, front, 180f);
            float[] other = { -half + 0.4f, WardDoor - 1f, WardDoor + 1f, ScanDoor - 1f, ScanDoor + 1f, LockerDoor - 1f, LockerDoor + 1f, StoreDoor - 1f, StoreDoor + 1f, half - 0.4f };
            Rails(k, other, behind, 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.PictureAt(s * half, 1.75f, -10.5f, s < 0 ? 90f : 270f, 1.7f, 1.1f, new Look(84, 136, 112), new Look(188, 214, 226));
                k.Plant(s * (half - 0.45f), 0f, -9.6f, 1.2f);
            }
            k.Bench(-1.4f, 0f, front, 180f, 1.8f, Birch);
            k.Extinguisher(8.3f, front, 180f);
            k.PinBoard(-13f, 1.3f, behind, 0f, 1.6f, 0.9f, 6);
            k.FloorLine(-half + 1f, -Passage - 0.06f, -10.55f, -10.45f, new Look(66, 124, 178));
            k.FloorLine(Passage + 0.06f, RoomDoors[1], -10.55f, -10.45f, new Look(222, 134, 58));
            // A wheelchair and a stretcher that wait for work.
            Wheelchair(k, 13.9f, -11.35f, 90f);
            Stretcher(k, -10.4f, -9.62f, 90f);
        }

        private static void Pharmacy(RoomKit k, List<DeskSpec> desks, float top)
        {
            CityMesh m = k.mesh;
            const float left = HospitalPlaces.PharmacyX + 0.07f;
            const float right = -HospitalPlaces.HallX - 0.07f;
            const float behind = HospitalPlaces.HallZ + 0.07f;
            // The counter looks at the hall.
            k.Begin(-11.6f, 0f, -4.6f, 90f);
            k.Counter(-3.0f, 3.0f, 0f, -0.32f, 0.32f, 1.02f, Birch, Enamel);
            k.Box(-3.0f, 3.0f, 0.4f, 0.56f, 0.34f, 0.355f, new Look(60, 148, 96), false, Faces.Back);
            k.Register(-1.2f, 1.02f, 0f, 0f);
            k.Computer(1.3f, 1.02f, -0.05f, 180f);
            k.Bottles(2.3f, 1.02f, 0.02f, 4, 12);
            k.End();
            desks.Add(new DeskSpec { kind = DeskKind.Pharmacy, min = new Vector3(-11.94f, 0f, -7.6f), max = new Vector3(-11.26f, 1.02f, -1.6f) });
            m.Text("Apotheek", new Vector3(-11.22f, 0.72f, -4.6f), 90f, new Vector2(1.7f, 0.26f), Ink);
            // Medicine cupboards behind it, and shelves for the customers.
            for (int i = 0; i < 3; i++)
            {
                Medicines(k, left, -2.0f - i * 2.45f, 90f, 2.3f, 40 + i);
            }
            Medicines(k, -9.4f, behind, 0f, 2.6f, 50);
            Cross(k, left + 0.42f, 2.75f, -4.45f, 90f, 0.5f);
            k.Poster(right, 1.45f, -7.4f, 270f, 0.7f, 1.0f, "Verkouden?", new Look(236, 244, 242), new Look(60, 148, 96), 4);
            k.Plant(right - 0.5f, 0f, -0.75f, 1.1f);
            k.Chair(right - 0.36f, 0f, -1.7f, -1, 0, Seat);
            k.Chair(right - 0.36f, 0f, -2.35f, -1, 0, Seat);
        }

        private static void Office(RoomKit k, List<DeskSpec> desks, float half)
        {
            float x = OfficeDoor;
            const float right = HospitalPlaces.PharmacyX - 0.07f;
            k.FloorOn(-half, right, HospitalPlaces.HallZ + 0.07f, -In, new Look(168, 140, 108, RoomSkin.Parquet));
            // The computer on it looks at the chief, who sits with the back to the window.
            k.Desk(x, 0f, -4.36f, 0f, 2.0f, Birch);
            desks.Add(new DeskSpec { kind = DeskKind.HospitalChief, min = new Vector3(x - 1.0f, 0f, -4.42f), max = new Vector3(x + 1.0f, 0.8f, -3.62f) });
            k.OfficeChair(x, 0f, -2.65f, 180f, RoomKit.Black);
            k.ChairAt(x - 0.6f, 0f, -5.4f, 0f, Seat, true, RoomKit.Chrome);
            k.ChairAt(x + 0.6f, 0f, -5.4f, 0f, Seat, true, RoomKit.Chrome);
            k.Rug(x, 0f, -4.6f, 3.6f, 3.0f, new Look(56, 112, 120), new Look(196, 206, 200));
            k.Bookcase(-half + 0.02f, 0f, -4.4f, 90f, 2.4f, 2.1f, 5, 31, Birch);
            k.Sofa(right - 0.02f, 0f, -6.6f, 270f, 1.9f, new Look(62, 104, 112, RoomSkin.Fabric), new Look(222, 168, 92, RoomSkin.Fabric));
            k.PictureAt(right - 0.004f, 1.8f, -6.6f, 270f, 1.5f, 0.9f, new Look(90, 132, 150), new Look(222, 206, 176));
            k.PictureAt(right - 0.004f, 1.75f, -3.0f, 270f, 0.6f, 0.8f, new Look(214, 204, 184), new Look(238, 234, 222));
            k.Plant(-half + 0.55f, 0f, -0.8f, 1.35f);
            k.Plant(right - 0.5f, 0f, -0.8f, 1.1f);
            k.FloorLamp(-half + 0.5f, 0f, -7.9f, new Look(240, 226, 192));
            k.TableLamp(x - 0.8f, 0.75f, -4.1f, RoomKit.Brass, new Look(240, 226, 192));
            k.FloorAgain();
        }

        private static void TreatmentRoom(RoomKit k, List<DeskSpec> desks, int bed, float x0, float x1, float top)
        {
            CityMesh m = k.mesh;
            float left = x0 + 0.07f;
            float right = x1 >= 21f ? x1 : x1 - 0.07f;
            Vector3 at = HospitalPlaces.LocalBed(bed, out float yaw);
            Bed(k, desks, at, yaw, true);
            ExamLamp(k, at.x + 0.5f, top, at.z + 0.2f);
            // A worktop with a basin along one wall, cupboards above it.
            k.Begin(left, 0f, -4.9f, 90f);
            k.Box(-2.2f, 2.2f, 0.1f, 0.86f, 0f, 0.55f, Enamel, false, Faces.Back | Faces.Bottom);
            k.Box(-2.2f, 2.2f, 0f, 0.1f, 0f, 0.48f, RoomKit.Black, false, Faces.Back | Faces.Bottom);
            k.Soft(-2.24f, 2.24f, 0.86f, 0.91f, 0f, 0.6f, 0.015f, new Look(96, 116, 120));
            k.Box(-2.2f, 2.2f, 1.5f, 2.2f, 0f, 0.34f, Enamel, false, Faces.Back);
            for (int i = 0; i < 6; i++)
            {
                float x = -2.2f + (i + 0.5f) * 4.4f / 6f;
                k.Box(x - 0.34f, x + 0.34f, 0.16f, 0.82f, 0.55f, 0.565f, i % 3 == 1 ? Mint : new Look(224, 230, 230), false, Faces.Back);
                k.Box(x - 0.34f, x + 0.34f, 1.54f, 2.16f, 0.34f, 0.355f, i % 2 == 0 ? new Look(224, 230, 230) : Mint, false, Faces.Back);
                k.Box(x + 0.22f, x + 0.25f, 0.62f, 0.76f, 0.565f, 0.585f, RoomKit.Chrome, false, Faces.Back);
                k.Box(x + 0.22f, x + 0.25f, 1.6f, 1.74f, 0.355f, 0.375f, RoomKit.Chrome, false, Faces.Back);
            }
            k.Box(-0.3f, 0.3f, 0.905f, 0.915f, 0.12f, 0.48f, RoomKit.Steel, false, Faces.Bottom);
            k.Post(new Vector3(0f, 0.91f, 0.08f), 0.018f, 0.26f, RoomKit.Chrome);
            k.Box(-0.015f, 0.015f, 1.14f, 1.17f, 0.08f, 0.26f, RoomKit.Chrome);
            k.Block(-2.2f, 2.2f, 0f, 0.91f, 0f, 0.58f);
            k.Bottles(-1.5f, 0.91f, 0.28f, 4, bed);
            k.Bottles(1.2f, 0.91f, 0.24f, 3, bed + 3);
            k.Carton(1.8f, 0.91f, 0.3f, 0.26f, 0.12f, 0.18f);
            k.End();
            Trolley(k, at.x - 1.25f, at.z + 0.1f, 90f);
            k.Stool(at.x + 1.75f, 0f, at.z + 0.7f, 0.52f, Seat);
            k.Desk(right, 0f, -7.2f, 270f, 1.3f, Birch);
            k.OfficeChair(right - 1.05f, 0f, -7.2f, 90f, Seat);
            // The chart with letters, for the eyes, and a body on the wall.
            k.Begin(right, 0f, -4.3f, 270f);
            k.Box(-0.32f, 0.32f, 1.2f, 2.2f, 0f, 0.012f, RoomKit.White, false, Faces.Back);
            k.End();
            string[] rows = { "E", "F P", "T O Z", "L P E D" };
            for (int i = 0; i < rows.Length; i++)
            {
                m.Text(rows[i], new Vector3(right - 0.02f, 2.04f - i * 0.23f, -4.3f), 270f, new Vector2(0.5f, 0.2f - i * 0.035f), new Color32(24, 28, 32, 255));
            }
            k.Poster(right - 0.002f, 1.2f, -2.6f, 270f, 0.75f, 1.05f, "Het lichaam", new Look(240, 240, 232), new Look(206, 108, 92), bed);
            k.Bin(right - 0.3f, 0f, -5.9f, new Look(214, 178, 48));
            Stripe(k, right, HospitalPlaces.HallZ + 0.07f, 270f, 8.6f, 1.0f);
        }
    }
}
