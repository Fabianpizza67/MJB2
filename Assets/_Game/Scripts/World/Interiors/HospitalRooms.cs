using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The hospital, three floors that are each made as one part. Ground floor: hall, pharmacy, plaster room, emergency room, X-ray, scan, lockers and store.
    /// First floor: intensive care, two operating rooms, recovery, laboratory. Second floor: patient rooms, staff room, the office of the chief.
    /// This file: the walls, windows and corridors. The rooms are in the other files, the ways through the walls in <see cref="HospitalPlan"/>. Any thread.
    /// </summary>
    public static partial class HospitalRooms
    {
        private const float In = HomeBuilder.Wall + 0.012f;
        private const float Thin = 0.14f;

        /// <summary>From the middle of a wall to its face.</summary>
        private const float T = 0.07f;
        private const float Front = HospitalPlaces.HallZ + T;
        private const float Behind = HospitalPlaces.BackZ - T;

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
        private static readonly Look Blue = new Look(66, 124, 178);
        private static readonly Look Orange = new Look(222, 134, 58);
        private static readonly Look Red = new Look(196, 58, 52);
        private static readonly Color32 Ink = new Color32(28, 66, 74, 255);
        private static readonly Color32 Light = new Color32(255, 252, 244, 255);

        /// <summary>On the inner side of a staff door: that always lets somebody out.</summary>
        public static bool BehindDoor(DoorSpec door, Vector3 world)
        {
            float z = door.building.Local(world).z;
            return door.turn > 90f ? z > door.local.z : z < door.local.z;
        }

        // Where the walls between the rooms stand, for each floor: at the street and at the back.
        private static readonly float[][] FrontWalls = { new[] { -14.8f, -7.6f, 7.6f }, new[] { -7.6f, 7.6f }, new[] { -14.8f, -7.6f, 0f, 7.6f, 14.8f } };
        private static readonly float[][] BackWalls = { new[] { -13f, -3.4f, 5.8f, 13f }, new[] { -12f, -3.4f, 5.8f, 14f }, new[] { -12f, -3.4f, 5.8f, 14f } };

        private static readonly float[] RoomLamps =
        {
            -18.4f, -2.8f, -18.4f, -6.6f, -11.2f, -2.8f, -11.2f, -6.6f, -3.8f, -3f, -3.8f, -6.8f, 3.8f, -3f, 3.8f, -6.8f, 11.2f, -2.8f, 11.2f, -6.6f, 18.4f, -2.8f, 18.4f, -6.6f,
            -18f, -10.5f, -12f, -10.5f, -6f, -10.5f, 0f, -10.5f, 6f, -10.5f, 12f, -10.5f, 18f, -10.5f,
            -17.5f, -14.6f, -17.5f, -19f, -17.5f, -23.4f, -8f, -14.6f, -8f, -19f, -8f, -23.4f, -0.2f, -13.4f, 2.6f, -17.2f, 2.6f, -22.6f, -2.2f, -23f,
            9.8f, -14.6f, 9.8f, -18.6f, 9.8f, -23.4f, 17.8f, -14.6f, 17.8f, -18.6f, 17.8f, -23.4f
        };

        public static void Build(CityMesh m, IslandBuilding b, int floor, List<DeskSpec> desks)
        {
            m.Raise = floor * b.floorHeight;
            int firstDesk = desks.Count;
            RoomKit k = new RoomKit(m, b, 0.56f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            float top = TownBuilder.RoomHeight(b);
            for (int i = 0; i < RoomLamps.Length; i += 2)
            {
                k.LightFrom(new Vector3(RoomLamps[i], top - 0.5f, RoomLamps[i + 1]), 1.1f);
            }
            Rect hole = Rect.MinMaxRect(HospitalPlaces.StairLeft, HospitalPlaces.StairHead, HospitalPlaces.StairRight, HospitalPlaces.StairFoot);
            k.Room(-half, half, back, -In, 0f, top, Floor, Wall, Ceiling, false, front: floor > 0, floorHole: floor > 0 ? hole : (Rect?)null, ceilingHole: floor < b.floors - 1 ? hole : (Rect?)null);
            if (floor == 0)
            {
                k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, Wall);
            }
            for (int i = 0; i < RoomLamps.Length; i += 2)
            {
                k.Panel(RoomLamps[i], top, RoomLamps[i + 1], 0.6f, 1.2f);
            }
            CorridorWall(k, floor, true, half, top);
            CorridorWall(k, floor, false, half, top);
            for (int i = 0; i < FrontWalls[floor].Length; i++)
            {
                float x = FrontWalls[floor][i];
                if (floor == 0 && i == 1)
                {
                    k.WallAlongZ(HospitalPlaces.HallZ, -In, 0f, top, x, Thin, Wall, 1.9f, 2.3f, PharmacyDoorZ);
                }
                else
                {
                    k.WallAlongZ(HospitalPlaces.HallZ, -In, 0f, top, x, Thin, Wall, 1f, 2.1f);
                }
            }
            for (int i = 0; i < BackWalls[floor].Length; i++)
            {
                k.WallAlongZ(back, HospitalPlaces.BackZ, 0f, top, BackWalls[floor][i], Thin, Wall, 1f, 2.1f);
            }
            Windows(k, b, floor, half, back);
            Core(k, desks, floor, back, top, b.floorHeight);
            Corridor(k, floor, half, top);
            switch (floor)
            {
                case 0: Ground(k, desks, half, back, top); break;
                case 1: First(k, desks, half, back, top); break;
                default: Second(k, desks, half, back, top); break;
            }
            for (int i = firstDesk; i < desks.Count; i++)
            {
                DeskSpec d = desks[i];
                d.min.y += m.Raise;
                d.max.y += m.Raise;
                desks[i] = d;
            }
            m.Raise = 0f;
        }

        private static void CorridorWall(RoomKit k, int floor, bool front, float half, float top)
        {
            List<HospitalWay> ways = HospitalPlan.Along(floor, front);
            float z = front ? HospitalPlaces.HallZ : HospitalPlaces.BackZ;
            float from = -half;
            for (int i = 0; i < ways.Count; i++)
            {
                // Every way has its own width, so the wall is made in pieces that meet halfway between two of them.
                float to = i + 1 < ways.Count ? (ways[i].x + ways[i].width * 0.5f + ways[i + 1].x - ways[i + 1].width * 0.5f) * 0.5f : half;
                k.WallAlongX(from, to, 0f, top, z, Thin, Wall, ways[i].width, ways[i].open ? 2.5f : HospitalPlan.DoorHigh, ways[i].x);
                from = to;
            }
        }

        private static void Windows(RoomKit k, IslandBuilding b, int floor, float half, float back)
        {
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / 2.6f));
            for (int c = 0; c < columns; c++)
            {
                float x = -b.width * 0.5f + (c + 0.5f) * b.width / columns;
                if (Mathf.Abs(x) > half - 0.9f)
                {
                    continue;
                }
                if ((floor > 0 || Mathf.Abs(x - b.door) > DoorPlan.EntranceWidth(b) * 0.5f + 0.9f) && Clear(FrontWalls[floor], x))
                {
                    k.Window(x, 0.9f, -In, 1.3f, 1.4f, false, -1f, false, null, true);
                }
                // No daylight in the X-ray, the scan and the operating rooms, and none behind the screen of the meeting room.
                bool dark = floor == 0 && x < HospitalPlaces.CoreLeft || floor == 1 && x > HospitalPlaces.CoreRight || floor == 2 && Mathf.Abs(x - 9.9f) < 2.3f;
                if (!dark && Clear(BackWalls[floor], x) && (floor > 0 || x < HospitalPlaces.CoreRight))
                {
                    k.Window(x, 0.95f, back, 1.1f, 1.25f, false, 1f, false, null, true);
                }
            }
        }

        private static bool Clear(float[] walls, float x)
        {
            for (int i = 0; i < walls.Length; i++)
            {
                if (Mathf.Abs(x - walls[i]) < 0.8f)
                {
                    return false;
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- the corridors

        private static void Corridor(RoomKit k, int floor, float half, float top)
        {
            CityMesh m = k.mesh;
            const float front = HospitalPlaces.HallZ - T;
            const float behind = HospitalPlaces.BackZ + T;
            for (int side = 0; side < 2; side++)
            {
                List<HospitalWay> ways = HospitalPlan.Along(floor, side == 0);
                float[] free = new float[ways.Count * 2 + 2];
                free[0] = -half + 0.4f;
                for (int i = 0; i < ways.Count; i++)
                {
                    float w = ways[i].width * 0.5f + 0.3f;
                    free[i * 2 + 1] = ways[i].x - w;
                    free[i * 2 + 2] = ways[i].x + w;
                    if (ways[i].sign != null)
                    {
                        Sign(m, ways[i].sign, ways[i].x, side == 0 ? front : behind, side == 0 ? 180f : 0f, ways[i].open ? 2.75f : 2.36f);
                    }
                }
                free[free.Length - 1] = half - 0.4f;
                Rails(k, free, side == 0 ? front : behind, side == 0 ? 180f : 0f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.PictureAt(s * half, 1.75f, -10.5f, s < 0 ? 90f : 270f, 1.7f, 1.1f, floor == 1 ? new Look(66, 108, 146) : new Look(84, 136, 112), new Look(188, 214, 226));
                k.Plant(s * (half - 0.45f), 0f, -9.6f, 1.2f);
            }
            k.Extinguisher(8.4f, front, 180f);
            // A line on the floor in the colour of the storey, from the lifts to both ends.
            Look line = floor == 0 ? Teal : floor == 1 ? Blue : Orange;
            k.FloorLine(-half + 1f, half - 1f, -10.55f, -10.45f, line);
            // Left and right: what is on this floor.
            string[] left = { "Gipskamer - R\u00F6ntgen - Scan", "Intensive care - Lab", "Kamers 201-203 - Dagkamer" };
            string[] right = { "Spoedeisende hulp", "Operatiekamers", "Personeel - Directie" };
            k.HangingSign(-7.4f, top, -10.5f, 90f, 2.6f, left[floor], line);
            k.HangingSign(7.9f, top, -10.5f, 270f, 2.6f, right[floor], line);
            if (floor == 0)
            {
                Wheelchair(k, 14.8f, -11.35f, 90f);
                Stretcher(k, -11.4f, -9.62f, 90f);
            }
            else if (floor == 1)
            {
                Stretcher(k, 13.9f, -11.4f, 90f);
                Drip(k, -13.0f, -11.65f);
                k.Bench(-10.6f, 0f, front, 180f, 1.8f, Birch);
            }
            else
            {
                Trolley(k, -14.6f, -9.4f, 0f);
                Wheelchair(k, 13.8f, -11.35f, 90f);
                k.PinBoard(-12.4f, 1.3f, behind, 0f, 1.6f, 0.9f, 6);
            }
        }
    }
}
