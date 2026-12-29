using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Everything in a car that can be looked at and clicked, next to the centre screen.</summary>
    public enum CabinControl : byte
    {
        Hazards,
        LightDial,
        WiperStalk,
        Engine,
        DoorLock,
        Belt,
        PassengerBelt,
        /// <summary>The four switches on the driver's door.</summary>
        DriverWindow0,
        DriverWindow1,
        DriverWindow2,
        DriverWindow3,
        /// <summary>The switch on each other door.</summary>
        OwnWindow1,
        OwnWindow2,
        OwnWindow3,
        VolumeUp,
        VolumeDown,
        NextTrack,
        PreviousTrack,
        CruiseSet,
        CruiseResume,
        CruiseCancel,
        CruiseUp,
        CruiseDown,
        Answer,
        HangUp,
        /// <summary>The buckles of the back seats: left, right and the middle of a bench.</summary>
        RearBelt2,
        RearBelt3,
        RearBelt4,
        /// <summary>Above the windscreen of a truck: to bed, or up again.</summary>
        Bunk,
        None = 255
    }

    /// <summary>
    /// Where the buttons of a car are, who can reach them and whether a look points at one. Pure numbers, no objects: the mesh, the
    /// look-and-click and the tests share it. Later hands can use the same places (<see cref="TryGetHandTarget"/>).
    /// </summary>
    public static class CabinControls
    {
        /// <summary>How far away a button can still be pressed, in metres from the eye.</summary>
        public const float Reach = 1.35f;
        /// <summary>Extra room around small buttons, so nobody has to aim at millimetres.</summary>
        public const float Tolerance = 0.006f;

        public static readonly CabinControl[] All =
        {
            CabinControl.Hazards, CabinControl.LightDial, CabinControl.WiperStalk, CabinControl.Engine, CabinControl.DoorLock, CabinControl.Belt, CabinControl.PassengerBelt,
            CabinControl.DriverWindow0, CabinControl.DriverWindow1, CabinControl.DriverWindow2, CabinControl.DriverWindow3, CabinControl.OwnWindow1, CabinControl.OwnWindow2,
            CabinControl.OwnWindow3, CabinControl.VolumeUp, CabinControl.VolumeDown, CabinControl.NextTrack, CabinControl.PreviousTrack, CabinControl.CruiseSet,
            CabinControl.CruiseResume, CabinControl.CruiseCancel, CabinControl.CruiseUp, CabinControl.CruiseDown, CabinControl.Answer, CabinControl.HangUp, CabinControl.RearBelt2, CabinControl.RearBelt3, CabinControl.RearBelt4, CabinControl.Bunk
        };

        private static readonly Quaternion FacingUp = Quaternion.Euler(90f, 0f, 0f);

        public static bool IsOnWheel(CabinControl control)
        {
            return control >= CabinControl.VolumeUp && control <= CabinControl.HangUp;
        }

        /// <summary>The seat a buckle belongs to, or -1 for everything that is not a buckle.</summary>
        public static int SeatOfBelt(CabinControl control)
        {
            switch (control)
            {
                case CabinControl.Belt: return 0;
                case CabinControl.PassengerBelt: return 1;
                case CabinControl.RearBelt2: return 2;
                case CabinControl.RearBelt3: return 3;
                case CabinControl.RearBelt4: return 4;
                default: return -1;
            }
        }

        /// <summary>The buckle of a seat.</summary>
        public static CabinControl BeltOf(int seat)
        {
            return seat <= 0 ? CabinControl.Belt : seat == 1 ? CabinControl.PassengerBelt : seat == 2 ? CabinControl.RearBelt2 : seat == 3 ? CabinControl.RearBelt3 : CabinControl.RearBelt4;
        }

        /// <summary>The window a switch moves, or -1.</summary>
        public static int WindowOf(CabinControl control)
        {
            if (control >= CabinControl.DriverWindow0 && control <= CabinControl.DriverWindow3)
            {
                return control - CabinControl.DriverWindow0;
            }
            return control >= CabinControl.OwnWindow1 && control <= CabinControl.OwnWindow3 ? control - CabinControl.OwnWindow1 + 1 : -1;
        }

        /// <summary>The door a button sits on (a loose part number), or -1 for the rest of the cabin.</summary>
        public static int DoorOf(CabinControl control)
        {
            switch (control)
            {
                case CabinControl.DoorLock:
                case CabinControl.DriverWindow0:
                case CabinControl.DriverWindow1:
                case CabinControl.DriverWindow2:
                case CabinControl.DriverWindow3: return VehicleLooseParts.DoorFrontLeft;
                case CabinControl.OwnWindow1: return VehicleLooseParts.DoorFrontRight;
                case CabinControl.OwnWindow2: return VehicleLooseParts.DoorRearLeft;
                case CabinControl.OwnWindow3: return VehicleLooseParts.DoorRearRight;
                default: return -1;
            }
        }

        /// <summary>Who can reach a button: the driver what is around them, the front passenger the middle and their own door, the others their own door.</summary>
        public static bool CanUse(CabinControl control, int seat)
        {
            switch (control)
            {
                case CabinControl.Hazards:
                case CabinControl.Bunk: return seat == 0 || seat == 1;
                case CabinControl.PassengerBelt:
                case CabinControl.RearBelt2:
                case CabinControl.RearBelt3:
                case CabinControl.RearBelt4: return seat == SeatOfBelt(control);
                case CabinControl.OwnWindow1: return seat == 1;
                case CabinControl.OwnWindow2: return seat == 2;
                case CabinControl.OwnWindow3: return seat == 3;
                case CabinControl.None: return false;
                default: return seat == 0;
            }
        }

        /// <summary>
        /// The place of a button in the car's own space; for buttons on the steering wheel in the wheel's own space. False when this car
        /// does not have it (rear windows in a two-seater).
        /// </summary>
        public static bool Place(CabinLayout cabin, CabinControl control, out CabinPanel place)
        {
            VehicleLayout seats = cabin.seats;
            float belt = cabin.beltY;
            place = default;
            int window = WindowOf(control);
            if (window >= cabin.Windows || control == CabinControl.OwnWindow1 && seats.seats < 2 || SeatOfBelt(control) >= seats.seats)
            {
                return false;
            }
            if (window >= 0)
            {
                bool own = control >= CabinControl.OwnWindow1;
                Vector3 at = cabin.WindowSwitch(own ? window : 0);
                if (!own)
                {
                    // Two by two, like the windows themselves.
                    at += new Vector3((window & 1) == 0 ? -0.016f : 0.016f, 0f, window < 2 ? 0.018f : -0.018f);
                }
                place = new CabinPanel(at, FacingUp, new Vector2(0.028f, 0.032f));
                return true;
            }
            switch (control)
            {
                case CabinControl.Bunk:
                    // In the roof between the seats, a little to the front.
                    place = new CabinPanel(new Vector3(0f, cabin.roofY - 0.024f, seats.frontRowZ + 0.36f), Quaternion.Euler(-90f, 0f, 0f), new Vector2(0.09f, 0.06f));
                    return cabin.style.shape == VehicleShape.Semi;
                case CabinControl.Hazards:
                    place = new CabinPanel(new Vector3(0f, MiddleVentY(cabin), cabin.dashBack + 0.044f), Quaternion.identity, new Vector2(0.031f, 0.029f));
                    return true;
                case CabinControl.LightDial:
                    place = new CabinPanel(new Vector3(cabin.driverX - 0.285f, belt - 0.138f, cabin.dashBack + 0.032f), Quaternion.Euler(18f, -8f, 0f), new Vector2(0.056f, 0.056f));
                    return true;
                case CabinControl.WiperStalk:
                    place = new CabinPanel(cabin.wheelCentre + cabin.wheelRotation * new Vector3(0.2f, 0.04f, 0.033f), cabin.wheelRotation, new Vector2(0.075f, 0.045f));
                    return true;
                case CabinControl.Engine:
                    place = cabin.level == CabinLevel.Cheap
                        ? new CabinPanel(new Vector3(0f, belt - 0.175f, cabin.dashBack + 0.048f), Quaternion.Euler(8f, 0f, 0f), new Vector2(0.05f, 0.05f))
                        : new CabinPanel(new Vector3(0f, seats.cushionY + 0.056f, seats.frontRowZ + 0.505f), Quaternion.Euler(62f, 0f, 0f), new Vector2(0.05f, 0.05f));
                    return true;
                case CabinControl.DoorLock:
                    place = new CabinPanel(cabin.WindowSwitch(0) + new Vector3(0f, 0f, 0.062f), FacingUp, new Vector2(0.034f, 0.028f));
                    return true;
                case CabinControl.Belt:
                case CabinControl.PassengerBelt:
                case CabinControl.RearBelt2:
                case CabinControl.RearBelt3:
                case CabinControl.RearBelt4:
                    {
                        // Beside the hip, on the side of the middle of the car; the middle seat has its own beside the left thigh, where its passenger can see it.
                        int seat = SeatOfBelt(control);
                        float x = seats.seatTop[seat].x;
                        bool middle = Mathf.Abs(x) < 0.01f;
                        float at = middle ? -0.17f : seat < 2 ? x - Mathf.Sign(x) * 0.262f : x - Mathf.Sign(x) * 0.25f;
                        float up = seat < 2 ? seats.cushionY + 0.045f : cabin.SeatTop(seat).y + (middle ? 0.1f : 0.05f);
                        place = new CabinPanel(new Vector3(at, up, (seat < 2 ? seats.frontRowZ : seats.rearRowZ) + (middle ? 0.15f : -0.08f)), Quaternion.Euler(70f, 0f, 0f), new Vector2(0.04f, 0.035f));
                        return true;
                    }
            }
            Vector2 on;
            switch (control)
            {
                case CabinControl.VolumeUp: on = new Vector2(-0.085f, 0.02f); break;
                case CabinControl.VolumeDown: on = new Vector2(-0.085f, -0.02f); break;
                case CabinControl.PreviousTrack: on = new Vector2(-0.108f, 0f); break;
                case CabinControl.NextTrack: on = new Vector2(-0.062f, 0f); break;
                case CabinControl.CruiseUp: on = new Vector2(0.085f, 0.02f); break;
                case CabinControl.CruiseDown: on = new Vector2(0.085f, -0.02f); break;
                case CabinControl.CruiseSet: on = new Vector2(0.062f, 0f); break;
                case CabinControl.CruiseResume: on = new Vector2(0.108f, 0f); break;
                case CabinControl.CruiseCancel: on = new Vector2(0.085f, 0f); break;
                case CabinControl.Answer: on = new Vector2(-0.02f, -0.076f); break;
                case CabinControl.HangUp: on = new Vector2(0.02f, -0.076f); break;
                default: return false;
            }
            place = new CabinPanel(new Vector3(on.x, on.y, -0.024f), Quaternion.identity, new Vector2(0.02f, 0.018f));
            return true;
        }

        /// <summary>The height of the two vents in the middle of the dashboard (under the screen).</summary>
        public static float MiddleVentY(CabinLayout cabin)
        {
            return cabin.HasScreen ? cabin.screen.centre.y - cabin.screen.size.y * 0.5f - 0.045f : cabin.beltY - 0.035f;
        }

        /// <summary>
        /// Where a look hits a flat panel. <paramref name="point"/> is 0..1 from the left and from the top. Only the front counts.
        /// </summary>
        public static bool Hit(CabinPanel panel, Vector3 from, Vector3 way, float margin, out Vector2 point, out float distance)
        {
            point = Vector2.zero;
            distance = 0f;
            Quaternion back = Quaternion.Inverse(panel.rotation);
            Vector3 origin = back * (from - panel.centre);
            Vector3 direction = back * way;
            if (direction.z <= 1e-4f || origin.z >= 0f)
            {
                return false;
            }
            distance = -origin.z / direction.z;
            Vector3 at = origin + direction * distance;
            if (Mathf.Abs(at.x) > panel.size.x * 0.5f + margin || Mathf.Abs(at.y) > panel.size.y * 0.5f + margin)
            {
                return false;
            }
            point = new Vector2(Mathf.Clamp01(at.x / panel.size.x + 0.5f), Mathf.Clamp01(0.5f - at.y / panel.size.y));
            return true;
        }

        /// <summary>The nearest button a look points at, in the car's space. <paramref name="wheelTurn"/> is how far the steering wheel is turned now.</summary>
        public static CabinControl Find(CabinLayout cabin, Vector3 from, Vector3 way, int seat, Quaternion wheelTurn, ushort missingParts, out float distance)
        {
            CabinControl best = CabinControl.None;
            distance = Reach;
            Quaternion wheel = cabin.wheelRotation * wheelTurn;
            for (int i = 0; i < All.Length; i++)
            {
                CabinControl control = All[i];
                int door = DoorOf(control);
                if (!CanUse(control, seat) || door >= 0 && VehicleLooseParts.Has(missingParts, door) || !Place(cabin, control, out CabinPanel place))
                {
                    continue;
                }
                if (IsOnWheel(control))
                {
                    place = new CabinPanel(cabin.wheelCentre + wheel * place.centre, wheel * place.rotation, place.size);
                }
                if (Hit(place, from, way, Tolerance, out _, out float at) && at < distance)
                {
                    distance = at;
                    best = control;
                }
            }
            return best;
        }

        /// <summary>Hook for hand models: where a fingertip goes for a button, in the car's space.</summary>
        public static bool TryGetHandTarget(CabinLayout cabin, CabinControl control, Quaternion wheelTurn, out Vector3 position, out Quaternion rotation)
        {
            bool there = Place(cabin, control, out CabinPanel place);
            Quaternion wheel = cabin.wheelRotation * wheelTurn;
            position = IsOnWheel(control) ? cabin.wheelCentre + wheel * place.centre : place.centre;
            rotation = IsOnWheel(control) ? wheel * place.rotation : place.rotation;
            return there;
        }

        /// <summary>What the player reads while looking at a button.</summary>
        public static string Label(CabinControl control)
        {
            switch (control)
            {
                case CabinControl.Hazards: return "Hazard lights";
                case CabinControl.LightDial: return "Headlights";
                case CabinControl.WiperStalk: return "Wipers";
                case CabinControl.Engine: return "Start or stop the engine";
                case CabinControl.DoorLock: return "Lock or unlock the doors";
                case CabinControl.Belt:
                case CabinControl.PassengerBelt:
                case CabinControl.RearBelt2:
                case CabinControl.RearBelt3:
                case CabinControl.RearBelt4: return "Seatbelt";
                case CabinControl.DriverWindow0: return "Front left window";
                case CabinControl.DriverWindow1: return "Front right window";
                case CabinControl.DriverWindow2: return "Rear left window";
                case CabinControl.DriverWindow3: return "Rear right window";
                case CabinControl.OwnWindow1:
                case CabinControl.OwnWindow2:
                case CabinControl.OwnWindow3: return "Window";
                case CabinControl.VolumeUp: return "Volume up";
                case CabinControl.VolumeDown: return "Volume down";
                case CabinControl.NextTrack: return "Next station";
                case CabinControl.PreviousTrack: return "Previous station";
                case CabinControl.CruiseSet: return "Cruise control: set";
                case CabinControl.CruiseResume: return "Cruise control: resume";
                case CabinControl.CruiseCancel: return "Cruise control: cancel";
                case CabinControl.CruiseUp: return "Cruise control: faster";
                case CabinControl.CruiseDown: return "Cruise control: slower";
                case CabinControl.Answer: return "Answer the call";
                case CabinControl.HangUp: return "Hang up";
                case CabinControl.Bunk: return "The bunk: go to bed or get up";
                default: return string.Empty;
            }
        }
    }
}
