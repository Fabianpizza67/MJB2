using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The rooms behind the corridor, and the things that only a hospital has.</summary>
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
            Look wood = new Look(190, 196, 198, RoomSkin.Metal);
            for (int i = 0; i < 3; i++)
            {
                Medicines(k, half, -13.7f - i * 2.5f, 270f, 2.3f, 70 + i);
            }
            k.ShelfAt(17.5f, 0f, back, 0f, 5.6f, 0.5f, 2.2f, 5, 35, wood, 1);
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

        // ---------------------------------------------------------------- things

        /// <summary>A bed on wheels with rails, a night table with a monitor and a drip. The feet point the way of the yaw.</summary>
        private static void Bed(RoomKit k, List<DeskSpec> desks, Vector3 at, float yaw, bool table)
        {
            const float top = HospitalPlaces.BedTop;
            k.Begin(at.x, 0f, at.z, yaw);
            k.Shadow(-0.5f, 0.5f, -1.05f, 1.05f, 0.18f, 0.4f);
            k.Box(-0.47f, 0.47f, 0.4f, 0.5f, -1.0f, 1.0f, RoomKit.Steel);
            k.Soft(-0.46f, 0.46f, 0.5f, top, -0.99f, 0.99f, 0.05f, Sheet);
            k.Soft(-0.34f, 0.34f, top - 0.01f, top + 0.07f, -0.95f, -0.6f, 0.035f, RoomKit.White);
            if (!table)
            {
                k.Soft(-0.49f, 0.49f, top - 0.12f, top + 0.03f, 0.42f, 0.97f, 0.025f, Blanket);
                k.Box(-0.485f, 0.485f, top + 0.03f, top + 0.034f, 0.42f, 0.5f, Sheet, false, Faces.Bottom);
            }
            k.Soft(-0.5f, 0.5f, 0.36f, 1.06f, -1.07f, -1.0f, 0.025f, Birch);
            k.Soft(-0.5f, 0.5f, 0.36f, 0.9f, 1.0f, 1.06f, 0.025f, Birch);
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s * 0.5f;
                k.Box(a - 0.012f, a + 0.012f, 0.84f, 0.865f, -0.8f, 0.2f, RoomKit.Chrome);
                k.Box(a - 0.012f, a + 0.012f, 0.72f, 0.74f, -0.8f, 0.2f, RoomKit.Chrome);
                for (int i = 0; i < 4; i++)
                {
                    float z = -0.79f + i * 0.325f;
                    k.Box(a - 0.01f, a + 0.01f, 0.46f, 0.84f, z - 0.01f, z + 0.01f, RoomKit.Chrome, false, Faces.Bottom);
                }
                for (int e = -1; e <= 1; e += 2)
                {
                    k.Box(s * 0.42f - 0.02f, s * 0.42f + 0.02f, 0.1f, 0.4f, e * 0.86f - 0.02f, e * 0.86f + 0.02f, RoomKit.Steel, false, Faces.Bottom | Faces.Top);
                    k.Box(s * 0.42f - 0.025f, s * 0.42f + 0.025f, 0f, 0.12f, e * 0.86f - 0.06f, e * 0.86f + 0.06f, RoomKit.Black, false, Faces.Bottom);
                }
            }
            k.Block(-0.5f, 0.5f, 0f, 0.7f, -1.06f, 1.06f);
            NightTable(k);
            Drip(k, 0.78f, -0.95f);
            k.End();
            float c = Mathf.Cos(yaw * Mathf.Deg2Rad);
            Vector3 middle = new Vector3(at.x, 0f, at.z + 0f * c);
            desks.Add(new DeskSpec { kind = DeskKind.HospitalBed, min = middle + new Vector3(-0.5f, 0f, -1.05f), max = middle + new Vector3(0.5f, 0.95f, 1.05f) });
        }

        private static void NightTable(RoomKit k)
        {
            k.Soft(-1.14f, -0.68f, 0.08f, 0.72f, -1.0f, -0.56f, 0.02f, Birch);
            k.Box(-1.1f, -0.72f, 0.44f, 0.66f, -0.56f, -0.545f, Birch.Shade(1.08f), false, Faces.Back);
            k.Box(-0.96f, -0.86f, 0.56f, 0.575f, -0.545f, -0.53f, RoomKit.Chrome, false, Faces.Back);
            k.Block(-1.14f, -0.68f, 0f, 0.72f, -1f, -0.56f);
            // The monitor: a dark screen with the lines of the heart and the breath.
            k.Box(-0.93f, -0.89f, 0.72f, 0.86f, -0.84f, -0.8f, RoomKit.Black);
            k.Soft(-1.11f, -0.71f, 0.84f, 1.16f, -0.87f, -0.76f, 0.02f, Enamel);
            k.Box(-1.08f, -0.74f, 0.88f, 1.13f, -0.76f, -0.755f, Screen, false, Faces.Back);
            Look green = new Look(96, 226, 120);
            for (int i = 0; i < 9; i++)
            {
                float x = -1.06f + i * 0.034f;
                float y = i % 4 == 2 ? 1.09f : i % 4 == 3 ? 1.03f : 1.05f;
                k.Glow(x, x + 0.03f, y, y + 0.006f, -0.755f, -0.752f, green);
                k.Glow(x, x + 0.03f, 0.95f + (i % 3 == 1 ? 0.012f : 0f), 0.956f + (i % 3 == 1 ? 0.012f : 0f), -0.755f, -0.752f, new Look(98, 190, 236));
            }
        }

        private static void Drip(RoomKit k, float x, float z)
        {
            k.Round(x, 0.03f, z, 0.17f, 0.15f, 0.03f, RoomKit.Chrome, 10);
            k.Post(new Vector3(x, 0.05f, z), 0.012f, 1.85f, RoomKit.Chrome);
            k.Box(x - 0.14f, x + 0.14f, 1.88f, 1.9f, z - 0.01f, z + 0.01f, RoomKit.Chrome);
            k.Soft(x + 0.06f, x + 0.18f, 1.6f, 1.84f, z - 0.025f, z + 0.025f, 0.02f, new Look(206, 226, 232));
            k.Box(x + 0.117f, x + 0.123f, 0.95f, 1.6f, z - 0.003f, z + 0.003f, new Look(220, 232, 236));
        }

        /// <summary>The panel above a bed: a lamp, sockets for air, and the number of the bed.</summary>
        private static void Headwall(RoomKit k, float x, float z, float turn, int number)
        {
            k.Begin(x, 0f, z, turn);
            k.Soft(-0.95f, 0.95f, 2.3f, 2.52f, 0f, 0.09f, 0.02f, Mint);
            k.Glow(-0.8f, 0.8f, 2.29f, 2.3f, 0.02f, 0.07f, new Look(255, 246, 224));
            for (int i = 0; i < 4; i++)
            {
                float a = -0.7f + i * 0.2f;
                k.Box(a - 0.045f, a + 0.045f, 2.35f, 2.44f, 0.09f, 0.105f, i == 0 ? new Look(70, 140, 200) : i == 1 ? new Look(222, 186, 70) : RoomKit.White, false, Faces.Back);
            }
            k.mesh.Text(number.ToString(), new Vector3(0.6f, 2.41f, 0.098f), 0f, new Vector2(0.3f, 0.17f), Ink);
            k.End();
        }

        private static void Curtain(RoomKit k, float x, float wall, float turn, float top)
        {
            k.Begin(x, 0f, wall, turn);
            k.Box(-0.015f, 0.015f, 2.5f, 2.53f, 0f, 2.7f, RoomKit.Chrome);
            k.Box(-0.01f, 0.01f, 2.53f, top, 2.6f, 2.62f, RoomKit.Chrome, false, Faces.Top | Faces.Bottom);
            for (int i = 0; i < 9; i++)
            {
                float z = 0.05f + i * 0.13f;
                float off = i % 2 == 0 ? 0.03f : -0.03f;
                k.Soft(off - 0.03f, off + 0.03f, 0.32f, 2.5f, z, z + 0.15f, 0.025f, i % 2 == 0 ? new Look(132, 190, 186, RoomSkin.Fabric) : new Look(146, 200, 196, RoomSkin.Fabric));
            }
            k.End();
        }

        /// <summary>The ring of the scanner around the head end of a narrow table.</summary>
        private static void Scanner(RoomKit k, List<DeskSpec> desks, Vector3 at, float yaw)
        {
            const float top = HospitalPlaces.BedTop;
            k.Begin(at.x, 0f, at.z, yaw);
            k.Shadow(-0.4f, 0.4f, -1.0f, 1.2f, 0.2f, 0.4f);
            k.Soft(-0.3f, 0.3f, 0f, 0.5f, -0.5f, 1.05f, 0.05f, Enamel);
            k.Box(-0.301f, 0.301f, 0.2f, 0.26f, -0.4f, 0.95f, Teal, false, Faces.Bottom | Faces.Top);
            k.Soft(-0.36f, 0.36f, 0.5f, top - 0.05f, -1.9f, 1.25f, 0.03f, Enamel);
            k.Soft(-0.32f, 0.32f, top - 0.05f, top, -1.85f, 1.2f, 0.025f, new Look(66, 84, 92, RoomSkin.Leather));
            k.Soft(-0.2f, 0.2f, top, top + 0.05f, -0.98f, -0.68f, 0.02f, new Look(196, 210, 212, RoomSkin.Fabric));
            k.Block(-0.36f, 0.36f, 0f, 0.7f, -1.3f, 1.25f);
            Ring(k, 1.04f, -1.95f, -1.2f, 0.46f, 1.0f);
            k.Box(-0.75f, 0.75f, 0f, 0.3f, -1.93f, -1.22f, Enamel);
            k.Block(-1.0f, 1.0f, 0f, 2.05f, -1.95f, -1.2f);
            k.Glow(-0.62f, -0.4f, 1.72f, 1.76f, -1.2f, -1.195f, new Look(96, 220, 160));
            k.Box(0.42f, 0.66f, 1.62f, 1.8f, -1.2f, -1.19f, Screen, false, Faces.Back);
            k.Glow(0.45f, 0.63f, 1.7f, 1.705f, -1.19f, -1.188f, new Look(98, 190, 236));
            k.End();
            desks.Add(new DeskSpec { kind = DeskKind.HospitalBed, min = at + new Vector3(-0.4f, 0f, -1.15f), max = at + new Vector3(0.4f, 0.95f, 1.25f) });
        }

        /// <summary>A thick ring that stands on the floor; its hole is round.</summary>
        private static void Ring(RoomKit k, float y, float z0, float z1, float inner, float outer)
        {
            const int sides = 28;
            CityMesh m = k.mesh;
            Look inside = new Look(196, 212, 216);
            for (int i = 0; i < sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                float b = 2f * Mathf.PI * (i + 1) / sides;
                Vector3 ua = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 ub = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f);
                Vector3 c = new Vector3(0f, y, 0f);
                Vector3 out0 = (ua + ub).normalized;
                k.Use(Enamel);
                float lip = inner + 0.1f;
                for (int s = 0; s < 2; s++)
                {
                    float z = s == 0 ? z0 : z1;
                    float deep = s == 0 ? z0 + 0.09f : z1 - 0.09f;
                    Vector3 to = s == 0 ? Vector3.back : Vector3.forward;
                    k.Use(Enamel);
                    m.Face(At(c, ua, lip, z), At(c, ub, lip, z), At(c, ub, outer - 0.06f, z), At(c, ua, outer - 0.06f, z), to, Enamel.colour);
                    m.Face(At(c, ua, outer - 0.06f, z), At(c, ub, outer - 0.06f, z), At(c, ub, outer, deep), At(c, ua, outer, deep), to + out0, Enamel.colour);
                    k.Use(Teal);
                    m.Face(At(c, ua, inner, deep), At(c, ub, inner, deep), At(c, ub, lip, z), At(c, ua, lip, z), to - out0, Teal.colour);
                }
                k.Use(inside);
                m.Face(At(c, ua, inner, z0 + 0.09f), At(c, ub, inner, z0 + 0.09f), At(c, ub, inner, z1 - 0.09f), At(c, ua, inner, z1 - 0.09f), -out0, inside.colour);
                k.Use(Enamel);
                m.Face(At(c, ua, outer, z0 + 0.09f), At(c, ub, outer, z0 + 0.09f), At(c, ub, outer, z1 - 0.09f), At(c, ua, outer, z1 - 0.09f), out0, Enamel.colour);
            }
        }

        private static Vector3 At(Vector3 centre, Vector3 way, float far, float z)
        {
            return new Vector3(centre.x + way.x * far, centre.y + way.y * far, z);
        }

        /// <summary>White bones on a dark picture: a hand, a leg or ribs.</summary>
        private static void Bones(RoomKit k, float x, float y, int kind)
        {
            Look bone = new Look(196, 214, 222);
            if (kind == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    k.Box(x - 0.13f + i * 0.075f, x - 0.095f + i * 0.075f, y - 0.02f, y + 0.18f + (i == 1 || i == 2 ? 0.05f : 0f), 0.078f, 0.08f, bone, false, Faces.Back);
                }
                k.Box(x - 0.13f, x + 0.13f, y - 0.14f, y - 0.04f, 0.078f, 0.08f, bone.Shade(0.8f), false, Faces.Back);
                return;
            }
            if (kind == 1)
            {
                k.Box(x - 0.035f, x + 0.035f, y - 0.28f, y - 0.02f, 0.078f, 0.08f, bone, false, Faces.Back);
                k.Box(x - 0.02f, x + 0.05f, y + 0.02f, y + 0.28f, 0.078f, 0.08f, bone, false, Faces.Back);
                return;
            }
            k.Box(x - 0.018f, x + 0.018f, y - 0.28f, y + 0.28f, 0.078f, 0.08f, bone, false, Faces.Back);
            for (int i = 0; i < 5; i++)
            {
                k.Box(x - 0.2f, x + 0.2f, y - 0.16f + i * 0.09f, y - 0.135f + i * 0.09f, 0.078f, 0.08f, bone.Shade(0.85f), false, Faces.Back);
            }
        }

        private static void ExamLamp(RoomKit k, float x, float top, float z)
        {
            k.Round(x, top - 0.06f, z, 0.12f, 0.12f, 0.06f, Enamel, 12, false);
            k.Box(x - 0.025f, x + 0.025f, 2.45f, top - 0.05f, z - 0.025f, z + 0.025f, Enamel);
            k.Box(x - 0.55f, x + 0.025f, 2.43f, 2.48f, z - 0.025f, z + 0.025f, Enamel);
            k.Round(x - 0.55f, 2.26f, z, 0.34f, 0.2f, 0.17f, Enamel, 16);
            k.Round(x - 0.55f, 2.255f, z, 0.28f, 0.28f, 0.01f, new Look(255, 250, 232), 14, false, true);
            k.LightFrom(new Vector3(x - 0.55f, 2.1f, z), 0.7f, false);
        }

        /// <summary>A steel table on wheels with bandages, bottles and scissors.</summary>
        private static void Trolley(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Shadow(-0.35f, 0.35f, -0.22f, 0.22f, 0.1f, 0.3f);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int e = -1; e <= 1; e += 2)
                {
                    k.Post(new Vector3(s * 0.33f, 0.04f, e * 0.2f), 0.012f, 0.82f, RoomKit.Chrome);
                }
            }
            k.Box(-0.36f, 0.36f, 0.78f, 0.8f, -0.23f, 0.23f, RoomKit.Steel);
            k.Box(-0.36f, 0.36f, 0.3f, 0.32f, -0.23f, 0.23f, RoomKit.Steel);
            k.Box(-0.3f, -0.02f, 0.8f, 0.815f, -0.16f, 0.16f, Blanket);
            for (int i = 0; i < 4; i++)
            {
                k.Box(-0.27f + i * 0.06f, -0.255f + i * 0.06f, 0.815f, 0.82f, -0.12f, 0.12f - i % 2 * 0.05f, RoomKit.Chrome);
            }
            for (int i = 0; i < 3; i++)
            {
                k.Round(0.08f + i * 0.1f, 0.8f, -0.1f, 0.036f, 0.036f, 0.06f, RoomKit.White, 9);
            }
            k.Bottles(0.12f, 0.8f, 0.1f, 3, 5);
            k.Carton(0f, 0.32f, 0f, 0.4f, 0.16f, 0.28f);
            k.Block(-0.36f, 0.36f, 0f, 0.85f, -0.23f, 0.23f);
            k.End();
        }

        /// <summary>An open cupboard full of boxes and bottles in rows. The back is against a wall.</summary>
        private static void Medicines(RoomKit k, float x, float z, float turn, float width, int seed)
        {
            System.Random random = new System.Random(seed);
            Look[] boxes = { new Look(238, 240, 240), new Look(70, 150, 170), new Look(222, 146, 74), new Look(120, 178, 128), new Look(204, 92, 84), new Look(236, 214, 130) };
            float w = width * 0.5f;
            k.Begin(x, 0f, z, turn);
            k.Shadow(-w, w, 0f, 0.4f, 0.12f);
            k.Box(-w, w, 0f, 2.2f, 0f, 0.03f, Enamel, false, Faces.Back | Faces.Bottom);
            k.Box(-w, -w + 0.03f, 0f, 2.2f, 0.03f, 0.38f, Enamel, false, Faces.Back | Faces.Bottom);
            k.Box(w - 0.03f, w, 0f, 2.2f, 0.03f, 0.38f, Enamel, false, Faces.Back | Faces.Bottom);
            k.Box(-w, w, 2.2f, 2.24f, 0f, 0.4f, Enamel, false, Faces.Back);
            k.Box(-w + 0.03f, w - 0.03f, 0f, 0.5f, 0.03f, 0.37f, Mint, false, Faces.Bottom | Faces.Back);
            k.Box(-0.006f, 0.006f, 0.04f, 0.48f, 0.37f, 0.374f, RoomKit.Steel, false, Faces.Back);
            for (int level = 0; level < 5; level++)
            {
                float y = 0.5f + level * 0.34f;
                k.Box(-w + 0.03f, w - 0.03f, y, y + 0.02f, 0.03f, 0.37f, Enamel);
                float at = -w + 0.07f;
                while (at < w - 0.16f)
                {
                    float wide = 0.05f + (float)random.NextDouble() * 0.08f;
                    float tall = 0.09f + (float)random.NextDouble() * 0.14f;
                    Look look = boxes[random.Next(boxes.Length)];
                    int same = 1 + random.Next(4);
                    for (int i = 0; i < same && at < w - 0.16f; i++)
                    {
                        k.Box(at, at + wide, y + 0.02f, y + 0.02f + tall, 0.14f, 0.32f, look, false, Faces.Bottom | Faces.Back);
                        k.Box(at + 0.008f, at + wide - 0.008f, y + 0.04f + tall * 0.3f, y + 0.04f + tall * 0.5f, 0.32f, 0.322f, RoomKit.White, false, Faces.Back);
                        at += wide + 0.006f;
                    }
                    at += 0.02f;
                }
            }
            k.Block(-w, w, 0f, 2.2f, 0f, 0.4f);
            k.End();
        }

        private static void Wheelchair(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Shadow(-0.3f, 0.3f, -0.3f, 0.35f, 0.12f, 0.35f);
            k.Soft(-0.23f, 0.23f, 0.47f, 0.52f, -0.2f, 0.24f, 0.02f, RoomKit.Black);
            k.Soft(-0.23f, 0.23f, 0.56f, 0.95f, -0.25f, -0.21f, 0.015f, RoomKit.Black);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 0.25f - 0.012f, s * 0.25f + 0.012f, 0.3f, 1.0f, -0.25f, -0.225f, RoomKit.Chrome);
                k.Box(s * 0.25f - 0.012f, s * 0.25f + 0.012f, 0.95f, 0.975f, -0.36f, -0.22f, RoomKit.Black);
                k.Box(s * 0.25f - 0.03f, s * 0.25f + 0.03f, 0.7f, 0.73f, -0.2f, 0.18f, RoomKit.Black);
                k.Box(s * 0.25f - 0.012f, s * 0.25f + 0.012f, 0.3f, 0.7f, 0.16f, 0.185f, RoomKit.Chrome);
                k.Box(s * 0.2f - 0.012f, s * 0.2f + 0.012f, 0.12f, 0.46f, 0.26f, 0.285f, RoomKit.Chrome);
                k.Box(s * 0.13f - 0.09f, s * 0.13f + 0.09f, 0.1f, 0.12f, 0.24f, 0.42f, RoomKit.Black);
                Wheel(k, s * 0.31f, 0.3f, -0.12f, 0.3f);
                Wheel(k, s * 0.24f, 0.09f, 0.22f, 0.09f);
            }
            k.Block(-0.32f, 0.32f, 0f, 0.9f, -0.35f, 0.4f);
            k.End();
        }

        /// <summary>A thin wheel that stands along z, with a grey middle.</summary>
        private static void Wheel(RoomKit k, float x, float y, float z, float radius)
        {
            const int sides = 14;
            CityMesh m = k.mesh;
            for (int i = 0; i < sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                float b = 2f * Mathf.PI * (i + 1) / sides;
                Vector3 ua = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a));
                Vector3 ub = new Vector3(0f, Mathf.Sin(b), Mathf.Cos(b));
                Vector3 c = new Vector3(x, y, z);
                Vector3 w = Vector3.right * 0.014f;
                k.Use(RoomKit.Black);
                m.Face(c + ua * radius - w, c + ub * radius - w, c + ub * radius + w, c + ua * radius + w, ua + ub, RoomKit.Black.colour);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Face(c + ua * radius * 0.86f + w * s, c + ub * radius * 0.86f + w * s, c + ub * radius + w * s, c + ua * radius + w * s, Vector3.right * s, RoomKit.Black.colour);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * i / 4f;
                Vector3 u = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * radius * 0.88f;
                Vector3 side = new Vector3(0f, Mathf.Cos(a), -Mathf.Sin(a)) * 0.006f;
                Vector3 c = new Vector3(x, y, z);
                k.Use(RoomKit.Chrome);
                m.Face(c - u - side, c + u - side, c + u + side, c - u + side, Vector3.right, RoomKit.Chrome.colour);
                m.Face(c - u - side, c + u - side, c + u + side, c - u + side, Vector3.left, RoomKit.Chrome.colour);
            }
        }

        private static void Stretcher(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            k.Shadow(-0.32f, 0.32f, -1f, 1f, 0.12f, 0.35f);
            k.Soft(-0.28f, 0.28f, 0.66f, 0.75f, -0.96f, 0.96f, 0.03f, new Look(232, 126, 40, RoomSkin.Leather));
            k.Soft(-0.22f, 0.22f, 0.75f, 0.81f, -0.92f, -0.64f, 0.025f, RoomKit.White);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 0.3f - 0.015f, s * 0.3f + 0.015f, 0.62f, 0.65f, -1.05f, 1.05f, RoomKit.Chrome);
                k.Box(-0.29f, 0.29f, 0.752f, 0.76f, s * 0.36f - 0.03f, s * 0.36f + 0.03f, RoomKit.Black, false, Faces.Bottom);
                for (int e = -1; e <= 1; e += 2)
                {
                    k.Box(s * 0.24f - 0.014f, s * 0.24f + 0.014f, 0.1f, 0.64f, e * 0.6f - 0.014f, e * 0.6f + 0.014f, RoomKit.Steel);
                    Wheel(k, s * 0.24f, 0.08f, e * 0.6f, 0.08f);
                }
            }
            k.Box(-0.24f, 0.24f, 0.2f, 0.22f, -0.6f, 0.6f, RoomKit.Steel);
            k.Block(-0.3f, 0.3f, 0f, 0.8f, -1f, 1f);
            k.End();
        }

        // ---------------------------------------------------------------- walls

        private static void Cross(RoomKit k, float x, float y, float z, float turn, float size)
        {
            Look green = new Look(48, 150, 98);
            k.Begin(x, y, z, turn);
            float a = size * 0.5f;
            float b = size * 0.17f;
            k.Box(-a, a, -b, b, 0f, 0.02f, green, false, Faces.Back);
            k.Box(-b, b, -a, a, 0f, 0.02f, green, false, Faces.Back);
            k.End();
        }

        private static void Stripe(RoomKit k, float x, float z, float turn, float length, float y)
        {
            k.Begin(x, y, z, turn);
            k.Box(0f, length, 0f, 0.16f, 0f, 0.006f, Teal, false, Faces.Back);
            k.Box(0f, length, 0.19f, 0.22f, 0f, 0.006f, Mint, false, Faces.Back);
            k.End();
        }

        private static void Sign(CityMesh m, string text, float x, float z, float turn)
        {
            m.Text(text, new Vector3(x, 2.34f, z + (turn > 90f ? -0.012f : 0.012f)), turn, new Vector2(1.5f, 0.2f), Ink);
        }

        /// <summary>Wooden rails between pairs of places along a wall of the corridor.</summary>
        private static void Rails(RoomKit k, float[] pairs, float z, float turn)
        {
            float side = turn > 90f ? -1f : 1f;
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                float a = pairs[i];
                float b = pairs[i + 1];
                if (b - a < 0.5f)
                {
                    continue;
                }
                float near = Mathf.Min(z + side * 0.05f, z + side * 0.09f);
                k.Box(a, b, 0.88f, 0.98f, near, near + 0.04f, Birch);
                float strip = Mathf.Min(z, z + side * 0.006f);
                k.Box(a, b, 0.2f, 0.86f, strip, strip + 0.006f, Mint, false, Faces.Bottom);
                for (float x = a + 0.2f; x < b; x += 1.1f)
                {
                    float post = Mathf.Min(z, z + side * 0.06f);
                    k.Box(x - 0.015f, x + 0.015f, 0.91f, 0.95f, post, post + 0.06f, RoomKit.Chrome, false, Faces.Back | Faces.Front);
                }
            }
        }
    }
}
