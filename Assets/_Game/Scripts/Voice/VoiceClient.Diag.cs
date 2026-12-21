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
                    VoiceDiag.Line("voice: no microphone, nobody heard. " + (Problem.Length > 0 ? Problem : string.Empty));
                    VoiceDiag.End();
                }
                return;
            }
            VoiceDiag.Begin();
            if (source != null)
            {
                long samples = mic != null ? mic.SamplesRead : 0;
                VoiceDiag.Line("mic '" + (mic != null ? mic.DeviceName : "test source") + "' device " + (mic != null ? mic.DeviceRate : VoiceFormat.SampleRate) + " Hz, used "
                    + VoiceFormat.SampleRate + " Hz | read " + (samples - lastSamplesRead) + "/s | frames " + (framesTaken - lastTaken) + "/s, sent " + (framesSent - lastSent)
                    + "/s | stalled " + (mic != null ? mic.SecondsStalled.ToString("0.0") : "-") + " s, wraps " + (mic != null ? mic.Wraps : 0) + ", skips " + (mic != null ? mic.Skips : 0)
                    + " | level " + Level.ToString("0.00") + ", gate " + (noiseGate.Open ? "open" : "closed") + " noise " + noiseGate.NoiseFloor.ToString("0.0000")
                    + " | " + (talking ? "TALKING" : "quiet"));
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
                VoiceDiag.Line("talker " + t.Sender + " " + t.Kind + " " + t.Distance.ToString("0") + " m | received " + (j.Received - lastReceived[i]) + "/s, lost "
                    + (j.Lost - lastLost[i]) + ", late " + (j.Late - lastLate[i]) + ", concealed " + (t.Concealed - lastConcealed[i]) + " | buffer " + j.FilledMs.ToString("0")
                    + "/" + j.DepthMs.ToString("0") + " ms, jitter " + j.JitterMs.ToString("0.0") + " ms | underruns " + (t.Underruns - lastUnderruns[i]) + " (dry " + (j.Starved - lastStarved[i])
                    + ") | decode " + decodeMs.ToString("0.000") + " ms | gain " + t.Gain.ToString("0.00"));
                lastReceived[i] = j.Received;
                lastLost[i] = j.Lost;
                lastLate[i] = j.Late;
                lastConcealed[i] = t.Concealed;
                lastUnderruns[i] = t.Underruns;
                lastDecodeTicks[i] = t.DecodeTicks;
                lastDecoded[i] = t.Decoded;
                lastStarved[i] = j.Starved;
            }
            VoiceDiag.Line("network: voice packets in " + (PacketsReceived - lastPackets) + "/s, out total " + PacketsSent + " | quality " + CityGame.Settings.QualityTier.Current);
            lastPackets = PacketsReceived;
            VoiceDiag.End();
        }
    }
}
