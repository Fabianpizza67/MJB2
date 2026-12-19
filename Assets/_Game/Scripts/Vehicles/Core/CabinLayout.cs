using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>One flat thing on the dashboard at a place and an angle, in the car's own space. Its front faces the local -Z.</summary>
    public struct CabinPanel
    {
        public Vector3 centre;
        public Quaternion rotation;
        public Vector2 size;

        public CabinPanel(Vector3 centre, Quaternion rotation, Vector2 size)
        {
            this.centre = centre;
            this.rotation = rotation;
            this.size = size;
        }
    }

    /// <summary>
    /// Where everything inside a car is: steering wheel, instruments, centre screen, buttons, mirror, windows and how much room a body has.
    /// Worked out from the model's sizes only (no meshes), so the interior mesh, the lit screens, the look-and-click logic, the seated pose
    /// and the tests all use the same numbers.
    /// </summary>
    public sealed class CabinLayout
    {
        /// <summary>Degrees the steering wheel leans back from upright: the top of the rim is further from the driver than the bottom.</summary>
        public const float WheelTilt = 24f;
        public const float Lining = 0.055f;
        public const float InnerSide = 0.071f;

        public readonly VehicleLayout seats;
        public readonly VehicleStyle style;
        public readonly CabinLevel level;
        public readonly VehicleScreen screenKind;

        public readonly float driverX;
        public readonly float floorY;
        public readonly float beltY;
        public readonly float dashBack;
        public readonly float dashFront;
        public readonly float sideX;
        public readonly float roofY;
        public readonly float rearZ;

        /// <summary>How much lower than the standard the seats are bolted in a low car, so people fit under its roof.</summary>
        public readonly float seatSink;

        public readonly Vector3 wheelCentre;
        public readonly Quaternion wheelRotation;
        public readonly float wheelRadius;

        public readonly CabinPanel instruments;
        public readonly CabinPanel screen;
        public readonly Vector3 innerMirror;

        public CabinLayout(VehicleModelConfig model) : this(model, new VehicleLayout(model))
        {
        }

        public CabinLayout(VehicleModelConfig model, VehicleLayout layout) : this(model, layout, VehicleStyle.For(model, layout))
        {
        }

        public CabinLayout(VehicleModelConfig model, VehicleLayout layout, VehicleStyle s)
        {
            seats = layout;
            style = s;
            level = LevelOf(model.Tier);
            screenKind = model.Screen;
            driverX = layout.seatTop[0].x;
            // Low cars would have their floor under the car: it never goes lower than the sill.
            floorY = Mathf.Max(layout.floorY, s.bottomY + 0.03f);
            beltY = s.beltY;
            dashBack = layout.dashZ - 0.05f;
            dashFront = s.windshieldBottomZ - 0.04f;
            sideX = s.halfWidth - InnerSide;
            roofY = s.roofY - Lining;
            rearZ = Mathf.Max(s.rearGlassBottomZ, -s.halfLength + 0.24f);

            seatSink = Mathf.Clamp(0.9f - (roofY - layout.cushionY), 0f, Mathf.Max(0f, layout.cushionY - floorY - 0.09f));

            wheelRadius = s.shape == VehicleShape.Coupe ? 0.172f : s.shape == VehicleShape.Suv ? 0.19f : 0.183f;
            wheelCentre = new Vector3(driverX, beltY - 0.01f, layout.frontRowZ + 0.5f);
            wheelRotation = Quaternion.Euler(WheelTilt, 0f, 0f);

            // Low enough to be read through the upper half of the steering wheel, between its rim and the airbag.
            instruments = new CabinPanel(new Vector3(driverX, beltY - 0.018f, dashBack + 0.03f), Quaternion.Euler(14f, 0f, 0f), new Vector2(0.3f, 0.3f * 140f / 320f));
            switch (screenKind)
            {
                case VehicleScreen.Wide:
                    // From beside the driver's instruments to in front of the passenger.
                    screen = new CabinPanel(new Vector3(0.11f, beltY + 0.024f, dashBack + 0.005f), Quaternion.Euler(12f, 0f, 0f), new Vector2(0.56f, 0.21f));
                    break;
                case VehicleScreen.Big:
                    screen = new CabinPanel(new Vector3(0.03f, beltY + 0.02f, dashBack + 0.005f), Quaternion.Euler(12f, 0f, 0f), new Vector2(0.4f, 0.2f));
                    break;
                case VehicleScreen.Centre:
                    screen = new CabinPanel(new Vector3(0.01f, beltY - 0.005f, dashBack + 0.035f), Quaternion.Euler(12f, 0f, 0f), new Vector2(0.26f, 0.26f * 260f / 420f));
                    break;
                case VehicleScreen.Small:
                    screen = new CabinPanel(new Vector3(0f, beltY - 0.02f, dashBack + 0.04f), Quaternion.Euler(12f, 0f, 0f), new Vector2(0.17f, 0.102f));
                    break;
                default:
                    screen = default;
                    break;
            }
            innerMirror = new Vector3(0f, roofY - 0.075f, s.roofFrontZ - 0.02f);
        }

        public static CabinLevel LevelOf(VehicleTier tier)
        {
            switch (tier)
            {
                case VehicleTier.Cheap: return CabinLevel.Cheap;
                case VehicleTier.Top:
                case VehicleTier.Super: return CabinLevel.Top;
                default: return CabinLevel.Mid;
            }
        }

        /// <summary>The top of a seat's cushion as it is drawn and sat on.</summary>
        public Vector3 SeatTop(int seat)
        {
            return seats.seatTop[Mathf.Clamp(seat, 0, seats.seats - 1)] + new Vector3(0f, -seatSink, 0f);
        }

        public bool HasScreen => screenKind != VehicleScreen.None;

        /// <summary>Half the room between the windows at a height: the doors below the belt line, narrowing towards the roof above it.</summary>
        public float HalfWidthAt(float y)
        {
            if (y <= beltY)
            {
                return sideX - 0.012f;
            }
            float t = Mathf.Clamp01((y - beltY) / Mathf.Max(0.1f, roofY - beltY));
            return Mathf.Lerp(style.halfWidth - 0.05f, style.halfWidth - style.cabinInset - 0.03f, t) - 0.01f;
        }

        /// <summary>The lowest glass or lining above a point, between the windscreen, the roof and the rear window.</summary>
        public float CeilingAt(float z)
        {
            if (z > style.roofFrontZ)
            {
                return Mathf.Lerp(roofY, beltY, Mathf.InverseLerp(style.roofFrontZ, style.windshieldBottomZ, z));
            }
            if (z < style.roofRearZ)
            {
                return Mathf.Lerp(roofY, beltY, Mathf.InverseLerp(style.roofRearZ, style.rearGlassBottomZ, z));
            }
            return roofY;
        }

        /// <summary>Which window belongs to a seat (0 front left, 1 front right, 2 rear left, 3 rear right); the rear middle seat has none.</summary>
        public static int WindowOf(int seat)
        {
            return seat >= 0 && seat < 4 ? seat : -1;
        }

        public int Windows => style.rearDoors ? 4 : 2;

        /// <summary>The place of the window switch for a window, on that door's armrest.</summary>
        public Vector3 WindowSwitch(int window)
        {
            bool left = (window & 1) == 0;
            float row = window < 2 ? seats.frontRowZ + 0.3f : seats.rearRowZ + 0.3f;
            return new Vector3((left ? -1f : 1f) * (sideX - 0.04f), beltY - 0.162f, row);
        }
    }
}
