using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What a bed in the hospital is for.</summary>
    public enum BedKind : byte
    {
        Ward,
        Emergency,
        Intensive,
        Surgery,
        Recovery,
        Plaster,
        XRay,
        Scanner
    }

    /// <summary>
    /// Where things are in the hospital, for the server and for the rooms themselves (see <see cref="HospitalRooms"/>): beds, lifts, bays for ambulances, the door.
    /// Local places are in the building: x along the front, z negative inwards, y up to the floor somebody is on. Any thread.
    /// </summary>
    public static class HospitalPlaces
    {
        public const string Kind = "hospital";
        public const int Floors = 3;
        public const float FloorHigh = 4f;

        // Walls: on every floor a corridor lies between the rooms at the street and the rooms at the back, with the stairs and the lifts in the middle of the back.
        public const float HallZ = -9f;
        public const float BackZ = -12f;
        public const float HallX = 7.6f;
        public const float SideX = 14.8f;
        public const float CoreLeft = -3.4f;
        public const float CoreRight = 5.8f;

        /// <summary>The top of a mattress above the floor.</summary>
        public const float BedTop = 0.66f;

        // The hole in the floors for the stairs.
        public const float StairLeft = -3.33f;
        public const float StairRight = -1.35f;
        public const float StairFoot = -14.6f;
        public const float StairHead = -20.4f;

        // The lifts: the middle of a cabin along x, half its width, and how deep it is.
        public const int Lifts = 2;
        public const float LiftHalf = 1.12f;
        public const float LiftBack = -14.6f;
        private static readonly float[] LiftAt = { 1.93f, 4.5f };

        private struct BedSpot
        {
            public float x;
            public float z;
            public float yaw;
            public int floor;
            public BedKind kind;

            public BedSpot(BedKind kind, int floor, float x, float z, float yaw)
            {
                this.kind = kind;
                this.floor = floor;
                this.x = x;
                this.z = z;
                this.yaw = yaw;
            }
        }

        /// <summary>The feet of somebody in it point the way of the yaw.</summary>
        private static readonly BedSpot[] BedAt =
        {
            new BedSpot(BedKind.Ward, 2, -20.55f, -2.5f, 90f), new BedSpot(BedKind.Ward, 2, -20.55f, -5.9f, 90f), new BedSpot(BedKind.Ward, 2, -13.45f, -2.5f, 90f),
            new BedSpot(BedKind.Ward, 2, -13.45f, -5.9f, 90f), new BedSpot(BedKind.Ward, 2, -6.25f, -2.5f, 90f), new BedSpot(BedKind.Ward, 2, -6.25f, -5.9f, 90f),
            new BedSpot(BedKind.Emergency, 0, 9.7f, -1.95f, 180f), new BedSpot(BedKind.Emergency, 0, 13.1f, -1.95f, 180f), new BedSpot(BedKind.Emergency, 0, 16.5f, -1.95f, 180f),
            new BedSpot(BedKind.Emergency, 0, 19.9f, -1.95f, 180f), new BedSpot(BedKind.Intensive, 1, -19.7f, -1.95f, 180f), new BedSpot(BedKind.Intensive, 1, -16.3f, -1.95f, 180f),
            new BedSpot(BedKind.Intensive, 1, -12.9f, -1.95f, 180f), new BedSpot(BedKind.Intensive, 1, -9.5f, -1.95f, 180f), new BedSpot(BedKind.Surgery, 1, 9.9f, -20.4f, 0f),
            new BedSpot(BedKind.Surgery, 1, 18f, -20.4f, 0f), new BedSpot(BedKind.Recovery, 1, 11.6f, -1.95f, 180f), new BedSpot(BedKind.Recovery, 1, 16.4f, -1.95f, 180f),
            new BedSpot(BedKind.Plaster, 0, -18.4f, -1.95f, 180f), new BedSpot(BedKind.XRay, 0, -17.6f, -20.6f, 0f), new BedSpot(BedKind.Scanner, 0, -8.2f, -20.6f, 0f)
        };

        /// <summary>The beds of the patient rooms come first.</summary>
        public const int WardBeds = 6;

        /// <summary>In front of the building, beside the entrance.</summary>
        private static readonly Vector3[] BayAt = { new Vector3(12.6f, 6.4f, 0f), new Vector3(16.6f, 6.4f, 0f), new Vector3(20.6f, 6.4f, 0f) };

        public static IslandBuilding Building => IslandData.Current.Find(Kind);
        public static bool Exists => Building != null;
        public static int Beds => BedAt.Length;
        public static int Bays => BayAt.Length;

        public static BedKind KindOf(int bed)
        {
            return BedAt[Mathf.Clamp(bed, 0, BedAt.Length - 1)].kind;
        }

        public static int FloorOf(int bed)
        {
            return BedAt[Mathf.Clamp(bed, 0, BedAt.Length - 1)].floor;
        }

        /// <summary>The number of a bed among those of its kind, from 1.</summary>
        public static int NumberOf(int bed)
        {
            int n = 1;
            for (int i = 0; i < bed && i < BedAt.Length; i++)
            {
                n += BedAt[i].kind == BedAt[Mathf.Clamp(bed, 0, BedAt.Length - 1)].kind ? 1 : 0;
            }
            return n;
        }

        /// <summary>The first bed of a kind.</summary>
        public static int First(BedKind kind)
        {
            for (int i = 0; i < BedAt.Length; i++)
            {
                if (BedAt[i].kind == kind)
                {
                    return i;
                }
            }
            return 0;
        }

        /// <summary>On the floor of its own storey (y is 0 there): for the rooms.</summary>
        public static Vector3 LocalBed(int bed, out float yaw)
        {
            BedSpot b = BedAt[Mathf.Clamp(bed, 0, BedAt.Length - 1)];
            yaw = b.yaw;
            return new Vector3(b.x, 0f, b.z);
        }

        private static Vector3 AtBed(int bed, Vector3 from, float up, out float yaw)
        {
            IslandBuilding b = Building;
            if (b == null)
            {
                yaw = 0f;
                return Vector3.zero;
            }
            Vector3 at = LocalBed(bed, out float local) + Vector3.up * (FloorOf(bed) * FloorHigh + up);
            yaw = b.yaw + local;
            return b.World(at + Quaternion.Euler(0f, local, 0f) * from);
        }

        /// <summary>Where the feet of the transform of somebody in this bed go: on the mattress, in its middle.</summary>
        public static Vector3 Bed(int bed, out float yaw)
        {
            return AtBed(bed, Vector3.zero, BedTop, out yaw);
        }

        /// <summary>On the floor beside a bed.</summary>
        public static Vector3 BesideBed(int bed, out float yaw)
        {
            return AtBed(bed, new Vector3(1.05f, 0f, 0.35f), 0.05f, out yaw);
        }

        /// <summary>The bed somebody stands at, or -1.</summary>
        public static int NearestBed(Vector3 world, float metres)
        {
            IslandBuilding b = Building;
            if (b == null)
            {
                return -1;
            }
            Vector3 here = b.Local(world);
            int best = -1;
            float nearest = metres * metres;
            for (int i = 0; i < BedAt.Length; i++)
            {
                float far = (new Vector2(here.x, here.z) - new Vector2(BedAt[i].x, BedAt[i].z)).sqrMagnitude;
                if (far < nearest && Mathf.Abs(here.y - BedAt[i].floor * FloorHigh) < 1.8f)
                {
                    nearest = far;
                    best = i;
                }
            }
            return best;
        }

        public static Vector3 Bay(int bay, out float yaw)
        {
            IslandBuilding b = Building;
            yaw = b != null ? b.yaw : 0f;
            return b != null ? b.World(new Vector3(BayAt[bay].x, 0.25f, BayAt[bay].y)) : Vector3.zero;
        }

        /// <summary>In the hall, in front of the reception.</summary>
        public static Vector3 Hall(out float yaw)
        {
            IslandBuilding b = Building;
            yaw = b != null ? b.yaw + 180f : 0f;
            return b != null ? b.World(new Vector3(0f, 0.05f, -3.6f)) : Vector3.zero;
        }

        public static bool Inside(Vector3 world)
        {
            IslandBuilding b = Building;
            if (b == null)
            {
                return false;
            }
            Vector3 p = b.Local(world);
            return p.z < 0f && p.z > -b.depth && Mathf.Abs(p.x) < b.width * 0.5f && p.y > -1f && p.y < b.Height;
        }

        /// <summary>Close enough for the people of the hospital to come out with a stretcher: inside, and in front of it up to the street.</summary>
        public static bool AtDoor(Vector3 world)
        {
            IslandBuilding b = Building;
            if (b == null)
            {
                return false;
            }
            Vector3 p = b.Local(world);
            return p.z < 14f && p.z > -b.depth - 2f && Mathf.Abs(p.x) < b.width * 0.5f + 4f && p.y > -2f && p.y < (p.z < 0f ? b.Height : 5f);
        }

        // ---------------------------------------------------------------- the lifts

        /// <summary>The middle of a cabin along the front.</summary>
        public static float LiftX(int lift)
        {
            return LiftAt[Mathf.Clamp(lift, 0, Lifts - 1)];
        }

        /// <summary>Which storey somebody in the building stands on.</summary>
        public static int StoreyOf(Vector3 world)
        {
            IslandBuilding b = Building;
            return b == null ? 0 : Mathf.Clamp(Mathf.RoundToInt((b.Local(world).y - 0.3f) / FloorHigh), 0, Floors - 1);
        }

        /// <summary>
        /// Somebody inside sees nothing of another storey, except at the stairs: then it does not have to be drawn. Both places in the space of the building.
        /// </summary>
        public static bool OutOfSight(int storey, Vector3 eye, float width, float depth, float height)
        {
            bool inside = eye.z < -0.3f && eye.z > -depth + 0.3f && Mathf.Abs(eye.x) < width * 0.5f - 0.3f && eye.y > 0f && eye.y < height;
            bool atStairs = eye.x > CoreLeft && eye.x < CoreRight && eye.z < HallZ;
            return inside && !atStairs && Mathf.FloorToInt(eye.y / FloorHigh) != storey;
        }

        /// <summary>The lift somebody stands in, or -1.</summary>
        public static int LiftOf(Vector3 world)
        {
            IslandBuilding b = Building;
            if (b == null || !Inside(world))
            {
                return -1;
            }
            Vector3 p = b.Local(world);
            for (int i = 0; i < Lifts; i++)
            {
                if (Mathf.Abs(p.x - LiftAt[i]) < LiftHalf + 0.05f && p.z < BackZ + 0.02f && p.z > LiftBack - 0.05f)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
