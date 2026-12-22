using System;

namespace CityGame.Voice
{
    /// <summary>The numbers that client and server agree on for voice.</summary>
    public static class VoiceFormat
    {
        public const string Message = "CityVoice";
        public const int SampleRate = 16000;
        public const int FrameSamples = 320;
        public const float FrameSeconds = 0.02f;
        public const int MaxPacket = 160;
        public const int Bitrate = 18000;

        /// <summary>Largest message from a client: header plus a packet.</summary>
        public const int MaxClientMessage = 4 + MaxPacket;

        /// <summary>Largest message to a client.</summary>
        public const int MaxServerMessage = 16 + MaxPacket;
    }

    /// <summary>How a talker's voice reaches a listener.</summary>
    public enum VoiceKind : byte
    {
        /// <summary>Somebody near the listener talks.</summary>
        Near = 0,

        /// <summary>A person in the listener's own phone call (anywhere in the world).</summary>
        Call = 1,

        /// <summary>The other side of a call heard through the speaker of a phone near the listener.</summary>
        Speaker = 2,

        /// <summary>The police radio: every officer at work hears it.</summary>
        Radio = 3
    }

    /// <summary>Client to server: one frame of voice. Where it goes is decided by the server alone.</summary>
    public struct VoiceUp
    {
        public const byte NearFlag = 1;
        public const byte CallFlag = 2;

        /// <summary>Set on the last packet of a talk, so listeners can stop at once.</summary>
        public const byte EndFlag = 4;

        /// <summary>The key of the police radio is down.</summary>
        public const byte RadioFlag = 8;

        public byte flags;
        public ushort sequence;
        public int length;
        public byte[] data;

        public static int Write(byte[] buffer, byte flags, ushort sequence, byte[] data, int length)
        {
            buffer[0] = flags;
            buffer[1] = (byte)sequence;
            buffer[2] = (byte)(sequence >> 8);
            buffer[3] = (byte)length;
            if (length > 0)
            {
                Buffer.BlockCopy(data, 0, buffer, 4, length);
            }
            return 4 + length;
        }

        /// <summary>Reads a message. False when it is too short, too long or does not add up. The payload is copied into <paramref name="data"/>.</summary>
        public static bool TryRead(byte[] message, int count, byte[] data, out VoiceUp up)
        {
            up = default;
            if (count < 4 || count > VoiceFormat.MaxClientMessage)
            {
                return false;
            }
            int length = message[3];
            if (length > VoiceFormat.MaxPacket || 4 + length != count)
            {
                return false;
            }
            up.flags = message[0];
            up.sequence = (ushort)(message[1] | message[2] << 8);
            up.length = length;
            up.data = data;
            Buffer.BlockCopy(message, 4, data, 0, length);
            return (up.flags & ~(NearFlag | CallFlag | EndFlag | RadioFlag)) == 0;
        }
    }

    /// <summary>Server to client: one frame of somebody's voice.</summary>
    public struct VoiceDown
    {
        public VoiceKind kind;
        public byte flags;
        public uint talker;
        public ushort sequence;
        public int length;

        /// <summary>For <see cref="VoiceKind.Speaker"/>: whose phone it comes out of.</summary>
        public uint holder;

        public static int Write(byte[] buffer, VoiceKind kind, byte flags, uint talker, ushort sequence, uint holder, byte[] data, int length)
        {
            buffer[0] = (byte)((byte)kind | flags << 2);
            buffer[1] = (byte)talker;
            buffer[2] = (byte)(talker >> 8);
            buffer[3] = (byte)(talker >> 16);
            buffer[4] = (byte)(talker >> 24);
            buffer[5] = (byte)sequence;
            buffer[6] = (byte)(sequence >> 8);
            buffer[7] = (byte)length;
            int at = 8;
            if (kind == VoiceKind.Speaker)
            {
                buffer[8] = (byte)holder;
                buffer[9] = (byte)(holder >> 8);
                buffer[10] = (byte)(holder >> 16);
                buffer[11] = (byte)(holder >> 24);
                at = 12;
            }
            if (length > 0)
            {
                Buffer.BlockCopy(data, 0, buffer, at, length);
            }
            return at + length;
        }

        public static bool TryRead(byte[] message, int count, byte[] data, out VoiceDown down)
        {
            down = default;
            if (count < 8 || count > VoiceFormat.MaxServerMessage)
            {
                return false;
            }
            int kind = message[0] & 3;
            if (kind > (int)VoiceKind.Radio)
            {
                return false;
            }
            int at = kind == (int)VoiceKind.Speaker ? 12 : 8;
            int length = message[7];
            if (count < at || length > VoiceFormat.MaxPacket || at + length != count)
            {
                return false;
            }
            down.kind = (VoiceKind)kind;
            down.flags = (byte)(message[0] >> 2);
            down.talker = (uint)(message[1] | message[2] << 8 | message[3] << 16 | message[4] << 24);
            down.sequence = (ushort)(message[5] | message[6] << 8);
            down.length = length;
            if (kind == (int)VoiceKind.Speaker)
            {
                down.holder = (uint)(message[8] | message[9] << 8 | message[10] << 16 | message[11] << 24);
            }
            Buffer.BlockCopy(message, at, data, 0, length);
            return true;
        }
    }
}
