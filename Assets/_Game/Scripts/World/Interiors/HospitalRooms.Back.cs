using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The rooms behind the corridor.</summary>
    public static partial class HospitalRooms
    {
        private static void Ward(RoomKit k, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            const float right = HospitalPlaces.WardX - 0.07f;
            const float front = HospitalPlaces.BackZ - 0.07f;
            for (int i = 0; i < HospitalPlaces.WardBeds; i++)
            {
                Vector3 at = HospitalPlaces.LocalBed(i, out float yaw);
                Bed(k, desks, at, yaw, false);
                bool south = yaw > 90f;
                float wall = south ? front : back;
                float turn = south ? 180f : 0f;
                Headwall(k, at.x, wall, turn, i + 1);
                // A curtain on a rail beside every bed, pushed half aside.
                float side = at.x + 2.05f;
                if (side < HospitalPlaces.WardX - 1.6f)
                {
                    Curtain(k, side, wall, turn, top);
                }
            }
            // The desk of the nurse sees all the beds.
            k.Counter(-5.9f, -3.9f, 0f, -19.9f, -19.3f, 1.02f, Birch, Enamel);
            k.Computer(-4.9f, 1.02f, -19.65f, 180f);
            k.Papers(-5.5f, 1.02f, -19.6f, 10f);
            k.TableLamp(-4.2f, 1.02f, -19.6f, RoomKit.Chrome, new Look(240, 232, 206));
            k.OfficeChair(-4.9f, 0f, -20.6f, 0f, Seat);
            Medicines(k, right, -22.4f, 270f, 2.0f, 61);
            k.Basin(right, 0f, -24.6f, 270f);
            k.PinBoard(right, 1.3f, -17.4f, 270f, 1.4f, 0.9f, 12);
            k.Television(-half + 0.02f, 0f, -19f, 90f, 1.4f, Birch);
            for (int i = 0; i < 3; i++)
            {
                k.PictureAt(right - 0.002f, 1.7f, -13.2f - i * 1.1f, 270f, 0.7f, 0.7f, new Look((byte)(90 + i * 40), 140, 128), new Look(226, 216, 190));
            }
            for (int i = 0; i < 3; i++)
            {
                k.ChairAt(-17.5f + i * 4.2f, 0f, i == 2 ? -17.2f : -16.6f, 140f + i * 30f, Seat, true, RoomKit.Chrome);
            }
            k.Table(-13.2f, 0f, -19f, 1.5f, 0.8f, 0.75f, Birch);
            k.ChairAt(-13.2f, 0f, -18.2f, 180f, Seat, true, RoomKit.Chrome);
            k.ChairAt(-13.2f, 0f, -19.8f, 0f, Seat, true, RoomKit.Chrome);
            k.Vase(-13.0f, 0.75f, -19f, RoomKit.White, new Look(226, 150, 70));
            k.FruitBowl(-13.5f, 0.75f, -19.05f);
            k.Plant(-half + 0.5f, 0f, -21.6f, 1.2f);
            Trolley(k, -7.8f, -22.2f, 0f);
            m.Text("Verpleging", new Vector3(-4.9f, 0.66f, -19.26f), 0f, new Vector2(1.5f, 0.22f), Ink);
        }

        private static void ScanRoom(RoomKit k, List<DeskSpec> desks, float back, float top)
        {
            const float left = HospitalPlaces.WardX + 0.07f;
            const float right = HospitalPlaces.ScanX - 0.07f;
            Vector3 at = HospitalPlaces.LocalBed(HospitalPlaces.Beds - 1, out float yaw);
            k.FloorOn(left, right, back, HospitalPlaces.BackZ - 0.07f, new Look(178, 196, 202, RoomSkin.Linoleum));
            Scanner(k, desks, at, yaw);
            // The doctor looks from behind glass.
            k.Box(right - 2.7f, right, 0f, 1.0f, -16.05f, -15.95f, Mint, true, Faces.Bottom);
            k.Box(right - 2.7f, right, 1.0f, 1.04f, -16.08f, -15.92f, Enamel);
            k.Box(right - 2.7f, right - 2.62f, 1.04f, 2.4f, -16.05f, -15.95f, RoomKit.Chrome);
            k.Box(right - 2.7f, right, 2.36f, 2.44f, -16.05f, -15.95f, RoomKit.Chrome);
            k.mesh.Solid(new Vector3(right - 2.7f, 1.0f, -16.05f), new Vector3(right, 2.4f, -15.95f));
            k.Desk(right - 1.35f, 0f, -15.5f, 0f, 1.9f, Birch);
            k.Computer(right - 1.8f, 0.76f, -15.55f, 0f);
            k.Computer(right - 0.95f, 0.76f, -15.55f, 0f);
            k.OfficeChair(right - 1.35f, 0f, -14.5f, 180f, Seat);
            // Pictures of bones on a light box.
            k.Begin(left, 0f, -15.6f, 90f);
            k.Box(-1.1f, 1.1f, 1.2f, 2.1f, 0f, 0.07f, RoomKit.Steel, false, Faces.Back);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.72f + i * 0.72f;
                k.Glow(x - 0.32f, x + 0.32f, 1.26f, 2.04f, 0.07f, 0.074f, new Look(206, 226, 236));
                k.Box(x - 0.26f, x + 0.26f, 1.3f, 2.0f, 0.074f, 0.078f, Screen, false, Faces.Back);
                Bones(k, x, 1.65f, i);
            }
            k.End();
            k.Coats(left, 0f, -13.4f, 90f, 3, 14);
            k.Wardrobe(right - 0.02f, 0f, -24.2f, 270f, 1.6f, Enamel);
            k.PictureAt(left + 0.002f, 1.7f, -20.4f, 90f, 2.2f, 1.3f, new Look(76, 128, 150), new Look(204, 222, 226));
            k.Plant(left + 0.5f, 0f, back + 0.6f, 1.2f);
            k.Glow(ScanDoor - 0.35f, ScanDoor + 0.35f, 2.32f, 2.48f, HospitalPlaces.BackZ + 0.08f, HospitalPlaces.BackZ + 0.11f, new Look(236, 178, 70));
            for (int i = 0; i < 2; i++)
            {
                k.Panel(-1.6f + i * 5.6f, top, -21.4f, 0.6f, 1.2f);
            }
            k.FloorAgain();
        }

        private static void LockerRoom(RoomKit k, List<DeskSpec> desks, float back)
        {
            const float left = HospitalPlaces.ScanX + 0.07f;
            const float right = HospitalPlaces.LockerX - 0.07f;
            Look steel = new Look(120, 164, 170, RoomSkin.Metal);
            k.Lockers(left, 0f, -16.2f, 90f, 13, steel);
            k.Lockers(right, 0f, -16.2f, 270f, 13, steel);
            desks.Add(new DeskSpec { kind = DeskKind.HospitalLocker, min = new Vector3(left, 0f, -18.8f), max = new Vector3(left + 0.5f, 1.9f, -13.6f) });
            desks.Add(new DeskSpec { kind = DeskKind.HospitalLocker, min = new Vector3(right - 0.5f, 0f, -18.8f), max = new Vector3(right, 1.9f, -13.6f) });
            k.Bench(9.4f, 0f, -15.2f, 90f, 2.2f, Birch);
            k.Bench(9.4f, 0f, -18.0f, 90f, 2.2f, Birch);
            k.WallAlongX(left, right, 0f, 2.4f, -20.4f, 0.1f, Mint, 1.1f, 2.1f, 9.4f);
            k.FloorOn(left, right, back, -20.45f, new Look(206, 216, 214, RoomSkin.FloorTiles));
            k.Shower(left + 0.6f, 0f, back, 0f);
            k.Shower(left + 1.9f, 0f, back, 0f);
            k.Toilet(right - 0.6f, 0f, back, 0f);
            k.Basin(right, 0f, -22.0f, 270f);
            k.Basin(right, 0f, -23.2f, 270f);
            k.Kitchen(left, 0f, -22.4f, 90f, 1.8f, Mint, Enamel, Wall);
            k.PinBoard(7.6f, 1.3f, HospitalPlaces.BackZ - 0.07f, 180f, 1.2f, 0.9f, 23);
            k.Clock(11.6f, 2.4f, HospitalPlaces.BackZ - 0.075f, 180f);
            k.Mirror(right, 0.4f, -19.6f, 270f, 0.7f, 1.6f);
            k.FloorAgain();
        }

        private static void Store(RoomKit k, float half, float back)
        {
            const float left = HospitalPlaces.LockerX + 0.07f;
            for (int i = 0; i < 3; i++)
            {
                Medicines(k, half, -13.7f - i * 2.5f, 270f, 2.3f, 70 + i);
            }
            Linen(k, 17.5f, back, 0f, 5.6f, 35);
            Stretcher(k, 14.0f, -15.4f, 0f);
            Stretcher(k, 14.0f, -18.4f, 0f);
            Wheelchair(k, 15.8f, -20.6f, 30f);
            Wheelchair(k, 14.4f, -22.0f, 70f);
            k.Washer(left, 0f, -24.6f, 90f);
            k.Washer(left, 0f, -23.9f, 90f);
            for (int i = 0; i < 5; i++)
            {
                k.Carton(18.6f + i % 2 * 0.7f, i > 2 ? 0.42f : 0f, -18.2f - i % 3 * 0.62f, 0.56f, 0.42f, 0.46f);
            }
        }
    }
}
