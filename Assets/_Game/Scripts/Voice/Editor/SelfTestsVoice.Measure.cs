using System;
using System.Diagnostics;
using UnityEngine;
using static CityGame.Core.EditorTools.SelfTests;

namespace CityGame.Voice.EditorTools
{
    public static partial class SelfTestsVoice
    {
        /// <summary>The measured numbers of the last <see cref="Measure"/>, one text line, for the report.</summary>
        public static string Measured { get; private set; } = string.Empty;

        /// <summary>
        /// The cost of voice: on the client one frame of the game with 4 (Low) and 8 (Medium and High) voices that talk all the time, plus the
        /// microphone path; on the server 32 players of whom 12 talk. Measured in the editor (slower than a build), so a build is better than this.
        /// </summary>
        private static void Measure()
        {
            float low = ClientMs(4);
            float medium = ClientMs(8);
            float mic = MicMs();
            string server = ServerNumbers(out float perRoute, out float perFrame, out float kbitIn, out float kbitOutBusiest, out float kbitOutAverage);
            Measured = "client decode and playback buffer per game frame (60 fps): Low 4 voices " + low.ToString("0.000") + " ms, Medium 8 voices " + medium.ToString("0.000")
                + " ms; microphone path per 20 ms frame " + mic.ToString("0.000") + " ms; server " + server
                + " (" + perRoute.ToString("0.0") + " us per relayed packet, " + perFrame.ToString("0.000") + " ms per frame at 60 fps; in " + kbitIn.ToString("0")
                + " kbit/s per talker, out " + kbitOutBusiest.ToString("0") + " kbit/s for the busiest listener, " + kbitOutAverage.ToString("0") + " on average)";
            UnityEngine.Debug.Log("VOICE-MEASURE " + Measured);
            Check(medium < 4f && low < 4f, "cost: 8 voices decode in under 4 ms per frame even in the editor (" + medium.ToString("0.000") + " ms)");
            Check(perFrame < 1f, "cost: the server relays 12 talkers to 32 players in under 1 ms per frame (" + perFrame.ToString("0.000") + " ms)");
            Check(kbitOutBusiest < 8f * 32f, "cost: a listener gets at most 8 voices (" + kbitOutBusiest.ToString("0") + " kbit/s)");
        }

        /// <summary>Milliseconds per game frame to receive, decode and buffer <paramref name="talkers"/> voices at 60 frames per second.</summary>
        private static float ClientMs(int talkers)
        {
            VoiceEncoder[] encoders = new VoiceEncoder[talkers];
            VoiceTalker[] voices = new VoiceTalker[talkers];
            byte[][] packets = new byte[talkers][];
            float[] frame = new float[VoiceFormat.FrameSamples];
            float[] audio = new float[VoiceFormat.SampleRate / 60 + 1];
            byte[] packet = new byte[VoiceFormat.MaxPacket];
            for (int i = 0; i < talkers; i++)
            {
                encoders[i] = new VoiceEncoder();
                voices[i] = new VoiceTalker();
                voices[i].Begin((uint)(i + 1), VoiceKind.Near, 0, 0f);
                packets[i] = new byte[VoiceFormat.MaxPacket];
            }
            // 300 frames of the game (5 seconds) with the voices talking: a 20 ms packet arrives every 1.2 game frames, the audio thread reads on its own.
            ushort sequence = 0;
            double carry = 0d;
            int games = 600;
            Stopwatch watch = new Stopwatch();
            double total = 0d;
            for (int g = 0; g < games; g++)
            {
                carry += 1d / 60d;
                while (carry >= VoiceFormat.FrameSeconds)
                {
                    carry -= VoiceFormat.FrameSeconds;
                    for (int i = 0; i < talkers; i++)
                    {
                        for (int s = 0; s < frame.Length; s++)
                        {
                            frame[s] = (float)Math.Sin((sequence * frame.Length + s) * (0.03 + i * 0.004)) * 0.3f;
                        }
                        int length = encoders[i].Encode(frame, 0, packet);
                        watch.Restart();
                        voices[i].Receive(sequence, packet, length, sequence * 0.02f);
                        watch.Stop();
                        total += watch.Elapsed.TotalMilliseconds;
                    }
                    sequence++;
                }
                watch.Restart();
                for (int i = 0; i < talkers; i++)
                {
                    voices[i].Pump(g / 60f + 0.02f);
                    voices[i].Read(audio);
                }
                watch.Stop();
                if (g >= 60)
                {
                    total += watch.Elapsed.TotalMilliseconds;
                }
            }
            return (float)(total / (games - 60));
        }

