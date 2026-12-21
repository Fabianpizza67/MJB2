using System;
using static CityGame.Core.EditorTools.SelfTests;

namespace CityGame.Voice.EditorTools
{
    public static partial class SelfTestsVoice
    {
        /// <summary>The numbers of the last <see cref="Link"/> run, for the report.</summary>
        public static string LinkReport { get; private set; } = string.Empty;

        private struct Scenario
        {
            public string name;
            public int latency, jitter, tick, hitch;
            public float loss, reorder;
        }

        private static readonly Scenario[] Scenarios =
        {
            new Scenario { name = "clean, server at 30 fps", latency = 20, tick = 33 },
            new Scenario { name = "50 ms, jitter 20", latency = 50, jitter = 20, tick = 33 },
            new Scenario { name = "150 ms, jitter 40, loss 5 %, reordering", latency = 150, jitter = 40, loss = 5f, reorder = 5f, tick = 33 },
            new Scenario { name = "100 ms, jitter 40, server hitches of 150 ms", latency = 100, jitter = 40, tick = 33, hitch = 150 },
        };

        /// <summary>Continuous speech-like sound through a made-up network: how much of it is heard, and the longest hole.</summary>
        private static void Link()
        {
            string report = string.Empty;
            for (int i = 0; i < Scenarios.Length; i++)
            {
                Scenario s = Scenarios[i];
                VoiceLinkSim sim = new VoiceLinkSim
                {
                    latencyMs = s.latency, jitterMs = s.jitter, lossPercent = s.loss, reorderPercent = s.reorder, serverTickMs = s.tick, hitchMs = s.hitch, seconds = 30, seed = 7 + i
                };
                sim.Run();
                string line = s.name + ": voiced " + sim.VoicedPercent.ToString("0.0") + " %, longest hole " + sim.LongestGapMs.ToString("0") + " ms, underruns " + sim.Underruns
                    + ", late " + sim.Late + ", concealed " + sim.Concealed + ", depth " + sim.AverageDepthMs.ToString("0") + " ms, packet bytes avg " + (sim.BytesTotal / Math.Max(1, sim.Sent)) + " max " + sim.BytesMax;
                report += line + "\n";
                UnityEngine.Debug.Log("VOICE-LINK " + line);
                Check(sim.VoicedPercent >= 95f && sim.LongestGapMs <= 150f, "link: " + s.name + " keeps 95 % voiced with no hole over 150 ms (" + sim.VoicedPercent.ToString("0.0") + " %, " + sim.LongestGapMs.ToString("0") + " ms)");
            }
            LinkReport = report;
            GateLevels();
            ServerCap(32000, false);
            ServerCap(new VoiceSettingsOnServer().bitrateCap, true);
        }

        /// <summary>The real encoder on loud, hard-to-code sound (speech plus noise) through the relay at its default settings, 30 seconds, a server that handles messages at 30 fps.</summary>
        private static void ServerCap(int cap, bool must)
        {
            VoiceRouter router = new VoiceRouter(new VoiceSettingsOnServer { bitrateCap = cap });
            VoicePeer talker = router.Add(1, 101, "talker");
            VoicePeer listener = router.Add(2, 102, "listener");
            talker.head = UnityEngine.Vector3.zero;
            listener.head = new UnityEngine.Vector3(5f, 0f, 0f);
            VoiceTarget[] targets = new VoiceTarget[8];
            VoiceEncoder encoder = new VoiceEncoder();
            float[] frame = new float[VoiceFormat.FrameSamples];
            byte[] packet = new byte[VoiceFormat.MaxPacket];
            System.Random random = new System.Random(9);
            int sent = 0, delivered = 0, bytes = 0, worstSecond = 0, second = 0, secondBytes = 0;
            for (int i = 0; i < 1500; i++)
            {
                VoiceTestSignal.Speech(frame, VoiceFormat.SampleRate, (long)i * frame.Length, 3f, random);
                for (int k = 0; k < frame.Length; k++)
                {
                    // Plus hard noise (breath, keys, a fan): the worst case for the encoder.
                    frame[k] = Math.Max(-1f, Math.Min(1f, frame[k] + (float)(random.NextDouble() - 0.5d) * 0.3f));
                }
                int length = encoder.Encode(frame, 0, packet);
                bytes += length;
                float now = (float)(Math.Floor(i * 0.02d * 30d) / 30d) + 5f;
                sent++;
                delivered += router.Route(talker, VoiceUp.NearFlag, length, now, targets);
                secondBytes += length + 14;
                if (i % 50 == 49)
                {
                    worstSecond = Math.Max(worstSecond, secondBytes);
                    secondBytes = 0;
                    second++;
                }
            }
            float kbit = bytes * 8f / 30f / 1000f;
            string line = "speech plus noise: " + (bytes / sent) + " bytes per packet, " + kbit.ToString("0.0") + " kbit/s (worst second " + (worstSecond * 8 / 1000) + " kbit/s with headers), " + delivered + " of " + sent + " delivered, cap " + cap + " bit/s";
            CaptureReport += line + "\n";
            UnityEngine.Debug.Log("VOICE-CAP " + line);
            if (must)
            Check(delivered == sent && router.Dropped == 0, "server cap: every packet of a loud noisy talker is relayed at the default cap (" + delivered + " of " + sent + ", " + line + ")");
        }

