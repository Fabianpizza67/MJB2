using CityGame.Network;
using CityGame.Player;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Server: what somebody points at, worked out from where the server has them and where they look. Bodies are measured, walls and cars are hit by a ray.</summary>
    public static class LifeAim
    {
        /// <summary>Metres from the side of a car to somebody who does something with it.</summary>
        private const float CarReach = 3f;
        private const float BodyRadius = 0.42f;
        private const float BodyHeight = 1.85f;

        private static bool Eye(ulong clientId, out Vector3 from, out Vector3 way)
        {
            from = way = Vector3.zero;
            if (!ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return false;
            }
            PlayerController controller = player.GetComponent<PlayerController>();
            from = player.transform.position + Vector3.up * ServerChecks.EyeHeight;
            way = Quaternion.Euler(controller.LookPitch, player.transform.eulerAngles.y, 0f) * Vector3.forward;
            return true;
        }

        /// <summary>How far along a line somebody who stands at <paramref name="feet"/> is hit, or a negative number.</summary>
        public static float Along(Vector3 from, Vector3 way, Vector3 feet, float range)
        {
            Vector3 flat = new Vector3(way.x, 0f, way.z);
            float speed = flat.magnitude;
            if (speed < 0.05f)
            {
                return -1f;
            }
            Vector3 to = feet - from;
            float t = (to.x * flat.x + to.z * flat.z) / (speed * speed);
            if (t < 0f || t > range)
            {
                return -1f;
            }
            Vector3 at = from + way * t;
            float side = new Vector2(at.x - feet.x, at.z - feet.z).magnitude;
            return side < BodyRadius && at.y > feet.y - 0.1f && at.y < feet.y + BodyHeight ? t : -1f;
        }

        public static ulong Person(ulong clientId, float range)
        {
            if (!Eye(clientId, out Vector3 from, out Vector3 way))
            {
                return ulong.MaxValue;
            }
            ulong best = ulong.MaxValue;
            float nearest = Physics.Raycast(from, way, out RaycastHit hit, range, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore) ? hit.distance : range;
            foreach (NetworkClient other in NetworkManager.Singleton.ConnectedClientsList)
            {
                if (other.PlayerObject == null || other.ClientId == clientId)
                {
                    continue;
                }
                float t = Along(from, way, other.PlayerObject.transform.position, nearest);
                if (t >= 0f)
                {
                    nearest = t;
                    best = other.ClientId;
                }
            }
            return best;
        }

        public static VehicleEntry Car(ulong clientId, float range)
        {
            if (!VehicleService.Exists || !Eye(clientId, out Vector3 from, out Vector3 way))
            {
                return null;
            }
            VehicleEntry best = null;
            float nearest = range;
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                if (car.net == null || !car.net.IsSpawned)
                {
                    continue;
                }
                Vector3 to = car.net.transform.position + Vector3.up * 0.8f - from;
                float distance = to.magnitude;
                // A little wider far away: a radar gun is not a sniper rifle.
                if (distance < nearest && Vector3.Angle(way, to) < Mathf.Max(3f, Mathf.Atan2(1.6f, distance) * Mathf.Rad2Deg)
                    && (!Physics.Raycast(from, to / distance, out RaycastHit hit, distance - 3f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore)))
                {
                    nearest = distance;
                    best = car;
                }
            }
            return best;
        }

        public static VehicleEntry CarNear(ulong clientId)
        {
            return VehicleService.Exists && ServerChecks.TryGetPlayer(clientId, out NetworkObject player) ? VehicleService.Current.CarBeside(clientId, player.transform.position, CarReach) : null;
        }

        public static bool IsBehind(ulong clientId, ulong other)
        {
            if (!ServerChecks.TryGetPlayer(clientId, out NetworkObject me) || !ServerChecks.TryGetPlayer(other, out NetworkObject them))
            {
                return false;
            }
            Vector3 to = them.transform.position - me.transform.position;
            to.y = 0f;
            return to.sqrMagnitude > 0.01f && Vector3.Dot(to.normalized, them.transform.forward) > 0.35f;
        }
    }
}
