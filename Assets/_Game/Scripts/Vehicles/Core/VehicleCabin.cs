using System;
using Unity.Netcode;

namespace CityGame.Vehicles
{
    /// <summary>What somebody in a car asks the server to do with the buttons inside. The numbers travel over the network: only add at the end.</summary>
    public enum CabinAction : byte
    {
        /// <summary>Value 1 starts, 0 stops, 2 the other way round.</summary>
        Engine = 0,
        /// <summary>Value is the window: it goes the other way.</summary>
        Window = 1,
        /// <summary>Value 0 off, 1 slow, 2 fast, 3 the next one.</summary>
        Wipers = 2,
        /// <summary>The own belt, the other way round.</summary>
        Belt = 3,
        CruiseSet = 4,
        CruiseResume = 5,
        CruiseCancel = 6,
        CruiseUp = 7,
        CruiseDown = 8,
        /// <summary>Value is how loud the radio plays in percent, 0 is off. Only what others hear of it.</summary>
        Radio = 9,
        /// <summary>Value 1 on, 0 off.</summary>
        Heating = 10,
        AutoUnlock = 11,
        Hazards = 12,
        /// <summary>Flash the lights and honk once, like the brand's phone app.</summary>
        Find = 13,
        /// <summary>Value 2 switches it the other way round. Stays as it is when the driver gets out.</summary>
        Handbrake = 14,
        /// <summary>Screens and radio on without the engine. Value 1 on, 0 off, 2 the other way round.</summary>
        Accessory = 15,
        /// <summary>Somebody touched a dark screen: it comes on for the grace time.</summary>
        Wake = 16,
        /// <summary>To bed behind the seats of a truck, or up again.</summary>
        Bunk = 17,
        Count = 18
    }

    /// <summary>How somebody gets out of a car at the speed it has.</summary>
    public enum ExitKind
    {
        /// <summary>Walking pace or slower: a normal exit.</summary>
        Normal,
        /// <summary>Faster: the player falls out and gets hurt by the speed.</summary>
        Jump,
        /// <summary>Faster than walking pace with the belt on: nothing happens, the belt must come off first.</summary>
        Unbuckle
    }

    /// <summary>What the rules need to know about the car besides its buttons.</summary>
    public struct CabinFacts
    {
        public float speedKmh;
        public bool forwardGear;
        /// <summary>The person asking has the key in their inventory, or the car has no key at all.</summary>
        public bool hasKey;
        public bool isOwner;
        /// <summary>The car came with a brand app: pre-heating, auto-unlock and finding work.</summary>
        public bool hasApp;
        public bool hasEnergy;
        public bool engineWorks;
        public bool onWheels;
        /// <summary>A truck for long roads, with a bed behind the seats.</summary>
        public bool hasBunk;
        public int windows;
        public float topSpeedKmh;
    }

    /// <summary>
    /// The state of everything inside a car that others can see or hear: engine, windows, wipers, belts, radio and cruise control. One small
    /// network variable, so late joiners get it too. It is not stored: after a restart every car is off with its windows shut.
    /// </summary>
    public struct VehicleCabin : INetworkSerializable, IEquatable<VehicleCabin>
    {
        private const byte EngineFlag = 1;
        private const byte CruiseFlag = 2;
        private const byte HeatingFlag = 4;
        private const byte AutoUnlockFlag = 8;
        private const byte HandbrakeFlag = 16;
        private const byte AccessoryFlag = 32;
        private const byte PowerFlag = 64;

        public byte flags;
        /// <summary>One bit per open window.</summary>
        public byte windows;
        public byte wipers;
        /// <summary>One bit per seat with its belt on.</summary>
        public byte belts;
        public byte radio;
        /// <summary>The speed the cruise control holds or held last, km/h. 0: never set since the engine started.</summary>
        public byte cruiseKmh;
        /// <summary>One bit per seat in which the owner of the car sits, so the screen knows what to offer. The bits 5 and 6: who of the two in front lies in the bunk.</summary>
        public byte ownerSeats;
        public const byte RestMask = 0x60;

        public bool EngineOn { get => Has(EngineFlag); set => Set(EngineFlag, value); }
        public bool CruiseOn { get => Has(CruiseFlag); set => Set(CruiseFlag, value); }
        public bool Heating { get => Has(HeatingFlag); set => Set(HeatingFlag, value); }
        public bool AutoUnlock { get => Has(AutoUnlockFlag); set => Set(AutoUnlockFlag, value); }

