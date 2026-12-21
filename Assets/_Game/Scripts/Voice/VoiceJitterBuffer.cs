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
        Lost,

        /// <summary>The next packet has not come yet, but the talk is going on: make up a frame (loss concealment) and wait for it.</summary>
        Conceal
    }

    /// <summary>
    /// Puts packets back in order and keeps a little reserve. The reserve adapts: it starts at 4 frames (80 ms), grows when packets come late
    /// (measured jitter, and every time the sound ran dry), up to 12 frames (240 ms), and shrinks slowly when all is calm. A packet that arrives
    /// inside the reserve is never thrown away. When the next packet has not come, the buffer asks for a made-up frame instead of going silent,
    /// for up to 6 frames, and waits for it; a later packet that comes first means the missing one is lost.
    /// It is driven by the audio: <see cref="Next"/> is called once for every 20 ms that the player needs, never by the frame time.
    /// No memory is made after the constructor.
    /// </summary>
    public sealed class VoiceJitterBuffer
    {
        public const int Slots = 32;
        public const int MinDepth = 3;
        public const int MaxDepth = 12;
        public const int StartDepth = 4;
        public const int MaxConceal = 6;
        private const double FrameSeconds = 0.02d;
        private const double TalkEndedSeconds = 0.6d;
        private const double ShrinkAfterSeconds = 8d;

        private readonly byte[][] data = new byte[Slots][];
        private readonly int[] lengths = new int[Slots];
        private readonly bool[] filled = new bool[Slots];
        private readonly int minDepth;
        private int depth;
        private ushort next;
        private bool playing;
        private int count;
        private int starving;
        private bool anyYet;
        private double lastArrival;
        private double lastNow;
        private double jitter;
        private double previousTransit;
        private bool haveTransit;
        private double baseTime;
        private int baseSequence;
        private int lastSequenceUnwrapped;
        private bool unwrapped;
        private double lastTrouble;

        public VoiceJitterBuffer(int depth = StartDepth)
        {
            minDepth = Math.Max(1, Math.Min(depth, MinDepth));
            this.depth = Math.Max(minDepth, Math.Min(depth, MaxDepth));
            for (int i = 0; i < Slots; i++)
            {
                data[i] = new byte[VoiceFormat.MaxPacket];
            }
        }

        /// <summary>Packets waiting.</summary>
        public int Count => count;

        /// <summary>The reserve that is wanted now, in frames and in milliseconds.</summary>
        public int Depth => depth;
        public float DepthMs => depth * 20f;

        /// <summary>What is waiting right now, in milliseconds.</summary>
        public float FilledMs => count * 20f;

        public bool Playing => playing;
        public int Lost { get; private set; }
        public int Late { get; private set; }
        public int Received { get; private set; }

        /// <summary>The sound ran dry while the talk went on (times).</summary>
        public int Starved { get; private set; }

        /// <summary>Packets thrown away because the reserve was far too full (an old burst).</summary>
        public int Trimmed { get; private set; }

        /// <summary>The measured jitter of the arrival times, in milliseconds.</summary>
        public float JitterMs => (float)(jitter * 1000d);

        public void Clear()
        {
            Array.Clear(filled, 0, Slots);
            count = 0;
            playing = false;
            anyYet = false;
            starving = 0;
            haveTransit = false;
            unwrapped = false;
            jitter = 0d;
        }

        /// <summary>For tests without a clock: every packet arrives 20 ms after the one before.</summary>
        public void Push(ushort sequence, byte[] packet, int length)
        {
            Push(sequence, packet, length, lastNow + FrameSeconds);
        }

        public void Push(ushort sequence, byte[] packet, int length, double now)
        {
            if (length > VoiceFormat.MaxPacket || length < 0)
            {
                return;
            }
            lastNow = now;
            Received++;
            if (anyYet && !playing && count == 0 && now - lastArrival > TalkEndedSeconds)
            {
                // A new talk after a pause: start from scratch.
                anyYet = false;
                haveTransit = false;
                unwrapped = false;
            }
            lastArrival = now;
            MeasureJitter(sequence, now);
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
                lastArrival = now;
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
            if (count > depth + 8)
            {
                Trim();
            }
        }

        /// <summary>RFC 3550 style: how much the time between packets differs from the 20 ms they were sent at.</summary>
        private void MeasureJitter(ushort sequence, double now)
        {
            int unwrap;
            if (!unwrapped)
            {
                unwrapped = true;
                unwrap = sequence;
                baseSequence = sequence;
                baseTime = now;
                lastSequenceUnwrapped = sequence;
            }
            else
            {
                int delta = (short)(sequence - (ushort)lastSequenceUnwrapped);
                unwrap = lastSequenceUnwrapped + delta;
                if (delta > 0)
                {
                    lastSequenceUnwrapped = unwrap;
                }
            }
            double transit = (now - baseTime) - (unwrap - baseSequence) * FrameSeconds;
            if (haveTransit)
            {
                double d = Math.Abs(transit - previousTransit);
                jitter += (d - jitter) / 8d;
            }
            previousTransit = transit;
            haveTransit = true;
            // Wanted reserve: the typical wobble times three plus two frames, between 3 and 12 frames. It grows at once and shrinks slowly.
            int wanted = (int)Math.Ceiling((jitter * 3d + 2d * FrameSeconds) / FrameSeconds);
            wanted = Math.Max(minDepth, Math.Min(MaxDepth, wanted));
            if (wanted > depth)
            {
                depth = wanted;
                lastTrouble = now;
            }
            else if (wanted < depth && now - lastTrouble > ShrinkAfterSeconds)
            {
                depth--;
                lastTrouble = now;
            }
        }

        /// <summary>The reserve is far too full (a burst after a hole): the oldest packets go, whole ones, so the delay does not grow.</summary>
        private void Trim()
        {
            while (count > depth + 2)
            {
                int slot = next % Slots;
                if (filled[slot])
                {
                    filled[slot] = false;
                    count--;
                    Trimmed++;
                }
                next++;
            }
        }

        /// <summary>For tests without a clock.</summary>
        public JitterResult Next(byte[] packet, out int length)
        {
            return Next(lastNow, packet, out length);
        }

        /// <summary>Once for every 20 ms that is needed. The packet is copied into <paramref name="packet"/>.</summary>
        public JitterResult Next(double now, byte[] packet, out int length)
        {
            length = 0;
            lastNow = Math.Max(lastNow, now);
            if (!playing)
            {
                if (count == 0 || count < depth && now - lastArrival < depth * FrameSeconds * 2d)
                {
                    return JitterResult.Nothing;
                }
                playing = true;
                starving = 0;
            }
            int slot = next % Slots;
            if (filled[slot])
            {
                length = lengths[slot];
                Buffer.BlockCopy(data[slot], 0, packet, 0, length);
                filled[slot] = false;
                count--;
                next++;
                starving = 0;
                return JitterResult.Packet;
            }
            if (count > 0)
            {
                // A later packet is here: this one is lost.
                next++;
                Lost++;
                starving = 0;
                return JitterResult.Lost;
            }
            if (now - lastArrival > TalkEndedSeconds)
            {
                // Nothing for a good while: the talk is over.
                playing = false;
                anyYet = false;
                starving = 0;
                return JitterResult.Nothing;
            }
            if (starving == 0)
            {
                // The reserve was too small: make it bigger.
                Starved++;
                depth = Math.Min(MaxDepth, depth + 1);
                lastTrouble = now;
            }
            starving++;
            if (starving <= MaxConceal)
            {
                return JitterResult.Conceal;
            }
            // A long hole: stop making sound up and wait until the reserve is full again.
            playing = false;
            starving = 0;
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
