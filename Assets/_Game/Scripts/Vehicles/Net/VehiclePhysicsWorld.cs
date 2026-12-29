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
        /// <summary>A surface flatter than about 55 degrees is something to drive on, not a wall.</summary>
        private const float GroundAbove = 0.57f;
        private const float OnWheels = 0.8f;
        /// <summary>The upward part of a ramp's own up direction: between 2 and 26 degrees.</summary>
        private const float RampFlattest = 0.9994f;
        private const float RampSteepest = 0.9f;
        private static readonly RaycastHit[] Hits = new RaycastHit[MaxHits];
        private static readonly Collider[] Overlaps = new Collider[24];
        private static readonly Dictionary<int, int> SurfaceCache = new Dictionary<int, int>();
        private static readonly Dictionary<int, bool> RampCache = new Dictionary<int, bool>();
        private static readonly Dictionary<int, ulong> PlayerCache = new Dictionary<int, ulong>();

        /// <summary>Collider instance id to the car's network id, for every spawned car.</summary>
        private static readonly Dictionary<int, ulong> VehicleColliders = new Dictionary<int, ulong>();

        /// <summary>The boxes of trailers: a truck without one drives its low back under them.</summary>
        private static readonly HashSet<int> TrailerColliders = new HashSet<int>();

        private readonly BoxCollider own;
        private int configGeneration = -1;
        private string[] surfaceNames;

        public VehiclePhysicsWorld(BoxCollider own)
        {
            this.own = own;
        }

        /// <summary>The cab of a truck that pulls trailers: a box of its own above the low frame. Null for everything else.</summary>
        public BoxCollider Cab { get; set; }

        /// <summary>The trailer behind this truck, or the truck in front of this trailer: the two never bump into each other.</summary>
        public BoxCollider Partner { get; set; }
        public BoxCollider PartnerCab { get; set; }

        public static int Mask => Physics.DefaultRaycastLayers & ~(1 << 5);

        public static void RegisterVehicle(Collider collider, ulong networkId, bool trailer = false)
        {
            VehicleColliders[collider.GetInstanceID()] = networkId;
            if (trailer)
            {
                TrailerColliders.Add(collider.GetInstanceID());
            }
        }

        public static void UnregisterVehicle(Collider collider)
        {
            if (collider != null)
            {
                VehicleColliders.Remove(collider.GetInstanceID());
                TrailerColliders.Remove(collider.GetInstanceID());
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
                if (Ours(c) || Hits[i].distance >= best || c is CharacterController || IsVehicle(c))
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

        private bool Ours(Collider c)
        {
            return c == own || Cab != null && c == Cab || Partner != null && c == Partner || PartnerCab != null && c == PartnerCab;
        }

        public int Overlap(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
        {
            // The place of the vehicle itself: the box it asks about can be higher than the frame of a truck.
            return Overlap(own, Cab, centre, rotation, halfExtents, centre - rotation * new Vector3(0f, VehicleTuning.Clearance + halfExtents.y, 0f), contacts);
        }

        public int OverlapTrailer(Vector3 centre, Quaternion rotation, Vector3 halfExtents, VehicleContact[] contacts)
        {
            if (Partner == null || !Partner.enabled)
            {
                return 0;
            }
            return Overlap(Partner, null, centre, rotation, halfExtents, centre - rotation * Partner.center, contacts);
        }

        private int Overlap(BoxCollider box, BoxCollider cab, Vector3 centre, Quaternion rotation, Vector3 halfExtents, Vector3 origin, VehicleContact[] contacts)
        {
            int count = Physics.OverlapBoxNonAlloc(centre, halfExtents, Overlaps, rotation, Mask, QueryTriggerInteraction.Ignore);
            int found = 0;
            // Nothing lower than the belly of a car on its wheels is a wall: the nose that dips at the foot of a bridge touches the seams of the pavement.
            float low = (rotation * Vector3.up).y > OnWheels ? origin.y + VehicleTuning.Clearance : float.MinValue;
            for (int i = 0; i < count && found < contacts.Length; i++)
            {
                Collider other = Overlaps[i];
                if (Ours(other) || !other.enabled)
                {
                    continue;
                }
                if (other is CharacterController)
                {
                    contacts[found++] = new VehicleContact { pedestrian = true, otherId = PlayerId(other) };
                    continue;
                }
                bool under = cab != null && TrailerColliders.Contains(other.GetInstanceID());
                Vector3 direction = Vector3.zero;
                float depth = 0f;
                bool hit = !under && Physics.ComputePenetration(box, origin, rotation, other, other.transform.position, other.transform.rotation, out direction, out depth);
                if (cab != null && Physics.ComputePenetration(cab, origin, rotation, other, other.transform.position, other.transform.rotation, out Vector3 above, out float deep) && (!hit || deep > depth))
                {
                    hit = true;
                    direction = above;
                    depth = deep;
                }
                if (!hit)
                {
                    continue;
                }
                Vector2 flat = new Vector2(direction.x, direction.z);
                bool vehicle = VehicleColliders.TryGetValue(other.GetInstanceID(), out ulong id);
                if (flat.sqrMagnitude < 0.0001f || !vehicle && (direction.y > GroundAbove || other.bounds.max.y < low || IsRamp(other)))
                {
                    // Pushed (mostly) up: that is ground or the deck of a bridge, the wheels deal with it.
                    continue;
                }
                float horizontal = flat.magnitude;
                flat /= horizontal;
                contacts[found++] = new VehicleContact
                {
                    normal = flat, depth = depth * horizontal + 0.001f, otherVehicle = vehicle, otherId = vehicle ? id : 0
                };
            }
            return found;
        }

        /// <summary>
        /// A flat box that is tilted a little: one piece of a ramp or of an arched bridge. Such a bridge is a row of boxes, and the end of the
        /// next one, hidden inside the one before it, would stop the nose of a car like a wall. The wheels decide whether it can be climbed.
        /// </summary>
        private static bool IsRamp(Collider collider)
        {
            int key = collider.GetInstanceID();
            if (!RampCache.TryGetValue(key, out bool ramp))
            {
                Transform t = collider.transform;
                Vector3 up = t.up;
                Vector3 size = collider is BoxCollider box ? Vector3.Scale(box.size, t.lossyScale) : Vector3.zero;
                ramp = up.y > RampSteepest && up.y < RampFlattest && size.y > 0f && size.y < size.x * 0.5f && size.y < size.z * 0.5f;
                RampCache[key] = ramp;
            }
            return ramp;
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

        /// <summary>The config's name of a surface that <see cref="ProbeGround"/> found.</summary>
        public string SurfaceName(int surface)
        {
            return surfaceNames != null && surface >= 0 && surface < surfaceNames.Length ? surfaceNames[surface] : string.Empty;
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
