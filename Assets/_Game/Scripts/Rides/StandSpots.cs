using CityGame.Vehicles;
using CityGame.World;
using UnityEngine;

namespace CityGame.Rides
{
    /// <summary>Finds a place to stand for somebody who gets off.</summary>
    public static class StandSpots
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>The ground under a point close to its height.</summary>
        public static bool Floor(Vector3 p, float up, float down, out float height)
        {
            height = 0f;
            float best = float.MaxValue;
            int count = Physics.RaycastNonAlloc(p + Vector3.up * up, Vector3.down, Hits, up + down, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < best && !(Hits[i].collider is CharacterController) && !VehiclePhysicsWorld.IsVehicle(Hits[i].collider) && Hits[i].normal.y > 0.6f)
                {
                    best = Hits[i].distance;
                    height = Hits[i].point.y;
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Dry ground with room for a person.</summary>
        public static bool Stand(Vector3 p, out Vector3 spot)
        {
            spot = p;
            if (!Floor(p, 0.9f, 1.2f, out float ground) || ground < MapLayout.WaterLevel + 0.03f)
            {
                return false;
            }
            spot.y = ground + 0.05f;
            return !Physics.CheckCapsule(spot + Vector3.up * 0.45f, spot + Vector3.up * 1.45f, 0.33f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }
    }
}
