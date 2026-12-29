using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    public enum DoorKind : byte
    {
        /// <summary>The front door of a building.</summary>
        Entrance = 0,
        /// <summary>A door between rooms.</summary>
        Inner = 1,
        /// <summary>The door of an apartment: has a lock and a bell.</summary>
        Flat = 2,
        /// <summary>The door of a cell: only the police open it.</summary>
        Cell = 3,
        /// <summary>A door for staff: from the inside anybody can open it.</summary>
        Staff = 4,
        /// <summary>The door of a lift: it slides open when the lift is there.</summary>
        Lift = 5
    }

    /// <summary>One door that works. The same list is made on the server and on every client, so its number says which door is meant.</summary>
    public sealed class DoorSpec
    {
        public int index;
        public DoorKind kind;
        public IslandBuilding building;

        /// <summary>The room part it belongs to (-1 = always there).</summary>
        public int part = -1;

        /// <summary>Middle of the opening on the floor, in the building's space.</summary>
        public Vector3 local;

        /// <summary>The way out of the room, in the building's space: 0 = the wall runs along x.</summary>
        public float turn;
        public float width;
        public float height;
        public bool twoLeaves;

        /// <summary>The number of the home behind it (101..., see HomeBook), else 0. Such a door has a lock and a bell.</summary>
        public int flat;

        /// <summary>The number of a cell or of a lift, else 0.</summary>
        public int cell;

        /// <summary>Wide enough for a car, in the front of a detached house.</summary>
        public bool IsGarage => flat != 0 && twoLeaves;

        public Vector3 World => building.World(local);
        public float Yaw => building.yaw + turn;

        /// <summary>The middle of the door, for reach and for sounds.</summary>
        public Vector3 Middle => World + Vector3.up * (height * 0.5f);
    }

    /// <summary>All doors that work, and which apartment is where.</summary>
    public static class DoorPlan
    {
        public const float EntranceHeight = 2.3f;
        public const float FlatDoorWidth = 0.92f;
        public const int MaxDoors = DoorBits.Count;

        private static List<DoorSpec> all;
        private static readonly Dictionary<int, DoorSpec> Flats = new Dictionary<int, DoorSpec>();

        public static IReadOnlyList<DoorSpec> All
        {
            get
            {
                if (all == null)
                {
                    Make();
                }
                return all;
            }
        }

        /// <summary>The front door of a home, or null when there is no such number.</summary>
        public static DoorSpec Flat(int number)
        {
            _ = All;
            return Flats.TryGetValue(number, out DoorSpec door) ? door : null;
        }

        /// <summary>The starter apartments, in the order in which they are handed out.</summary>
        public static List<int> FlatNumbers()
        {
            List<int> numbers = new List<int>();
            for (int i = 0; i < All.Count; i++)
            {
                if (HomeBook.IsStarter(All[i].flat))
                {
                    numbers.Add(All[i].flat);
                }
            }
            return numbers;
        }

        public static float EntranceWidth(IslandBuilding b)
        {
            switch (b.kind)
            {
                case "keys": return 1.1f;
                case HospitalPlaces.Kind:
                case "hall": return 2.4f;
                case "rowhome":
                case "canalhome": return 1.0f;
                case "villa": return 1.1f;
                case "shop": return 1.2f;
                case "office":
                case "units": return 1.4f;
                case "warehouse":
                case "barn": return 3.2f;
                default: return 1.7f;
            }
        }

        public static float EntranceTop(IslandBuilding b)
        {
            return b.kind == "hall" ? 2.4f : b.kind == "warehouse" || b.kind == "barn" ? 3.1f : EntranceHeight;
        }

        private static void Make()
        {
            List<DoorSpec> list = new List<DoorSpec>();
            Flats.Clear();
            IslandBuilding[] buildings = IslandData.Current.buildings;
            for (int i = 0; i < buildings.Length; i++)
            {
                IslandBuilding b = buildings[i];
                if (!b.CanEnter)
                {
                    continue;
                }
                float width = EntranceWidth(b);
                list.Add(new DoorSpec
                {
                    index = list.Count, kind = DoorKind.Entrance, building = b, local = new Vector3(b.door, 0f, -0.15f), width = width,
                    height = EntranceTop(b), twoLeaves = width > 1.3f, flat = b.IsHome && b.kind != "units" ? HomeBook.NumberOf(i, 0) : 0
                });
                InteriorPlans.Doors(b, list);
            }
            if (list.Count > MaxDoors)
            {
                Debug.LogError("[World] There are more doors (" + list.Count + ") than fit in the door state (" + MaxDoors + ").");
            }
            for (int i = 0; i < list.Count; i++)
            {
                list[i].index = i;
                // A detached house has a second door with the same lock, that of the garage.
                if (list[i].flat != 0 && !Flats.ContainsKey(list[i].flat))
                {
                    Flats[list[i].flat] = list[i];
                }
            }
            all = list;
        }
    }
}
