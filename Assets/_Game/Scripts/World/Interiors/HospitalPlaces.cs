using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// Where things are in the hospital, for the server and for the rooms themselves (see <see cref="HospitalRooms"/>): beds, bays for ambulances, the door.
    /// Local places are in the building: x along the front, z negative inwards. Any thread.
    /// </summary>
    public static class HospitalPlaces
    {
        public const string Kind = "hospital";

        // Walls: the corridor lies between the rooms at the street and the rooms at the back.
        public const float HallZ = -9f;
        public const float BackZ = -12f;
        public const float HallX = 7.6f;
        public const float PharmacyX = -14.8f;
        public const float TreatX = 14.8f;
        public const float WardX = -3.4f;
        public const float ScanX = 5.8f;
        public const float LockerX = 13f;

        /// <summary>The top of a mattress above the floor.</summary>
        public const float BedTop = 0.66f;

        /// <summary>x, z and how somebody in it is turned: the feet point that way.</summary>
        private static readonly Vector3[] BedAt =
        {
            new Vector3(-19.6f, -24.55f, 0f), new Vector3(-15.4f, -24.55f, 0f), new Vector3(-11.2f, -24.55f, 0f),
            new Vector3(-19.6f, -13.45f, 180f), new Vector3(-15.4f, -13.45f, 180f), new Vector3(-11.2f, -13.45f, 180f),
            new Vector3(11.2f, -3.6f, 180f), new Vector3(18.4f, -3.6f, 180f), new Vector3(1.2f, -20.4f, 0f)
        };

        /// <summary>The ward: the rest are the treatment rooms and the scanner.</summary>
        public const int WardBeds = 6;

        /// <summary>In front of the building, beside the entrance.</summary>
        private static readonly Vector3[] BayAt = { new Vector3(12.6f, 6.4f, 0f), new Vector3(16.6f, 6.4f, 0f), new Vector3(20.6f, 6.4f, 0f) };

        public static IslandBuilding Building => IslandData.Current.Find(Kind);
        public static bool Exists => Building != null;
        public static int Beds => BedAt.Length;
        public static int Bays => BayAt.Length;

        public static Vector3 LocalBed(int bed, out float yaw)
        {
            Vector3 b = BedAt[Mathf.Clamp(bed, 0, BedAt.Length - 1)];
            yaw = b.z;
            return new Vector3(b.x, 0f, b.y);
        }

        /// <summary>Where the feet of the transform of somebody in this bed go: on the mattress, in its middle.</summary>
        public static Vector3 Bed(int bed, out float yaw)
        {
            IslandBuilding b = Building;
            if (b == null)
            {
                yaw = 0f;
                return Vector3.zero;
            }
            Vector3 at = LocalBed(bed, out float local);
            yaw = b.yaw + local;
            return b.World(at + Vector3.up * BedTop);
        }

        /// <summary>On the floor beside a bed.</summary>
        public static Vector3 BesideBed(int bed, out float yaw)
        {
            IslandBuilding b = Building;
            if (b == null)
            {
                yaw = 0f;
                return Vector3.zero;
            }
            Vector3 at = LocalBed(bed, out float local);
            yaw = b.yaw + local;
            return b.World(at + Quaternion.Euler(0f, local, 0f) * new Vector3(1.05f, 0f, 0.35f) + Vector3.up * 0.05f);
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
                float far = (new Vector2(here.x, here.z) - new Vector2(BedAt[i].x, BedAt[i].y)).sqrMagnitude;
                if (far < nearest && Mathf.Abs(here.y) < 3f)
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
            return p.z < 0f && p.z > -b.depth && Mathf.Abs(p.x) < b.width * 0.5f && p.y > -1f && p.y < 4f;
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
            return p.z < 14f && p.z > -b.depth - 2f && Mathf.Abs(p.x) < b.width * 0.5f + 4f && p.y > -2f && p.y < 5f;
        }
    }
}