        private static float MicMs()
        {
            VoiceEncoder encoder = new VoiceEncoder();
            VoiceResampler resampler = new VoiceResampler();
            NoiseGate gate = new NoiseGate();
            resampler.SetRate(48000);
            float[] chunk = new float[960];
            float[] frame = new float[VoiceFormat.FrameSamples];
            byte[] packet = new byte[VoiceFormat.MaxPacket];
            Stopwatch watch = Stopwatch.StartNew();
            int frames = 0;
            for (int f = 0; f < 500; f++)
            {
                for (int i = 0; i < chunk.Length; i++)
                {
                    chunk[i] = (float)Math.Sin((f * chunk.Length + i) * 0.03) * 0.3f;
                }
                resampler.Push(chunk, chunk.Length);
                while (resampler.TakeFrame(frame))
                {
                    VoiceLevel.Rms(frame, 0, frame.Length);
                    gate.Process(frame, 0, frame.Length);
                    encoder.Encode(frame, 0, packet);
                    frames++;
                }
            }
            return (float)(watch.Elapsed.TotalMilliseconds / Math.Max(1, frames));
        }

        /// <summary>32 players on a street, 12 of them talking at once, for 5 seconds of 20 ms packets.</summary>
        private static string ServerNumbers(out float perRoute, out float perFrame, out float kbitIn, out float kbitOutBusiest, out float kbitOutAverage)
        {
            Crowd crowd = new Crowd();
            VoicePeer[] peers = new VoicePeer[32];
            for (int i = 0; i < peers.Length; i++)
            {
                // A small square: everybody is within 25 metres of most others, so the 8 nearest rule is what limits.
                peers[i] = crowd.Add((ulong)(i + 1), (i % 8) * 3f, (i / 8) * 3f);
            }
            int talking = 12;
            const int PacketBytes = 46;
            const int Overhead = 16;
            int packets = 250;
            long routed = 0;
            long delivered = 0;
            long[] down = new long[peers.Length];
            Stopwatch watch = new Stopwatch();
            double routeTime = 0d;
            for (int p = 0; p < packets; p++)
            {
                crowd.now += 0.02f;
                for (int t = 0; t < talking; t++)
                {
                    watch.Restart();
                    int n = crowd.router.Route(peers[t], VoiceUp.NearFlag, PacketBytes, crowd.now, crowd.targets);
                    watch.Stop();
                    routeTime += watch.Elapsed.TotalMilliseconds;
                    routed++;
                    for (int i = 0; i < n; i++)
                    {
                        delivered++;
                        down[(int)crowd.targets[i].listener.clientId - 1] += PacketBytes + Overhead;
                    }
                }
            }
            double seconds = packets * 0.02d;
            perRoute = (float)(routeTime * 1000d / Math.Max(1, routed));
            perFrame = (float)(routeTime / seconds / 60d);
            kbitIn = (PacketBytes + 4 + 24) * 8f * 50f / 1000f;
            long busiest = 0;
            long sum = 0;
            for (int i = 0; i < down.Length; i++)
            {
                busiest = Math.Max(busiest, down[i]);
                sum += down[i];
            }
            kbitOutBusiest = (float)(busiest * 8d / seconds / 1000d);
            kbitOutAverage = (float)(sum * 8d / seconds / 1000d / down.Length);
            return "32 players, 12 talking: " + routed + " packets in, " + delivered + " out in " + seconds.ToString("0") + " s";
        }
    }
}
