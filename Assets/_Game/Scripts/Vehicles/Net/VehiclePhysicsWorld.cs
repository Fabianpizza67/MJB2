using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The real world for the car simulation: ray casts for the wheels and an overlap box for the body against the city's colliders,
    /// which exist on the client and on the headless server alike. Walking players are reported, not bumped into; other cars are solid.
    /// Allocation free after the first touch of each collider (results are cached per collider).
    /// </summary>
    public sealed class VehiclePhysicsWorld : IVehicleWorld
    {
        private const int MaxHits = 12;
        private static readonly RaycastHit[] Hits = new RaycastHit[MaxHits];
        private static readonly Collider[] Overlaps = new Collider[24];
        private static readonly Dictionary<int, int> SurfaceCache = new Dictionary<int, int>();
        private static readonly Dictionary<int, ulong> PlayerCache = new Dictionary<int, ulong>();

        /// <summary>Collider instance id to the car's network id, for every spawned car.</summary>
        private static readonly Dictionary<int, ulong> VehicleColliders = new Dictionary<int, ulong>();

        private readonly BoxCollider own;
        private int configGeneration = -1;
        private string[] surfaceNames;

        public VehiclePhysicsWorld(BoxCollider own)
        {
            this.own = own;
        }

        public static int Mask => Physics.DefaultRaycastLayers & ~(1 << 5);

        public static void RegisterVehicle(Collider collider, ulong networkId)
        {
            VehicleColliders[collider.GetInstanceID()] = networkId;
        }

        public static void UnregisterVehicle(Collider collider)
        {
            if (collider != null)
            {
                VehicleColliders.Remove(collider.GetInstanceID());
            }
        }

        public static bool IsVehicle(Collider collider)
        {
            return VehicleColliders.ContainsKey(collider.GetInstanceID());
        }

        public bool ProbeGround(Vector3 from, float length, out float distance, out Vector3 normal, out int surface)
        {
            distance = 0f;
            normal = Vector3.up;
            surface = 0;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, Hits, length, Mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Collider bestCollider = null;
            for (int i = 0; i < count; i++)
            {
                Collider c = Hits[i].collider;
                if (c == own || Hits[i].distance >= best || c is CharacterController || IsVehicle(c))
                {
                    continue;
                }
                best = Hits[i].distance;
                normal = Hits[i].normal;
                bestCollider = c;
            }
            if (bestCollider == null)
            {
                return false;
            }
            distance = best;
            surface = SurfaceOf(bestCollider);
            return true;
        }

        public int Overlap(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
        {
            int count = Physics.OverlapBoxNonAlloc(centre, halfExtents, Overlaps, rotation, Mask, QueryTriggerInteraction.Ignore);
            int found = 0;
            Vector3 origin = centre - rotation * own.center;
            for (int i = 0; i < count && found < contacts.Length; i++)
            {
                Collider other = Overlaps[i];
                if (other == own || !other.enabled)
                {
                    continue;
                }
                if (other is CharacterController)
                {
                    contacts[found++] = new VehicleContact { pedestrian = true, otherId = PlayerId(other) };
                    continue;
                }
                if (!Physics.ComputePenetration(own, origin, rotation, other, other.transform.position, other.transform.rotation, out Vector3 direction, out float depth))
                {
                    continue;
                }
                Vector2 flat = new Vector2(direction.x, direction.z);
                if (flat.sqrMagnitude < 0.0001f)
                {
                    // Pushed straight up or down: that is ground, the wheels deal with it.
                    continue;
                }
                float horizontal = flat.magnitude;
                flat /= horizontal;
                bool vehicle = VehicleColliders.TryGetValue(other.GetInstanceID(), out ulong id);
                contacts[found++] = new VehicleContact
                {
                    normal = flat, depth = depth * horizontal + 0.001f, otherVehicle = vehicle, otherId = vehicle ? id : 0
                };
            }
            return found;
        }

        private static ulong PlayerId(Collider collider)
        {
            int key = collider.GetInstanceID();
            if (!PlayerCache.TryGetValue(key, out ulong id))
            {
                Unity.Netcode.NetworkObject net = collider.GetComponentInParent<Unity.Netcode.NetworkObject>();
                id = net != null ? net.NetworkObjectId : 0;
                PlayerCache[key] = id;
            }
            return id;
        }

        /// <summary>Surface type from the names of the object, its parents and its material: bike lanes, cobbles, paving, grass, wood.</summary>
        private int SurfaceOf(Collider collider)
        {
            if (configGeneration != VehicleConfigStore.Generation)
            {
                configGeneration = VehicleConfigStore.Generation;
                SurfaceCache.Clear();
                VehicleConfig config = VehicleConfigStore.Current;
                surfaceNames = new string[config.surfaces.Length];
                for (int i = 0; i < surfaceNames.Length; i++)
                {
                    surfaceNames[i] = config.surfaces[i].name;
                }
            }
            int key = collider.GetInstanceID();
            if (SurfaceCache.TryGetValue(key, out int surface))
            {
                return surface;
            }
            surface = Classify(collider);
            SurfaceCache[key] = surface;
            return surface;
        }

        private int Classify(Collider collider)
        {
            Transform t = collider.transform;
            for (int depth = 0; t != null && depth < 3; depth++, t = t.parent)
            {
                int found = FromName(t.name);
                if (found >= 0)
                {
                    return found;
                }
            }
            Renderer renderer = collider.GetComponent<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null)
            {
                int found = FromName(renderer.sharedMaterial.name);
                if (found >= 0)
                {
                    return found;
                }
            }
            return Index("asphalt");
        }

        private int FromName(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("bike"))
            {
                return Index("bike_lane");
            }
            if (n.Contains("cobble"))
            {
                return Index("cobbles");
            }
            if (n.Contains("grass") || n.Contains("lawn"))
            {
                return Index("grass");
            }
            if (n.Contains("wood") || n.Contains("deck"))
            {
                return Index("wood");
            }
            if (n.Contains("paving") || n.Contains("sidewalk") || n.Contains("square") || n.Contains("quay") || n.Contains("pavement"))
            {
                return Index("paving");
            }
            if (n.Contains("road") || n.Contains("asphalt") || n.Contains("street"))
            {
                return Index("asphalt");
            }
            return -1;
        }

        private int Index(string surfaceName)
        {
            for (int i = 0; i < surfaceNames.Length; i++)
            {
                if (surfaceNames[i] == surfaceName)
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
