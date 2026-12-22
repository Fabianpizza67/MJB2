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

        private static readonly Look Lino = new Look(134, 134, 116, RoomSkin.Stone);
        private static readonly Look Stained = new Look(200, 188, 156, RoomSkin.Plaster);
        private static readonly Look OldWalls = new Look(206, 190, 150, RoomSkin.OldPaper);
        private static readonly Look Corridor = new Look(182, 188, 170, RoomSkin.Plaster);
        private static readonly Look Damp = new Look(136, 122, 86, RoomSkin.Plaster);
        private static readonly Look Crack = new Look(84, 76, 62);
        private static readonly Look OldTrim = new Look(190, 180, 156);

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
            k.Trim = OldTrim;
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
                k.Rail(0.1f, y, z1, z0);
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
                k.Stairs(-w + 0.15f, 0.0f, z0, y, z1, y + b.floorHeight, new Look(150, 146, 134, RoomSkin.Stone), true);
            }
            // Walls: the back, the front, and the sides except at the corridor.
            k.Use(Stained);
            float high = y + b.floorHeight;
            m.Face(new Vector3(-w, y, back), new Vector3(w, y, back), new Vector3(w, high, back), new Vector3(-w, high, back), Vector3.forward, Stained.colour);
            if (floor == 0)
            {
                k.FrontInside(-w, w, y, high, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, Stained);
            }
            else
            {
                k.Use(Stained);
                m.Face(new Vector3(-w, y, -In), new Vector3(w, y, -In), new Vector3(w, high, -In), new Vector3(-w, high, -In), Vector3.back, Stained.colour);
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
            // A green band on the lower wall, worn off in places, a radiator that is cold and a note nobody read.
            Look band = new Look(104, 124, 104, RoomSkin.OldPaper);
            for (int s = -1; s <= 1; s += 2)
            {
                float wall = s * (w - 0.05f);
                k.Box(Mathf.Min(wall, wall - s * 0.008f), Mathf.Max(wall, wall - s * 0.008f), y, y + 1.15f, mid + CorridorHalf, -In, band, false, Faces.Bottom);
            }
            k.Radiator(-1.5f, y, -In, 180f, 0.8f);
            k.PinBoard(-w + 0.06f, y + 1.35f, -2.1f, 90f, 0.9f, 0.6f, 21 + floor);
            if (floor == 0)
            {
                k.Bin(-1.8f, 0f, -1.1f, RoomKit.Steel);
                k.Carton(-1.75f, 0.012f, -3.6f, 0.4f, 0.3f, 0.32f);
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
            k.Box(x0, x1, y, y + 0.012f, z0, z1, Lino, false, Faces.Bottom | Faces.Sides);
            if (solid)
            {
                k.mesh.Solid(new Vector3(x0, y - 0.25f, z0), new Vector3(x1, y, z1));
            }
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
            k.Trim = OldTrim;
            k.Room(a, c, mid - CorridorHalf, mid + CorridorHalf, y, top, Lino, Corridor, RoomKit.White, false, wing < 0, wing > 0, false, false);
            m.Solid(new Vector3(a, y - 0.25f, -b.depth + In), new Vector3(c, y, -In));
            for (int i = 0; i < 3; i++)
            {
                k.Panel(Mathf.Lerp(a, c, (i + 0.5f) / 3f), top, mid, 0.18f, 1.2f);
            }
            // A bucket under the leak, and a bike that somebody took upstairs.
            float leak = Mathf.Lerp(a, c, 0.68f);
            k.Round(leak, y, mid - 0.6f, 0.12f, 0.16f, 0.28f, new Look(70, 110, 150), 10, false, false, true);
            k.Round(leak, y + 0.2f, mid - 0.6f, 0.14f, 0.14f, 0.005f, new Look(120, 140, 140), 8);
            Blot(k, new Vector3(leak, top - 0.004f, mid - 0.5f), Vector3.right, Vector3.forward, Vector3.down, 0.42f, Damp, floor * 7 + wing);
            k.Carton(Mathf.Lerp(a, c, 0.31f), y + 0.012f, mid + 0.7f, 0.34f, 0.26f, 0.3f);
            k.Shoes(Mathf.Lerp(a, c, 0.52f), y, mid - 0.72f, 170f, new Look(90, 70, 54));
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
                    k.Box(doors[p] - 0.46f, doors[p] + 0.46f, y, y + 0.014f, wallZ - 0.07f, wallZ + 0.07f, RoomKit.DarkWood, false, Faces.Bottom);
                }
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
                        k.Box(wx - WallThin * 0.5f, wx + WallThin * 0.5f, y, top, z0, z1, OldWalls, true, Faces.Top | Faces.Bottom);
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

        /// <summary>A stain with ragged edges on a wall or a ceiling. <paramref name="a"/> and <paramref name="b"/> lie in the surface.</summary>
        private static void Blot(RoomKit k, Vector3 at, Vector3 a, Vector3 b, Vector3 look, float radius, Look colour, int seed)
        {
            System.Random random = new System.Random(seed);
            const int sides = 11;
            Vector3 first = Vector3.zero;
            Vector3 last = Vector3.zero;
            k.Use(colour);
            for (int i = 0; i <= sides; i++)
            {
                float turn = i * 2f * Mathf.PI / sides;
                float r = radius * (0.62f + 0.38f * (float)random.NextDouble());
                Vector3 p = i == sides ? first : at + a * (Mathf.Cos(turn) * r) + b * (Mathf.Sin(turn) * r * 0.75f);
                if (i == 0) first = p;
                else k.mesh.Triangle(at, last, p, look, colour.colour);
                last = p;
            }
        }

        /// <summary>
        /// One apartment: bed, table, chair, a kitchen corner, a window that rattles, and nothing that matches. The bed, the table and the kitchen
        /// have fixed places; what hangs, lies and leaks is different behind every door.
        /// </summary>
        private static void Room(RoomKit k, IslandBuilding b, int number, float x, float y, float top, int side, List<DeskSpec> desks)
        {
            CityMesh m = k.mesh;
            System.Random random = new System.Random(number * 31 + 7);
            Bounds r = Inside(b, number);
            float x0 = r.min.x;
            float x1 = r.max.x;
            float near = side > 0 ? r.min.z : r.max.z;
            float far = side > 0 ? r.max.z : r.min.z;
            float intoRoom = side > 0 ? 180f : 0f;
            k.Surface = SurfaceKind.TiredRoom;
            // Only the faces that are not walls already: floor, ceiling, the outer wall.
            k.Room(x0 - 0.001f, x1 + 0.001f, r.min.z, r.max.z, y, top, new Look(134, 112, 86, RoomSkin.OldFloor), OldWalls, new Look(208, 198, 170, RoomSkin.Plaster), false, false, false, side < 0, side > 0);
            if (Mathf.Abs(x) > b.width * 0.5f - Pitch(b))
            {
                float wx = x > 0f ? x1 : x0;
                k.Use(OldWalls);
                m.Face(new Vector3(wx, y, r.min.z), new Vector3(wx, y, r.max.z), new Vector3(wx, top, r.max.z), new Vector3(wx, top, r.min.z), x > 0f ? Vector3.left : Vector3.right, OldWalls.colour);
            }
            if (Mathf.Abs(x) < StairHalf + Pitch(b))
            {
                // The wall of the stairwell, seen from this side.
                float wx = x > 0f ? x0 - 0.001f : x1 + 0.001f;
                k.Use(OldWalls);
                m.Face(new Vector3(wx, y, r.min.z), new Vector3(wx, y, r.max.z), new Vector3(wx, top, r.max.z), new Vector3(wx, top, r.min.z), x > 0f ? Vector3.right : Vector3.left, OldWalls.colour);
            }
            // A bare bulb on a crooked cable.
            float lampZ = side > 0 ? -2.6f : -b.depth + 2.6f;
            k.Round(x, top - 0.03f, lampZ, 0.05f, 0.05f, 0.03f, OldTrim, 6);
            k.Box(x - 0.006f, x + 0.006f, top - 0.3f, top, lampZ - 0.006f, lampZ + 0.006f, RoomKit.Black, false, Faces.Top | Faces.Bottom);
            k.Round(x, top - 0.36f, lampZ, 0.02f, 0.02f, 0.06f, RoomKit.Black, 6);
            k.Round(x, top - 0.42f, lampZ, 0.028f, 0.038f, 0.035f, new Look(255, 232, 180), 8, false, true);
            k.Round(x, top - 0.385f, lampZ, 0.038f, 0.02f, 0.035f, new Look(255, 232, 180), 8, true, true);
            // The bed under the window in the corner away from the door: a mattress that sags, a patched blanket.
            float bedZ = far - side * BedFromWall;
            Look blanket = random.Next(2) == 0 ? new Look(100, 114, 138, RoomSkin.Fabric) : new Look(142, 106, 86, RoomSkin.Fabric);
            k.Bed(x0 + BedX, y, bedZ, 0.86f, 1.96f, blanket, side);
            k.Box(x0 + BedX - 0.1f, x0 + BedX + 0.16f, y + 0.474f, y + 0.48f, Mathf.Min(bedZ - side * 0.35f, bedZ - side * 0.6f), Mathf.Max(bedZ - side * 0.35f, bedZ - side * 0.6f), new Look(176, 146, 96, RoomSkin.Fabric), false, Faces.Bottom);
            desks.Add(new DeskSpec { kind = DeskKind.FlatInside, flat = number, min = new Vector3(x0 + 0.05f, y, Mathf.Min(bedZ - 0.98f, bedZ + 0.98f)), max = new Vector3(x0 + 0.91f, y + 0.5f, Mathf.Max(bedZ - 0.98f, bedZ + 0.98f)) });
            // The window with one curtain left, and tape over a crack in the glass.
            k.Window(x + 0.2f, y + 0.95f, far, 1.1f, 1.1f, false, -side, false);
            Look rag = new Look(150, 134, 96, RoomSkin.Fabric);
            float curtain = far - side * 0.09f;
            for (int i = 0; i < 3; i++)
            {
                float cx0 = x + 0.62f + i * 0.09f;
                k.Box(cx0, cx0 + 0.09f, y + 0.75f + 0.05f * i, y + 2.17f, Mathf.Min(curtain, curtain - side * (i % 2 == 0 ? 0.05f : 0.02f)), Mathf.Max(curtain, curtain - side * (i % 2 == 0 ? 0.05f : 0.02f)), i % 2 == 0 ? rag : rag.Shade(0.85f));
            }
            k.Box(x - 0.45f, x + 0.98f, y + 2.16f, y + 2.18f, Mathf.Min(curtain, curtain - side * 0.02f), Mathf.Max(curtain, curtain - side * 0.02f), RoomKit.Steel);
            float tape = far - side * 0.034f;
            k.Box(x - 0.22f, x - 0.18f, y + 1.1f, y + 1.62f, Mathf.Min(tape, tape - side * 0.003f), Mathf.Max(tape, tape - side * 0.003f), new Look(170, 150, 110));
            // Table and chair on the other side: from two different kitchens.
            float tableZ = near + side * 2.35f;
            k.Table(x1 - 0.38f, y, tableZ, 0.7f, 0.6f, 0.74f, new Look(156, 120, 82, RoomSkin.WoodGrain));
            k.ChairAt(x1 - 0.42f, y, tableZ + side * 0.62f, side > 0 ? 174f : -6f, random.Next(2) == 0 ? new Look(96, 124, 112, RoomSkin.Fabric) : new Look(152, 88, 66, RoomSkin.Fabric), true, new Look(196, 188, 170));
            k.Mug(x1 - 0.5f, y + 0.74f, tableZ, new Look(190, 76, 62));
            k.Bottles(x1 - 0.24f, y + 0.74f, tableZ + 0.16f, 2, number);
            k.Papers(x1 - 0.36f, y + 0.74f, tableZ - 0.12f, random.Next(40));
            // The kitchen corner: one hob, a sink, a cupboard whose door hangs loose.
            float ka = near + side * 0.2f;
            float kb = near + side * 1.6f;
            float z0 = Mathf.Min(ka, kb);
            float z1 = Mathf.Max(ka, kb);
            KitchenCorner(k, x0, y, (z0 + z1) * 0.5f, random);
            // A crate for a night table, clothes on a nail, a rug with a hole.
            float crateZ = bedZ - side * 1.3f;
            k.Crate(x0 + 0.24f, y + 0.012f, crateZ, 0.4f, 0.36f, 0.34f);
            k.TableLamp(x0 + 0.24f, y + 0.37f, crateZ, new Look(120, 90, 70), new Look(226, 196, 140));
            k.Coats(x1, y, near + side * 1.05f, 270f, 2, number);
            k.Shoes(x1 - 0.3f, y, near + side * 0.6f, 200f, new Look(84, 66, 52));
            k.Rug(x + 0.35f, y, far - side * 1.5f, 1.1f, 1.5f, new Look(132, 92, 78), new Look(120, 110, 92));
            k.Carton(x1 - 0.3f, y + 0.012f, far - side * 0.35f, 0.44f, 0.34f, 0.36f);
            k.Carton(x1 - 0.32f, y + 0.352f, far - side * 0.35f, 0.32f, 0.22f, 0.28f);
            k.Radiator(x + 0.2f, y, far, intoRoom, 0.7f);
            Decay(k, random, number, x, y, top, side, near, far, x0, x1, lampZ);
        }

        /// <summary>The kitchen against the west wall, 1.4 m long with its middle at z.</summary>
        private static void KitchenCorner(RoomKit k, float x, float y, float z, System.Random random)
        {
            k.Begin(x, y, z, 90f);
            Look front = random.Next(2) == 0 ? new Look(206, 200, 176) : new Look(164, 184, 172);
            Look odd = new Look(176, 146, 104, RoomSkin.WoodGrain);
            const float w = 0.7f;
            k.Shadow(-w, w, 0f, 0.5f, 0.12f);
            k.Box(-w, w, 0f, 0.86f, 0f, 0.5f, front.Shade(0.82f), false, Faces.Bottom | Faces.Back);
            k.Box(-w, w, 0.86f, 0.9f, 0f, 0.54f, new Look(132, 126, 114, RoomSkin.Stone));
            k.Box(-w + 0.02f, -0.24f, 0.1f, 0.84f, 0.5f, 0.516f, front, false, Faces.Back);
            k.Box(-0.22f, 0.22f, 0.1f, 0.84f, 0.5f, 0.516f, odd, false, Faces.Back);
            k.Box(0.24f, w - 0.02f, 0.1f, 0.84f, 0.5f, 0.516f, front, false, Faces.Back);
            k.Box(-0.3f, -0.27f, 0.6f, 0.72f, 0.516f, 0.54f, RoomKit.Steel);
            k.Box(0.14f, 0.17f, 0.6f, 0.72f, 0.516f, 0.54f, RoomKit.Black);
            k.Box(-w, w, 0.9f, 1.35f, 0f, 0.012f, new Look(204, 204, 184, RoomSkin.Tiles), false, Faces.Back | Faces.Bottom);
            // The sink with a dripping tap and dishes from yesterday.
            k.Box(-0.58f, -0.16f, 0.9f, 0.912f, 0.08f, 0.44f, RoomKit.Steel, false, Faces.Bottom);
            k.Box(-0.53f, -0.21f, 0.912f, 0.914f, 0.13f, 0.4f, new Look(84, 86, 84), false, Faces.Bottom | Faces.Sides);
            k.Round(-0.37f, 0.9f, 0.07f, 0.016f, 0.013f, 0.2f, RoomKit.Chrome, 6);
            k.Box(-0.38f, -0.36f, 1.08f, 1.1f, 0.07f, 0.2f, RoomKit.Chrome);
            for (int i = 0; i < 3; i++)
            {
                k.Round(-0.08f, 0.9f + i * 0.014f, 0.28f, 0.07f, 0.1f, 0.012f, i == 1 ? new Look(150, 170, 180) : RoomKit.White, 10);
            }
            // One hob with a pan.
            k.Box(0.2f, 0.58f, 0.9f, 0.93f, 0.1f, 0.44f, RoomKit.Black, false, Faces.Bottom);
            k.Round(0.39f, 0.93f, 0.27f, 0.09f, 0.09f, 0.006f, new Look(110, 70, 56), 10);
            k.Round(0.39f, 0.936f, 0.27f, 0.08f, 0.085f, 0.07f, RoomKit.Steel, 10, false);
            k.Round(0.39f, 0.98f, 0.27f, 0.08f, 0.08f, 0.004f, new Look(150, 90, 50), 10);
            k.Box(0.47f, 0.64f, 0.98f, 0.995f, 0.26f, 0.28f, RoomKit.Black);
            // The cupboard above: one door shut, one hanging.
            k.Box(-w, 0.1f, 1.45f, 1.95f, 0f, 0.28f, front.Shade(0.82f), false, Faces.Back);
            k.Box(-w + 0.01f, -0.31f, 1.46f, 1.94f, 0.28f, 0.296f, front, false, Faces.Back);
            k.Begin(0.1f, 1.45f, 0.28f, 62f);
            k.Box(-0.385f, 0f, 0f, 0.48f, 0f, 0.016f, front.Shade(0.94f));
            k.End();
            k.Box(-0.29f, 0.08f, 1.47f, 1.93f, 0.28f, 0.283f, new Look(70, 62, 50), false, Faces.Back);
            k.Bottles(-0.2f, 1.47f, 0.2f, 2, 3);
            k.Block(-w, w, 0f, 0.9f, 0f, 0.52f);
            k.End();
        }

        /// <summary>Damp, cracks, paper that came loose, a leak in the ceiling and a cable along the wall. All of it a hair in front of the wall.</summary>
        private static void Decay(RoomKit k, System.Random random, int number, float x, float y, float top, int side, float near, float far, float x0, float x1, float lampZ)
        {
            CityMesh m = k.mesh;
            float inward = -side;
            Vector3 look = new Vector3(0f, 0f, inward);
            float fz = far + inward * 0.004f;
            float dampX = random.Next(2) == 0 ? x0 + 0.5f : x1 - 0.6f;
            Blot(k, new Vector3(dampX, top - 0.32f, fz), Vector3.right, Vector3.up, look, 0.4f, Damp, number);
            Blot(k, new Vector3(dampX + 0.1f, top - 0.24f, fz + inward * 0.002f), Vector3.right, Vector3.up, look, 0.22f, Damp.Shade(0.8f), number + 1);
            Vector3 left = Vector3.right;
            float mould = near + side * (2.2f + (float)random.NextDouble());
            Blot(k, new Vector3(x0 + 0.004f, y + 0.25f, mould), Vector3.forward, Vector3.up, left, 0.34f, new Look(104, 106, 82, RoomSkin.Plaster), number + 2);
            // Two cracks: one down the outer wall, one over the wall behind the table.
            CrackLine(k, random, new Vector3(x + ((float)random.NextDouble() - 0.5f) * 1.2f, top, fz + inward * 0.003f), Vector3.right, look, 6);
            CrackLine(k, random, new Vector3(x1 - 0.005f, top, near + side * (2f + (float)random.NextDouble() * 1.4f)), Vector3.forward, Vector3.left, 7);
            // Strips of wallpaper that hang from the wall, showing their pale back.
            Look back = new Look(222, 212, 184);
            for (int i = 0; i < 3; i++)
            {
                float z = near + side * (1.9f + i * 1.05f + (float)random.NextDouble() * 0.3f);
                float width = 0.14f + (float)random.NextDouble() * 0.14f;
                float at = top - 0.12f - (float)random.NextDouble() * 0.3f;
                float drop = 0.28f + (float)random.NextDouble() * 0.35f;
                bool east = i % 2 == 0;
                float wx = east ? x1 : x0;
                float way = east ? -1f : 1f;
                Vector3 a = new Vector3(wx + way * 0.004f, at, z);
                Vector3 b = a + Vector3.forward * width;
                Vector3 c = b + new Vector3(way * 0.13f, -drop, 0.02f);
                Vector3 d = a + new Vector3(way * 0.1f, -drop, -0.01f);
                k.Use(new Look(150, 142, 128, RoomSkin.Concrete));
                m.Face(new Vector3(wx + way * 0.003f, at - drop * 1.05f, z), new Vector3(wx + way * 0.003f, at - drop, z + width), b, a, new Vector3(way, 0f, 0f), new Color32(158, 150, 134, 0));
                k.Use(back);
                m.Face(a, b, c, d, new Vector3(way, 0.3f, 0f), back.colour);
                m.Face(a, b, c, d, new Vector3(-way, -0.3f, 0f), back.Shade(0.8f).colour);
            }
            // The leak around the lamp, and the pot under it.
            Vector3 up = new Vector3(x - 0.05f, top - 0.004f, lampZ - 0.4f);
            Blot(k, up, Vector3.right, Vector3.forward, Vector3.down, 0.55f, Damp, number + 3);
            Blot(k, up + Vector3.down * 0.002f, Vector3.right, Vector3.forward, Vector3.down, 0.32f, Damp.Shade(1.2f), number + 4);
            k.Round(x - 0.1f, y + 0.012f, lampZ - 0.4f, 0.1f, 0.12f, 0.12f, new Look(178, 74, 56), 10, false, false, true);
            k.Round(x - 0.1f, y + 0.09f, lampZ - 0.4f, 0.112f, 0.112f, 0.003f, new Look(130, 140, 136), 8);
            // The cable from the switch at the door over the wall.
            float cable = near + side * 1.55f;
            k.Box(x1 - 0.015f, x1, y + 1.05f, top - 0.05f, cable - 0.008f, cable + 0.008f, RoomKit.Black);
            k.Box(x1 - 0.02f, x1, y + 1.0f, y + 1.1f, cable - 0.04f, cable + 0.04f, OldTrim);
            k.Box(x1 - 0.015f, x1, top - 0.06f, top - 0.045f, Mathf.Min(cable, lampZ), Mathf.Max(cable, lampZ), RoomKit.Black);
        }

        private static void CrackLine(RoomKit k, System.Random random, Vector3 from, Vector3 along, Vector3 look, int pieces)
        {
            k.Use(Crack);
            Vector3 at = from;
            float wide = 0.013f;
            for (int i = 0; i < pieces; i++)
            {
                Vector3 next = at + along * (((float)random.NextDouble() - 0.5f) * 0.3f) + Vector3.down * 0.2f;
                float thin = wide * 0.86f;
                k.mesh.Face(at - along * wide, at + along * wide, next + along * thin, next - along * thin, look, Crack.colour);
                if (i % 2 == 1)
                {
                    Vector3 branch = at + along * (random.Next(2) == 0 ? 0.16f : -0.16f) + Vector3.down * 0.1f;
                    k.mesh.Triangle(at - Vector3.up * 0.008f, at + Vector3.up * 0.008f, branch, look, Crack.colour);
                }
                at = next;
                wide = thin;
            }
        }
    }
}
