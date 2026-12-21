using System;
using System.Collections.Generic;

namespace CityGame.Voice.EditorTools
{
    /// <summary>
    /// A voice link on a computer: a talker sends a continuous sound with the real Opus encoder, a made-up network adds latency, jitter, loss,
    /// reordering and the bursts of a server that only runs at a few frames per second, and a listener plays it with the real
    /// <see cref="VoiceTalker"/>: packets arrive at their time, the game thread pumps at its frame rate, the audio thread reads at its own clock.
    /// Everything runs in simulated time (1 ms steps), so it is exact and repeatable.
    /// </summary>
    public sealed class VoiceLinkSim
    {
        public int latencyMs = 20;
        public int jitterMs;
        public float lossPercent;
        public float reorderPercent;

        /// <summary>The server (or client) handles network messages once per frame: 0 = at once, 33 = a 30 fps server.</summary>
        public int serverTickMs;
        public int gameFps = 60;

        /// <summary>The audio thread asks for this many samples at a time (Unity: about 1024 samples at 48 kHz, 21 ms).</summary>
        public int audioChunkSamples = 341;
        public int seconds = 30;
        public int seed = 1;

        /// <summary>Hiccups of the game thread: every so often a frame takes this long.</summary>
        public int hitchMs;
        public int hitchEveryMs = 5000;

        /// <summary>false = a pure tone, true = a signal that changes like speech (pitch, loudness, noise).</summary>
        public bool speechLike = true;

        public float VoicedPercent;
        public float LongestGapMs;
        public int GapsOver150;
        public int Underruns;
        public int Sent;
        public int Delivered;
        public int Lost;
        public int Late;
        public int Concealed;
        public int BytesTotal;
        public int BytesMax;
        public float AverageDepthMs;

        private struct Pending
        {
            public int due;
            public ushort sequence;
            public byte[] data;
            public int length;
        }

        public void Run()
        {
            Random random = new Random(seed);
            VoiceEncoder encoder = new VoiceEncoder();
            VoiceTalker talker = new VoiceTalker();
            talker.Begin(1, VoiceKind.Near, 0, 0f);
            List<Pending> wire = new List<Pending>();
            float[] frame = new float[VoiceFormat.FrameSamples];
            byte[] packet = new byte[VoiceFormat.MaxPacket];
            float[] audio = new float[audioChunkSamples];
            int total = seconds * 1000;
            int frameEvery = Math.Max(1, 1000 / gameFps);
            double audioClock = 0d;
            double audioStep = audioChunkSamples * 1000d / VoiceFormat.SampleRate;
            int nextFrame = 0;
            int nextHitch = hitchEveryMs;
            int blockedUntil = 0;
            ushort sequence = 0;
            int voicedChunks = 0;
            int chunks = 0;
            int silentRun = 0;
            double depthSum = 0d;
            int depthCount = 0;
            List<Pending> arrived = new List<Pending>();
            int lastTick = 0;
            for (int ms = 0; ms < total; ms++)
            {
                if (ms % 20 == 0)
                {
                    FillFrame(frame, sequence, random);
                    int length = encoder.Encode(frame, 0, packet);
                    Sent++;
                    BytesTotal += length;
                    BytesMax = Math.Max(BytesMax, length);
                    if (random.NextDouble() * 100d >= lossPercent)
                    {
                        int delay = latencyMs + (jitterMs > 0 ? random.Next(0, jitterMs + 1) : 0);
                        if (reorderPercent > 0f && random.NextDouble() * 100d < reorderPercent)
                        {
                            delay += 30 + random.Next(0, 30);
                        }
                        byte[] copy = new byte[length];
                        Buffer.BlockCopy(packet, 0, copy, 0, length);
                        wire.Add(new Pending { due = ms + delay, sequence = sequence, data = copy, length = length });
                    }
                    else
                    {
                        Lost++;
                    }
                    sequence++;
                }
                // The network: what is due waits for the next handling of messages (a server or a client frame), then arrives together.
                for (int i = wire.Count - 1; i >= 0; i--)
                {
                    if (wire[i].due <= ms)
                    {
                        arrived.Add(wire[i]);
                        wire.RemoveAt(i);
                    }
                }
                bool tick = serverTickMs <= 1 || ms - lastTick >= serverTickMs;
                if (tick && arrived.Count > 0)
                {
                    lastTick = ms;
                    arrived.Sort((a, b) => a.due.CompareTo(b.due));
                    for (int i = 0; i < arrived.Count; i++)
                    {
                        talker.Receive(arrived[i].sequence, arrived[i].data, arrived[i].length, ms / 1000f);
                        Delivered++;
                    }
                    arrived.Clear();
                }
                if (hitchMs > 0 && ms >= nextHitch)
                {
                    blockedUntil = ms + hitchMs;
                    nextHitch += hitchEveryMs;
                }
                if (ms >= nextFrame && ms >= blockedUntil)
                {
                    nextFrame = ms + frameEvery;
                    talker.Pump(ms / 1000f);
                    if (ms > 1000)
                    {
                        depthSum += talker.Jitter.DepthMs;
                        depthCount++;
                    }
                }
                while (audioClock <= ms)
                {
                    audioClock += audioStep;
                    talker.Read(audio);
                    if (ms > 1000)
                    {
                        chunks++;
                        float rms = VoiceLevel.Rms(audio, 0, audio.Length);
                        bool voiced = rms > 0.01f;
                        if (voiced)
                        {
                            voicedChunks++;
                            silentRun = 0;
                        }
                        else
                        {
                            silentRun++;
                            LongestGapMs = Math.Max(LongestGapMs, (float)(silentRun * audioStep));
                        }
                    }
                }
            }
            VoicedPercent = chunks == 0 ? 0f : voicedChunks * 100f / chunks;
            Late = talker.Jitter.Late;
            Concealed = talker.Concealed;
            Underruns = talker.Underruns;
            AverageDepthMs = depthCount == 0 ? 0f : (float)(depthSum / depthCount);
        }

        private void FillFrame(float[] frame, int index, Random random)
        {
            if (!speechLike)
            {
                for (int i = 0; i < frame.Length; i++)
                {
                    frame[i] = (float)Math.Sin(2d * Math.PI * 300d * (index * (double)frame.Length + i) / VoiceFormat.SampleRate) * 0.3f;
                }
                return;
            }
            VoiceTestSignal.Speech(frame, VoiceFormat.SampleRate, (long)index * frame.Length, 1f, random);
        }
    }
}