        /// <summary>
        /// The regression test of the stutter that was reported from the live game: continuous speech from microphones of different loudness goes
        /// through the noise gate. Every quiet microphone must still be sent continuously (not in short bursts), and the pauses cut.
        /// </summary>
        private static void GateLevels()
        {
            float[] scales = { 1f, 0.3f, 0.15f, 0.08f, 0.05f };
            string line = string.Empty;
            for (int k = 0; k < scales.Length; k++)
            {
                NoiseGate gate = new NoiseGate();
                System.Random random = new System.Random(3 + k);
                float[] frame = new float[VoiceFormat.FrameSamples];
                int speechFrames = 0, speechPassed = 0, pauseFrames = 0, pauseCut = 0, longestMute = 0, mute = 0;
                double rmsSum = 0d;
                int frames = 20 * 50;
                for (int f = 0; f < frames; f++)
                {
                    long first = (long)f * VoiceFormat.FrameSamples;
                    VoiceTestSignal.SpeechWithPauses(frame, VoiceFormat.SampleRate, first, scales[k], random);
                    double t = first / (double)VoiceFormat.SampleRate;
                    bool talking = t % 4d <= 3.5d;
                    float before = VoiceLevel.Rms(frame, 0, frame.Length);
                    gate.Process(frame, 0, frame.Length);
                    bool passed = VoiceLevel.Rms(frame, 0, frame.Length) > 0.0001f;
                    if (talking && t > 1d)
                    {
                        speechFrames++;
                        rmsSum += before;
                        speechPassed += passed ? 1 : 0;
                        mute = passed ? 0 : mute + 1;
                        longestMute = Math.Max(longestMute, mute);
                    }
                    else if (!talking && t % 4d > 3.9d)
                    {
                        pauseFrames++;
                        pauseCut += passed ? 0 : 1;
                    }
                }
                float share = speechPassed * 100f / Math.Max(1, speechFrames);
                line += "scale " + scales[k] + " (mean " + (rmsSum / Math.Max(1, speechFrames)).ToString("0.0000") + " rms): sent " + share.ToString("0.0") + " %, longest cut " + (longestMute * 20) + " ms, pauses cut " + pauseCut + "/" + pauseFrames + "; ";
                Check(share >= 97f && longestMute * 20 <= 100, "gate: continuous speech at mean level " + (rmsSum / Math.Max(1, speechFrames)).ToString("0.000") + " is sent without gaps (" + share.ToString("0.0") + " %, longest cut " + longestMute * 20 + " ms)");
                Check(pauseCut >= pauseFrames * 0.6f, "gate: the end of a pause at that level is cut again (" + pauseCut + " of " + pauseFrames + ")");
            }
            GateReport = line;
            UnityEngine.Debug.Log("VOICE-GATE " + line);
        }

        public static string GateReport { get; private set; } = string.Empty;
    }
}
