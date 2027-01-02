using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Housing;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What sort of home it is: says how big it is, how many things fit in and what it costs.</summary>
    public enum HomeType : byte
    {
        /// <summary>An apartment: one side of the ground floor of an apartment block.</summary>
        Flat = 0,
        /// <summary>A row house or a canal house.</summary>
        Row = 1,
        /// <summary>A detached house with a garden and a garage.</summary>
        Detached = 2,
        /// <summary>An apartment in one of the narrow blocks: about a metre less wide, and cheaper.</summary>
        Small = 3,
        /// <summary>No home: the room of a company. Only the furniture in it works as in a home.</summary>
        Work = 4
    }

    /// <summary>One home that can be rented or bought.</summary>
    public sealed class HomeSpot
    {
        public int number;
        public HomeType type;
        public IslandBuilding building;

        /// <summary>-1 or 1: the left or the right flat of a block. 0 = the whole house.</summary>
        public int side;
        public string address;

        /// <summary>The rooms, in the building's space.</summary>
        public Bounds inside;

        /// <summary>The way somebody looks who comes in through the own front door, in the building's space.</summary>
        public float inward;

        /// <summary>For the room of a company: the shelves, registers and ovens that stand in it, which furniture has to leave free.</summary>
        public IReadOnlyList<Fitting> fittings;

        /// <summary>The crates that stand in it, only while somebody looks for a place for something. Null otherwise.</summary>
        public List<StandingCrate> crates;
    }

    /// <summary>A crate on the floor of a room, in the space of the building.</summary>
    public struct StandingCrate
    {
        public FloorBox box;
        public float low;
        public float high;
    }

    /// <summary>
    /// Every home of the town that a player can rent or buy, and its number. The numbers 101 to 324 are the starter apartments (FlatRooms); a home here has
    /// 1000 + two times the place of its building in the map + 1 for the right flat of a block. That number is on its door, on its keys and in the
    /// database, so buildings in Island.json must keep their order. The same on the server and every client.
    /// </summary>
    public static class HomeBook
    {
        public const int First = 1000;

        /// <summary>The rooms that a company can rent have numbers from here: this plus the place of the building in the map. Only for furniture.</summary>
        public const int Work = 10000;

        /// <summary>The narrow apartment blocks are less wide than this.</summary>
        private const float NarrowBlock = 23f;

        /// <summary>Every sort of home, the cheapest first.</summary>
        public static readonly HomeType[] Types = { HomeType.Small, HomeType.Flat, HomeType.Row, HomeType.Detached };

        private static List<HomeSpot> all;
        private static readonly Dictionary<int, HomeSpot> ByNumber = new Dictionary<int, HomeSpot>();

        public static IReadOnlyList<HomeSpot> All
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

        /// <summary>Null for a number that is no home of this list (also for a starter apartment).</summary>
        public static HomeSpot Of(int number)
        {
            if (number >= Work)
            {
                return WorkOf(number - Work);
            }
            _ = All;
            return ByNumber.TryGetValue(number, out HomeSpot spot) ? spot : null;
        }

        public static bool IsStarter(int number)
        {
            return number > 0 && number < First;
        }

        public static bool IsWork(int number)
        {
            return number >= Work;
        }

        private static readonly Dictionary<int, HomeSpot> Works = new Dictionary<int, HomeSpot>();

        private static HomeSpot WorkOf(int building)
        {
            if (Works.TryGetValue(building, out HomeSpot spot))
            {
                return spot;
            }
            if (!ShopFloor.CanRent(building))
            {
                return null;
            }
            IslandBuilding b = ShopFloor.Of(building);
            float half = b.width * 0.5f - (b.kind == "shop" ? 0.01f : 0f) - HomeBuilder.Wall - 0.012f;
            Bounds inside = new Bounds();
            inside.SetMinMax(new Vector3(-half, 0f, -b.depth + HomeBuilder.Wall + 0.012f), new Vector3(half, TownBuilder.RoomHeight(b), -HomeBuilder.Wall - 0.012f));
            spot = new HomeSpot { number = Work + building, type = HomeType.Work, building = b, side = 0, address = ShopFloor.Address(building), inside = inside, inward = 180f };
            Works.Add(building, spot);
            return spot;
        }

        /// <summary>Which home or room of a company a point in the world is in, or 0.</summary>
        public static int PlaceAt(Vector3 world)
        {
            int home = At(world);
            IReadOnlyList<int> rooms = ShopFloor.Rentable;
            for (int i = 0; home == 0 && i < rooms.Count; i++)
            {
                IslandBuilding b = ShopFloor.Of(rooms[i]);
                float x = world.x - b.x;
                float z = world.z - b.z;
                if (x * x + z * z < 2500f && Inside(WorkOf(rooms[i]), world))
                {
                    return Work + rooms[i];
                }
            }
            return home;
        }

        public static int NumberOf(int building, int side)
        {
            return First + building * 2 + (side > 0 ? 1 : 0);
        }

        /// <summary>The number of a home from its building, for rooms and doors that are being made.</summary>
        public static int NumberOf(IslandBuilding b, int side)
        {
            return NumberOf(CityPlaces.NumberOf(b), side);
        }

        private static void Make()
        {
            List<HomeSpot> list = new List<HomeSpot>();
            ByNumber.Clear();
            IslandBuilding[] buildings = IslandData.Current.buildings;
            for (int i = 0; i < buildings.Length; i++)
            {
                IslandBuilding b = buildings[i];
                if (b.kind == "units")
                {
                    Add(list, i, b, -1);
                    Add(list, i, b, 1);
                }
                else if (b.IsHome)
                {
                    Add(list, i, b, 0);
                }
            }
            all = list;
        }

        private static void Add(List<HomeSpot> list, int index, IslandBuilding b, int side)
        {
            HomeSpot spot = new HomeSpot
            {
                number = NumberOf(index, side), side = side, building = b, type = side != 0 ? (b.width < NarrowBlock ? HomeType.Small : HomeType.Flat) : b.kind == "villa" ? HomeType.Detached : HomeType.Row,
                address = b.street + " " + b.number + (side < 0 ? " A" : side > 0 ? " B" : string.Empty), inside = HomeRooms.Inside(b, side), inward = side == 0 ? 180f : side > 0 ? 90f : 270f
            };
            list.Add(spot);
            ByNumber[spot.number] = spot;
        }

        /// <summary>"Wilgenkade 17-101", or "Tulpenstraat 12 B".</summary>
        public static string Address(int number)
        {
            HomeSpot spot = Of(number);
            if (spot != null)
            {
                return spot.address;
            }
            IslandBuilding block = IslandData.Current.Find("flats");
            return block != null ? block.street + " " + block.number + "-" + number : "apartment " + number;
        }

        /// <summary>Which home a point in the world is in: a starter apartment, a home of this list, or 0.</summary>
        public static int At(Vector3 world)
        {
            int flat = FlatRooms.At(world);
            if (flat != 0)
            {
                return flat;
            }
            IReadOnlyList<HomeSpot> list = All;
            for (int i = 0; i < list.Count; i++)
            {
                float x = world.x - list[i].building.x;
                float z = world.z - list[i].building.z;
                if (x * x + z * z < 500f && Inside(list[i], world))
                {
                    return list[i].number;
                }
            }
            return 0;
        }

        public static bool Inside(HomeSpot spot, Vector3 world)
        {
            return spot.inside.Contains(spot.building.Local(world + Vector3.up * 0.3f));
        }

        /// <summary>A free place just inside the own front door, looking in. In a starter apartment beside the bed.</summary>
        public static bool ArrivalSpot(int number, out Vector3 position, out float yaw)
        {
            HomeSpot spot = Of(number);
            if (spot == null)
            {
                return FlatRooms.BedSpot(number, out position, out yaw);
            }
            Vector3 door = spot.type == HomeType.Work ? new Vector3(spot.building.door, 0f, 0f) : DoorPlan.Flat(number).local;
            Vector3 way = Quaternion.Euler(0f, spot.inward, 0f) * Vector3.forward;
            position = spot.building.World(new Vector3(door.x, 0.05f, door.z) + way * 1.0f);
            yaw = spot.building.yaw + spot.inward;
            return true;
        }
    }
}
