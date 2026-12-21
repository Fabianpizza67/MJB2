using System;

namespace CityGame.Voice
{
    /// <summary>What <see cref="VoiceJitterBuffer.Next"/> found for the next 20 ms.</summary>
    public enum JitterResult
    {
        /// <summary>Nothing to play (not talking, or still filling up).</summary>
        Nothing,
        Packet,

        /// <summary>The frame was lost; <see cref="VoiceJitterBuffer.HasFollowing"/> says whether the next one can repair it.</summary>
        Lost
    }

    /// <summary>
    /// Puts packets back in order and waits a little (default 3 frames, 60 ms) before it starts, so small delays do not make holes. A packet that
    /// never comes is reported as lost once a later one has arrived. A talk that stops is noticed after a short silence. No memory is made after
    /// the constructor.
    /// </summary>
    public sealed class VoiceJitterBuffer
    {
        public const int Slots = 16;
        private const int GiveUpFrames = 8;

        private readonly byte[][] data = new byte[Slots][];
        private readonly int[] lengths = new int[Slots];
        private readonly bool[] filled = new bool[Slots];
        private readonly int depth;
        private ushort next;
        private bool playing;
        private int count;
        private int empty;
        private bool anyYet;

        public VoiceJitterBuffer(int depth = 3)
        {
            this.depth = Math.Max(1, Math.Min(depth, Slots / 2));
            for (int i = 0; i < Slots; i++)
            {
                data[i] = new byte[VoiceFormat.MaxPacket];
            }
        }

        public int Count => count;
        public bool Playing => playing;
        public int Lost { get; private set; }
        public int Late { get; private set; }
        public int Received { get; private set; }

        public void Clear()
        {
            Array.Clear(filled, 0, Slots);
            count = 0;
            playing = false;
            anyYet = false;
            empty = 0;
        }

        public void Push(ushort sequence, byte[] packet, int length)
        {
            if (length > VoiceFormat.MaxPacket || length < 0)
            {
                return;
            }
            Received++;
            if (!anyYet)
            {
                anyYet = true;
                next = sequence;
            }
            int ahead = (ushort)(sequence - next);
            if (playing && ahead >= 0x8000)
            {
                // Older than what was already played.
                Late++;
                return;
            }
            if (ahead >= 0x8000)
            {
                // Before the start of a not yet playing buffer: start earlier.
                int back = (ushort)(next - sequence);
                if (back < Slots)
                {
                    next = sequence;
                    ahead = 0;
                }
                else
                {
                    return;
                }
            }
            if (ahead >= Slots)
            {
                // Far ahead: the talk went on without us (or a new talk started). Start again from here.
                Clear();
                anyYet = true;
                next = sequence;
                ahead = 0;
            }
            int slot = sequence % Slots;
            if (filled[slot])
            {
                return;
            }
            Buffer.BlockCopy(packet, 0, data[slot], 0, length);
            lengths[slot] = length;
            filled[slot] = true;
            count++;
        }

        /// <summary>Once per 20 ms. The packet is copied into <paramref name="packet"/>.</summary>
        public JitterResult Next(byte[] packet, out int length)
        {
            length = 0;
            if (!playing)
            {
                if (count < depth)
                {
                    return JitterResult.Nothing;
                }
                playing = true;
                empty = 0;
            }
            int slot = next % Slots;
            if (filled[slot])
            {
                length = lengths[slot];
                Buffer.BlockCopy(data[slot], 0, packet, 0, length);
                filled[slot] = false;
                count--;
                next++;
                empty = 0;
                return JitterResult.Packet;
            }
            if (count > 0)
            {
                // A later packet is here: this one is lost.
                next++;
                Lost++;
                return JitterResult.Lost;
            }
            empty++;
            if (empty >= GiveUpFrames)
            {
                playing = false;
                anyYet = false;
            }
            return JitterResult.Nothing;
        }

        /// <summary>After <see cref="JitterResult.Lost"/>: the following packet is there and holds a repair of the lost frame.</summary>
        public bool HasFollowing(byte[] packet, out int length)
        {
            int slot = next % Slots;
            if (filled[slot])
            {
                length = lengths[slot];
                Buffer.BlockCopy(data[slot], 0, packet, 0, length);
                return true;
            }
            length = 0;
            return false;
        }
    }
}
