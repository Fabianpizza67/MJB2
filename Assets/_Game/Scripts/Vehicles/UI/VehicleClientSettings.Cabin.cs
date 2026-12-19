using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The choices about sitting in a car: starting, the belt chime, the view and the place of the seat (per model).</summary>
    public static partial class VehicleClientSettings
    {
        public const float MinCabinFov = 45f;
        public const float MaxCabinFov = 85f;
        public const float StandardCabinFov = 60f;
        /// <summary>How far a seat moves from its middle: forward and back, up and down, in metres.</summary>
        public const float SeatForward = 0.12f;
        public const float SeatUp = 0.06f;

        private const string KeyAutoStart = "vehicles.autoStart";
        private const string KeyAutoLights = "vehicles.autoLights";
        private const string KeyReadout = "vehicles.speedReadout";
        private const string KeyChime = "vehicles.beltChime";
        private const string KeyFov = "vehicles.cabinFov";
        private const string KeyPanel = "vehicles.keysPanel";
        private const string KeyHint = "vehicles.gearHintSeen";
        private const string KeyGears = "vehicles.gears";
        private const string KeySeat = "vehicles.seat.";

        private static readonly Dictionary<string, Vector2> Seats = new Dictionary<string, Vector2>();
        private static int autoStart = -1;
        private static int readout = -1;
        private static int autoLights = -1;
        private static int chime = -1;
        private static int gears = -1;
        private static float fov = -1f;

        /// <summary>The engine starts by itself when you sit down behind the wheel (you still need the key). Off by default.</summary>
        public static bool AutoStart
        {
            get => Flag(ref autoStart, KeyAutoStart, 0);
            set => SetFlag(ref autoStart, KeyAutoStart, value);
        }

        /// <summary>The light dial was last left on automatic, so it stands there in the next car too.</summary>
        public static bool AutoLights
        {
            get => Flag(ref autoLights, KeyAutoLights, 0);
            set
            {
                if (value != AutoLights)
                {
                    SetFlag(ref autoLights, KeyAutoLights, value);
                }
            }
        }

        /// <summary>A small speed and gear line on the screen, next to the instruments in the car. Off by default.</summary>
        public static bool SpeedReadout
        {
            get => Flag(ref readout, KeyReadout, 0);
            set => SetFlag(ref readout, KeyReadout, value);
        }

        /// <summary>Shift by yourself, or not (the default). Electric cars always shift by themselves.</summary>
        public static GearMode Gears
        {
            get
            {
                if (gears < 0)
                {
                    gears = Mathf.Clamp(PlayerPrefs.GetInt(KeyGears, 0), 0, 2);
                }
                return (GearMode)gears;
            }
            set
            {
                gears = (int)value;
                PlayerPrefs.SetInt(KeyGears, gears);
                Changed?.Invoke();
            }
        }

        public static bool BeltChime
        {
            get => Flag(ref chime, KeyChime, 1);
            set => SetFlag(ref chime, KeyChime, value);
        }

        /// <summary>The vertical field of view inside a car, in degrees.</summary>
        public static float CabinFov
        {
            get
            {
                if (fov < 0f)
                {
                    fov = Mathf.Clamp(PlayerPrefs.GetFloat(KeyFov, StandardCabinFov), MinCabinFov, MaxCabinFov);
                }
                return fov;
            }
            set
            {
                fov = Mathf.Clamp(value, MinCabinFov, MaxCabinFov);
                PlayerPrefs.SetFloat(KeyFov, fov);
                Changed?.Invoke();
            }
        }

        /// <summary>The list with the car's keys is shown while seated.</summary>
        public static bool KeysPanel
        {
            get => PlayerPrefs.GetInt(KeyPanel, 0) == 1;
            set => PlayerPrefs.SetInt(KeyPanel, value ? 1 : 0);
        }

        public static bool CabinHintSeen
        {
            get => PlayerPrefs.GetInt(KeyHint, 0) == 1;
            set => PlayerPrefs.SetInt(KeyHint, value ? 1 : 0);
        }

        /// <summary>The seat of a model: x forward, y up, in metres from the middle.</summary>
        public static Vector2 SeatOf(string model)
        {
            if (!Seats.TryGetValue(model, out Vector2 seat))
            {
                seat = ClampSeat(new Vector2(PlayerPrefs.GetFloat(KeySeat + model + ".z", 0f), PlayerPrefs.GetFloat(KeySeat + model + ".y", 0f)));
                Seats[model] = seat;
            }
            return seat;
        }

        public static void SetSeat(string model, Vector2 seat)
        {
            seat = ClampSeat(seat);
            Seats[model] = seat;
            PlayerPrefs.SetFloat(KeySeat + model + ".z", seat.x);
            PlayerPrefs.SetFloat(KeySeat + model + ".y", seat.y);
        }

        public static Vector2 ClampSeat(Vector2 seat)
        {
            return new Vector2(Mathf.Clamp(seat.x, -SeatForward, SeatForward), Mathf.Clamp(seat.y, -SeatUp, SeatUp));
        }

        /// <summary>Forgets the cached values (tests change PlayerPrefs underneath).</summary>
        public static void ReloadCabin()
        {
            autoStart = autoLights = readout = chime = gears = -1;
            fov = -1f;
            Seats.Clear();
        }

        private static bool Flag(ref int cached, string key, int standard)
        {
            if (cached < 0)
            {
                cached = PlayerPrefs.GetInt(key, standard);
            }
            return cached == 1;
        }

        private static void SetFlag(ref int cached, string key, bool value)
        {
            cached = value ? 1 : 0;
            PlayerPrefs.SetInt(key, cached);
            Changed?.Invoke();
        }
    }
}
