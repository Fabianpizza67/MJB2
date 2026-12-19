using System;

namespace CityGame.Vehicles
{
    /// <summary>Where the gear lever is. Drive covers every forward gear, also the ones the driver picks by hand.</summary>
    public enum GearSelector : byte
    {
        Park = 0,
        Reverse = 1,
        Neutral = 2,
        Drive = 3
    }

    /// <summary>What the driver asks of the gearbox, once per press. The numbers travel over the network: only add at the end.</summary>
    public enum GearShift : byte
    {
        None = 0,
        Park = 1,
        Reverse = 2,
        Neutral = 3,
        Drive = 4,
        /// <summary>Automatic: one step along P R N D. By hand: the next gear.</summary>
        Up = 5,
        Down = 6,
        /// <summary>First gear; the others follow, up to the ninth (an H-shifter).</summary>
        Gear1 = 7,
        Gear9 = 15
    }

    /// <summary>The player's own choice of how to shift. Electric cars have one gear, so for them every choice is automatic.</summary>
    public enum GearMode : byte
    {
        Automatic = 0,
        /// <summary>Shift up and down; the clutch works by itself and the engine never stalls.</summary>
        Sequential = 1,
        /// <summary>The driver works the clutch too, and can stall the engine.</summary>
        Manual = 2
    }

    /// <summary>Why a shift did nothing, so the driver can be told.</summary>
    public enum GearAnswer : byte
    {
        Fine = 0,
        TooFast = 1,
        NeedsClutch = 2,
        TooManyRevs = 3
    }

    /// <summary>The rules of the gear lever, without a car around them. Client and server use exactly these.</summary>
    public static class GearRules
    {
        /// <summary>Faster than this (km/h) the car does not go into park or the other direction.</summary>
        public const float SlowKmh = 5f;
        /// <summary>How far the clutch must be pressed to move the lever.</summary>
        public const float ClutchDown = 0.5f;
        private const float MostRevs = 1.06f;

        /// <summary>Does what the driver asks, or says why not. Gear -1 is reverse, 0 none.</summary>
        public static GearAnswer Apply(ref VehicleState s, VehicleTuning t, GearShift shift, GearMode mode, float clutch, float kmh)
        {
            bool byHand = mode != GearMode.Automatic && t.gears > 1;
            switch (shift)
            {
                case GearShift.None: return GearAnswer.Fine;
                case GearShift.Up: return byHand ? Step(ref s, t, 1, mode, clutch, kmh) : Lever(ref s, t, (GearSelector)Math.Min(3, (int)s.selector + 1), kmh);
                case GearShift.Down: return byHand ? Step(ref s, t, -1, mode, clutch, kmh) : Lever(ref s, t, (GearSelector)Math.Max(0, (int)s.selector - 1), kmh);
                case GearShift.Park: return Lever(ref s, t, GearSelector.Park, kmh);
                case GearShift.Neutral: return Lever(ref s, t, GearSelector.Neutral, kmh);
                case GearShift.Reverse:
                    return byHand ? Gear(ref s, t, -1, mode, clutch, kmh) : Lever(ref s, t, GearSelector.Reverse, kmh);
                case GearShift.Drive:
                    return byHand ? Gear(ref s, t, s.gear > 0 ? s.gear : Fitting(t, kmh), mode, clutch, kmh) : Lever(ref s, t, GearSelector.Drive, kmh);
                default:
                    int gear = Math.Min(shift - GearShift.Gear1 + 1, t.gears);
                    return byHand ? Gear(ref s, t, gear, mode, clutch, kmh) : Lever(ref s, t, GearSelector.Drive, kmh);
            }
        }

