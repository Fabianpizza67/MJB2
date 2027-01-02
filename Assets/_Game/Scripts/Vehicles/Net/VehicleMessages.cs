using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Driver to server: the newest commands plus those of the last two messages, so a lost message changes nothing.
    /// Reading fills one shared array (messages are handled one at a time), so nothing is allocated.
    /// </summary>
    public struct VehicleBatch : INetworkSerializable
    {
        public const int MaxCommands = 32;
        private static readonly VehicleCommand[] Shared = new VehicleCommand[MaxCommands];

        public int count;
        public bool broken;

        public VehicleCommand this[int index] => Shared[index];

        public static VehicleBatch Collect(VehiclePredictor predictor, uint first, uint last)
        {
            if (last - first >= MaxCommands)
            {
                first = last - MaxCommands + 1;
            }
            VehicleBatch batch = new VehicleBatch { count = (int)(last - first + 1) };
            for (int i = 0; i < batch.count; i++)
            {
                Shared[i] = predictor.Get(first + (uint)i);
            }
            return batch;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            byte size = (byte)count;
            uint first = count > 0 ? Shared[0].sequence : 0;
            serializer.SerializeValue(ref size);
            serializer.SerializeValue(ref first);
            if (serializer.IsReader)
            {
                FastBufferReader reader = serializer.GetFastBufferReader();
                broken = size == 0 || size > MaxCommands || reader.Length - reader.Position < size * VehicleCommand.WireSize;
                count = broken ? 0 : size;
            }
            for (int i = 0; i < count; i++)
            {
                VehicleCommand command = Shared[i];
                command.Serialize(serializer);
                command.sequence = first + (uint)i;
                Shared[i] = command;
                broken |= serializer.IsReader && !command.IsValid;
            }
        }
    }

    /// <summary>Server to the driver, every tick: the true state after the newest handled command.</summary>
    public struct VehicleOwnerState : INetworkSerializable
    {
        public int tick;
        public uint handled;
        public byte placement;
        public VehicleState state;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref tick);
            serializer.SerializeValue(ref handled);
            serializer.SerializeValue(ref placement);
            state.Serialize(serializer);
        }
    }

    /// <summary>What everybody needs to draw a car: place, body lean, wheels, engine and the lamps that follow the pedals.</summary>
    public struct VehicleSnapshot
    {
        public const byte BrakeFlag = 1;
        public const byte ReverseFlag = 2;
        public const byte HandbrakeFlag = 4;
        public const byte ThrottleFlag = 8;
        public const byte ParkFlag = 16;
        public const byte ByHandFlag = 32;
        public const byte TumblingFlag = 64;
        public const byte ScrapeFlag = 128;

        public Vector3 position;
        public float yaw;
        public float pitch;
        public float roll;
        /// <summary>Forward speed, m/s (negative when reversing).</summary>
        public float speed;
        public float steer;
        public float rpm;
        public sbyte gear;
        public byte flags;
        /// <summary>Tyre slide 0..1 for the squeal.</summary>
        public float slip;
        /// <summary>0..1 how hard the engine works.</summary>
        public float load;
        /// <summary>Heading of the trailer behind it.</summary>
        public float trailerYaw;

        public bool Braking => (flags & BrakeFlag) != 0;
        public bool Reversing => (flags & ReverseFlag) != 0;
        public bool Handbrake => (flags & HandbrakeFlag) != 0;
        public bool Throttle => (flags & ThrottleFlag) != 0;
        public bool Parked => (flags & ParkFlag) != 0;
        /// <summary>Rolling over, or lying on its side or roof.</summary>
        public bool OffWheels => (flags & TumblingFlag) != 0;
        /// <summary>Sliding along a wall or another car.</summary>
        public bool Scraping => (flags & ScrapeFlag) != 0;

        /// <summary>P, R, N, D, or the gear's number when the driver shifts by hand.</summary>
        public char GearLetter => Parked ? 'P' : GearRules.Letter(gear < 0 ? GearSelector.Reverse : gear == 0 ? GearSelector.Neutral : GearSelector.Drive, gear, (flags & ByHandFlag) != 0);

        /// <param name="mostRpm">The highest engine speed that is heard (<see cref="VehicleSimulator.MostHeardRpm"/>).</param>
        public static VehicleSnapshot From(in VehicleState s, in VehicleCommand last, float slip, float load, bool scraping = false, float mostRpm = float.MaxValue)
        {
            byte flags = 0;
            if (last.Brake > 0.05f)
            {
                flags |= BrakeFlag;
            }
            if (s.gear < 0)
            {
                flags |= ReverseFlag;
            }
            if (last.Handbrake)
            {
                flags |= HandbrakeFlag;
            }
            if (last.Throttle > 0.3f)
            {
                flags |= ThrottleFlag;
            }
            if (s.selector == GearSelector.Park)
            {
                flags |= ParkFlag;
            }
            if (s.byHand)
            {
                flags |= ByHandFlag;
            }
            if (s.tumbling)
            {
                flags |= TumblingFlag;
            }
            if (scraping)
            {
                flags |= ScrapeFlag;
            }
            return new VehicleSnapshot
            {
                position = s.position, yaw = s.yaw, pitch = s.pitch, roll = s.roll, speed = s.ForwardSpeed, steer = s.steer, rpm = Mathf.Min(s.rpm, mostRpm),
                gear = s.gear, flags = flags, slip = slip, load = load, trailerYaw = s.trailerYaw
            };
        }

        public static VehicleSnapshot Lerp(in VehicleSnapshot a, in VehicleSnapshot b, float t)
        {
            return new VehicleSnapshot
            {
                position = Vector3.Lerp(a.position, b.position, t), yaw = Mathf.LerpAngle(a.yaw, b.yaw, t), pitch = Mathf.LerpAngle(a.pitch, b.pitch, t),
                roll = Mathf.LerpAngle(a.roll, b.roll, t), speed = Mathf.Lerp(a.speed, b.speed, t), steer = Mathf.Lerp(a.steer, b.steer, t),
                rpm = Mathf.Lerp(a.rpm, b.rpm, t), gear = t < 0.5f ? a.gear : b.gear, flags = t < 0.5f ? a.flags : b.flags, slip = Mathf.Lerp(a.slip, b.slip, t),
                load = Mathf.Lerp(a.load, b.load, t), trailerYaw = Mathf.LerpAngle(a.trailerYaw, b.trailerYaw, t)
            };
        }
    }

    /// <summary>
    /// Server to everybody but the driver, every tick while the car moves (about once a second while it stands): 33 bytes of
    /// payload. Angles and engine values are packed small; the position stays exact.
    /// </summary>
    public struct VehicleOtherState : INetworkSerializable
    {
        public const int WireSize = 4 + 12 + 2 + 2 + 2 + 2 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 2;
        private const float AngleScale = 100f;
        private const double TimeScale = 10000d;

        private uint time;
        private Vector3 position;
        private ushort yaw;
        private short pitch;
        private short roll;
        private short speed;
        private sbyte steer;
        private byte rpm;
        private sbyte gear;
        private byte flags;
        private byte slip;
        private byte load;
        private ushort trailer;
        public byte placement;

        public VehicleOtherState(double moveTime, in VehicleSnapshot s, byte placement)
        {
            time = (uint)(moveTime * TimeScale);
            position = s.position;
            yaw = (ushort)(Mathf.RoundToInt(Mathf.Repeat(s.yaw, 360f) / 360f * 65536f) & 0xFFFF);
            pitch = (short)Mathf.RoundToInt(Mathf.DeltaAngle(0f, s.pitch) * AngleScale);
            roll = (short)Mathf.RoundToInt(Mathf.DeltaAngle(0f, s.roll) * AngleScale);
            speed = (short)Mathf.Clamp(Mathf.RoundToInt(s.speed * 100f), short.MinValue, short.MaxValue);
            steer = (sbyte)Mathf.RoundToInt(Mathf.Clamp(s.steer, -1f, 1f) * 127f);
            rpm = (byte)Mathf.Clamp(Mathf.RoundToInt(s.rpm / 50f), 0, 255);
            gear = s.gear;
            flags = s.flags;
            slip = (byte)Mathf.RoundToInt(Mathf.Clamp01(s.slip) * 255f);
            load = (byte)Mathf.RoundToInt(Mathf.Clamp01(s.load) * 255f);
            trailer = (ushort)(Mathf.RoundToInt(Mathf.Repeat(s.trailerYaw, 360f) / 360f * 65536f) & 0xFFFF);
            this.placement = placement;
        }

        public double Time => time / TimeScale;

        public VehicleSnapshot Snapshot => new VehicleSnapshot
        {
            position = position, yaw = yaw * (360f / 65536f), pitch = pitch / AngleScale, roll = roll / AngleScale, speed = speed / 100f, steer = steer / 127f,
            rpm = rpm * 50f, gear = gear, flags = flags, slip = slip / 255f, load = load / 255f, trailerYaw = trailer * (360f / 65536f)
        };

        public bool IsValid => float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref time);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref pitch);
            serializer.SerializeValue(ref roll);
            serializer.SerializeValue(ref speed);
            serializer.SerializeValue(ref steer);
            serializer.SerializeValue(ref rpm);
            serializer.SerializeValue(ref gear);
            serializer.SerializeValue(ref flags);
            serializer.SerializeValue(ref slip);
            serializer.SerializeValue(ref load);
            serializer.SerializeValue(ref trailer);
            serializer.SerializeValue(ref placement);
        }
    }
}