        /// <summary>The parking brake is pulled. A real switch: press once to set it, once to release it; it stays when the driver leaves.</summary>
        public bool Handbrake { get => Has(HandbrakeFlag); set => Set(HandbrakeFlag, value); }

        /// <summary>The player switched screens and radio on without the engine.</summary>
        public bool Accessory { get => Has(AccessoryFlag); set => Set(AccessoryFlag, value); }

        /// <summary>Screens and radio have power: the engine runs, accessory mode is on, or one of them went off only just now (<see cref="CarPower"/>).</summary>
        public bool Powered { get => Has(PowerFlag); set => Set(PowerFlag, value); }

        public bool WindowOpen(int window)
        {
            return window >= 0 && (windows & (1 << window)) != 0;
        }

        public bool OwnerIn(int seat)
        {
            return seat >= 0 && (ownerSeats & (1 << seat)) != 0;
        }

        /// <summary>The driver (0) or the passenger (1) of a truck lies in the bunk behind the seats.</summary>
        public bool Resting(int seat)
        {
            return (seat == 0 || seat == 1) && (ownerSeats & (0x20 << seat)) != 0;
        }

        public void SetResting(int seat, bool on)
        {
            if (seat == 0 || seat == 1)
            {
                ownerSeats = (byte)(on ? ownerSeats | 0x20 << seat : ownerSeats & ~(0x20 << seat));
            }
        }

        public bool Belted(int seat)
        {
            return seat >= 0 && (belts & (1 << seat)) != 0;
        }

        private bool Has(byte flag)
        {
            return (flags & flag) != 0;
        }

        private void Set(byte flag, bool on)
        {
            flags = (byte)(on ? flags | flag : flags & ~flag);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref flags);
            serializer.SerializeValue(ref windows);
            serializer.SerializeValue(ref wipers);
            serializer.SerializeValue(ref belts);
            serializer.SerializeValue(ref radio);
            serializer.SerializeValue(ref cruiseKmh);
            serializer.SerializeValue(ref ownerSeats);
        }

        public bool Equals(VehicleCabin other)
        {
            return flags == other.flags && windows == other.windows && wipers == other.wipers && belts == other.belts && radio == other.radio
                && cruiseKmh == other.cruiseKmh && ownerSeats == other.ownerSeats;
        }

        public override bool Equals(object obj)
        {
            return obj is VehicleCabin other && Equals(other);
        }

