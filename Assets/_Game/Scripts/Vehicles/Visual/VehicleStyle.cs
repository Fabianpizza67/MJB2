using UnityEngine;

namespace CityGame.Vehicles
{
    public enum VehicleShape : byte
    {
        Hatchback,
        Sedan,
        Estate,
        Suv,
        Coupe,
        /// <summary>From here on: vehicles for work.</summary>
        Van,
        Truck,
        Tractor,
        /// <summary>A truck with a bed behind the seats and a plate for a trailer.</summary>
        Semi,
        Trailer,
        Lifter
    }

    /// <summary>
    /// The shape of a car body in its own space (metres, origin on the ground at the centre, +Z the nose), worked out from the model's
    /// sizes and seat layout so the interior always fits around the seats. A few known models get their own touches (the supercar's
    /// spoiler, the police livery); any new model from vehicles.config.json gets a sensible shape from its tier.
    /// </summary>
    public sealed class VehicleStyle
    {
        public const float WheelInset = 0.03f;

        public VehicleShape shape;
        public float length;
        public float width;
        public float height;
        public float halfLength;
        public float halfWidth;
        public float bottomY;
        public float beltY;
        public float hoodFrontY;
        public float roofY;
        public float windshieldBottomZ;
        public float roofFrontZ;
        public float roofRearZ;
        public float rearGlassBottomZ;
        public float trunkY;
        public float cabinInset;
        public float frontAxleZ;
        public float rearAxleZ;
        public float wheelRadius;
        public float wheelX;
        public float wheelWidth;
        /// <summary>The rear wheels: the same as the front ones, but not on a tractor.</summary>
        public float rearRadius;
        public float rearWidth;
        public float rearX;
        /// <summary>The top of the closed box behind the cab; 0 without one.</summary>
        public float boxTop;
        /// <summary>For a trailer: what kind it is.</summary>
        public string body = string.Empty;
        public bool spoiler;
        /// <summary>What a garage hung on it (only the parts that change the shape).</summary>
        public CarTuning tuned;
        public bool police;
        public bool lightBar;

        /// <summary>Yellow with stripes, and a bed instead of crates in the back.</summary>
        public bool ambulance;
        public bool electric;
        public bool rearDoors;
        public byte paintGloss = 235;

        public bool Work => shape >= VehicleShape.Van;
        /// <summary>No cab: no windows, doors or car interior.</summary>
        public bool Open => shape == VehicleShape.Tractor || shape == VehicleShape.Trailer || shape == VehicleShape.Lifter;

        /// <summary>The back of the cab of a truck with a bed, and the low deck behind it.</summary>
        public const float SleeperRear = -0.42f;
        public const float DeckY = 0.95f;

        /// <summary>The floor of the box of a truck.</summary>
        public const float TruckFloorY = 1.2f;

        /// <summary>The back somebody can walk into, or null.</summary>
        public CargoRoom room;

