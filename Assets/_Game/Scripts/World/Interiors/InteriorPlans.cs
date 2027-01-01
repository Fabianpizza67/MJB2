using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What can be used in a room: the server measures the reach to it, the client opens a window.</summary>
    public enum DeskKind : byte
    {
        IdDesk = 0,
        Atm = 1,
        KeyCounter = 2,
        BankCounter = 3,
        CafeCounter = 4,
        FlatInside = 5,
        JobBoard = 6,
        /// <summary>The till of the supermarket, and its shelves.</summary>
        MarketTill = 7,
        MarketShelf = 8,
        FoodBank = 9,
        HarbourDesk = 10,
        PostDesk = 11,
        PoliceDesk = 12,
        PoliceLocker = 13,
        PrisonDesk = 14,

        /// <summary>The town hall: companies and buildings to rent.</summary>
        CompanyDesk = 15,

        /// <summary>The harbour office: goods by the crate for companies.</summary>
        Wholesale = 16,

        CarDealer = 17,
        Garage = 18,
        DrivingSchool = 19,

        /// <summary>Not in a room: the hut of the bus depot.</summary>
        BusDepot = 20,

        /// <summary>The town hall: the spares of signed contracts.</summary>
        Archive = 21,

        /// <summary>In a home: the kitchen, and the shower (or the stairs to it).</summary>
        HomeKitchen = 22,
        HomeBath = 23,

        /// <summary>In the hospital: the reception, the counter of the pharmacy, the lockers of the doctors, the desk of the chief, and a bed.</summary>
        HospitalDesk = 24,
        Pharmacy = 25,
        HospitalLocker = 26,
        HospitalChief = 27,
        HospitalBed = 28,

        /// <summary>The buttons in a lift of the hospital.</summary>
        Lift = 29,

        /// <summary>The counter of the furniture store.</summary>
        FurnitureStore = 30
    }

    public struct DeskSpec
    {
        public DeskKind kind;
        public Vector3 min;
        public Vector3 max;

        /// <summary>The number of an apartment, for things inside one.</summary>
        public int flat;
    }

    /// <summary>A piece of a building that is made and thrown away as one: a whole shop, or half a storey of the apartment block.</summary>
    public sealed class InteriorPart
    {
        public IslandBuilding building;
        public int number;

        /// <summary>In the building's space.</summary>
        public Bounds bounds;
        public float range;
        private DoorSpec entrance;

        /// <summary>Its front door is open, so somebody on the street can look in.</summary>
        public bool EntranceOpen
        {
            get
            {
                if (entrance == null)
                {
                    for (int i = 0; i < DoorPlan.All.Count && entrance == null; i++)
                    {
                        entrance = DoorPlan.All[i].building == building && DoorPlan.All[i].kind == DoorKind.Entrance ? DoorPlan.All[i] : null;
                    }
                }
                return entrance != null && CityDoors.IsOpen(entrance);
            }
        }

        public float Distance(Vector3 world)
        {
            return Mathf.Sqrt(bounds.SqrDistance(building.Local(world)));
        }
    }

    /// <summary>Which rooms there are, their doors and what stands in them. The rooms themselves are in PublicRooms and FlatRooms.</summary>
    public static class InteriorPlans
    {
        public const float ShopRange = 24f;
        public const float FlatRange = 9f;

        /// <summary>A home whose front door is open is shown from this far.</summary>
        public const float OpenRange = 26f;

        /// <summary>How much further away a part must be before it goes again.</summary>
        public const float Slack = 6f;

        private static List<InteriorPart> parts;

        public static IReadOnlyList<InteriorPart> Parts
        {
            get
            {
                if (parts == null)
                {
                    parts = new List<InteriorPart>();
                    IslandBuilding[] all = IslandData.Current.buildings;
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i].CanEnter)
                        {
                            AddParts(all[i], parts);
                        }
                    }
                }
                return parts;
            }
        }

        private static void AddParts(IslandBuilding b, List<InteriorPart> list)
        {
            if (b.kind == HospitalPlaces.Kind)
            {
                for (int f = 0; f < b.floors; f++)
                {
                    Bounds storey = new Bounds();
                    storey.SetMinMax(new Vector3(-b.width * 0.5f, f * b.floorHeight, -b.depth), new Vector3(b.width * 0.5f, (f + 1) * b.floorHeight, 0f));
                    list.Add(new InteriorPart { building = b, number = f, bounds = storey, range = f == 0 ? ShopRange : FlatRange });
                }
                return;
            }
            if (b.kind != "flats")
            {
                Bounds whole = new Bounds();
                whole.SetMinMax(new Vector3(-b.width * 0.5f, 0f, -b.depth), new Vector3(b.width * 0.5f, b.kind == "hall" ? PublicRooms.CouncilTop : b.floorHeight, 0f));
                list.Add(new InteriorPart { building = b, number = 0, bounds = whole, range = b.IsHome ? FlatRange : ShopRange });
                return;
            }
            for (int f = 0; f < b.floors; f++)
            {
                for (int side = 0; side < 3; side++)
                {
                    // The middle with the stairs, the west wing and the east wing.
                    Bounds bounds = new Bounds();
                    float y = f * b.floorHeight;
                    float a = side == 0 ? -FlatRooms.StairHalf : side == 1 ? -b.width * 0.5f : FlatRooms.StairHalf;
                    float c = side == 0 ? FlatRooms.StairHalf : side == 1 ? -FlatRooms.StairHalf : b.width * 0.5f;
                    bounds.SetMinMax(new Vector3(a, y, -b.depth), new Vector3(c, y + b.floorHeight, 0f));
                    list.Add(new InteriorPart { building = b, number = f * 3 + side, bounds = bounds, range = side == 0 ? FlatRange + 5f : FlatRange });
                }
            }
        }

        /// <summary>The doors behind the front door of a building.</summary>
        public static void Doors(IslandBuilding b, List<DoorSpec> list)
        {
            switch (b.kind)
            {
                case "hall":
                    list.Add(Inner(b, new Vector3(PublicRooms.CouncilWallX, 0f, -4.5f), 90f, 1.0f));
                    break;
                case "cafe":
                    list.Add(Inner(b, new Vector3(-6.05f, 0f, PublicRooms.CafeToiletZ), 0f, 0.86f));
                    list.Add(Inner(b, new Vector3(-4.35f, 0f, PublicRooms.CafeToiletZ), 0f, 0.86f));
                    break;
                case "flats":
                    FlatRooms.Doors(b, list);
                    break;
                case "units":
                    HomeRooms.UnitDoors(b, list);
                    break;
                case "villa":
                    HomeRooms.VillaDoors(b, list);
                    break;
                case "police":
                case "prison":
                    LawRooms.Doors(b, list);
                    break;
                case HospitalPlaces.Kind:
                    HospitalPlan.Doors(b, list);
                    break;
            }
        }

        internal static DoorSpec Inner(IslandBuilding b, Vector3 at, float turn, float width, DoorKind kind = DoorKind.Inner, int number = 0)
        {
            return new DoorSpec { kind = kind, cell = number, building = b, part = 0, local = at, turn = turn, width = width, height = 2.1f };
        }

        /// <summary>Makes the rooms of a part. Any thread.</summary>
        public static CityMesh Build(InteriorPart part, List<DeskSpec> desks, bool onlySolids)
        {
            CityMesh mesh = new CityMesh { OnlySolids = onlySolids };
            switch (part.building.kind)
            {
                case "hall":
                    PublicRooms.TownHall(mesh, part.building, desks);
                    break;
                case "bank":
                    PublicRooms.Bank(mesh, part.building, desks);
                    break;
                case "cafe":
                    PublicRooms.Cafe(mesh, part.building, desks);
                    break;
                case "keys":
                    PublicRooms.KeyShop(mesh, part.building, desks);
                    break;
                case "flats":
                    FlatRooms.Build(mesh, part.building, part.number, desks);
                    break;
                case "rowhome":
                case "canalhome":
                    HomeRooms.House(mesh, part.building, desks);
                    break;
                case "units":
                    HomeRooms.Units(mesh, part.building, desks);
                    break;
                case "villa":
                    HomeRooms.Villa(mesh, part.building, desks);
                    break;
                case "police":
                case "prison":
                    LawRooms.Build(mesh, part.building, desks);
                    break;
                case HospitalPlaces.Kind:
                    HospitalRooms.Build(mesh, part.building, part.number, desks);
                    break;
                default:
                    WorkRooms.Build(mesh, part.building, desks);
                    break;
            }
            mesh.CutHoles();
            return mesh;
        }
    }
}
