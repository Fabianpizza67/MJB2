using System.Collections.Generic;
using CityGame.World;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>The numbers are sent and the names are stored.</summary>
    public enum BreakKind : byte
    {
        Window = 0,
        Door = 1,
        Lamp = 2,
        Bin = 3,
        Rack = 4,
        Furniture = 5
    }

    /// <summary>One thing that can break: which one it is, and where it is to be seen.</summary>
    public struct BreakSpot
    {
        public BreakKind kind;

        /// <summary>The number of the building, the door, the lamp, the bin, the rack or the piece of furniture.</summary>
        public long place;

        /// <summary>For a window: which one of the building.</summary>
        public int part;

        /// <summary>Middle of the thing at the bottom, and the way out of the wall.</summary>
        public Vector3 at;
        public float yaw;
        public float width;
        public float height;

        public bool Same(in BreakSpot other)
        {
            return kind == other.kind && place == other.place && part == other.part;
        }
    }

    /// <summary>Finds what somebody hits: windows and doors of the new town, and the lamps, bins and bike racks in its streets. Worked out from the map, the same everywhere.</summary>
    public static class BreakSpots
    {
        private const float Edge = 0.08f;

        /// <summary>What is at this point of a wall or a thing, or false.</summary>
        public static bool At(Vector3 point, out BreakSpot spot)
        {
            return Door(point, out spot) || Window(point, out spot) || Street(point, out spot);
        }

        public static bool Door(Vector3 point, out BreakSpot spot)
        {
            spot = default;
            IReadOnlyList<DoorSpec> doors = DoorPlan.All;
            for (int i = 0; i < doors.Count; i++)
            {
                DoorSpec d = doors[i];
                if ((d.World - point).sqrMagnitude > 16f || d.kind == DoorKind.Cell || d.kind == DoorKind.Lift || d.kind == DoorKind.Staff || d.kind == DoorKind.Inner)
                {
                    continue;
                }
                Vector3 p = Quaternion.Euler(0f, -d.Yaw, 0f) * (point - d.World);
                if (Mathf.Abs(p.x) <= d.width * 0.5f + Edge && Mathf.Abs(p.z) < 0.35f && p.y > -0.1f && p.y < d.height + Edge)
                {
                    spot = OfDoor(i);
                    return true;
                }
            }
            return false;
        }

        public static BreakSpot OfDoor(int index)
        {
            DoorSpec d = DoorPlan.All[index];
            return new BreakSpot { kind = BreakKind.Door, place = index, at = d.World, yaw = d.Yaw, width = d.width, height = d.height };
        }

        public static bool Window(Vector3 point, out BreakSpot spot)
        {
            spot = default;
            IslandBuilding[] all = IslandData.Current.buildings;
            for (int i = 0; i < all.Length; i++)
            {
                IslandBuilding b = all[i];
                float reach = b.width * 0.5f + b.depth + 2f;
                if ((new Vector2(b.x - point.x, b.z - point.z)).sqrMagnitude > reach * reach)
                {
                    continue;
                }
                Vector3 p = b.Local(point);
                bool front = Mathf.Abs(p.z) < 0.4f;
                if (!front && Mathf.Abs(p.z + b.depth) > 0.4f)
                {
                    continue;
                }
                List<WindowPlan.Spot> windows = WindowPlan.AllOf(b);
                for (int w = 0; w < windows.Count; w++)
                {
                    WindowPlan.Spot s = windows[w];
                    if (s.front == front && Mathf.Abs(p.x - s.x) <= s.width * 0.5f + Edge && p.y > s.y - Edge && p.y < s.y + s.height + Edge)
                    {
                        spot = OfWindow(i, w);
                        return true;
                    }
                }
            }
            return false;
        }

        public static BreakSpot OfWindow(int building, int window)
        {
            IslandBuilding b = IslandData.Current.buildings[building];
            WindowPlan.Spot s = WindowPlan.AllOf(b)[window];
            return new BreakSpot
            {
                kind = BreakKind.Window, place = building, part = window, at = b.World(new Vector3(s.x, s.y, s.front ? 0.05f : -b.depth - 0.05f)), yaw = b.yaw + (s.front ? 0f : 180f), width = s.width,
                height = s.height
            };
        }

        public static bool Street(Vector3 point, out BreakSpot spot)
        {
            IslandData d = IslandData.Current;
            spot = default;
            if (Nearest(d.bins, 2, point, 0.7f, out int n))
            {
                spot = new BreakSpot { kind = BreakKind.Bin, place = n, at = new Vector3(d.bins[n * 2], MapLayout.SidewalkTop, d.bins[n * 2 + 1]), width = 0.5f, height = 0.95f };
                return true;
            }
            if (Nearest(d.lamps, 3, point, 0.4f, out n))
            {
                spot = new BreakSpot { kind = BreakKind.Lamp, place = n, at = new Vector3(d.lamps[n * 3], MapLayout.SidewalkTop, d.lamps[n * 3 + 1]), yaw = d.lamps[n * 3 + 2], width = 0.2f, height = 4.4f };
                return true;
            }
            if (Nearest(d.racks, 3, point, 2.2f, out n))
            {
                spot = new BreakSpot { kind = BreakKind.Rack, place = n, at = new Vector3(d.racks[n * 3], MapLayout.SidewalkTop, d.racks[n * 3 + 1]), yaw = d.racks[n * 3 + 2], width = 4f, height = 0.95f };
                return true;
            }
            return false;
        }

        private static bool Nearest(float[] list, int size, Vector3 point, float metres, out int number)
        {
            number = -1;
            float best = metres * metres;
            for (int i = 0; i + size <= list.Length; i += size)
            {
                float x = list[i] - point.x;
                float z = list[i + 1] - point.z;
                float far = x * x + z * z;
                if (far < best)
                {
                    best = far;
                    number = i / size;
                }
            }
            return number >= 0 && point.y < 6f;
        }
    }
}
