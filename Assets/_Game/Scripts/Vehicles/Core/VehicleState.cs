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
        /// <summary>-1 reverse, 1..n forward.</summary>
        public sbyte gear;
        public float shiftTimer;
        /// <summary>Accelerations of the last step in the car's frame, for weight transfer (m/s²).</summary>
        public float accelForward;
        public float accelSide;
        public bool grounded;
        /// <summary>Seconds the wheels have been locked since the brake was pressed (ABS may step in late).</summary>
        public float lockSeconds;
        /// <summary>Seconds the driver has held the brake while standing (to engage reverse).</summary>
        public float reverseHold;

        public VehicleState(Vector3 position, float yaw)
        {
            this = default;
            this.position = position;
            this.yaw = yaw;
            gear = 1;
            grounded = true;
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
                && Finite(rpm) && Finite(steer) && Finite(accelForward) && Finite(accelSide);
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
            serializer.SerializeValue(ref reverseHold);
        }

        /// <summary>Bytes of <see cref="Serialize"/>.</summary>
        public const int WireSize = 12 + 4 + 8 + 4 * 7 + 4 + 1 + 4 + 4 + 4 + 1 + 4 + 4;
    }

    /// <summary>
    /// One short piece of driver input. Never contains a position or a speed: the client only asks, the server decides.
    /// The client runs it at once and the server later, so both use exactly these rounded values.
    /// </summary>
    public struct VehicleCommand
    {
        public const float MaxSeconds = 0.05f;
        public const int WireSize = 7;

        private const float TimeScale = 10000f;
        private const ushort MaxTime = 500;
        private const byte HandbrakeFlag = 1;
        private const byte DirectFlag = 2;
        private const float SteerScale = 32767f;

        public uint sequence;
        private ushort time;
        private byte throttle;
        private byte brake;
        private short steer;
        private byte flags;

        public VehicleCommand(uint sequence, float seconds, float throttle, float brake, float steer, bool handbrake, bool direct = false)
        {
            this.sequence = sequence;
            time = (ushort)Mathf.Clamp(Mathf.RoundToInt(seconds * TimeScale), 1, MaxTime);
            this.throttle = (byte)Mathf.RoundToInt(Mathf.Clamp01(throttle) * 255f);
            this.brake = (byte)Mathf.RoundToInt(Mathf.Clamp01(brake) * 255f);
            this.steer = (short)Mathf.RoundToInt(Mathf.Clamp(steer, -1f, 1f) * SteerScale);
            flags = (byte)((handbrake ? HandbrakeFlag : 0) | (direct ? DirectFlag : 0));
        }

        public float Seconds => time / TimeScale;
        public float Throttle => throttle / 255f;
        public float Brake => brake / 255f;
        public float Steer => Mathf.Clamp(steer / SteerScale, -1f, 1f);
        public bool Handbrake => (flags & HandbrakeFlag) != 0;

        /// <summary>The steering is a wheel's: the front wheels go exactly where it points.</summary>
        public bool Direct => (flags & DirectFlag) != 0;

        /// <summary>False for values the real game never sends.</summary>
        public bool IsValid => time >= 1 && time <= MaxTime && flags <= (HandbrakeFlag | DirectFlag);

        public void Serialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref time);
            serializer.SerializeValue(ref throttle);
            serializer.SerializeValue(ref brake);
            serializer.SerializeValue(ref steer);
            serializer.SerializeValue(ref flags);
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

        public static VehicleCondition Healthy => new VehicleCondition { power = 1f, pull = 0f, topSpeed = 1f };
    }
}
