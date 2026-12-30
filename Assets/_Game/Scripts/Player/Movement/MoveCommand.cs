using Unity.Netcode;
using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// One short piece of input: which keys, which way the player looks and for how long. The client runs it at once,
    /// the server runs the same command later, so both must calculate with exactly the same (rounded) values.
    /// Never contains a position: the client only ever asks, the server decides.
    /// </summary>
    public struct MoveCommand
    {
        /// <summary>Longest time one command may last; longer frames are cut up.</summary>
        public const float MaxSeconds = 0.05f;

        /// <summary>Bytes of one command in a message (without its number).</summary>
        public const int WireSize = 7;

        private const float TimeScale = 10000f;
        private const ushort MaxTime = 500;
        private const byte JumpFlag = 1;
        private const byte SprintFlag = 2;
        private const byte ClimbFlag = 4;

        public uint sequence;
        private ushort time;
        private ushort yaw;
        private sbyte x;
        private sbyte y;
        private byte flags;

        public MoveCommand(uint sequence, float seconds, Vector2 move, float yawDegrees, bool jump, bool sprint, bool climb = false)
        {
            this.sequence = sequence;
            time = (ushort)Mathf.Clamp(Mathf.RoundToInt(seconds * TimeScale), 1, MaxTime);
            move = Vector2.ClampMagnitude(move, 1f);
            x = (sbyte)Mathf.RoundToInt(move.x * 127f);
            y = (sbyte)Mathf.RoundToInt(move.y * 127f);
            yaw = PackYaw(yawDegrees);
            flags = (byte)((jump ? JumpFlag : 0) | (sprint ? SprintFlag : 0) | (climb ? ClimbFlag : 0));
        }

        public float Seconds => time / TimeScale;
        public float Yaw => UnpackYaw(yaw);
        public bool Jump => (flags & JumpFlag) != 0;
        public bool Sprint => (flags & SprintFlag) != 0;

        /// <summary>The jump key is held: hands go to whatever can be climbed.</summary>
        public bool Climb => (flags & ClimbFlag) != 0;

        /// <summary>Never longer than 1, whatever was received.</summary>
        public Vector2 Move => Vector2.ClampMagnitude(new Vector2(x / 127f, y / 127f), 1f);

        /// <summary>False for values the real game never sends.</summary>
        public bool IsValid => time >= 1 && time <= MaxTime;

        public static ushort PackYaw(float degrees)
        {
            return (ushort)(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 65536f) & 0xFFFF);
        }

        public static float UnpackYaw(ushort packed)
        {
            return packed * (360f / 65536f);
        }

        public void Serialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref time);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref y);
            serializer.SerializeValue(ref flags);
        }
    }
}
