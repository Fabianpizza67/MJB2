using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The apartment block: three storeys, a stairwell in the middle and on every storey 24 tiny apartments along a corridor (101 to 124, 201 to
    /// 224, 301 to 324). Every apartment is the same cramped, worn room; what is private is the lock on its door. Any thread.
    /// </summary>
    public static class FlatRooms
    {
        public const int PerWing = 6;
        private const float BedX = 0.48f;
        private const float BedFromWall = 1.05f;
        public const int PerFloor = PerWing * 4;
        public const float StairHalf = 2.2f;
        private const float CorridorHalf = 0.9f;
        private const float WallThin = 0.1f;
        private const float In = HomeBuilder.Wall + 0.012f;

        private static readonly Color32 Lino = new Color32(126, 128, 112, 0);
        private static readonly Color32 Stained = new Color32(196, 186, 156, 0);
        private static readonly Color32 Corridor = new Color32(178, 184, 168, 0);
        private static readonly Color32 Damp = new Color32(136, 124, 88, 0);
        private static readonly Color32 Crack = new Color32(84, 76, 62, 0);

        private static float Pitch(IslandBuilding b)
        {
            return (b.width * 0.5f - In - StairHalf) / PerWing;
        }

        private static float Middle(IslandBuilding b)
        {
            return -b.depth * 0.5f;
        }

        /// <summary>Where an apartment is: storey, wing (-1 west, 1 east), side (1 front, -1 back) and place in the row.</summary>
        private static void Locate(int number, out int floor, out int wing, out int side, out int place)
        {
            int n = number % 100 - 1;
            floor = number / 100 - 1;
            wing = n < PerWing * 2 ? -1 : 1;
            side = n / PerWing % 2 == 0 ? 1 : -1;
            place = n % PerWing;
        }

        private static float CentreX(IslandBuilding b, int wing, int place)
        {
            return wing * (StairHalf + (place + 0.5f) * Pitch(b));
        }

        public static void Doors(IslandBuilding b, List<DoorSpec> list)
        {
            for (int f = 0; f < b.floors; f++)
            {
                for (int n = 1; n <= PerFloor; n++)
                {
                    int number = (f + 1) * 100 + n;
                    Locate(number, out _, out int wing, out int side, out int place);
                    float x = CentreX(b, wing, place) + Pitch(b) * 0.5f - 0.72f;
                    list.Add(new DoorSpec
                    {
                        kind = DoorKind.Flat, building = b, part = f * 3 + (wing < 0 ? 1 : 2), flat = number,
                        local = new Vector3(x, f * b.floorHeight, Middle(b) + side * (CorridorHalf + WallThin * 0.5f)), turn = side > 0 ? 180f : 0f,
                        width = DoorPlan.FlatDoorWidth, height = 2.05f
                    });
                }
            }
        }

        /// <summary>The inside of an apartment in the building's space (walls not included).</summary>
        public static Bounds Inside(IslandBuilding b, int number)
        {
            Locate(number, out int floor, out int wing, out int side, out int place);
            float half = Pitch(b) * 0.5f - WallThin * 0.5f;
            float x = CentreX(b, wing, place);
            float near = Middle(b) + side * (CorridorHalf + WallThin);
            float far = side > 0 ? -In : -b.depth + In;
            float y = floor * b.floorHeight;
            Bounds bounds = new Bounds();
            bounds.SetMinMax(new Vector3(x - half, y, Mathf.Min(near, far)), new Vector3(x + half, y + b.floorHeight - 0.25f, Mathf.Max(near, far)));
            return bounds;
        }

        /// <summary>Which apartment a point in the world is in, or 0.</summary>
        public static int At(Vector3 world)
        {
            IslandBuilding b = IslandData.Current.Find("flats");
            if (b == null)
            {
                return 0;
            }
            Vector3 p = b.Local(world + Vector3.up * 0.3f);
            if (p.x < -b.width * 0.5f || p.x > b.width * 0.5f || p.z > 0f || p.z < -b.depth || p.y < 0f || Mathf.Abs(p.x) < StairHalf)
            {
                return 0;
            }
            int floor = Mathf.FloorToInt(p.y / b.floorHeight);
            if (floor >= b.floors)
            {
                return 0;
            }
            int wing = p.x < 0f ? 0 : 1;
            int side = p.z > Middle(b) ? 0 : 1;
            int place = Mathf.Clamp(Mathf.FloorToInt((Mathf.Abs(p.x) - StairHalf) / Pitch(b)), 0, PerWing - 1);
            int number = (floor + 1) * 100 + wing * PerWing * 2 + side * PerWing + place + 1;
            return Inside(b, number).Contains(p) ? number : 0;
        }

        /// <summary>Where the owner stands next to the bed, and which way they look.</summary>
        public static bool BedSpot(int number, out Vector3 position, out float yaw)
        {
            position = Vector3.zero;
            yaw = 0f;
            IslandBuilding b = IslandData.Current.Find("flats");
            if (b == null || DoorPlan.Flat(number) == null)
            {
                return false;
            }
            Locate(number, out _, out _, out int side, out _);
            Bounds room = Inside(b, number);
            Vector3 local = new Vector3(room.center.x + 0.1f, room.min.y + 0.05f, side > 0 ? room.max.z - 1.9f : room.min.z + 1.9f);
            position = b.World(local);
            yaw = b.yaw + (side > 0 ? 180f : 0f);
            return true;
        }

        /// <summary>The middle of the window of an apartment.</summary>
        public static bool WindowAt(int number, out Vector3 position)
        {
            position = Vector3.zero;
            IslandBuilding b = IslandData.Current.Find("flats");
            if (b == null || DoorPlan.Flat(number) == null)
            {
                return false;
            }
            Locate(number, out _, out _, out int side, out _);
            Bounds room = Inside(b, number);
            position = b.World(new Vector3(room.center.x + 0.2f, room.min.y + 1.5f, side > 0 ? room.max.z : room.min.z));
            return true;
        }

        /// <summary>The feet of somebody who lies in the bed (lying on the back), and the way their feet point.</summary>
        public static bool InBed(int number, out Vector3 position, out float yaw)
        {
            position = Vector3.zero;
            yaw = 0f;
            IslandBuilding b = IslandData.Current.Find("flats");
            if (b == null || DoorPlan.Flat(number) == null)
            {
                return false;
            }
            Locate(number, out _, out _, out int side, out _);
            Bounds room = Inside(b, number);
            float middle = (side > 0 ? room.max.z : room.min.z) - side * BedFromWall;
            position = b.World(new Vector3(room.min.x + BedX, room.min.y + 0.68f, middle - side * 0.85f));
            yaw = b.yaw + (side > 0 ? 180f : 0f);
            return true;
        }

        public static void Build(CityMesh m, IslandBuilding b, int part, List<DeskSpec> desks)
        {
            int floor = part / 3;
            int wing = part % 3 == 0 ? 0 : part % 3 == 1 ? -1 : 1;
            if (wing == 0)
            {
                Stairwell(m, b, floor);
            }
            else
            {
                Wing(m, b, floor, wing, desks);
            }
        }

        private static void Stairwell(CityMesh m, IslandBuilding b, int floor)
        {
            RoomKit k = new RoomKit(m, b, 0.42f);
            float y = floor * b.floorHeight;
            float top = y + b.floorHeight - 0.25f;
            float back = -b.depth + In;
            float mid = Middle(b);
            k.LightFrom(new Vector3(0f, top - 0.2f, -3f), 0.7f);
            k.LightFrom(new Vector3(0f, top - 0.2f, -9.5f), 0.7f);
            const float w = StairHalf;
            // The hole for the stairs is behind the corridor; the flight goes up along the back.
            const float flight = 4.2f;
            float z0 = mid - CorridorHalf - 0.2f;
            float z1 = z0 - flight;
            bool last = floor == b.floors - 1;
            m.Kind = SurfaceKind.Room;
            FloorPiece(k, -w, w, floor == 0 ? back : mid - CorridorHalf - 0.2f, -In, y, floor > 0);
            if (floor > 0)
            {
                // Next to the hole, and the landing where the flight arrives.
                FloorPiece(k, 0.1f, w, back, z0, y, true);
                FloorPiece(k, -w, 0.1f, back, z1, y, true);
                Rail(k, 0.1f, y, z1, z0);
            }
            if (last)
            {
                k.Box(-w, w, top, top + 0.02f, back, -In, RoomKit.White, false, Faces.Top | Faces.Sides);
            }
            else
            {
                k.Box(-w, w, top, top + 0.25f, z0, -In, RoomKit.White, false, Faces.Top);
                k.Box(0.1f, w, top, top + 0.25f, back, z0, RoomKit.White, false, Faces.Top);
                k.Box(-w, 0.1f, top, top + 0.25f, back, z1, RoomKit.White, false, Faces.Top);
                k.Stairs(-w + 0.15f, 0.0f, z0, y, z1, y + b.floorHeight, new Color32(140, 136, 124, 0));
            }
            // Walls: the back, the front, and the sides except at the corridor.
            m.Kind = SurfaceKind.Room;
            float high = y + b.floorHeight;
            m.Face(new Vector3(-w, y, back), new Vector3(w, y, back), new Vector3(w, high, back), new Vector3(-w, high, back), Vector3.forward, Stained);
            if (floor == 0)
            {
                k.FrontInside(-w, w, y, high, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, Stained);
            }
            else
            {
                m.Face(new Vector3(-w, y, -In), new Vector3(w, y, -In), new Vector3(w, high, -In), new Vector3(-w, high, -In), Vector3.back, Stained);
                k.Window(0f, y + 0.9f, -In, 1.3f, 1.2f, false, -1f, false);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * w - 0.05f, s * w + 0.05f, y, high, mid + CorridorHalf, -In, Stained, true, Faces.Top | Faces.Bottom);
                k.Box(s * w - 0.05f, s * w + 0.05f, y, high, back, mid - CorridorHalf, Stained, true, Faces.Top | Faces.Bottom);
                k.Box(s * w - 0.05f, s * w + 0.05f, y + 2.2f, high, mid - CorridorHalf, mid + CorridorHalf, Stained, true, Faces.Top);
            }
            k.Panel(0f, top, -3f, 1.2f, 0.18f);
            int first = (floor + 1) * 100;
            m.Text((first + 1) + " - " + (first + PerWing * 2), new Vector3(-w + 0.06f, y + 1.9f, mid + CorridorHalf + 0.7f), 90f, new Vector2(1.0f, 0.2f), new Color32(50, 54, 60, 255));
            m.Text((first + PerWing * 2 + 1) + " - " + (first + PerFloor), new Vector3(w - 0.06f, y + 1.9f, mid + CorridorHalf + 0.7f), 270f, new Vector2(1.0f, 0.2f), new Color32(50, 54, 60, 255));
            if (floor == 0)
            {
                // The letter boxes.
                for (int i = 0; i < 24; i++)
                {
                    float bx = w - 0.16f;
                    float by = 0.75f + i / 6 * 0.28f;
                    float bz = -0.9f - i % 6 * 0.36f;
                    k.Box(bx, bx + 0.1f, by, by + 0.24f, bz - 0.32f, bz, RoomKit.Steel, false, Faces.Right);
                    k.Box(bx - 0.005f, bx, by + 0.15f, by + 0.17f, bz - 0.26f, bz - 0.06f, RoomKit.Black);
                }
            }
        }

        private static void FloorPiece(RoomKit k, float x0, float x1, float z0, float z1, float y, bool solid)
        {
            k.Box(x0, x1, y - 0.0f, y + 0.012f, z0, z1, Lino, false, Faces.Bottom | Faces.Sides);
            if (solid)
            {
                k.mesh.Solid(new Vector3(x0, y - 0.25f, z0), new Vector3(x1, y, z1));
            }
        }

        private static void Rail(RoomKit k, float x, float y, float z0, float z1)
        {
            k.Box(x - 0.02f, x + 0.03f, y + 0.95f, y + 1.0f, z0, z1, RoomKit.Black);
            for (float z = z0; z <= z1; z += 0.35f)
            {
                k.Box(x - 0.01f, x + 0.01f, y, y + 0.95f, z - 0.01f, z + 0.01f, RoomKit.Black, false, Faces.Top | Faces.Bottom);
            }
            k.mesh.Solid(new Vector3(x - 0.03f, y, z0), new Vector3(x + 0.03f, y + 1.0f, z1));
        }

        private static void Wing(CityMesh m, IslandBuilding b, int floor, int wing, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.36f);
            float y = floor * b.floorHeight;
            float top = y + b.floorHeight - 0.25f;
            float mid = Middle(b);
            float pitch = Pitch(b);
            float a = wing < 0 ? -b.width * 0.5f + In : StairHalf;
            float c = wing < 0 ? -StairHalf : b.width * 0.5f - In;
            // The corridor lamps, then one bare lamp in every room.
            for (int i = 0; i < 3; i++)
            {
                k.LightFrom(new Vector3(Mathf.Lerp(a, c, (i + 0.5f) / 3f), top - 0.15f, mid), 0.62f, i == 1);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                for (int p = 0; p < PerWing; p++)
                {
                    k.LightFrom(new Vector3(CentreX(b, wing, p), top - 0.35f, s > 0 ? -2.6f : -b.depth + 2.6f), 0.5f, false);
                }
            }
            k.Surface = SurfaceKind.Room;
            k.Room(a, c, mid - CorridorHalf, mid + CorridorHalf, y, top, Lino, Corridor, RoomKit.White, false, wing < 0, wing > 0, false, false);
            m.Solid(new Vector3(a, y - 0.25f, -b.depth + In), new Vector3(c, y, -In));
            for (int i = 0; i < 3; i++)
            {
                k.Panel(Mathf.Lerp(a, c, (i + 0.5f) / 3f), top, mid, 0.18f, 1.2f);
            }
            // A bucket under the leak, and a bike that somebody took upstairs.
            m.Kind = SurfaceKind.Room;
            m.Post(new Vector3(Mathf.Lerp(a, c, 0.68f), y, mid - 0.6f), 0.16f, 0.3f, new Color32(70, 110, 150, 0), 7, false);
            Color32 white = new Color32(255, 255, 255, 255);
            for (int s = -1; s <= 1; s += 2)
            {
                float wallZ = mid + s * (CorridorHalf + WallThin * 0.5f);
                float[] doors = new float[PerWing];
                for (int p = 0; p < PerWing; p++)
                {
                    int at = wing < 0 ? PerWing - 1 - p : p;
                    doors[p] = CentreX(b, wing, at) + pitch * 0.5f - 0.72f;
                }
                k.WallAlongX(a, c, y, top, wallZ, WallThin, Corridor, DoorPlan.FlatDoorWidth, 2.05f, doors);
                for (int p = 0; p < PerWing; p++)
                {
                    int number = (floor + 1) * 100 + (wing < 0 ? 0 : PerWing * 2) + (s > 0 ? 0 : PerWing) + p + 1;
                    float x = CentreX(b, wing, p);
                    if (p > 0)
                    {
                        float wx = wing * (StairHalf + p * pitch);
                        float z0 = s > 0 ? mid + CorridorHalf + WallThin : -b.depth + In;
                        float z1 = s > 0 ? -In : mid - CorridorHalf - WallThin;
                        k.Surface = SurfaceKind.TiredRoom;
                        k.Box(wx - WallThin * 0.5f, wx + WallThin * 0.5f, y, top, z0, z1, Stained, true, Faces.Top | Faces.Bottom);
                    }
                    Room(k, b, number, x, y, top, s, desks);
                    k.Surface = SurfaceKind.Room;
                    // Number and bell next to the door.
                    float px = x + pitch * 0.5f - 0.72f - DoorPlan.FlatDoorWidth * 0.5f - 0.2f;
                    float pz = wallZ - s * (WallThin * 0.5f);
                    k.Box(px - 0.1f, px + 0.1f, y + 1.55f, y + 1.7f, Mathf.Min(pz, pz - s * 0.015f), Mathf.Max(pz, pz - s * 0.015f), new Color32(26, 62, 128, 0));
                    m.Text(number.ToString(), new Vector3(px, y + 1.625f, pz - s * 0.02f), s > 0 ? 180f : 0f, new Vector2(0.18f, 0.12f), white);
                    k.Box(px - 0.03f, px + 0.03f, y + 1.2f, y + 1.29f, Mathf.Min(pz, pz - s * 0.02f), Mathf.Max(pz, pz - s * 0.02f), RoomKit.White);
                }
            }
        }

        /// <summary>One apartment: bed, table, chair, a kitchen corner, a window that rattles, and nothing else.</summary>
        private static void Room(RoomKit k, IslandBuilding b, int number, float x, float y, float top, int side, List<DeskSpec> desks)
        {
            CityMesh m = k.mesh;
            System.Random random = new System.Random(number * 31 + 7);
            Bounds r = Inside(b, number);
            float x0 = r.min.x;
            float x1 = r.max.x;
            float near = side > 0 ? r.min.z : r.max.z;
            float far = side > 0 ? r.max.z : r.min.z;
            k.Surface = SurfaceKind.TiredRoom;
            m.Kind = k.Surface;
            // Only the faces that are not walls already: floor, ceiling, the outer wall.
            k.Room(x0 - 0.001f, x1 + 0.001f, r.min.z, r.max.z, y, top, new Color32(118, 104, 84, 0), Stained, new Color32(206, 198, 172, 0), false, false, false, side < 0, side > 0);
            if (Mathf.Abs(x) > b.width * 0.5f - Pitch(b))
            {
                float wx = x > 0f ? x1 : x0;
                m.Face(new Vector3(wx, y, r.min.z), new Vector3(wx, y, r.max.z), new Vector3(wx, top, r.max.z), new Vector3(wx, top, r.min.z), x > 0f ? Vector3.left : Vector3.right, Stained);
            }
            float lampZ = side > 0 ? -2.6f : -b.depth + 2.6f;
            k.Pendant(x, top, lampZ, 0.25f, new Color32(150, 140, 110, 0));
            // The bed under the window in the corner away from the door.
            float bedZ = far - side * BedFromWall;
            Color32 blanket = random.Next(2) == 0 ? new Color32(96, 112, 140, 0) : new Color32(140, 104, 84, 0);
            k.Bed(x0 + BedX, y, bedZ, 0.86f, 1.96f, blanket, side);
            desks.Add(new DeskSpec { kind = DeskKind.FlatInside, flat = number, min = new Vector3(x0 + 0.05f, y, Mathf.Min(bedZ - 0.98f, bedZ + 0.98f)), max = new Vector3(x0 + 0.91f, y + 0.5f, Mathf.Max(bedZ - 0.98f, bedZ + 0.98f)) });
            k.Window(x + 0.2f, y + 0.95f, far, 1.1f, 1.1f, false, -side, false);
            // Table and chair on the other side.
            float tableZ = near + side * 2.35f;
            k.Table(x1 - 0.38f, y, tableZ, 0.7f, 0.6f, 0.74f, new Color32(150, 116, 80, 0));
            k.Chair(x1 - 0.42f, y, tableZ + side * 0.62f, 0, -side, new Color32(112, 78, 54, 0));
            k.Box(x1 - 0.5f, x1 - 0.42f, y + 0.74f, y + 0.84f, tableZ - 0.04f, tableZ + 0.04f, new Color32(190, 70, 60, 0));
            // The kitchen corner: one hob, a sink, a small fridge.
            float ka = near + side * 0.2f;
            float kb = near + side * 1.6f;
            float z0 = Mathf.Min(ka, kb);
            float z1 = Mathf.Max(ka, kb);
            k.Box(x0, x0 + 0.52f, y, y + 0.86f, z0, z1, new Color32(214, 208, 190, 0), true, Faces.Bottom | Faces.Left);
            k.Box(x0, x0 + 0.54f, y + 0.86f, y + 0.9f, z0, z1, new Color32(120, 116, 108, 0));
            k.Box(x0 + 0.12f, x0 + 0.42f, y + 0.9f, y + 0.915f, z0 + 0.12f, z0 + 0.46f, RoomKit.Steel);
            k.Box(x0 + 0.12f, x0 + 0.42f, y + 0.9f, y + 0.93f, z1 - 0.5f, z1 - 0.14f, RoomKit.Black);
            k.Box(x0, x0 + 0.3f, y + 1.45f, y + 1.95f, z0, z0 + 0.8f, new Color32(206, 200, 180, 0));
            // Damp in a corner, cracks, a peeling patch, a loose cable.
            float dampX = random.Next(2) == 0 ? x0 + 0.5f : x1 - 0.6f;
            float inward = -side;
            float fz = far + inward * 0.004f;
            Vector3 look = new Vector3(0f, 0f, inward);
            m.Face(new Vector3(dampX - 0.35f, top - 0.75f, fz), new Vector3(dampX + 0.2f, top - 0.5f, fz), new Vector3(dampX + 0.42f, top, fz), new Vector3(dampX - 0.42f, top, fz), look, Damp);
            float cx = x + ((float)random.NextDouble() - 0.5f) * 1.4f;
            float cy = top;
            for (int i = 0; i < 5; i++)
            {
                float nx = cx + ((float)random.NextDouble() - 0.5f) * 0.3f;
                m.Face(new Vector3(cx - 0.012f, cy, fz + inward * 0.002f), new Vector3(cx + 0.012f, cy, fz + inward * 0.002f), new Vector3(nx + 0.012f, cy - 0.22f, fz + inward * 0.002f), new Vector3(nx - 0.012f, cy - 0.22f, fz + inward * 0.002f), look, Crack);
                cx = nx;
                cy -= 0.22f;
            }
            float ceilingY = top - 0.004f;
            m.Face(new Vector3(x - 0.5f, ceilingY, lampZ - 0.6f), new Vector3(x + 0.35f, ceilingY, lampZ - 0.75f), new Vector3(x + 0.5f, ceilingY, lampZ - 0.1f), new Vector3(x - 0.4f, ceilingY, lampZ - 0.05f), Vector3.down, Damp);
            k.Box(x1 - 0.02f, x1, y + 0.3f, top, near + side * 1.1f - 0.01f, near + side * 1.1f + 0.01f, RoomKit.Black);
        }
    }
}
