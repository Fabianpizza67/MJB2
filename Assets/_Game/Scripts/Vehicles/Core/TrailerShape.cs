using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Where a trailer is held and where it rolls, in its own space (origin on the ground under its middle, +Z towards the truck), and where a truck
    /// holds it. The simulation, the server and the pictures all use these.
    /// </summary>
    public static class TrailerShape
    {
        /// <summary>The pin stands this far behind the front of the trailer: it swings round behind the cab without touching it.</summary>
        private const float PinBehindFront = 0.8f;
        private const float AxlePart = 0.27f;
        private const float LegsPart = 0.19f;

        /// <summary>The two axles are this far before and behind the middle of the group.</summary>
        public const float AxleSpread = 0.6f;

        /// <summary>The upper side of the plate the pin sits in, and of the floor over it.</summary>
        public const float PlateY = 1.12f;
        public const float FloorY = 1.25f;

        /// <summary>The plate lies a little before the rear axle of the truck.</summary>
        private const float PlateBeforeAxle = 0.27f;

        /// <summary>The furthest a trailer turns against the truck.</summary>
        public const float MostDegrees = 78f;

        /// <summary>How near the pin has to be to the plate to close, along the truck and across, and how crooked the two may stand.</summary>
        public const float CloseAlong = 1.1f;
        public const float CloseAcross = 0.6f;
        public const float CloseDegrees = 60f;

        public static float Pin(float length)
        {
            return length * 0.5f - PinBehindFront;
        }

        public static float Axle(float length)
        {
            return -length * AxlePart;
        }

        /// <summary>The legs it stands on without a truck.</summary>
        public static float Legs(float length)
        {
            return length * LegsPart;
        }

        /// <summary>From the pin to the middle of the axles.</summary>
        public static float Reach(float length)
        {
            return Pin(length) - Axle(length);
        }

        /// <summary>The plate on a truck with this wheelbase.</summary>
        public static float Plate(float wheelbase)
        {
            return -wheelbase * 0.53f + PlateBeforeAxle;
        }

        /// <summary>The place of a trailer whose pin sits at a point, over the ground.</summary>
        public static Vector3 Behind(Vector3 pin, float yaw, float length)
        {
            return pin - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * Pin(length);
        }

        /// <summary>Is the pin of a trailer near enough to the plate of a truck to close?</summary>
        public static bool Fits(Vector3 truck, float truckYaw, float wheelbase, Vector3 trailer, float trailerYaw, float length)
        {
            Vector3 pin = trailer + Quaternion.Euler(0f, trailerYaw, 0f) * Vector3.forward * Pin(length);
            Vector3 local = Quaternion.Euler(0f, -truckYaw, 0f) * (pin - truck);
            return Mathf.Abs(local.z - Plate(wheelbase)) <= CloseAlong && Mathf.Abs(local.x) <= CloseAcross && Mathf.Abs(local.y) < 1.2f
                && Mathf.Abs(Mathf.DeltaAngle(truckYaw, trailerYaw)) <= CloseDegrees;
        }
    }

    /// <summary>What a vehicle carries and pulls, as the simulation needs it. The same on the server and on the computer of the driver.</summary>
    public struct VehicleRig
    {
        private const float PinShare = 0.3f;

        /// <summary>Kilograms in the vehicle itself.</summary>
        public float load;
        public bool coupled;
        /// <summary>The trailer, empty and as it is now.</summary>
        public float trailerEmpty;
        public float trailerMass;
        /// <summary>What it may weigh.</summary>
        public float trailerMost;
        /// <summary>The plate on the truck, the pin on the trailer, and from the pin to its axles.</summary>
        public float plate;
        public float pin;
        public float reach;
        public Vector3 boxHalf;
        public float boxY;

        public bool Any => coupled || load > 0f;

        /// <summary>What presses on the driven wheels.</summary>
        public float OnPin => trailerMass * PinShare;

        /// <summary>0 empty .. 1 full (and more: too heavy).</summary>
        public float Fullness => coupled ? Mathf.Clamp((trailerMass - trailerEmpty) / Mathf.Max(1f, trailerMost - trailerEmpty), 0f, 1.5f) : 0f;

        public static VehicleRig Of(VehicleModelConfig truck, float load, VehicleModelConfig trailer, float trailerLoad)
        {
            VehicleRig r = new VehicleRig { load = Mathf.Max(0f, load) };
            if (trailer == null || !trailer.IsTrailer || !truck.IsSemi)
            {
                return r;
            }
            r.coupled = true;
            r.trailerEmpty = trailer.mass_kg;
            r.trailerMass = trailer.mass_kg + Mathf.Max(0f, trailerLoad);
            r.trailerMost = trailer.mass_kg + Mathf.Max(1000f, trailer.load_kg);
            r.plate = TrailerShape.Plate(truck.wheelbase);
            r.pin = TrailerShape.Pin(trailer.length);
            r.reach = TrailerShape.Reach(trailer.length);
            // The space under the floor stays free: only what sticks out hits something.
            const float low = 0.45f;
            r.boxHalf = new Vector3(trailer.width * 0.5f - 0.03f, (trailer.height - low) * 0.5f, trailer.length * 0.5f - 0.03f);
            r.boxY = low + r.boxHalf.y;
            return r;
        }
    }
}
