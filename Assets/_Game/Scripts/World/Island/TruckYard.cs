using System;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>
    /// The concrete strip north of the cargo quay, where trucks and trailers stand: they do not fit in a parking bay. Two rows with a lane between them; all
    /// noses point east, to the way out. Drive past a trailer, and back up straight.
    /// </summary>
    public static class TruckYard
    {
        private const float North = 102.3f;
        private const float South = 91f;
        private const float East = 90f;

        /// <summary>x, z, yaw.</summary>
        public static readonly Vector3[] Trailers = Row(884.5f, 17.5f, 5);
        public static readonly Vector3[] Trucks = Row(966f, 7f, 4);

        /// <summary>Where the forklift of the yard stands: x, z, yaw.</summary>
        public static readonly Vector3 Lifter = new Vector3(1000.5f, 95f, 270f);

        /// <summary>The middle of the yard, for the way there on the map.</summary>
        public static readonly Vector3 Middle = new Vector3(972f, 0f, 96.5f);

        /// <summary>Under the crane, between its legs.</summary>
        public static readonly Vector3 UnderCrane = new Vector3(1013f, 0f, 84f);

        private static Vector3[] Row(float x, float step, int count)
        {
            Vector3[] all = new Vector3[count * 2];
            for (int i = 0; i < count; i++)
            {
                // From the exit inwards: the nearest place is given away first.
                float at = x + (count - 1 - i) * step;
                all[i * 2] = new Vector3(at, North, East);
                all[i * 2 + 1] = new Vector3(at, South, East);
            }
            return all;
        }

        /// <summary>A place nobody stands on, or false when the yard is full. The nearest to the exit first.</summary>
        public static bool Free(bool trailer, Func<Vector3, bool> taken, out Vector3 spot, out float yaw)
        {
            Vector3[] all = trailer ? Trailers : Trucks;
            for (int i = 0; i < all.Length; i++)
            {
                Vector3 at = new Vector3(all[i].x, GroundAt(all[i].x, all[i].y), all[i].y);
                if (!taken(at))
                {
                    spot = at;
                    yaw = all[i].z;
                    return true;
                }
            }
            spot = default;
            yaw = 0f;
            return false;
        }

        private static float GroundAt(float x, float z)
        {
            return Physics.Raycast(new Vector3(x, 20f, z), Vector3.down, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.point.y < 2f
                ? hit.point.y : MapLayout.SidewalkTop;
        }
    }
}
