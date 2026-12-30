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

        /// <summary>Degrees that the next look is off, set by a gun just before it asks who is hit.</summary>
        public static float Spread { get; set; }

        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        /// <summary>
        /// The first wall, car or thing on a line. The solid shapes of players do not count, the own one either: bodies are measured by <see cref="Along"/>, and
        /// their shape would stop the line just before the body that it should find.
        /// </summary>
        public static bool Solid(Vector3 from, Vector3 way, float range, out RaycastHit hit)
        {
            hit = default;
            int count = Physics.RaycastNonAlloc(from, way, Hits, range, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < nearest && !(Hits[i].collider is CharacterController))
                {
                    nearest = Hits[i].distance;
                    hit = Hits[i];
                }
            }
            return nearest < float.MaxValue;
        }

        public static bool Eye(ulong clientId, out Vector3 from, out Vector3 way)
        {
            from = way = Vector3.zero;
            if (!ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return false;
            }
            PlayerController controller = player.GetComponent<PlayerController>();
            from = player.transform.position + Vector3.up * ServerChecks.EyeHeight;
            // A hurt arm or the shakes: nobody can aim straight with those, and it is the server that says where the shot goes.
            float shake = LifeWorld.Exists ? LifeWorld.Current.Medical.Shake(LifeWorld.Current.OwnerOf(clientId)) : 0f;
            shake += Spread;
            Vector2 off = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;
            way = Quaternion.Euler(controller.LookPitch + off.y, player.transform.eulerAngles.y + off.x, 0f) * Vector3.forward;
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

        /// <summary>The same for a body that stands somewhere without a player: how far away it is hit, or a negative number.</summary>
        public static float BodyAlong(ulong clientId, Vector3 feet, float range)
        {
            if (!Eye(clientId, out Vector3 from, out Vector3 way))
            {
                return -1f;
            }
            float free = Solid(from, way, range, out RaycastHit hit) ? hit.distance : range;
            return Along(from, way, feet, free);
        }

        public static ulong Person(ulong clientId, float range)
        {
            if (!Eye(clientId, out Vector3 from, out Vector3 way))
            {
                return ulong.MaxValue;
            }
            ulong best = ulong.MaxValue;
            float nearest = Solid(from, way, range, out RaycastHit hit) ? hit.distance : range;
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

        /// <summary>The first wall, car or thing that somebody looks at.</summary>
        public static bool Look(ulong clientId, float range, out RaycastHit hit)
        {
            hit = default;
            return Eye(clientId, out Vector3 from, out Vector3 way) && Solid(from, way, range, out hit);
        }

        /// <summary>Somebody has another in front of them.</summary>
        public static bool Faces(ulong clientId, ulong other)
        {
            if (!ServerChecks.TryGetPlayer(clientId, out NetworkObject me) || !ServerChecks.TryGetPlayer(other, out NetworkObject them))
            {
                return false;
            }
            Vector3 to = them.transform.position - me.transform.position;
            to.y = 0f;
            return to.sqrMagnitude < 0.01f || Vector3.Dot(to.normalized, me.transform.forward) > 0.3f;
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
                    && (!Solid(from, to / distance, distance - 3f, out RaycastHit hit)))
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
