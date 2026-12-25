using CityGame.Characters.Animation;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// Client to server: the newest commands plus those of the last messages, so a lost message changes nothing.
    /// Reading fills one shared array (messages are handled one at a time), so nothing is allocated.
    /// </summary>
    public struct MoveBatch : INetworkSerializable
    {
        public const int MaxCommands = 32;
        private static readonly MoveCommand[] Shared = new MoveCommand[MaxCommands];

        public int count;
        /// <summary>The vehicle these commands walk in, 0 for the street.</summary>
        public byte deck;
        public bool broken;
        /// <summary>Where the player looks up or down (degrees, positive = down). Only shown to others, never simulated.</summary>
        public sbyte pitch;

        public MoveCommand this[int index] => Shared[index];

        /// <summary>Collects commands first..last of the predictor, at most the newest MaxCommands.</summary>
        public static MoveBatch Collect(MovePredictor predictor, uint first, uint last, float pitch, byte deck = 0)
        {
            if (last - first >= MaxCommands)
            {
                first = last - MaxCommands + 1;
            }
            MoveBatch batch = new MoveBatch { count = (int)(last - first + 1), pitch = AnimPack.PackPitch(pitch), deck = deck };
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
            serializer.SerializeValue(ref pitch);
            serializer.SerializeValue(ref deck);
            if (serializer.IsReader)
            {
                FastBufferReader reader = serializer.GetFastBufferReader();
                broken = size == 0 || size > MaxCommands || reader.Length - reader.Position < size * MoveCommand.WireSize;
                count = broken ? 0 : size;
            }
            for (int i = 0; i < count; i++)
            {
                MoveCommand command = Shared[i];
                command.Serialize(serializer);
                command.sequence = first + (uint)i;
                Shared[i] = command;
                broken |= serializer.IsReader && !command.IsValid;
            }
        }
    }

    /// <summary>Server to the owner, every tick: the true state after the newest handled command.</summary>
    public struct OwnerState : INetworkSerializable
    {
        public int tick;
        public uint handled;
        public MoveState state;
        /// <summary>Changes when the server put the player somewhere else.</summary>
        public byte placement;
        public byte serverFrameRate;
        /// <summary>The vehicle the place is in, 0 for the world.</summary>
        public byte deck;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref tick);
            serializer.SerializeValue(ref handled);
            serializer.SerializeValue(ref state.position);
            serializer.SerializeValue(ref state.verticalVelocity);
            serializer.SerializeValue(ref state.grounded);
            serializer.SerializeValue(ref placement);
            serializer.SerializeValue(ref serverFrameRate);
            serializer.SerializeValue(ref deck);
        }
    }

    /// <summary>Server to everybody else, every tick while the player moves, with the four animation bytes.</summary>
    public struct OtherState : INetworkSerializable
    {
        private const double TimeScale = 10000d;

        private uint time;
        private ushort yaw;
        public Vector3 position;
        public byte placement;
        public bool resting;
        public AnimPack anim;
        /// <summary>The vehicle the place is in, 0 for the world.</summary>
        public byte deck;

        public OtherState(double moveTime, Vector3 position, float yaw, byte placement, bool resting, AnimPack anim, byte deck = 0)
        {
            this.deck = deck;
            this.anim = anim;
            time = (uint)(moveTime * TimeScale);
            this.yaw = MoveCommand.PackYaw(yaw);
            this.position = position;
            this.placement = placement;
            this.resting = resting;
        }

        public double Time => time / TimeScale;
        public float Yaw => MoveCommand.UnpackYaw(yaw);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref time);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref placement);
            serializer.SerializeValue(ref resting);
            serializer.SerializeValue(ref anim.forward);
            serializer.SerializeValue(ref anim.side);
            serializer.SerializeValue(ref anim.flags);
            serializer.SerializeValue(ref anim.pitch);
            serializer.SerializeValue(ref deck);
        }
    }
}
