using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Rides
{
    /// <summary>The real city for <see cref="RideMotion"/>. People on foot are not walls: they step aside. Cars and buses are.</summary>
    public sealed class RideWorld : IRideWorld
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[12];
        private static readonly Collider[] Near = new Collider[24];
        private readonly Collider own;

        /// <summary>Also people on foot stop it (a bus).</summary>
        public bool peopleStop;

        public float Wet => VehicleWeather.Wetness;

        public RideWorld(Collider own)
        {
            this.own = own;
        }

        public bool Ground(Vector3 from, float length, out float height)
        {
            height = 0f;
            float best = float.MaxValue;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, Hits, length, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = Hits[i].collider;
                if (Hits[i].distance < best && c != own && !(c is CharacterController) && !VehiclePhysicsWorld.IsVehicle(c))
                {
                    best = Hits[i].distance;
                    height = Hits[i].point.y;
                }
            }
            return best < float.MaxValue;
        }

        public bool Free(in RideState at, RideSpec k)
        {
            Box(at, k, k.back, k.nose, 0f, out Vector3 centre, out Vector3 half);
            int count = Physics.OverlapBoxNonAlloc(centre, half, Near, at.Rotation, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Near[i] != own && (peopleStop || !(Near[i] is CharacterController)))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>The solid part of a body: raised by the kerb it can climb.</summary>
        public static void Box(in RideState at, RideSpec k, float from, float to, float wider, out Vector3 centre, out Vector3 half)
        {
            float low = Mathf.Max(k.clearance, k.stepUp + 0.04f);
            half = new Vector3(k.width * 0.5f + wider, (k.height - low) * 0.5f, (to - from) * 0.5f);
            centre = at.Position + at.Rotation * new Vector3(0f, low + half.y, (from + to) * 0.5f);
        }
    }
}
