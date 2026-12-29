using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What a car touched in one step.</summary>
    public struct VehicleContact
    {
        /// <summary>Horizontal direction that pushes the car out (unit length).</summary>
        public Vector2 normal;
        public float depth;
        /// <summary>A walking player: the car is not stopped, the server decides what happens to the person.</summary>
        public bool pedestrian;
        /// <summary>Network object id of the player or the other car, 0 for the world.</summary>
        public ulong otherId;
        public bool otherVehicle;
    }

    /// <summary>
    /// The world as a car feels it: the ground under each wheel and what the body bumps into. The game uses
    /// <see cref="VehiclePhysicsWorld"/> (Unity physics, the same colliders on client and server); tests use a flat world.
    /// </summary>
    public interface IVehicleWorld
    {
        /// <summary>Casts down from <paramref name="from"/>. True with the distance, ground normal and surface index on a hit.</summary>
        bool ProbeGround(Vector3 from, float length, out float distance, out Vector3 normal, out int surface);

        /// <summary>
        /// Fills <paramref name="contacts"/> with everything the collision box overlaps at this pose (not the car itself) and returns how many.
        /// </summary>
        int Overlap(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts);

        /// <summary>The same for the box of the trailer behind it. The truck and its trailer never touch each other.</summary>
        int OverlapTrailer(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
        {
            return Overlap(centre, rotation, halfExtents, contacts);
        }
    }

    /// <summary>An endless flat floor at a height, with optional walls, for the self-tests.</summary>
    public sealed class FlatVehicleWorld : IVehicleWorld
    {
        public float height;
        public int surface;
        /// <summary>A wall at z = wallZ facing south (-Z) when set.</summary>
        public bool hasWall;
        public float wallZ;

        public bool ProbeGround(Vector3 from, float length, out float distance, out Vector3 normal, out int surfaceIndex)
        {
            distance = from.y - height;
            normal = Vector3.up;
            surfaceIndex = surface;
            return distance >= 0f && distance <= length;
        }

        public int Overlap(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
        {
            if (!hasWall)
            {
                return 0;
            }
            // Furthest reach of the rotated box along +Z.
            Vector3 ax = rotation * new Vector3(halfExtents.x, 0f, 0f);
            Vector3 az = rotation * new Vector3(0f, 0f, halfExtents.z);
            Vector3 ay = rotation * new Vector3(0f, halfExtents.y, 0f);
            float reach = Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z);
            float depth = centre.z + reach - wallZ;
            if (depth <= 0f || contacts.Length == 0)
            {
                return 0;
            }
            contacts[0] = new VehicleContact { normal = new Vector2(0f, -1f), depth = depth };
            return 1;
        }
    }
}
