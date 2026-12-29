using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The second floor: three rooms for patients, the post of the nurses, the staff room, the office of the chief, a day room, physiotherapy, a room to meet and one to sleep.</summary>
    public static partial class HospitalRooms
    {
        private static void Second(RoomKit k, List<DeskSpec> desks, float half, float back, float top)
        {
            for (int room = 0; room < 3; room++)
            {
                PatientRoom(k, desks, room, room == 0 ? -half : room == 1 ? -14.8f + T : -7.6f + T, room == 0 ? -14.8f - T : room == 1 ? -7.6f - T : -T, top);
            }
            NursePost(k, top);
            StaffRoom(k);
            Office(k, desks, half);
            Physio(k, half, back);
            DayRoom(k, back);
            MeetingRoom(k, back);
            SleepRoom(k, half, back);
        }

        private static void PatientRoom(RoomKit k, List<DeskSpec> desks, int room, float left, float right, float top)
        {
            Look warm = room == 0 ? new Look(236, 226, 206, RoomSkin.Plaster) : room == 1 ? new Look(214, 228, 232, RoomSkin.Plaster) : new Look(224, 232, 212, RoomSkin.Plaster);
            // The wall behind the beds has its own colour.
            k.Box(left, left + 0.012f, 0.12f, top - 0.08f, Front, -In, warm, false, Faces.Left);
            for (int i = 0; i < 2; i++)
            {
                int bed = room * 2 + i;
                Vector3 at = HospitalPlaces.LocalBed(bed, out float yaw);
                Bed(k, desks, at, yaw, false);
                Headwall(k, left + 0.012f, at.z, 90f, 201 + room);
                k.ChairAt(at.x + 1.3f, 0f, at.z + (i == 0 ? 0.95f : -0.95f), i == 0 ? 200f : 340f, Seat, true, RoomKit.Chrome);
                k.Vase(at.x - 0.72f, 0.72f, at.z + 0.98f, RoomKit.White, i == 0 ? new Look(226, 150, 70) : new Look(210, 96, 120));
            }
            SideCurtain(k, left + 0.012f, -4.2f, top);
            k.Wardrobe(right - 0.02f, 0f, -7.9f, 270f, 1.5f, Birch);
            k.Television(right - 0.02f, 0f, -4.2f, 270f, 1.3f, Birch);
            k.Basin(right, 0f, -6.2f, 270f);
            k.RoundTable(right - 1.2f, 0f, -1.4f, 0.4f, Birch);
            k.ChairAt(right - 0.5f, 0f, -1.4f, 270f, Seat, true, RoomKit.Chrome);
            k.FruitBowl(right - 1.2f, 0.75f, -1.4f);
            k.PictureAt(right - 0.002f, 1.75f, -2.3f, 270f, 0.9f, 0.7f, new Look((byte)(96 + room * 50), 150, 132), new Look(236, 226, 196));
            k.Plant(right - 0.45f, 0f, -0.75f, 1.1f);
        }

        /// <summary>A curtain that comes out of a side wall, along x.</summary>
        private static void SideCurtain(RoomKit k, float wall, float z, float top)
        {
            k.Begin(wall, 0f, z, 90f);
            Curtain(k, 0f, 0f, 0f, top);
            k.End();
        }

        private static void NursePost(RoomKit k, float top)
        {
            const float left = T;
            const float right = HospitalPlaces.HallX - T;
            k.Counter(2.7f, 6.1f, 0f, -8.55f, -7.95f, 1.05f, Birch, Enamel);
            k.Box(2.7f, 6.1f, 0.42f, 0.6f, -8.58f, -8.565f, Orange, false, Faces.Front);
            k.mesh.Text("Verpleging", new Vector3(4.4f, 0.8f, -8.6f), 180f, new Vector2(1.8f, 0.24f), Ink);
            k.Computer(3.4f, 1.05f, -8.2f, 0f);
            k.Computer(5.4f, 1.05f, -8.2f, 0f);
            k.OfficeChair(3.4f, 0f, -7.2f, 180f, Seat);
            k.OfficeChair(5.4f, 0f, -7.2f, 180f, Seat);
            k.Papers(4.4f, 1.05f, -8.2f, 8f);
            for (int i = 0; i < 4; i++)
            {
                k.Filing(left + 0.02f, 0f, -5.2f - i * 0.5f, 90f, i % 2 == 0 ? Enamel : Mint);
            }
            Medicines(k, right, -5.4f, 270f, 2.4f, 121);
            Trolley(k, 3.8f, -5.0f, 0f);
            k.Table(3.8f, 0f, -2.6f, 1.9f, 0.9f, 0.75f, Birch);
            for (int s = -1; s <= 1; s += 2)
            {
                k.ChairAt(3.8f + s * 0.5f, 0f, -1.75f, 180f, Seat, true, RoomKit.Chrome);
                k.ChairAt(3.8f + s * 0.5f, 0f, -3.45f, 0f, Seat, true, RoomKit.Chrome);
                k.Mug(3.8f + s * 0.5f, 0.75f, -2.4f, s < 0 ? Orange : Teal);
            }
            k.PinBoard(left, 1.25f, -2.6f, 90f, 1.8f, 1.0f, 41);
            k.PinBoard(right, 1.25f, -2.4f, 270f, 1.6f, 1.0f, 42);
            k.Plant(right - 0.5f, 0f, -0.8f, 1.2f);
            k.HangingSign(3.8f, top, HospitalPlaces.HallZ - 0.45f, 180f, 2.0f, "Verpleging", Orange);
        }

        /// <summary>The kitchen, a long table, a worn sofa and the board with who works when.</summary>
        private static void StaffRoom(RoomKit k)
        {
            const float left = HospitalPlaces.HallX + T;
            const float right = HospitalPlaces.SideX - T;
            Look cloth = new Look(158, 96, 70, RoomSkin.Fabric);
            k.FloorOn(left, right, Front, -In, new Look(178, 146, 108, RoomSkin.Planks));
            k.Kitchen(left, 0f, -3.0f, 90f, 3.2f, new Look(96, 146, 142), Birch, Wall);
            k.Fridge(left, 0f, -5.3f, 90f, Enamel);
            k.CoffeeMachine(left + 0.3f, 0.92f, -4.1f, 90f);
            k.Table(10.9f, 0f, -3.0f, 1.0f, 2.4f, 0.75f, Birch);
            for (int i = 0; i < 3; i++)
            {
                k.ChairAt(10.0f, 0f, -2.2f - i * 0.8f, 90f, i == 1 ? Orange : Seat, true, RoomKit.Chrome);
                k.ChairAt(11.8f, 0f, -2.2f - i * 0.8f, 270f, i == 2 ? Orange : Seat, true, RoomKit.Chrome);
            }
            k.Mug(10.7f, 0.75f, -2.5f, Red);
            k.Mug(11.1f, 0.75f, -3.6f, Teal);
            k.Plate(11.0f, 0.75f, -2.9f, new Look(214, 160, 96));
            k.Papers(10.8f, 0.75f, -3.2f, 25f);
            k.Sofa(right - 0.02f, 0f, -5.6f, 270f, 2.2f, cloth, new Look(222, 206, 160, RoomSkin.Fabric));
            k.CoffeeTable(12.9f, 0f, -5.6f, 0.6f, 1.1f, Birch);
            k.Television(right - 0.02f, 0f, -2.0f, 270f, 1.2f, Birch);
            // The roster.
            k.Box(8.4f, 10.2f, 1.2f, 2.2f, Front, Front + 0.03f, Enamel, false, Faces.Back);
            Look[] marks = { Teal, Orange, Blue, Red };
            for (int i = 0; i < 28; i++)
            {
                float x = 8.5f + i % 7 * 0.235f;
                float y = 1.3f + i / 7 * 0.2f;
                k.Box(x, x + 0.19f, y, y + 0.13f, Front + 0.03f, Front + 0.034f, i * 11 % 5 == 4 ? new Look(224, 230, 230) : marks[i * 11 % 5 % 4], false, Faces.Back);
            }
            k.Coats(13.9f, 0f, Front, 0f, 4, 51);
            k.Plant(12.6f, 0f, -0.75f, 1.2f);
            k.FloorAgain();
        }

        private static void Office(RoomKit k, List<DeskSpec> desks, float half)
        {
            const float x = 18.4f;
            const float left = HospitalPlaces.SideX + T;
            k.FloorOn(left, half, Front, -In, new Look(168, 140, 108, RoomSkin.Parquet));
            // The computer on it looks at the chief, who sits with the back to the window.
            k.Desk(x, 0f, -4.36f, 0f, 2.0f, Birch);
            desks.Add(new DeskSpec { kind = DeskKind.HospitalChief, min = new Vector3(x - 1.0f, 0f, -4.42f), max = new Vector3(x + 1.0f, 0.8f, -3.62f) });
            k.OfficeChair(x, 0f, -2.65f, 180f, RoomKit.Black);
            k.ChairAt(x - 0.6f, 0f, -5.4f, 0f, Seat, true, RoomKit.Chrome);
            k.ChairAt(x + 0.6f, 0f, -5.4f, 0f, Seat, true, RoomKit.Chrome);
            k.Rug(x, 0f, -4.6f, 3.6f, 3.0f, new Look(56, 112, 120), new Look(196, 206, 200));
            k.Bookcase(half - 0.02f, 0f, -4.4f, 270f, 2.4f, 2.1f, 5, 31, Birch);
            k.Sofa(left + 0.02f, 0f, -6.6f, 90f, 1.9f, new Look(62, 104, 112, RoomSkin.Fabric), new Look(222, 168, 92, RoomSkin.Fabric));
            k.PictureAt(left + 0.004f, 1.8f, -6.6f, 90f, 1.5f, 0.9f, new Look(90, 132, 150), new Look(222, 206, 176));
            k.PictureAt(left + 0.004f, 1.75f, -3.0f, 90f, 0.6f, 0.8f, new Look(214, 204, 184), new Look(238, 234, 222));
            k.Plant(half - 0.55f, 0f, -0.8f, 1.35f);
            k.Plant(left + 0.5f, 0f, -0.8f, 1.1f);
            k.FloorLamp(half - 0.5f, 0f, -7.9f, new Look(240, 226, 192));
            k.TableLamp(x + 0.8f, 0.75f, -4.1f, RoomKit.Brass, new Look(240, 226, 192));
            k.FloorAgain();
        }

        private static void Physio(RoomKit k, float half, float back)
        {
            const float right = -12f - T;
            k.FloorOn(-half, right, back, Behind, new Look(206, 178, 138, RoomSkin.Planks));
            // Two bars to learn to walk again.
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(-19.6f + s * 0.34f - 0.025f, -19.6f + s * 0.34f + 0.025f, 0.9f, 0.95f, -20.6f, -16.0f, RoomKit.Oak, false);
                for (int i = 0; i < 3; i++)
                {
                    k.Post(new Vector3(-19.6f + s * 0.34f, 0f, -20.4f + i * 2.1f), 0.025f, 0.9f, RoomKit.Steel);
                }
                k.mesh.Solid(new Vector3(-19.6f + s * 0.34f - 0.03f, 0f, -20.6f), new Vector3(-19.6f + s * 0.34f + 0.03f, 0.95f, -16.0f));
            }
            Look[] balls = { Teal, Orange, new Look(196, 92, 120) };
            for (int i = 0; i < 3; i++)
            {
                float r = 0.3f + i * 0.05f;
                k.Round(-20.8f + i * 0.95f, 0.02f, back + 0.7f, r * 0.7f, r, r, balls[i], 14, false);
                k.Round(-20.8f + i * 0.95f, 0.02f + r, back + 0.7f, r, r * 0.55f, r * 0.85f, balls[i], 14);
            }
            for (int i = 0; i < 2; i++)
            {
                k.Soft(-16.4f, -14.6f, 0.015f, 0.09f, -18.6f - i * 2.4f, -16.9f - i * 2.4f + 0.1f, 0.03f, i == 0 ? Blue : Teal);
            }
            // Wall bars, a mirror and weights.
            k.Begin(right, 0f, -16.0f, 270f);
            for (int i = 0; i < 12; i++)
            {
                k.Box(-0.9f, 0.9f, 0.2f + i * 0.19f, 0.235f + i * 0.19f, 0.09f, 0.125f, RoomKit.Oak);
            }
            for (int s = -1; s <= 1; s++)
            {
                k.Box(s * 0.88f - 0.025f, s * 0.88f + 0.025f, 0f, 2.5f, 0f, 0.12f, RoomKit.Oak, false, Faces.Back);
            }
            k.Block(-0.9f, 0.9f, 0f, 2.5f, 0f, 0.13f);
            k.End();
            k.Mirror(-half, 0.3f, -18.4f, 90f, 2.6f, 1.9f);
            for (int i = 0; i < 6; i++)
            {
                k.Round(right - 0.35f, 0.02f, -20.0f - i * 0.28f, 0.09f, 0.09f, 0.14f + i % 3 * 0.05f, i % 2 == 0 ? RoomKit.Black : Red, 10);
            }
            k.Bench(-14.2f, 0f, back, 0f, 1.8f, Birch);
            k.Plant(right - 0.5f, 0f, back + 0.6f, 1.3f);
            k.Poster(right - 0.002f, 1.45f, -22.6f, 270f, 0.7f, 1.0f, "Stap voor stap", new Look(248, 240, 222), Orange, 6);
            k.FloorAgain();
        }

        private static void DayRoom(RoomKit k, float back)
        {
            const float left = -12f + T;
            const float right = HospitalPlaces.CoreLeft - T;
            Look cloth = new Look(120, 146, 116, RoomSkin.Fabric);
            Look pillow = new Look(232, 206, 140, RoomSkin.Fabric);
            k.FloorOn(left, right, back, Behind, new Look(190, 156, 116, RoomSkin.Parquet));
            k.Rug(-8.4f, 0f, -22.6f, 4.2f, 3.4f, new Look(96, 124, 104), new Look(216, 206, 180));
            k.Sofa(left + 0.02f, 0f, -22.6f, 90f, 2.3f, cloth, pillow);
            k.Armchair(-8.6f, 0f, -20.6f, 180f, cloth, pillow);
            k.Armchair(-6.9f, 0f, -20.8f, 200f, cloth, pillow);
            k.CoffeeTable(-8.8f, 0f, -22.6f, 0.8f, 1.3f, Birch);
            k.Vase(-8.8f, 0.42f, -22.4f, RoomKit.White, new Look(214, 110, 96));
            k.Television(right - 0.02f, 0f, -22.6f, 270f, 1.6f, Birch);
            for (int t = 0; t < 2; t++)
            {
                float z = -15.0f - t * 2.7f;
                k.RoundTable(-9.9f, 0f, z, 0.55f, Birch);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120f + t * 40f;
                    k.ChairAt(-9.9f + Mathf.Sin(a * Mathf.Deg2Rad) * 0.9f, 0f, z + Mathf.Cos(a * Mathf.Deg2Rad) * 0.9f, a + 180f, i == t ? Orange : Seat, true, RoomKit.Chrome);
                }
                k.Mug(-9.7f, 0.75f, z, t == 0 ? Red : Blue);
            }
            k.Bookcase(right, 0f, -15.2f, 270f, 2.2f, 1.9f, 5, 63, Birch);
            k.Bookcase(right, 0f, -17.6f, 270f, 2.2f, 1.9f, 5, 64, Birch);
            k.PictureAt(left + 0.002f, 1.8f, -17.0f, 90f, 2.2f, 1.2f, new Look(86, 132, 104), new Look(230, 216, 176));
            k.Plant(left + 0.5f, 0f, back + 0.6f, 1.6f);
            k.Plant(right - 0.5f, 0f, back + 0.6f, 1.4f);
            k.Plant(left + 0.5f, 0f, -13.0f, 1.2f);
            k.FloorAgain();
        }

        private static void MeetingRoom(RoomKit k, float back)
        {
            const float left = HospitalPlaces.CoreRight + T;
            const float right = 14f - T;
            k.FloorOn(left, right, back, Behind, new Look(96, 116, 126, RoomSkin.Carpet));
            k.Table(9.9f, 0f, -18.6f, 1.6f, 5.2f, 0.75f, Birch);
            for (int i = 0; i < 5; i++)
            {
                k.OfficeChair(8.6f, 0f, -16.6f - i * 1.0f, 90f, Seat);
                k.OfficeChair(11.2f, 0f, -16.6f - i * 1.0f, 270f, Seat);
                k.Papers(i % 2 == 0 ? 9.4f : 10.4f, 0.75f, -16.6f - i * 1.0f, i * 17f);
            }
            k.Vase(9.9f, 0.75f, -18.6f, RoomKit.White, new Look(96, 164, 172));
            // The screen with somebody's heart on it.
            k.Box(8.3f, 11.5f, 0.95f, 2.6f, back + 0.02f, back + 0.07f, RoomKit.Black, false, Faces.Back);
            k.Glow(8.36f, 11.44f, 1.0f, 2.55f, back + 0.07f, back + 0.074f, new Look(40, 70, 88));
            for (int i = 0; i < 22; i++)
            {
                float x = 8.5f + i * 0.13f;
                float y = 1.75f + (i % 7 == 3 ? 0.42f : i % 7 == 4 ? -0.18f : 0f);
                k.Glow(x, x + 0.12f, y, y + 0.02f, back + 0.074f, back + 0.077f, new Look(96, 226, 120));
            }
            k.Bookcase(left, 0f, -17.4f, 90f, 2.2f, 1.9f, 5, 73, Birch);
            k.PinBoard(right, 1.2f, -18.6f, 270f, 2.4f, 1.1f, 74);
            k.CoffeeMachine(left + 0.35f, 0.9f, -21.2f, 90f);
            k.Box(left, left + 0.55f, 0f, 0.9f, -21.9f, -20.5f, Birch, true, Faces.Bottom);
            k.Plant(right - 0.5f, 0f, back + 0.6f, 1.4f);
            k.FloorAgain();
        }

        /// <summary>For doctors on a long shift: two bunks, a desk and a shower.</summary>
        private static void SleepRoom(RoomKit k, float half, float back)
        {
            const float left = 14f + T;
            Look dark = new Look(70, 92, 126, RoomSkin.Fabric);
            k.FloorOn(left, half, back, Behind, new Look(150, 124, 98, RoomSkin.Planks));
            for (int i = 0; i < 2; i++)
            {
                float x = half - 0.5f;
                float z = -14.6f - i * 3.0f;
                for (int level = 0; level < 2; level++)
                {
                    float y = 0.35f + level * 1.05f;
                    k.Box(x - 0.48f, x + 0.48f, y, y + 0.08f, z - 1.02f, z + 1.02f, RoomKit.Oak);
                    k.Soft(x - 0.45f, x + 0.45f, y + 0.08f, y + 0.24f, z - 1.0f, z + 1.0f, 0.05f, Sheet);
                    k.Soft(x - 0.46f, x + 0.46f, y + 0.12f, y + 0.27f, z - 1.0f, z + 0.45f, 0.03f, level == i ? dark : Blanket);
                    k.Soft(x - 0.3f, x + 0.3f, y + 0.24f, y + 0.33f, z + 0.6f, z + 0.94f, 0.04f, RoomKit.White);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int e = -1; e <= 1; e += 2)
                    {
                        k.Box(x + s * 0.46f - 0.03f, x + s * 0.46f + 0.03f, 0f, 1.85f, z + e * 1.02f - 0.03f, z + e * 1.02f + 0.03f, RoomKit.Oak, false, Faces.Bottom);
                    }
                }
                k.Block(x - 0.5f, x + 0.5f, 0f, 1.6f, z - 1.05f, z + 1.05f);
            }
            k.Desk(left, 0f, -15.4f, 90f, 1.6f, Birch);
            k.OfficeChair(left + 1.1f, 0f, -15.4f, 270f, Seat);
            k.TableLamp(left + 0.3f, 0.75f, -14.9f, RoomKit.Brass, new Look(240, 206, 150));
            k.Wardrobe(left + 0.02f, 0f, -18.4f, 90f, 1.8f, Birch);
            k.WallAlongX(left, half, 0f, 2.6f, -21.4f, 0.1f, Mint, 1.1f, 2.1f, 18f);
            k.FloorOn(left, half, back, -21.45f, new Look(206, 216, 214, RoomSkin.FloorTiles));
            k.Shower(left + 0.7f, 0f, back, 0f);
            k.Toilet(half - 0.7f, 0f, back, 0f);
            k.Basin(left, 0f, -22.6f, 90f);
            k.Basin(half, 0f, -22.6f, 270f);
            k.Rug(18f, 0f, -17.0f, 2.2f, 2.8f, new Look(84, 104, 132), new Look(206, 196, 172));
            k.Plant(left + 0.5f, 0f, -20.6f, 1.1f);
            k.FloorAgain();
        }
    }
}