        private static GearAnswer Lever(ref VehicleState s, VehicleTuning t, GearSelector to, float kmh)
        {
            if (to == s.selector)
            {
                return GearAnswer.Fine;
            }
            bool tooFast = to == GearSelector.Park ? Math.Abs(kmh) > SlowKmh : to == GearSelector.Reverse ? kmh > SlowKmh : to == GearSelector.Drive && kmh < -SlowKmh;
            if (tooFast)
            {
                return GearAnswer.TooFast;
            }
            s.selector = to;
            s.gear = (sbyte)(to == GearSelector.Reverse ? -1 : to == GearSelector.Drive ? Fitting(t, kmh) : 0);
            return GearAnswer.Fine;
        }

        private static GearAnswer Gear(ref VehicleState s, VehicleTuning t, int gear, GearMode mode, float clutch, float kmh)
        {
            if (s.gear == gear && s.selector != GearSelector.Park)
            {
                return GearAnswer.Fine;
            }
            if (gear < 0 ? kmh > SlowKmh : kmh < -SlowKmh)
            {
                return GearAnswer.TooFast;
            }
            if (mode == GearMode.Manual && clutch < ClutchDown)
            {
                return GearAnswer.NeedsClutch;
            }
            if (gear > 0 && t.Rpm(kmh / 3.6f, gear) > t.redlineRpm * MostRevs)
            {
                return GearAnswer.TooManyRevs;
            }
            s.selector = gear < 0 ? GearSelector.Reverse : GearSelector.Drive;
            s.gear = (sbyte)gear;
            s.shiftTimer = mode == GearMode.Sequential ? t.shiftTime * 0.7f : 0f;
            return GearAnswer.Fine;
        }

        /// <summary>One gear up or down by hand: R, N, 1, 2 and so on. Up from park is neutral.</summary>
        private static GearAnswer Step(ref VehicleState s, VehicleTuning t, int step, GearMode mode, float clutch, float kmh)
        {
            if (s.selector == GearSelector.Park)
            {
                return step > 0 ? Lever(ref s, t, GearSelector.Neutral, kmh) : GearAnswer.Fine;
            }
            int wanted = s.gear + step;
            if (wanted < -1 || wanted > t.gears)
            {
                return GearAnswer.Fine;
            }
            return wanted == 0 ? Lever(ref s, t, GearSelector.Neutral, kmh) : Gear(ref s, t, wanted, mode, clutch, kmh);
        }

        /// <summary>The lowest gear that does not over-rev at this speed, with some room left.</summary>
        public static int Fitting(VehicleTuning t, float kmh)
        {
            int gear = 1;
            while (gear < t.gears && t.Rpm(Math.Max(0f, kmh) / 3.6f, gear) > t.redlineRpm * 0.85f)
            {
                gear++;
            }
            return gear;
        }

        /// <summary>P, R, N, D, or the number of the gear when the driver shifts by hand.</summary>
        public static char Letter(GearSelector selector, int gear, bool byHand)
        {
            switch (selector)
            {
                case GearSelector.Park: return 'P';
                case GearSelector.Reverse: return 'R';
                case GearSelector.Neutral: return 'N';
                default: return byHand && gear > 0 ? (char)('0' + Math.Min(gear, 9)) : 'D';
            }
        }

        private static readonly string[] Letters = { "P", "R", "N", "D", "1", "2", "3", "4", "5", "6", "7", "8", "9" };

        /// <summary>The same as a text, without making a new one every frame.</summary>
        public static string Text(char letter)
        {
            return letter >= '1' && letter <= '9' ? Letters[3 + letter - '0'] : letter == 'P' ? Letters[0] : letter == 'R' ? Letters[1] : letter == 'N' ? Letters[2] : Letters[3];
        }

        /// <summary>What to tell the driver, or null.</summary>
        public static string Explain(GearAnswer answer)
        {
            switch (answer)
            {
                case GearAnswer.TooFast: return "Slow down first to change direction or park.";
                case GearAnswer.NeedsClutch: return "Press the clutch to shift.";
                case GearAnswer.TooManyRevs: return "Too fast for that gear.";
                default: return null;
            }
        }
    }
}
