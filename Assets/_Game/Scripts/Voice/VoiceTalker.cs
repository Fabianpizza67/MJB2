using System.Threading;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>
    /// One voice that is heard on this computer: its packets, its decoder and one 3D audio source. The audio thread reads from a ring that the
    /// game thread fills, so nothing waits. Everything is made once when the talker is made; talkers are reused.
    /// </summary>
    public sealed class VoiceTalker
    {
        public const int RingSize = 8192;
        private const int TargetSamples = VoiceFormat.FrameSamples * 3;

        private readonly float[] ring = new float[RingSize];
        private readonly VoiceDecoder decoder = new VoiceDecoder();
        private readonly VoiceJitterBuffer jitter = new VoiceJitterBuffer();
        private readonly byte[] packet = new byte[VoiceFormat.MaxPacket];
        private readonly byte[] following = new byte[VoiceFormat.MaxPacket];
        private readonly float[] frame = new float[VoiceFormat.FrameSamples];
        private int writePos;
        private int readPos;

        public GameObject root;
        public AudioSource source;
        public AudioLowPassFilter lowPass;

        public bool Active { get; private set; }
        public ulong Key { get; private set; }
        public uint Sender { get; private set; }
        public uint Holder { get; private set; }
        public VoiceKind Kind { get; private set; }
        public float LastPacket { get; private set; }
        public float Distance { get; set; }

        /// <summary>What the muffling wants: a gain and a low-pass cut-off in hertz (22000 = none).</summary>
        public float TargetGain = 1f;
        public float TargetCutoff = 22000f;
        public float Gain = 1f;
        public float Cutoff = 22000f;

        /// <summary>True when the voice is blocked (a wall on Low): nothing is decoded.</summary>
        public bool Blocked;

        /// <summary>For the tests: a measure of how loud the last frames were (the average of the absolute values).</summary>
        public float Level { get; private set; }

        /// <summary>The audio thread wanted more than there was while a voice was playing (a hole in the sound).</summary>
        public int Underruns { get; private set; }

        /// <summary>Samples that were played from the ring (audio thread, only read by tests).</summary>
        public long Played;
        public int Decoded { get; private set; }

        /// <summary>Time spent decoding (Stopwatch ticks) and the samples the audio thread wanted but did not get while a talk was going on.</summary>
        public long DecodeTicks;
        public long UnderrunSamples;
        public long LongestGapSamples;
        private long gapRun;
        private float[] simulated;
        private double simulatedDebt;

        /// <summary>
        /// For test clients without sound hardware: reads from the ring at the real pace of the clock, like the audio thread would.
        /// </summary>
        public void SimulateAudio(double seconds)
        {
            const int Chunk = 341;
            simulated = simulated ?? new float[Chunk];
            simulatedDebt += seconds * VoiceFormat.SampleRate;
            while (simulatedDebt >= Chunk)
            {
                Read(simulated);
                simulatedDebt -= Chunk;
            }
        }
        private volatile bool talkLive;
        public int Concealed { get; private set; }
        public float NextMuffleCheck;

        public VoiceJitterBuffer Jitter => jitter;

        public static ulong KeyOf(uint sender, VoiceKind kind)
        {
            return (ulong)sender << 2 | (ulong)kind;
        }

        public void Begin(uint sender, VoiceKind kind, uint holder, float now)
        {
            Sender = sender;
            Kind = kind;
            Holder = holder;
            Key = KeyOf(sender, kind);
            Active = true;
            LastPacket = now;
            jitter.Clear();
            decoder.Reset();
            Blocked = false;
            Level = 0f;
            Gain = TargetGain = 1f;
            Cutoff = TargetCutoff = 22000f;
            NextMuffleCheck = 0f;
            Volatile.Write(ref readPos, Volatile.Read(ref writePos));
        }

        public void End()
        {
            Active = false;
            Volatile.Write(ref readPos, Volatile.Read(ref writePos));
        }

        public void Receive(ushort sequence, byte[] data, int length, float now)
        {
            LastPacket = now;
            if (!Blocked)
            {
                jitter.Push(sequence, data, length, now);
            }
        }

        /// <summary>The audio thread asks for samples.</summary>
        public void Read(float[] data)
        {
            int read = Volatile.Read(ref readPos);
            int available = Volatile.Read(ref writePos) - read;
            int count = data.Length;
            int take = available < count ? (available > 0 ? available : 0) : count;
            for (int i = 0; i < take; i++)
            {
                data[i] = ring[(read + i) & (RingSize - 1)];
            }
            for (int i = take; i < count; i++)
            {
                data[i] = 0f;
            }
            if (take < count && talkLive)
            {
                Underruns++;
                UnderrunSamples += count - take;
                gapRun += count - take;
                if (gapRun > LongestGapSamples)
                {
                    LongestGapSamples = gapRun;
                }
            }
            else if (take == count)
            {
                gapRun = 0;
            }
            Volatile.Write(ref readPos, read + take);
            Played += take;
        }

        /// <summary>
        /// Game thread, every frame: decode as much as the audio clock has used up, so the ring always holds about 60 ms. How often this is called
        /// does not matter: what is decoded follows what was played.
        /// </summary>
        public void Pump(float now)
        {
            if (Blocked)
            {
                jitter.Clear();
                return;
            }
            talkLive = now - LastPacket < 0.6f;
            int guard = 8;
            while (guard-- > 0 && Volatile.Read(ref writePos) - Volatile.Read(ref readPos) < TargetSamples)
            {
                JitterResult result = jitter.Next(now, packet, out int length);
                if (result == JitterResult.Nothing)
                {
                    break;
                }
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                bool ok;
                if (result == JitterResult.Packet)
                {
                    ok = decoder.Decode(packet, length, false, frame, 0);
                    Decoded++;
                }
                else if (jitter.HasFollowing(following, out int followLength))
                {
                    // The packet after the lost one has a rough copy of the lost frame inside.
                    ok = decoder.Decode(following, followLength, true, frame, 0);
                    Concealed++;
                }
                else
                {
                    decoder.Conceal(frame, 0);
                    ok = true;
                    Concealed++;
                }
                if (!ok)
                {
                    System.Array.Clear(frame, 0, frame.Length);
                }
                DecodeTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
                Write();
            }
        }

        private void Write()
        {
            int at = Volatile.Read(ref writePos);
            float sum = 0f;
            for (int i = 0; i < frame.Length; i++)
            {
                ring[(at + i) & (RingSize - 1)] = frame[i];
                sum += frame[i] < 0f ? -frame[i] : frame[i];
            }
            Level = Level * 0.5f + sum / frame.Length * 0.5f;
            Volatile.Write(ref writePos, at + frame.Length);
        }

        /// <summary>Nothing arrives and nothing is left to play.</summary>
        public bool Idle(float now)
        {
            return now - LastPacket > 2f && Volatile.Read(ref writePos) - Volatile.Read(ref readPos) <= 0 && jitter.Count == 0;
        }
    }
}
