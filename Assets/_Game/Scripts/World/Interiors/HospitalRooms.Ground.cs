using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The ground floor at the street: the hall, the pharmacy, the plaster room and the emergency room.</summary>
    public static partial class HospitalRooms
    {
        private const float PharmacyDoorZ = -4.6f;
        private const float DeskZ = -6.15f;
        private const float Passage = 5.2f;

        private static void Ground(RoomKit k, List<DeskSpec> desks, float half, float back, float top)
        {
            Hall(k, desks, top);
            Pharmacy(k, desks);
            PlasterRoom(k, desks, half, top);
            Emergency(k, desks, half, top);
            XRayRoom(k, desks, half, back, top);
            ScanRoom(k, desks, back);
            LockerRoom(k, desks, back);
            Store(k, half, back);
        }

        private static void Hall(RoomKit k, List<DeskSpec> desks, float top)
        {
            CityMesh m = k.mesh;
            const float half = HospitalPlaces.HallX - T;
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
            const float wall = Front;
            k.Box(-3.6f, 3.6f, 0.1f, top - 0.35f, wall, wall + 0.04f, Birch, false, Faces.Back);
            for (int i = 1; i < 6; i++)
            {
                k.Box(-3.6f + i * 1.2f - 0.012f, -3.6f + i * 1.2f + 0.012f, 0.1f, top - 0.35f, wall + 0.04f, wall + 0.044f, Birch.Shade(0.7f), false, Faces.Back);
            }
            m.Text("Ziekenhuis", new Vector3(0f, 2.75f, wall + 0.06f), 0f, new Vector2(3.4f, 0.42f), Ink);
            Cross(k, -2.75f, 2.75f, wall + 0.05f, 0f, 0.34f);
            k.Clock(2.9f, 2.45f, wall + 0.044f, 0f);
            for (int i = 0; i < 3; i++)
            {
                k.Filing(-2.6f + i * 0.5f, 0f, wall + 0.044f, 0f, Enamel);
            }
            k.Bookcase(2.2f, 0f, wall + 0.044f, 0f, 1.4f, 1.3f, 3, 21, Birch);
            // Signs above the ways out of the hall.
            k.HangingSign(-Passage, top, wall + 0.45f, 0f, 2.3f, "Liften - R\u00F6ntgen", Teal);
            k.HangingSign(Passage, top, wall + 0.45f, 0f, 2.3f, "Liften - Spoed", Red);
            m.Text("Apotheek", new Vector3(-half + 0.01f, 2.62f, PharmacyDoorZ), 90f, new Vector2(1.7f, 0.32f), Ink);
            Cross(k, -half + 0.01f, 2.62f, PharmacyDoorZ + 1.15f, 90f, 0.26f);
            Stripe(k, half, wall, 270f, 8.7f, 1.0f);
            Stripe(k, -half, -In, 90f, -In - PharmacyDoorZ - 1.05f, 1.0f);
            k.Vending(half, -5.6f, 270f, Teal, 4);
            k.WaterCooler(half, -6.7f, 270f);
            k.LeafletRack(-half, -7.7f, 90f, 5);
            k.Poster(half - 0.005f, 1.45f, -1.9f, 270f, 0.7f, 1.0f, "Was je handen", new Look(236, 244, 242), Teal, 3);
            k.Poster(half - 0.005f, 1.45f, -3.1f, 270f, 0.7f, 1.0f, "Rust is goed", new Look(248, 240, 222), new Look(214, 140, 66), 8);
            k.Extinguisher(-half, -8.5f, 90f);
            k.Rug(0f, 0f, -1.5f, 3.0f, 1.9f, new Look(66, 84, 88), new Look(96, 116, 120));
            // Lines on the floor show the way: green to the lifts, red to the emergency room.
            k.FloorLine(-Passage - 0.16f, -Passage - 0.06f, -10.45f, -4.3f, Teal);
            k.FloorLine(Passage + 0.06f, Passage + 0.16f, -10.35f, -4.3f, Red);
            k.FloorLine(Passage + 0.06f, 18.4f, -10.35f, -10.25f, Red);
        }

        private static void Pharmacy(RoomKit k, List<DeskSpec> desks)
        {
            CityMesh m = k.mesh;
            const float left = -HospitalPlaces.SideX + T;
            const float right = -HospitalPlaces.HallX - T;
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
            Medicines(k, -9.4f, Front, 0f, 2.6f, 50);
            Cross(k, left + 0.42f, 2.75f, -4.45f, 90f, 0.5f);
            k.Poster(right, 1.45f, -7.4f, 270f, 0.7f, 1.0f, "Verkouden?", new Look(236, 244, 242), new Look(60, 148, 96), 4);
            k.Plant(right - 0.5f, 0f, -0.75f, 1.1f);
            k.Chair(right - 0.36f, 0f, -1.7f, -1, 0, Seat);
            k.Chair(right - 0.36f, 0f, -2.35f, -1, 0, Seat);
        }

        /// <summary>Where arms and legs get their plaster: a bed, a basin with white water and shelves with rolls.</summary>
        private static void PlasterRoom(RoomKit k, List<DeskSpec> desks, float half, float top)
        {
            const float right = -HospitalPlaces.SideX - T;
            Vector3 at = HospitalPlaces.LocalBed(HospitalPlaces.First(BedKind.Plaster), out float yaw);
            Bed(k, desks, at, yaw, true);
            ExamLamp(k, at.x + 0.5f, top, at.z + 0.2f);
            Worktop(k, -half, -5.2f, 90f, 4.4f, true);
            for (int i = 0; i < 7; i++)
            {
                k.Round(-half + 0.3f, 0.91f, -3.6f - i * 0.2f, 0.07f, 0.07f, 0.14f, RoomKit.White, 10);
            }
            k.Round(-half + 0.32f, 0.91f, -6.3f, 0.2f, 0.16f, 0.14f, RoomKit.Steel, 14);
            k.Carton(-half + 0.3f, 0.91f, -6.9f, 0.3f, 0.2f, 0.26f);
            Trolley(k, at.x + 1.6f, at.z - 0.6f, 90f);
            k.Stool(at.x - 1.35f, 0f, at.z - 0.8f, 0.5f, Seat);
            k.Desk(right, 0f, -7.0f, 270f, 1.4f, Birch);
            k.OfficeChair(right - 1.05f, 0f, -7.0f, 90f, Seat);
            LightBox(k, right, -4.6f, 270f, 2);
            // Crutches against the wall.
            for (int i = 0; i < 3; i++)
            {
                float x = -21.0f + i * 0.28f;
                k.Box(x - 0.012f, x + 0.012f, 0f, 1.25f, Front + 0.05f, Front + 0.075f, RoomKit.Chrome);
                k.Box(x - 0.09f, x + 0.09f, 0.8f, 0.83f, Front + 0.05f, Front + 0.08f, RoomKit.Black);
                k.Box(x - 0.05f, x + 0.05f, 1.25f, 1.29f, Front + 0.04f, Front + 0.09f, RoomKit.Black);
            }
            k.Poster(-half + 0.002f, 1.2f, -1.6f, 90f, 0.75f, 1.05f, "Hou het droog", new Look(240, 240, 232), new Look(96, 140, 190), 2);
            k.Bin(right - 0.3f, 0f, -5.7f, new Look(214, 178, 48));
        }

        /// <summary>The emergency room: four places with curtains, a post where all of them are watched, and the cart for when a heart stops.</summary>
        private static void Emergency(RoomKit k, List<DeskSpec> desks, float half, float top)
        {
            CityMesh m = k.mesh;
            const float left = HospitalPlaces.HallX + T;
            int first = HospitalPlaces.First(BedKind.Emergency);
            k.FloorOn(left, half, -4.0f, -In, new Look(182, 204, 208, RoomSkin.Linoleum));
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = HospitalPlaces.LocalBed(first + i, out float yaw);
                Bed(k, desks, at, yaw, true);
                ExamLamp(k, at.x + 0.5f, top, at.z - 0.4f);
                if (i < 3)
                {
                    Curtain(k, at.x + 1.72f, -In, 180f, top);
                }
                k.Box(at.x - 0.24f, at.x + 0.24f, 2.72f, 3.1f, -In - 0.02f, -In, Red, false, Faces.Front);
                m.Text((i + 1).ToString(), new Vector3(at.x, 2.91f, -In - 0.03f), 180f, new Vector2(0.4f, 0.3f), Light);
            }
            k.FloorAgain();
            // The post in the middle, with screens for every place.
            k.Counter(12.6f, 17.0f, 0f, -6.35f, -5.7f, 1.05f, Birch, Enamel);
            k.Box(12.6f, 17.0f, 0.42f, 0.6f, -5.68f, -5.665f, Red, false, Faces.Back);
            m.Text("Spoed", new Vector3(14.8f, 0.8f, -5.65f), 0f, new Vector2(1.5f, 0.24f), Ink);
            for (int i = 0; i < 3; i++)
            {
                k.Computer(13.3f + i * 1.5f, 1.05f, -6.1f, 180f);
            }
            k.Papers(14.05f, 1.05f, -5.9f, 12f);
            k.Mug(15.55f, 1.05f, -5.9f, Teal);
            k.OfficeChair(13.4f, 0f, -7.1f, 0f, Seat);
            k.OfficeChair(16.2f, 0f, -7.1f, 0f, Seat);
            CrashCart(k, 11.6f, -5.5f, 0f);
            Trolley(k, 18.2f, -5.6f, 0f);
            Drip(k, 11.0f, -4.9f);
            Worktop(k, half, -6.4f, 270f, 3.4f, true);
            k.Bottles(half - 0.3f, 0.91f, -5.4f, 4, 7);
            k.Carton(half - 0.3f, 0.91f, -6.6f, 0.26f, 0.14f, 0.2f);
            k.Basin(left, 0f, -5.4f, 90f);
            Medicines(k, left, -7.4f, 90f, 1.9f, 33);
            // A white board with who lies where.
            k.Box(13.4f, 16.2f, 1.25f, 2.35f, Front, Front + 0.03f, Enamel, false, Faces.Back);
            for (int i = 0; i < 4; i++)
            {
                float y = 2.05f - i * 0.22f;
                m.Text((i + 1).ToString(), new Vector3(16.0f, y, Front + 0.036f), 0f, new Vector2(0.2f, 0.14f), Ink);
                k.Box(13.6f + i % 3 * 0.35f, 15.7f, y - 0.03f, y - 0.015f, Front + 0.03f, Front + 0.034f, i == 2 ? Red : Blue, false, Faces.Back);
            }
            k.Clock(12.75f, 2.3f, Front, 0f);
            Stretcher(k, 8.6f, -8.3f, 90f);
            k.Bin(19.8f, 0f, Front + 0.3f, new Look(214, 178, 48));
            k.WallPhone(17.0f, 1.4f, Front, 0f);
        }
    }
}
