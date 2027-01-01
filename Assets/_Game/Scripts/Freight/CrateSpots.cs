using System.Collections.Generic;
using CityGame.Farms;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>A place where crates are delivered: outside the front door of a building, or beside the gate of a field.</summary>
    public readonly struct CrateDoor
    {
        public readonly IslandBuilding building;

        /// <summary>-1 or 1 for one of the two homes of a block: which side of the door is used first.</summary>
        public readonly int side;
        public readonly int field;
        public readonly string name;

        public CrateDoor(IslandBuilding building, string name, int side = 0)
        {
            this.building = building;
            this.name = name;
            this.side = side;
            field = -1;
        }

        public CrateDoor(int field)
        {
            building = null;
            side = 0;
            this.field = field;
            name = PolderPlan.Name(field);
        }

        public bool Exists => building != null || field >= 0;
        public float Yaw => building != null ? building.yaw : 0f;

        /// <summary>The middle of it, to walk to.</summary>
        public Vector3 Place => building != null ? building.World(new Vector3(building.door, 0f, 1.1f)) : PolderPlan.Sign(field);
    }

    /// <summary>
    /// Where crates stand: in neat piles beside a door, and on top of each other when somebody puts one on another. Only sums, the same with and without a
    /// picture.
    /// </summary>
    public static class CrateSpots
    {
        public const float Tall = 0.46f;
        public const float FlatTall = 0.16f;

        /// <summary>From the middle of one pile to the next, along the wall and away from it.</summary>
        public const float Along = 0.78f;
        public const float AlongFlat = 1.3f;
        public const float Deep = 0.72f;

        /// <summary>No pile gets higher than this.</summary>
        public const float Highest = 1.45f;

        /// <summary>Two crates closer together than this are in the same pile.</summary>
        private const float SamePile = 0.42f;

        /// <summary>So many rows away from the wall; when those are full the piles get higher.</summary>
        private const int Rows = 15;

        public static float TallOf(Crate c)
        {
            return FreightWorld.IsFlat(c.item) ? FlatTall : Tall;
        }

        /// <summary>Where the n-th pile of a door is: first both sides of the door along the wall, then further from the wall.</summary>
        public static Vector3 Pile(in CrateDoor door, int n)
        {
            if (door.building == null)
            {
                Vector3 sign = PolderPlan.Sign(door.field);
                return sign + new Vector3(1.1f + n % 20 * Along, 0f, 0.9f + n / 20 * Deep);
            }
            IslandBuilding b = door.building;
            Sides(b, out int left, out int right);
            int first = door.side != 0 ? door.side : right >= left ? 1 : -1;
            int row = n / (left + right);
            int at = n % (left + right);
            int here = first > 0 ? right : left;
            int s = at < here ? first : -first;
            int k = at < here ? at : at - here;
            return b.World(new Vector3(b.door + s * (0.95f + Along * (k + 0.5f)), 0f, 0.62f + row * Deep));
        }

        /// <summary>How many piles fit along the wall on both sides of the door.</summary>
        private static void Sides(IslandBuilding b, out int left, out int right)
        {
            left = Mathf.Max(0, Mathf.FloorToInt((b.door - 0.95f + b.width * 0.5f - 0.1f) / Along));
            right = Mathf.Max(0, Mathf.FloorToInt((b.width * 0.5f - 0.1f - b.door - 0.95f) / Along));
            if (left + right == 0)
            {
                left = right = 1;
            }
        }

        /// <summary>How many piles there are at a door before they get higher.</summary>
        private static int Piles(in CrateDoor door)
        {
            if (door.building == null)
            {
                return 20 * 6;
            }
            Sides(door.building, out int left, out int right);
            return (left + right) * Rows;
        }

        /// <summary>How high the crates at one place reach, above <paramref name="ground"/>. 0 when there are none.</summary>
        public static float TopAt(List<Crate> crates, float x, float z, float ground, float floors = 2.2f)
        {
            float top = 0f;
            for (int i = 0; i < crates.Count; i++)
            {
                Crate c = crates[i];
                if (c.place == CratePlace.Ground && Mathf.Abs(c.at.x - x) < SamePile && Mathf.Abs(c.at.z - z) < SamePile && Mathf.Abs(c.at.y - ground) < floors)
                {
                    top = Mathf.Max(top, c.at.y + TallOf(c) - ground);
                }
            }
            return top;
        }

        /// <summary>The next free place at a door for a crate that is this tall.</summary>
        public static Vector3 Next(in CrateDoor door, List<Crate> crates, float tall, ref int pile)
        {
            int piles = Piles(door);
            for (; pile < piles * 50; pile++)
            {
                Vector3 at = Pile(door, pile % piles);
                at.y = Ground(at);
                float top = TopAt(crates, at.x, at.z, at.y, Highest * 50f);
                if (top + tall <= Highest * (1 + pile / piles))
                {
                    return at + Vector3.up * top;
                }
            }
            return Pile(door, 0);
        }

        /// <summary>The height of the floor at a place: on a server without that part of the map, the height that was given.</summary>
        public static float Ground(Vector3 at)
        {
            return Physics.Raycast(at + Vector3.up * 1.1f, Vector3.down, out RaycastHit hit, 2.4f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore) && !(hit.collider is CharacterController)
                && hit.collider.attachedRigidbody == null && hit.normal.y > 0.7f ? hit.point.y : at.y;
        }

        /// <summary>A place beside the front door of a home, of a starter apartment or of the room of a company.</summary>
        public static CrateDoor Of(int number)
        {
            HomeSpot spot = HomeBook.Of(number);
            if (spot != null)
            {
                return new CrateDoor(spot.building, spot.address, spot.side);
            }
            IslandBuilding block = IslandData.Current.Find("flats");
            return new CrateDoor(block, HomeBook.Address(number));
        }

        public static CrateDoor OfKind(string kind, string name)
        {
            return new CrateDoor(IslandData.Current.Find(kind), name);
        }

        /// <summary>Goods that stand here are at hand for who works in this building: inside, or outside along its walls.</summary>
        public static bool AtBuilding(IslandBuilding b, Vector3 world)
        {
            Vector3 p = b.Local(world);
            return Mathf.Abs(p.x) < b.width * 0.5f + 4f && p.z > -b.depth - 4f && p.z < 13f && p.y > -2f && p.y < 4f;
        }

        /// <summary>The same for a field: on it or at its gate.</summary>
        public static bool AtField(int field, Vector3 world)
        {
            Rect r = PolderPlan.Area(field);
            return world.x > r.xMin - 1f && world.x < r.xMax + 1.9f && world.z > r.yMin && world.z < r.yMax + 8f;
        }
    }
}