        public static VehicleStyle For(VehicleModelConfig model, VehicleLayout layout)
        {
            VehicleStyle s = new VehicleStyle
            {
                length = model.length, width = model.width, height = model.height, halfLength = model.length * 0.5f, halfWidth = model.width * 0.5f,
                wheelRadius = model.wheel_radius, frontAxleZ = model.wheelbase * 0.47f, rearAxleZ = -model.wheelbase * 0.53f,
                wheelX = model.track * 0.5f, wheelWidth = Mathf.Clamp(model.width * 0.11f, 0.18f, 0.27f), electric = model.Energy == EnergyKind.Electric,
                rearDoors = layout.seats > 2
            };
            switch (model.Tier)
            {
                case VehicleTier.Cheap: s.shape = VehicleShape.Hatchback; break;
                case VehicleTier.Super: s.shape = VehicleShape.Coupe; break;
                case VehicleTier.Police: s.shape = VehicleShape.Sedan; break;
                default: s.shape = model.height > 1.62f ? VehicleShape.Suv : VehicleShape.Sedan; break;
            }
            switch (model.id)
            {
                case "lindro_familia": s.shape = VehicleShape.Estate; break;
                case "corvane_eq": s.shape = VehicleShape.Sedan; s.paintGloss = 255; break;
                case "astrel_terra": s.shape = VehicleShape.Suv; break;
                case "velcore_fulmine": s.shape = VehicleShape.Coupe; s.spoiler = true; s.paintGloss = 255; break;
                case "corvane_halden": s.shape = VehicleShape.Estate; s.paintGloss = 255; break;
                case "politie": s.police = true; s.lightBar = true; break;
                case VehicleModelConfig.AmbulanceId: s.ambulance = true; s.lightBar = true; break;
            }
            if (model.IsWork)
            {
                s.shape = model.kind == "van" ? VehicleShape.Van : model.kind == "truck" ? VehicleShape.Truck : model.IsSemi ? VehicleShape.Semi : model.IsTrailer ? VehicleShape.Trailer
                    : model.kind == "lifter" ? VehicleShape.Lifter : VehicleShape.Tractor;
                s.body = model.body;
                s.paintGloss = 200;
            }
            // Tyres stand a little inside the widest line of the body, whatever the physics track is: in the arch, never through the side.
            s.wheelX = s.halfWidth - WheelInset - s.wheelWidth * 0.5f;
            s.rearRadius = s.wheelRadius;
            s.rearWidth = s.wheelWidth;
            s.rearX = s.wheelX;
            if (model.Tier == VehicleTier.Police)
            {
                s.police = true;
                s.lightBar = true;
            }

            s.bottomY = Mathf.Max(0.16f, s.wheelRadius * 0.62f);
            s.beltY = layout.cushionY + (s.shape == VehicleShape.Coupe ? 0.3f : 0.38f);
            s.beltY = Mathf.Min(s.beltY, s.height - 0.42f);
            s.hoodFrontY = s.beltY - (s.shape == VehicleShape.Coupe ? 0.22f : s.shape == VehicleShape.Suv ? 0.06f : 0.14f);
            s.roofY = s.height;
            if (s.Work)
            {
                s.Working(layout);
                return s;
            }
            s.cabinInset = s.shape == VehicleShape.Suv ? 0.08f : s.shape == VehicleShape.Coupe ? 0.2f : 0.14f;
            s.windshieldBottomZ = Mathf.Min(layout.dashZ + 0.3f, s.halfLength - 0.75f);
            float rake = s.shape == VehicleShape.Coupe ? 0.95f : s.shape == VehicleShape.Suv ? 0.55f : 0.72f;
            s.roofFrontZ = s.windshieldBottomZ - rake;
            bool twoRows = layout.seats > 2;
            s.roofRearZ = twoRows ? layout.rearRowZ - 0.25f : layout.frontRowZ - 0.4f;
            switch (s.shape)
            {
                case VehicleShape.Hatchback:
                    s.roofRearZ = Mathf.Min(s.roofRearZ, -s.halfLength + 0.35f);
                    s.rearGlassBottomZ = -s.halfLength + 0.12f;
                    s.trunkY = s.beltY;
                    break;
                case VehicleShape.Estate:
                case VehicleShape.Suv:
                    s.roofRearZ = -s.halfLength + 0.3f;
                    s.rearGlassBottomZ = -s.halfLength + 0.12f;
                    s.trunkY = s.beltY;
                    break;
                case VehicleShape.Coupe:
                    s.rearGlassBottomZ = s.roofRearZ - 0.85f;
                    s.trunkY = s.beltY - 0.02f;
                    break;
                default:
                    s.rearGlassBottomZ = s.roofRearZ - 0.6f;
                    s.trunkY = s.beltY + 0.02f;
                    break;
            }
            s.rearGlassBottomZ = Mathf.Max(s.rearGlassBottomZ, -s.halfLength + 0.1f);
            return s;
        }

        /// <summary>A cab for two with a steep window, and the load behind it.</summary>
        private void Working(VehicleLayout layout)
        {
            if (shape == VehicleShape.Trailer)
            {
                Behind();
                return;
            }
            roofY = shape == VehicleShape.Truck ? Mathf.Min(height, 2.45f) : shape == VehicleShape.Semi ? Mathf.Min(height - 0.35f, 2.72f) : height;
            beltY = Mathf.Min(layout.cushionY + 0.38f, roofY - 0.5f);
            hoodFrontY = beltY - 0.06f;
            cabinInset = 0.1f;
            windshieldBottomZ = Mathf.Min(layout.dashZ + 0.3f, halfLength - 0.6f);
            roofFrontZ = windshieldBottomZ - 0.45f;
            roofRearZ = layout.frontRowZ - 0.45f;
            rearGlassBottomZ = roofRearZ - 0.06f;
            trunkY = beltY;
            boxTop = Open ? 0f : height;
            if (shape == VehicleShape.Semi)
            {
                // The cab goes on behind the seats, for the bed; then there is only the low deck with the plate.
                roofRearZ = SleeperRear + 0.06f;
                rearGlassBottomZ = SleeperRear;
                trunkY = DeckY;
                boxTop = 0f;
            }
            if (shape == VehicleShape.Tractor)
            {
                wheelWidth = 0.26f;
                wheelX = halfWidth - WheelInset - wheelWidth * 0.5f;
                rearRadius = wheelRadius * 1.55f;
                rearWidth = 0.42f;
                rearX = halfWidth - WheelInset - rearWidth * 0.5f;
            }
        }

        /// <summary>A trailer: two axles far back, and a tail with lamps under the floor.</summary>
        private void Behind()
        {
            float axle = TrailerShape.Axle(length);
            frontAxleZ = axle + TrailerShape.AxleSpread;
            rearAxleZ = axle - TrailerShape.AxleSpread;
            bottomY = 0.5f;
            beltY = TrailerShape.FloorY - 0.1f;
            hoodFrontY = beltY;
            trunkY = beltY;
            roofY = height;
            windshieldBottomZ = halfLength - 0.3f;
            roofFrontZ = halfLength - 0.4f;
            roofRearZ = 0f;
            rearGlassBottomZ = -halfLength + 0.4f;
        }
    }
}
