using System;
using System.Collections.Generic;
using CityGame.Housing;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// Which buildings can be rented and where fittings may stand in them. The same sums on the server and on every client, so what the player sees in
    /// placement mode is what the server says.
    /// </summary>
    public static class ShopFloor
    {
        /// <summary>The steps in which a free place is looked for. People place things by the centimetre.</summary>
        public const float Grid = 0.25f;
        public const float Reach = 3f;
        public const int ShelfPlaces = 8;
        public const int CratePlaces = 12;
        public const int FridgePlaces = 10;
        public const int RackPlaces = 8;

        /// <summary>The last kind of fitting that can be bought.</summary>
        public const FittingKind Last = FittingKind.SelfCheckout;

        private const float DoorDeep = 1.7f;

        private static List<int> rentable;

        /// <summary>The buildings (numbers in IslandData) that a company can rent: the shops, offices and warehouses without a use of their own.</summary>
        public static IReadOnlyList<int> Rentable
        {
            get
            {
                if (rentable == null)
                {
                    List<int> list = new List<int>();
                    IslandBuilding[] all = IslandData.Current.buildings;
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i].kind == "shop" || (all[i].kind == "office" || all[i].kind == "warehouse") && !CityPlaces.Taken(all[i]))
                        {
                            list.Add(i);
                        }
                    }
                    rentable = list;
                }
                return rentable;
            }
        }

        public static bool CanRent(int building)
        {
            return ((List<int>)Rentable).Contains(building);
        }

        public static IslandBuilding Of(int building)
        {
            IslandBuilding[] all = IslandData.Current.buildings;
            return building >= 0 && building < all.Length ? all[building] : null;
        }

        public static string Address(int building)
        {
            IslandBuilding b = Of(building);
            return b == null ? "nowhere" : b.street + " " + b.number;
        }

        public static string TypeOf(int building)
        {
            string kind = Of(building).kind;
            return kind == "shop" ? "Shop" : kind == "office" ? "Office" : "Warehouse";
        }

        public static int PlacesOf(FittingKind kind)
        {
            return kind == FittingKind.Shelf ? ShelfPlaces : kind == FittingKind.Crate ? CratePlaces : kind == FittingKind.Fridge ? FridgePlaces : kind == FittingKind.Stall ? MarketPlan.Places : kind == FittingKind.Showroom ? 1
                : kind == FittingKind.ClothesRack ? RackPlaces : IsMannequin(kind) ? CityGame.Characters.ClothesCatalog.SlotNames.Length : 0;
        }

        public static string NameOf(FittingKind kind)
        {
            switch (kind)
            {
                case FittingKind.Shelf: return "Shelf";
                case FittingKind.Register: return "Cash register";
                case FittingKind.Crate: return "Storage rack";
                case FittingKind.Worktop: return "Worktop";
                case FittingKind.Oven: return "Oven";
                case FittingKind.Stove: return "Stove";
                case FittingKind.Fridge: return "Fridge";
                case FittingKind.Table: return "Table";
                case FittingKind.Mixer: return "Mixer";
                case FittingKind.Stall: return "Market stall";
                case FittingKind.Workbench: return "Workbench";
                case FittingKind.Showroom: return "Showroom place";
                case FittingKind.ClothesRack: return "Clothes rack";
                case FittingKind.MannequinMan: return "Mannequin, man";
                case FittingKind.MannequinWoman: return "Mannequin, woman";
                case FittingKind.FittingRoom: return "Fitting room";
                case FittingKind.SelfCheckout: return "Self-checkout";
                default: return "Shop sign";
            }
        }

        public static bool IsMannequin(FittingKind kind)
        {
            return kind == FittingKind.MannequinMan || kind == FittingKind.MannequinWoman;
        }

        /// <summary>Everybody can see exactly what is on it. Of a crate the others only see that there is something.</summary>
        public static bool Shows(FittingKind kind)
        {
            return kind == FittingKind.Shelf || kind == FittingKind.Showroom || kind == FittingKind.ClothesRack || IsMannequin(kind);
        }

        /// <summary>It takes a place on the floor of a building: a sign hangs outside, and a stall is on the market.</summary>
        public static bool Stands(FittingKind kind)
        {
            return kind != FittingKind.Sign && kind != FittingKind.Stall;
        }

        /// <summary>Width and depth on the floor.</summary>
        public static Vector2 Size(FittingKind kind)
        {
            switch (kind)
            {
                case FittingKind.Shelf:
                case FittingKind.Register:
                case FittingKind.ClothesRack:
                case FittingKind.Worktop: return new Vector2(1.5f, 0.5f);
                case FittingKind.Oven:
                case FittingKind.Stove:
                case FittingKind.Fridge: return new Vector2(0.75f, 0.75f);
                case FittingKind.Table: return new Vector2(1.5f, 1f);
                case FittingKind.MannequinMan:
                case FittingKind.MannequinWoman: return new Vector2(0.75f, 0.75f);
                case FittingKind.FittingRoom: return new Vector2(1.25f, 1.25f);
                case FittingKind.SelfCheckout: return new Vector2(0.75f, 0.5f);
                case FittingKind.Mixer: return new Vector2(0.5f, 0.5f);
                case FittingKind.Workbench: return new Vector2(2f, 0.75f);
                case FittingKind.Showroom: return new Vector2(2.25f, 2.25f);
                default: return new Vector2(1f, 0.5f);
            }
        }

        /// <summary>The floor inside the walls.</summary>
        public static Rect Room(IslandBuilding b)
        {
            float half = b.width * 0.5f - HomeBuilder.Wall - 0.03f;
            return Rect.MinMaxRect(-half, -b.depth + HomeBuilder.Wall + 0.02f, half, -HomeBuilder.Wall - 0.02f);
        }

        public static float Area(IslandBuilding b)
        {
            Rect r = Room(b);
            return r.width * r.height;
        }

        /// <summary>The most fittings in one building.</summary>
        public static int Most(IslandBuilding b)
        {
            return Mathf.Clamp(Mathf.FloorToInt(Area(b) / 5f), 4, 48);
        }

        /// <summary>The place that it takes on the floor.</summary>
        public static FloorBox Box(FittingKind kind, float x, float z, int turn)
        {
            Vector2 s = Size(kind);
            return new FloorBox(x, z, s.x, s.y, turn);
        }

        /// <summary>The same as a rectangle along the walls, a little more when it stands at an angle.</summary>
        public static Rect Foot(FittingKind kind, float x, float z, int turn)
        {
            FloorBox box = Box(kind, x, z, turn);
            return new Rect(x - box.ReachX, z - box.ReachZ, box.ReachX * 2f, box.ReachZ * 2f);
        }

        /// <summary>The floor as the walls leave it free, from the ground to the ceiling.</summary>
        public static Bounds Inside(IslandBuilding b)
        {
            Rect room = Room(b);
            Bounds inside = new Bounds();
            inside.SetMinMax(new Vector3(room.xMin, 0f, room.yMin), new Vector3(room.xMax, TownBuilder.RoomHeight(b), room.yMax));
            return inside;
        }

        /// <summary>Null when a fitting may stand there, else why not. The one with the number <paramref name="self"/> is left out.</summary>
        public static string WhyNot(IslandBuilding b, IReadOnlyList<Fitting> others, FittingKind kind, float x, float z, int turn, long self)
        {
            if (float.IsNaN(x) || float.IsNaN(z) || !(Mathf.Abs(x) < 100f) || !(Mathf.Abs(z) < 100f) || turn < 0 || turn >= 360 || turn % HomeFloor.TurnStep != 0)
            {
                return "That is not a place on the floor.";
            }
            FloorBox foot = Box(kind, x, z, turn);
            if (!foot.Within(Inside(b)))
            {
                return "It must stand inside the building.";
            }
            float open = DoorPlan.EntranceWidth(b) * 0.5f + 0.2f;
            if (foot.Cuts(new FloorBox(b.door, -DoorDeep * 0.5f, open * 2f, DoorDeep, 0f)))
            {
                return "Keep the door free.";
            }
            for (int i = 0; i < others.Count; i++)
            {
                Fitting o = others[i];
                if (o.placed && o.id != self && Stands(o.kind) && foot.Cuts(Box(o.kind, o.x, o.z, o.turn)))
                {
                    return "Something else is in the way.";
                }
            }
            return null;
        }

        public static float Snap(float v)
        {
            return Mathf.Round(v / Grid) * Grid;
        }

        /// <summary>The nearest free spot to where a new thing would like to stand. False when the room is full.</summary>
        public static bool Find(IslandBuilding b, IReadOnlyList<Fitting> others, FittingKind kind, ref float x, ref float z, int turn)
        {
            Rect room = Room(b);
            float bestX = 0f;
            float bestZ = 0f;
            float best = float.MaxValue;
            for (float gx = Snap(room.xMin); gx <= room.xMax; gx += Grid)
            {
                for (float gz = Snap(room.yMin); gz <= room.yMax; gz += Grid)
                {
                    float d = (gx - x) * (gx - x) + (gz - z) * (gz - z);
                    if (d < best && WhyNot(b, others, kind, gx, gz, turn, 0) == null)
                    {
                        best = d;
                        bestX = gx;
                        bestZ = gz;
                    }
                }
            }
            x = best < float.MaxValue ? bestX : x;
            z = best < float.MaxValue ? bestZ : z;
            return best < float.MaxValue;
        }

        /// <summary>Where the free shelf and register of a new shop stand.</summary>
        public static bool Start(IslandBuilding b, IReadOnlyList<Fitting> others, FittingKind kind, out float x, out float z, out int turn)
        {
            Rect room = Room(b);
            float side = b.door > 0.1f ? -1f : 1f;
            if (kind == FittingKind.Register)
            {
                turn = 0;
                x = side * (room.xMax - 1.2f);
                z = room.yMin + 1.7f;
            }
            else
            {
                turn = side > 0f ? 90 : 270;
                x = -side * room.xMax;
                z = room.center.y;
            }
            return Find(b, others, kind, ref x, ref z, turn);
        }

        public static Vector3 World(IslandBuilding b, Fitting f, float ahead)
        {
            Vector3 front = Quaternion.Euler(0f, f.turn, 0f) * Vector3.forward;
            return b.World(new Vector3(f.x, 0f, f.z) + front * ahead);
        }

        public static bool Inside(IslandBuilding b, Vector3 world, float extra)
        {
            Vector3 p = b.Local(world);
            return Mathf.Abs(p.x) < b.width * 0.5f + extra && p.z < extra && p.z > -b.depth - extra && p.y > -1f && p.y < b.floorHeight;
        }

        /// <summary>Metres over the ground from somebody to the walls of a building: 0 inside it. On another floor it is out of reach.</summary>
        public static float Away(IslandBuilding b, Vector3 world)
        {
            Vector3 p = b.Local(world);
            if (p.y < -1.5f || p.y > b.floorHeight)
            {
                return float.MaxValue;
            }
            return new Vector2(Mathf.Max(0f, Mathf.Abs(p.x) - b.width * 0.5f), Mathf.Max(0f, Mathf.Max(p.z, -b.depth - p.z))).magnitude;
        }

        /// <summary>The way of a customer: from the street to the shelf, to the register and out again.</summary>
        public static Vector3[] Visit(IslandBuilding b, Fitting shelf, Fitting register, out Vector3[] leave)
        {
            Vector3[] way = WayIn(b, World(b, shelf, Size(shelf.kind).y * 0.5f + 0.6f), out leave);
            leave = new[] { leave[1], leave[2], leave[3] };
            return new[] { way[0], way[1], way[2], way[3], World(b, register, 0.8f) };
        }

        /// <summary>From the street through the door to a point inside, and the same way out again.</summary>
        public static Vector3[] WayIn(IslandBuilding b, Vector3 to, out Vector3[] leave)
        {
            Vector3 street = b.World(new Vector3(b.door + 1.5f, 0f, 5.5f));
            Vector3 before = b.World(new Vector3(b.door, 0f, 1.2f));
            Vector3 inside = b.World(new Vector3(b.door, 0f, -1.5f));
            leave = new[] { to, inside, before, street };
            return new[] { street, before, inside, to };
        }

        /// <summary>What is left of a way from the point that is nearest, for somebody who turns around halfway.</summary>
        public static Vector3[] Rest(Vector3[] way, Vector3 at)
        {
            int nearest = 0;
            for (int i = 1; i < way.Length; i++)
            {
                nearest = (way[i] - at).sqrMagnitude < (way[nearest] - at).sqrMagnitude ? i : nearest;
            }
            Vector3[] rest = new Vector3[way.Length - nearest];
            Array.Copy(way, nearest, rest, 0, rest.Length);
            return rest;
        }

        public static float Length(Vector3[] way)
        {
            float sum = 0f;
            for (int i = 1; i < way.Length; i++)
            {
                sum += Vector3.Distance(way[i - 1], way[i]);
            }
            return sum;
        }
    }
}
