using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Everything needed to continue driving a car from some moment. The horizontal motion (position, heading, velocity,
    /// yaw rate) is the real simulation; height, pitch and roll follow the ground and the weight transfer through springs.
    /// </summary>
    public struct VehicleState
    {
        public Vector3 position;
        /// <summary>Heading in degrees, 0 = north (+Z), clockwise.</summary>
        public float yaw;
        /// <summary>World velocity on the ground plane (x east, y north), m/s.</summary>
        public Vector2 velocity;
        /// <summary>Radians per second, clockwise seen from above.</summary>
        public float yawRate;
        public float verticalVelocity;
        public float pitch;
        public float roll;
        public float pitchRate;
        public float rollRate;
        /// <summary>Actual front wheel angle as a fraction of full lock (-1 left .. 1 right).</summary>
        public float steer;
        public float rpm;
        /// <summary>-1 reverse, 0 none (park and neutral), 1..n forward.</summary>
        public sbyte gear;
        public float shiftTimer;
        /// <summary>Accelerations of the last step in the car's frame, for weight transfer (m/s²).</summary>
        public float accelForward;
        public float accelSide;
        public bool grounded;
        /// <summary>Seconds the wheels have been locked since the brake was pressed (ABS may step in late).</summary>
        public float lockSeconds;
        public GearSelector selector;
        /// <summary>The driver shifts by hand (a personal setting; never in an electric car).</summary>
        public bool byHand;
        /// <summary>The engine died because the clutch came up too early. The server switches it off; starting it again clears this.</summary>
        public bool stalled;
        /// <summary>How far the body swings after the side force (m/s²), and how fast that changes: too far and the car tips over.</summary>
        public float sway;
        public float swayRate;
        /// <summary>Not on its wheels: rolling, or lying on its side or roof (then <see cref="grounded"/> is true). It cannot be driven.</summary>
        public bool tumbling;
        /// <summary>Being pushed back onto its wheels.</summary>
        public bool righting;
        /// <summary>How much faster the wheels of an axle turn than the road goes by (m/s): positive spins, negative is braked or locked.</summary>
        public float spinFront;
        public float spinRear;
        /// <summary>Heading in degrees of the trailer behind it; the same as <see cref="yaw"/> without one.</summary>
        public float trailerYaw;

        /// <summary>Lying still on its side or roof.</summary>
        public bool Overturned => tumbling && grounded;

        public VehicleState(Vector3 position, float yaw)
        {
            this = default;
            this.position = position;
            this.yaw = yaw;
            trailerYaw = yaw;
            grounded = true;
        }

        /// <summary>The same, but in D instead of P (tests and cars without a driver).</summary>
        public static VehicleState InDrive(Vector3 position, float yaw, Vector2 velocity = default)
        {
            return new VehicleState(position, yaw) { selector = GearSelector.Drive, gear = 1, velocity = velocity };
        }

        public Quaternion Rotation => Quaternion.Euler(pitch, yaw, roll);

        public Vector3 Forward => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        /// <summary>Speed along the car's nose (negative when reversing), m/s.</summary>
        public float ForwardSpeed
        {
            get
            {
                float s = Mathf.Sin(yaw * Mathf.Deg2Rad);
                float c = Mathf.Cos(yaw * Mathf.Deg2Rad);
                return velocity.x * s + velocity.y * c;
            }
        }

        public float SpeedKmh => velocity.magnitude * 3.6f;

        public bool IsFinite()
        {
            return Finite(position.x) && Finite(position.y) && Finite(position.z) && Finite(yaw) && Finite(velocity.x) && Finite(velocity.y)
                && Finite(yawRate) && Finite(verticalVelocity) && Finite(pitch) && Finite(roll) && Finite(pitchRate) && Finite(rollRate)
                && Finite(rpm) && Finite(steer) && Finite(accelForward) && Finite(accelSide) && Finite(sway) && Finite(swayRate) && Finite(trailerYaw)
                && Finite(spinFront) && Finite(spinRear);
        }

        private static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>The part sent to the driver's own client every tick so it can check its prediction.</summary>
        public void Serialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref velocity);
            serializer.SerializeValue(ref yawRate);
            serializer.SerializeValue(ref verticalVelocity);
            serializer.SerializeValue(ref pitch);
            serializer.SerializeValue(ref roll);
            serializer.SerializeValue(ref pitchRate);
            serializer.SerializeValue(ref rollRate);
            serializer.SerializeValue(ref steer);
            serializer.SerializeValue(ref rpm);
            serializer.SerializeValue(ref gear);
            serializer.SerializeValue(ref shiftTimer);
            serializer.SerializeValue(ref accelForward);
            serializer.SerializeValue(ref accelSide);
            serializer.SerializeValue(ref grounded);
            serializer.SerializeValue(ref lockSeconds);
            byte lever = (byte)((int)selector | (byHand ? 4 : 0) | (stalled ? 8 : 0) | (tumbling ? 16 : 0) | (righting ? 32 : 0));
            serializer.SerializeValue(ref lever);
            selector = (GearSelector)(lever & 3);
            byHand = (lever & 4) != 0;
            stalled = (lever & 8) != 0;
            tumbling = (lever & 16) != 0;
            righting = (lever & 32) != 0;
            serializer.SerializeValue(ref sway);
            serializer.SerializeValue(ref swayRate);
            serializer.SerializeValue(ref trailerYaw);
            serializer.SerializeValue(ref spinFront);
            serializer.SerializeValue(ref spinRear);
        }

        /// <summary>Bytes of <see cref="Serialize"/>.</summary>
        public const int WireSize = 12 + 4 + 8 + 4 * 7 + 4 + 1 + 4 + 4 + 4 + 1 + 4 + 1 + 8 + 4 + 8;
    }

    /// <summary>
    /// One short piece of driver input. Never contains a position or a speed: the client only asks, the server decides.
    /// The client runs it at once and the server later, so both use exactly these rounded values.
    /// </summary>
    public struct VehicleCommand
    {
        public const float MaxSeconds = 0.05f;
        public const int WireSize = 9;

        private const float TimeScale = 10000f;
        private const ushort MaxTime = 500;
        private const byte HandbrakeFlag = 1;
        private const byte DirectFlag = 2;
        private const int ModeShift = 2;
        private const int ModeMask = 3;
        private const byte AidsOffFlag = 16;
        private const float SteerScale = 32767f;

        public uint sequence;
        private ushort time;
        private byte throttle;
        private byte brake;
        private short steer;
        private byte flags;
        private byte clutch;
        private byte shift;

        public VehicleCommand(uint sequence, float seconds, float throttle, float brake, float steer, bool handbrake, bool direct = false,
            GearShift shift = GearShift.None, GearMode mode = GearMode.Automatic, float clutch = 0f, bool aidsOff = false)
        {
            this.sequence = sequence;
            time = (ushort)Mathf.Clamp(Mathf.RoundToInt(seconds * TimeScale), 1, MaxTime);
            this.throttle = (byte)Mathf.RoundToInt(Mathf.Clamp01(throttle) * 255f);
            this.brake = (byte)Mathf.RoundToInt(Mathf.Clamp01(brake) * 255f);
            this.steer = (short)Mathf.RoundToInt(Mathf.Clamp(steer, -1f, 1f) * SteerScale);
            flags = (byte)((handbrake ? HandbrakeFlag : 0) | (direct ? DirectFlag : 0) | (int)mode << ModeShift | (aidsOff ? AidsOffFlag : 0));
            this.clutch = (byte)Mathf.RoundToInt(Mathf.Clamp01(clutch) * 255f);
            this.shift = (byte)shift;
        }

        public float Seconds => time / TimeScale;
        public float Throttle => throttle / 255f;
        public float Brake => brake / 255f;
        public float Steer => Mathf.Clamp(steer / SteerScale, -1f, 1f);
        public bool Handbrake => (flags & HandbrakeFlag) != 0;

        /// <summary>The steering is a wheel's: the front wheels go exactly where it points.</summary>
        public bool Direct => (flags & DirectFlag) != 0;

        /// <summary>How the driver shifts.</summary>
        public GearMode Mode => (GearMode)(flags >> ModeShift & ModeMask);
        /// <summary>The driver switched ABS and traction control off. Only cars that have that switch listen to it.</summary>
        public bool AidsOff => (flags & AidsOffFlag) != 0;
        /// <summary>0 released .. 1 pressed.</summary>
        public float Clutch => clutch / 255f;
        /// <summary>What to do with the lever, once, at the start of this command.</summary>
        public GearShift Shift => (GearShift)shift;

        /// <summary>False for values the real game never sends.</summary>
        public bool IsValid => time >= 1 && time <= MaxTime && flags < AidsOffFlag * 2 && Mode <= GearMode.Manual && shift <= (byte)GearShift.Gear9;

        public void Serialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref time);
            serializer.SerializeValue(ref throttle);
            serializer.SerializeValue(ref brake);
            serializer.SerializeValue(ref steer);
            serializer.SerializeValue(ref flags);
            serializer.SerializeValue(ref clutch);
            serializer.SerializeValue(ref shift);
        }
    }

    /// <summary>
    /// What the car itself allows, decided by the server and synced to everyone: fuel and engine health give the power, a
    /// damaged front wheel pulls to one side. Client and server simulate with the same values.
    /// </summary>
    public struct VehicleCondition
    {
        /// <summary>0 = the engine does nothing (empty, broken or switched off), 1 = full power.</summary>
        public float power;
        /// <summary>-1..1, a constant steering offset from a damaged front.</summary>
        public float pull;
        /// <summary>0..1 multiplier on the top speed from wheel damage.</summary>
        public float topSpeed;
        /// <summary>How worn the tyres are, 0 = new, 1 = worn out.</summary>
        public float wornFront;
        public float wornRear;

        public static VehicleCondition Healthy => new VehicleCondition { power = 1f, pull = 0f, topSpeed = 1f };
    }
}