        public override int GetHashCode()
        {
            return flags | windows << 4 | wipers << 8 | belts << 12 | radio << 18 | cruiseKmh << 24;
        }
    }

    /// <summary>
    /// The rules of the buttons inside a car. Only the server decides with them; they are a separate class without any objects, so the tests
    /// can check every case.
    /// </summary>
    public static class CabinRules
    {
        public const float CruiseMinKmh = 30f;
        /// <summary>Uphill the car may drop a little below the minimum before the cruise control gives up.</summary>
        public const float CruiseDropKmh = 22f;
        public const int CruiseStepKmh = 5;
        public const int MaxWipers = 2;
        /// <summary>A hit this hard switches the cruise control off.</summary>
        public const float CruiseCrashKmh = 15f;

        /// <summary>Whether this seat may use this at all. Windows are checked per window in <see cref="Apply"/>.</summary>
        public static bool CanUse(CabinAction action, int seat)
        {
            switch (action)
            {
                case CabinAction.Window:
                case CabinAction.Belt: return seat >= 0;
                case CabinAction.Hazards:
                case CabinAction.Radio:
                case CabinAction.Heating:
                case CabinAction.AutoUnlock:
                case CabinAction.Accessory:
                case CabinAction.Wake:
                case CabinAction.Bunk:
                case CabinAction.Find: return seat == 0 || seat == 1;
                default: return seat == 0;
            }
        }

        /// <summary>The driver moves every window, everybody else their own.</summary>
        public static bool CanUseWindow(int window, int seat, int windows)
        {
            return window >= 0 && window < windows && (seat == 0 || seat == window);
        }

        /// <summary>Into the bunk of a standing truck, one person at a time, or out of it. The engine goes off and the belt comes loose.</summary>
        private static string Bunk(ref VehicleCabin cabin, int seat, in CabinFacts car)
        {
            if (cabin.Resting(seat))
            {
                cabin.SetResting(seat, false);
                return null;
            }
            if (!car.hasBunk)
            {
                return "There is no bed in here.";
            }
            if (cabin.Resting(1 - seat))
            {
                return "Somebody lies there already.";
            }
            if (car.speedKmh > 1f || !cabin.Handbrake)
            {
                return car.speedKmh > 1f ? "Stand still first." : "Pull the handbrake first.";
            }
            if (seat == 0)
            {
                EngineOff(ref cabin);
            }
            cabin.belts &= (byte)~(1 << seat);
            cabin.SetResting(seat, true);
            return null;
        }

        /// <summary>Walking pace: up to this speed (km/h) getting out is normal.</summary>
        public const float NormalExitKmh = 5f;

        /// <summary>What getting out does at this speed. The belt must come off first when the car is faster than walking pace.</summary>
        public static ExitKind Exit(float kmh, bool belted)
        {
            return kmh <= NormalExitKmh ? ExitKind.Normal : belted ? ExitKind.Unbuckle : ExitKind.Jump;
        }

        /// <summary>The cabin after a request. Returns null when it is allowed, otherwise the reason to show.</summary>
        public static string Apply(ref VehicleCabin cabin, CabinAction action, int value, int seat, in CabinFacts car)
        {
            if (!CanUse(action, seat))
            {
                return seat < 0 ? "Sit in the car first." : "Only the driver can do that.";
            }
            if (cabin.Resting(seat) && action != CabinAction.Bunk && action != CabinAction.Window && action != CabinAction.Radio && action != CabinAction.Wake && action != CabinAction.Accessory && action != CabinAction.Heating)
            {
                return "Get out of bed first.";
            }
            switch (action)
            {
                case CabinAction.Bunk:
                    return Bunk(ref cabin, seat, car);
                case CabinAction.Engine:
                    return Engine(ref cabin, value == 2 ? !cabin.EngineOn : value == 1, car);
                case CabinAction.Window:
                    if (!CanUseWindow(value, seat, car.windows))
                    {
                        return "You can only use your own window.";
                    }
                    cabin.windows ^= (byte)(1 << value);
                    return null;
                case CabinAction.Wipers:
                    int wanted = value > MaxWipers ? (cabin.wipers + 1) % (MaxWipers + 1) : value < 0 ? 0 : value;
                    if (wanted > 0 && !cabin.EngineOn)
                    {
                        return "Start the engine first.";
                    }
                    cabin.wipers = (byte)wanted;
                    return null;
                case CabinAction.Belt:
                    cabin.belts ^= (byte)(1 << seat);
                    return null;
                case CabinAction.Radio:
                    cabin.radio = (byte)(value < 0 ? 0 : value > 100 ? 100 : value);
                    return null;
                case CabinAction.Heating:
                case CabinAction.AutoUnlock:
                case CabinAction.Find:
                    if (!car.hasApp)
                    {
                        return "This car cannot do that.";
                    }
                    if (!car.isOwner)
                    {
                        return "Only the owner can do that.";
                    }
                    if (action == CabinAction.Heating)
                    {
                        cabin.Heating = value != 0;
                    }
                    else if (action == CabinAction.AutoUnlock)
                    {
                        cabin.AutoUnlock = value != 0;
                    }
                    return null;
                case CabinAction.Hazards:
                case CabinAction.Wake:
                    return null;
                case CabinAction.Accessory:
                    bool on = value == 2 ? !cabin.Accessory : value != 0;
                    if (on && !car.hasEnergy)
                    {
                        return "There is no energy left for the screens.";
                    }
                    cabin.Accessory = on;
                    return null;
                case CabinAction.Handbrake:
                    cabin.Handbrake = value == 2 ? !cabin.Handbrake : value != 0;
                    return null;
                default:
                    return Cruise(ref cabin, action, car);
            }
        }

        private static string Engine(ref VehicleCabin cabin, bool on, in CabinFacts car)
        {
            if (!on)
            {
                EngineOff(ref cabin);
                return null;
            }
            if (cabin.EngineOn)
            {
                return null;
            }
            if (!car.hasKey)
            {
                return "You need the key of this car to start it.";
            }
            if (!car.onWheels)
            {
                return "The engine does not start: the car is not on its wheels.";
            }
            if (!car.engineWorks)
            {
                return "The engine does not start: it is broken.";
            }
            if (!car.hasEnergy)
            {
                return "The engine does not start: there is no energy left.";
            }
            cabin.EngineOn = true;
            cabin.cruiseKmh = 0;
            return null;
        }

        private static string Cruise(ref VehicleCabin cabin, CabinAction action, in CabinFacts car)
        {
            if (action == CabinAction.CruiseCancel)
            {
                cabin.CruiseOn = false;
                return null;
            }
            bool step = action == CabinAction.CruiseUp || action == CabinAction.CruiseDown;
            if (step && !cabin.CruiseOn)
            {
                return cabin.cruiseKmh == 0 ? "Set the cruise control first." : "Resume the cruise control first.";
            }
            if (!cabin.EngineOn || !car.forwardGear || car.speedKmh < CruiseMinKmh)
            {
                return "Cruise control works forward, from " + (int)CruiseMinKmh + " km/h.";
            }
            if (action == CabinAction.CruiseResume && cabin.cruiseKmh == 0)
            {
                return "Set the cruise control first.";
            }
            float top = Math.Min(250f, Math.Max(CruiseMinKmh, car.topSpeedKmh));
            float wanted = action == CabinAction.CruiseSet ? (float)Math.Round(car.speedKmh)
                : action == CabinAction.CruiseUp ? cabin.cruiseKmh + CruiseStepKmh
                : action == CabinAction.CruiseDown ? cabin.cruiseKmh - CruiseStepKmh : cabin.cruiseKmh;
            cabin.cruiseKmh = (byte)Math.Min(top, Math.Max(CruiseMinKmh, wanted));
            cabin.CruiseOn = true;
            return null;
        }

        /// <summary>Everything that needs a running engine stops with it. The radio, the windows and the belts stay as they are.</summary>
        public static void EngineOff(ref VehicleCabin cabin)
        {
            cabin.EngineOn = false;
            cabin.CruiseOn = false;
            cabin.wipers = 0;
        }

        /// <summary>
        /// Somebody got out: their belt is off. The engine keeps running (until somebody switches it off) and so does the handbrake as it was;
        /// only the cruise control lets go, because nobody holds the wheel. Without anybody in front accessory mode ends; the radio plays on as
        /// long as the car has power (<see cref="PowerOff"/>).
        /// </summary>
        public static void LeftSeat(ref VehicleCabin cabin, int seat, bool frontEmpty)
        {
            cabin.belts &= (byte)~(1 << seat);
            cabin.SetResting(seat, false);
            if (seat == 0)
            {
                cabin.CruiseOn = false;
            }
            if (frontEmpty)
            {
                cabin.Accessory = false;
            }
        }

        /// <summary>Screens and radio lose their power: the grace time after the engine or accessory mode is over.</summary>
        public static void PowerOff(ref VehicleCabin cabin)
        {
            cabin.Powered = false;
            cabin.radio = 0;
        }

        /// <summary>Every frame on the server: the cruise control lets go when the driver brakes, shifts out of forward or the car got too slow.</summary>
        public static bool CruiseMustStop(in VehicleCabin cabin, float speedKmh, bool forwardGear, bool braking, bool handbrake)
        {
            return cabin.CruiseOn && (!cabin.EngineOn || braking || handbrake || !forwardGear || speedKmh < CruiseDropKmh);
        }

        /// <summary>What is left of an injury: the belt takes its part away.</summary>
        public static float Injury(float damage, bool belted, float beltFactor)
        {
            return belted ? damage * beltFactor : damage;
        }
    }

    /// <summary>
    /// Holds a speed on the driver's own computer by pressing the throttle, like a foot would. So the driving itself does not change, and the
    /// server simulates the same throttle it always gets.
    /// </summary>
    public sealed class CruiseControl
    {
        private const float PerMetre = 0.22f;
        private const float PerMetreSecond = 0.06f;

        private float held;

        public void Reset()
        {
            held = 0f;
        }

        public float Throttle(float wantedKmh, float speed, float dt)
        {
            float off = wantedKmh / 3.6f - speed;
            float next = held + off * PerMetreSecond * dt;
            float throttle = off * PerMetre + next;
            // Only remember more while the pedal still has room: otherwise it would shoot past the speed after a hill.
            if (throttle < 1f && throttle > 0f || throttle >= 1f && off < 0f || throttle <= 0f && off > 0f)
            {
                held = next < 0f ? 0f : next > 1f ? 1f : next;
            }
            return throttle < 0f ? 0f : throttle > 1f ? 1f : throttle;
        }
    }
}
