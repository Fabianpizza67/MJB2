using System.Threading;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>
    /// One voice that is heard on this computer: its packets, its decoder and one 3D audio source. The audio thread reads from a ring that the
    /// game thread fills, so nothing waits. Everything is made once when the talker is made; talkers are reused.
    /// The audio thread asks for exactly one DSP buffer at the output rate (<see cref="Render"/>, called by <see cref="VoiceFilter"/>), reads the
    /// 16 kHz ring with a running fractional position (so no click and no gap at the seams) and, when the ring is short, gives silence for exactly
    /// the missing samples and goes on. (Unity's streaming clip reader asked for bursts of up to 4096 samples, far more than the ring held, and
    /// zero-filled the rest: sound for about a quarter of the time. That is why the clip reader is not used.)
    /// </summary>
    public sealed class VoiceTalker
    {
        public const int RingSize = 8192;
        /// <summary>
        /// The ring is kept at least this full by the game thread (3 frames, 60 ms) and, when there is a real audio thread, at least two of its
        /// buffers plus a frame. It must stay smaller than the reserve of the jitter buffer (4 frames at the start), or the ring eats that reserve.
        /// </summary>
        private const int MinTargetSamples = VoiceFormat.FrameSamples * 3;

        /// <summary>A new voice starts playing when the ring holds this much (3 frames, 60 ms).</summary>
        private const int PrimeSamples = VoiceFormat.FrameSamples * 3;

        private readonly float[] ring = new float[RingSize];
        private readonly VoiceDecoder decoder = new VoiceDecoder();
        private readonly VoiceJitterBuffer jitter = new VoiceJitterBuffer();
        private readonly byte[] packet = new byte[VoiceFormat.MaxPacket];
        private readonly byte[] following = new byte[VoiceFormat.MaxPacket];
        private readonly float[] frame = new float[VoiceFormat.FrameSamples];
        private int writePos;
        private int readPos;
        private volatile bool primed;
        private volatile int chunk16;
        private double fraction;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Test clients with real audio only: measures what really comes out of the audio thread.</summary>
        public VoiceAudioTap Tap;
#endif
        public GameObject root;
        public AudioSource source;
        public VoiceFilter filter;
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

        /// <summary>How the audio thread reads (diagnostics): calls, and the smallest and biggest request in samples.</summary>
        public long ReadCalls;
        public int ReadMin = int.MaxValue;
        public int ReadMax;
        public int Decoded { get; private set; }

        /// <summary>Time spent decoding (Stopwatch ticks) and the samples the audio thread wanted but did not get while a talk was going on.</summary>
        public long DecodeTicks;
        public long UnderrunSamples;
        public long LongestGapSamples;
        private long gapRun;
        private volatile bool simulating;
        private float[] simulated;
        private double simulatedDebt;

        /// <summary>
        /// For test clients without sound hardware: reads from the ring at the real pace of the clock, like the audio thread would.
        /// </summary>
        public void SimulateAudio(double seconds)
        {
            const int Chunk = 341;
            simulating = true;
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

        private static AudioClip carrier;

        /// <summary>A short looping clip that only keeps the audio source playing; <see cref="VoiceFilter"/> replaces what it gives.</summary>
        private static AudioClip Carrier()
        {
            if (carrier == null)
            {
                carrier = AudioClip.Create("voice carrier", 1024, 1, VoiceFormat.SampleRate, false);
                float[] ones = new float[1024];
                for (int i = 0; i < ones.Length; i++)
                {
                    ones[i] = 1f;
                }
                carrier.SetData(ones, 0);
            }
            return carrier;
        }

        /// <summary>A talker with its own pooled 3D audio source (made once, reused for many voices).</summary>
        public static VoiceTalker Create(float range, AnimationCurve rolloff)
        {
            VoiceTalker talker = new VoiceTalker();
            GameObject go = new GameObject("Voice");
            go.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(go);
            AudioSource audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = true;
            audio.spatialBlend = 1f;
            audio.dopplerLevel = 0f;
            audio.rolloffMode = AudioRolloffMode.Custom;
            audio.minDistance = 1f;
            audio.maxDistance = range;
            audio.SetCustomCurve(AudioSourceCurveType.CustomRolloff, rolloff);
            audio.priority = 40;
            audio.clip = Carrier();
            VoiceFilter voice = go.AddComponent<VoiceFilter>();
            voice.talker = talker;
            AudioLowPassFilter muffle = go.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = VoiceAcoustics.Clear;
            talker.root = go;
            talker.source = audio;
            talker.lowPass = muffle;
            talker.filter = voice;
            return talker;
        }

        /// <summary>Not from a place in the world: a phone call and the police radio.</summary>
        public static bool Everywhere(VoiceKind kind)
        {
            return kind == VoiceKind.Call || kind == VoiceKind.Radio;
        }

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
            primed = false;
            Volatile.Write(ref readPos, Volatile.Read(ref writePos));
        }

        public void End()
        {
            Active = false;
            primed = false;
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
            ReadCalls++;
            ReadMin = count < ReadMin ? count : ReadMin;
            ReadMax = count > ReadMax ? count : ReadMax;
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
        /// The audio thread, one DSP buffer: the 16 kHz ring played at <paramref name="outputRate"/> (cubic interpolation, the fractional position is
        /// kept from call to call), the same sample on every channel. Samples that are not there yet give silence, one for one, and the voice goes on.
        /// Nothing is allocated and nothing waits.
        /// </summary>
        public void Render(float[] data, int channels, int outputRate)
        {
            if (simulating)
            {
                // A test client without sound hardware drains the ring itself; the audio thread must not take samples as well.
                System.Array.Clear(data, 0, data.Length);
                return;
            }
            int frames = data.Length / channels;
            ReadCalls++;
            ReadMin = frames < ReadMin ? frames : ReadMin;
            ReadMax = frames > ReadMax ? frames : ReadMax;
            chunk16 = (int)((long)frames * VoiceFormat.SampleRate / outputRate) + 1;
            int read = Volatile.Read(ref readPos);
            int write = Volatile.Read(ref writePos);
            if (!primed)
            {
                if (write - read < PrimeSamples)
                {
                    System.Array.Clear(data, 0, data.Length);
                    return;
                }
                primed = true;
                fraction = 0d;
            }
            double step = (double)VoiceFormat.SampleRate / outputRate;
            double frac = fraction;
            int start = read;
            int missing = 0;
            for (int i = 0; i < frames; i++)
            {
                float v = 0f;
                if (write - read >= 3)
                {
                    float xm = ring[(read - 1) & (RingSize - 1)];
                    float x0 = ring[read & (RingSize - 1)];
                    float x1 = ring[(read + 1) & (RingSize - 1)];
                    float x2 = ring[(read + 2) & (RingSize - 1)];
                    float f = (float)frac;
                    float c1 = 0.5f * (x1 - xm);
                    float c2 = xm - 2.5f * x0 + 2f * x1 - 0.5f * x2;
                    float c3 = 0.5f * (x2 - xm) + 1.5f * (x0 - x1);
                    v = ((c3 * f + c2) * f + c1) * f + x0;
                    frac += step;
                    while (frac >= 1d)
                    {
                        frac -= 1d;
                        read++;
                    }
                }
                else
                {
                    missing++;
                }
                for (int c = 0; c < channels; c++)
                {
                    data[i * channels + c] = v;
                }
            }
            fraction = frac;
            Volatile.Write(ref readPos, read);
            Played += read - start;
            if (missing > 0 && talkLive)
            {
                long lost = (long)missing * VoiceFormat.SampleRate / outputRate;
                Underruns++;
                UnderrunSamples += lost;
                gapRun += lost;
                if (gapRun > LongestGapSamples)
                {
                    LongestGapSamples = gapRun;
                }
            }
            else if (missing == 0)
            {
                gapRun = 0;
            }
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
            int target = chunk16 * 2 + VoiceFormat.FrameSamples;
            target = target < MinTargetSamples ? MinTargetSamples : target;
            while (guard-- > 0 && Volatile.Read(ref writePos) - Volatile.Read(ref readPos) < target)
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
