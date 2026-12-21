using System.Diagnostics;
using CityGame.Vehicles;
using UnityEngine.InputSystem;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>The once-a-second numbers for voice.log and the overlay.</summary>
    public sealed partial class VoiceClient
    {
        private float nextDiag;
        private long framesTaken;
        private long framesSent;
        private long lastTaken;
        private long lastSent;
        private long lastSamplesRead;
        private long lastPackets;
        private readonly int[] lastReceived = new int[8];
        private readonly int[] lastLost = new int[8];
        private readonly int[] lastLate = new int[8];
        private readonly int[] lastConcealed = new int[8];
        private readonly int[] lastUnderruns = new int[8];
        private readonly long[] lastDecodeTicks = new long[8];
        private readonly int[] lastDecoded = new int[8];
        private readonly int[] lastStarved = new int[8];
        private InputAction diagAction;
        private bool diagLookedUp;

        private void UpdateDiag()
        {
            if (!diagLookedUp && VehicleControlsWindow.Controls != null)
            {
                diagLookedUp = true;
                diagAction = VehicleControlsWindow.Controls.FindAction("Player/VoiceDiagnostics", false);
                diagAction?.Enable();
            }
            if (diagAction != null && diagAction.WasPressedThisFrame() && HasControl)
            {
                VoiceDiag.Overlay = !VoiceDiag.Overlay;
                nextDiag = 0f;
            }
            float now = Time.unscaledTime;
            if (now < nextDiag)
            {
                return;
            }
            nextDiag = now + 1f;
            MicSource mic = source as MicSource;
            bool anyTalker = ActiveTalkers > 0;
            if (source == null && !anyTalker)
            {
                if (VoiceDiag.Overlay)
                {
                    VoiceDiag.Begin();
                    VoiceDiag.Start();
                    VoiceDiag.Add("stat  voice: no microphone, nobody heard. ");
                    VoiceDiag.Add(Problem);
                    VoiceDiag.Finish();
                    VoiceDiag.End();
                }
                return;
            }
            VoiceDiag.Begin();
            if (source != null)
            {
                long samples = mic != null ? mic.SamplesRead : 0;
                VoiceDiag.Start();
                VoiceDiag.Add("stat  mic '");
                VoiceDiag.Add(mic != null ? mic.DeviceName : "test source");
                VoiceDiag.Add("' device ");
                VoiceDiag.Add(mic != null ? mic.DeviceRate : VoiceFormat.SampleRate);
                VoiceDiag.Add(" Hz, used ");
                VoiceDiag.Add(VoiceFormat.SampleRate);
                VoiceDiag.Add(" Hz | read ");
                VoiceDiag.Add(samples - lastSamplesRead);
                VoiceDiag.Add("/s | frames ");
                VoiceDiag.Add(framesTaken - lastTaken);
                VoiceDiag.Add("/s, sent ");
                VoiceDiag.Add(framesSent - lastSent);
                VoiceDiag.Add("/s | stalled ");
                if (mic != null)
                {
                    VoiceDiag.Add(mic.SecondsStalled, 1);
                }
                else
                {
                    VoiceDiag.Add('-');
                }
                VoiceDiag.Add(" s, wraps ");
                VoiceDiag.Add(mic != null ? mic.Wraps : 0);
                VoiceDiag.Add(", skips ");
                VoiceDiag.Add(mic != null ? mic.Skips : 0);
                VoiceDiag.Add(" | level ");
                VoiceDiag.Add(Level, 2);
                VoiceDiag.Add(", gate ");
                VoiceDiag.Add(noiseGate.Open ? "open" : "closed");
                VoiceDiag.Add(" noise ");
                VoiceDiag.Add(noiseGate.NoiseFloor, 4);
                VoiceDiag.Add(talking ? " | TALKING" : " | quiet");
                VoiceDiag.Finish();
                lastSamplesRead = samples;
                lastTaken = framesTaken;
                lastSent = framesSent;
            }
            for (int i = 0; i < 8; i++)
            {
                VoiceTalker t = ActiveTalker(i);
                if (t == null)
                {
                    continue;
                }
                VoiceJitterBuffer j = t.Jitter;
                int decoded = t.Decoded - lastDecoded[i];
                double decodeMs = decoded > 0 ? (t.DecodeTicks - lastDecodeTicks[i]) * 1000d / Stopwatch.Frequency / decoded : 0d;
                VoiceDiag.Start();
                VoiceDiag.Add("stat  talker ");
                VoiceDiag.Add(t.Sender);
                VoiceDiag.Add(' ');
                VoiceDiag.Add(KindNames[(int)t.Kind % KindNames.Length]);
                VoiceDiag.Add(' ');
                VoiceDiag.Add(t.Distance, 0);
                VoiceDiag.Add(" m | received ");
                VoiceDiag.Add(j.Received - lastReceived[i]);
                VoiceDiag.Add("/s, lost ");
                VoiceDiag.Add(j.Lost - lastLost[i]);
                VoiceDiag.Add(", late ");
                VoiceDiag.Add(j.Late - lastLate[i]);
                VoiceDiag.Add(", concealed ");
                VoiceDiag.Add(t.Concealed - lastConcealed[i]);
                VoiceDiag.Add(" | buffer ");
                VoiceDiag.Add(j.FilledMs, 0);
                VoiceDiag.Add('/');
                VoiceDiag.Add(j.DepthMs, 0);
                VoiceDiag.Add(" ms, jitter ");
                VoiceDiag.Add(j.JitterMs, 1);
                VoiceDiag.Add(" ms | underruns ");
                VoiceDiag.Add(t.Underruns - lastUnderruns[i]);
                VoiceDiag.Add(" (dry ");
                VoiceDiag.Add(j.Starved - lastStarved[i]);
                VoiceDiag.Add(") | decode ");
                VoiceDiag.Add(decodeMs, 3);
                VoiceDiag.Add(" ms | gain ");
                VoiceDiag.Add(t.Gain, 2);
                VoiceDiag.Finish();
                lastReceived[i] = j.Received;
                lastLost[i] = j.Lost;
                lastLate[i] = j.Late;
                lastConcealed[i] = t.Concealed;
                lastUnderruns[i] = t.Underruns;
                lastDecodeTicks[i] = t.DecodeTicks;
                lastDecoded[i] = t.Decoded;
                lastStarved[i] = j.Starved;
            }
            VoiceDiag.Start();
            VoiceDiag.Add("stat  network: voice packets in ");
            VoiceDiag.Add(PacketsReceived - lastPackets);
            VoiceDiag.Add("/s, out total ");
            VoiceDiag.Add(PacketsSent);
            VoiceDiag.Add(" | quality ");
            int tier = (int)CityGame.Settings.QualityTier.Current;
            VoiceDiag.Add(tier >= 0 && tier < TierNames.Length ? TierNames[tier] : "?");
            VoiceDiag.Finish();
            lastPackets = PacketsReceived;
            VoiceDiag.End();
        }

        private static readonly string[] KindNames = { "Near", "Call", "Speaker", "?" };
        private static readonly string[] TierNames = System.Enum.GetNames(typeof(CityGame.Settings.GraphicsPreset));
    }
}
