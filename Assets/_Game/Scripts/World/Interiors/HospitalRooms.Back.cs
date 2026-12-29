using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The ground floor behind the corridor: X-ray, the scanner, the lockers of the staff and the store.</summary>
    public static partial class HospitalRooms
    {
        private static void XRayRoom(RoomKit k, List<DeskSpec> desks, float half, float back, float top)
        {
            const float right = -13f - T;
            k.FloorOn(-half, right, back, Behind, new Look(170, 188, 198, RoomSkin.Linoleum));
            Vector3 at = HospitalPlaces.LocalBed(HospitalPlaces.First(BedKind.XRay), out float yaw);
            XRayTable(k, desks, at, yaw, top);
            Screened(k, -half, -half + 3.2f, -16f, -half + 1.6f);
            LightBox(k, right, -16.4f, 270f, 3);
            // The board to stand against, for a picture of the ribs.
            k.Begin(-half, 0f, -21.6f, 90f);
            k.Box(-0.08f, 0.08f, 0f, 2.3f, 0f, 0.12f, RoomKit.Steel, false, Faces.Bottom);
            k.Soft(-0.28f, 0.28f, 1.1f, 1.7f, 0.12f, 0.2f, 0.02f, Enamel);
            k.Box(-0.22f, 0.22f, 1.16f, 1.64f, 0.2f, 0.204f, Screen, false, Faces.Back);
            k.Block(-0.28f, 0.28f, 0f, 2.3f, 0f, 0.2f);
            k.End();
            k.Coats(right, 0f, -14.2f, 270f, 3, 14);
            k.Wardrobe(right - 0.02f, 0f, -24.4f, 270f, 1.6f, Enamel);
            k.Bench(-17.6f, 0f, back, 0f, 1.8f, Birch);
            Warning(k, -17.6f);
            k.FloorAgain();
        }

        private static void ScanRoom(RoomKit k, List<DeskSpec> desks, float back)
        {
            const float left = -13f + T;
            const float right = HospitalPlaces.CoreLeft - T;
            k.FloorOn(left, right, back, Behind, new Look(178, 196, 202, RoomSkin.Linoleum));
            Scanner(k, desks, HospitalPlaces.LocalBed(HospitalPlaces.First(BedKind.Scanner), out float yaw), yaw);
            Screened(k, right - 3.0f, right, -16f, right - 1.5f);
            k.PictureAt(left + 0.002f, 1.7f, -20.4f, 90f, 2.6f, 1.4f, new Look(76, 128, 150), new Look(204, 222, 226));
            LightBox(k, left, -15.2f, 90f, 2);
            k.Wardrobe(right - 0.02f, 0f, -24.2f, 270f, 1.6f, Enamel);
            k.Plant(left + 0.5f, 0f, back + 0.6f, 1.2f);
            k.ChairAt(-11.8f, 0f, -17.6f, 60f, Seat, true, RoomKit.Chrome);
            Warning(k, -8.2f);
            k.FloorAgain();
        }

        /// <summary>The desk behind glass from where the pictures are made. The screen looks at whoever sits with the back to the door.</summary>
        private static void Screened(RoomKit k, float x0, float x1, float z, float desk)
        {
            GlassX(k, x0, x1, z);
            k.Desk(desk, 0f, z + 0.1f, 0f, 1.9f, Birch);
            k.OfficeChair(desk, 0f, z + 1.25f, 180f, Seat);
        }

        /// <summary>The lamp above the door that says somebody is inside.</summary>
        private static void Warning(RoomKit k, float x)
        {
            k.Glow(x - 0.4f, x + 0.4f, 2.58f, 2.74f, HospitalPlaces.BackZ + 0.08f, HospitalPlaces.BackZ + 0.11f, new Look(236, 178, 70));
        }

        private static void LockerRoom(RoomKit k, List<DeskSpec> desks, float back)
        {
            const float left = HospitalPlaces.CoreRight + T;
            const float right = 13f - T;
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
            k.PinBoard(7.6f, 1.3f, Behind, 180f, 1.2f, 0.9f, 23);
            k.Clock(11.6f, 2.4f, Behind - 0.005f, 180f);
            k.Mirror(right, 0.4f, -19.6f, 270f, 0.7f, 1.6f);
            k.FloorAgain();
        }

        private static void Store(RoomKit k, float half, float back)
        {
            const float left = 13f + T;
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
