using System;
using System.Collections.Generic;
using static CityGame.Core.EditorTools.SelfTests;

namespace CityGame.Voice.EditorTools
{
    public static partial class SelfTestsVoice
    {
        public static string CaptureReport { get; private set; } = string.Empty;

        /// <summary>The capture code against a microphone that behaves like the real one, at three device rates and with frames of 4 ms to 33 ms.</summary>
        private static void Capture()
        {
            string report = string.Empty;
            int[] rates = { 16000, 44100, 48000 };
            int[] fps = { 30, 60, 240 };
            for (int r = 0; r < rates.Length; r++)
            {
                for (int f = 0; f < fps.Length; f++)
                {
                    FakeMicDevice device = new FakeMicDevice { deviceRate = rates[r], jitterSeconds = 0.004d };
                    double now = 0d;
                    device.Clock = () => now;
                    MicSource mic = new MicSource(device) { Clock = () => now };
                    VoiceResampler resampler = new VoiceResampler();
                    Check(mic.Start(null), "capture " + rates[r] + " Hz: the fake microphone starts");
                    Check(mic.DeviceRate == rates[r], "capture " + rates[r] + " Hz: the code uses the rate the device really gives (" + mic.DeviceRate + ")");
                    List<float> output = new List<float>();
                    float[] frame = new float[VoiceFormat.FrameSamples];
                    double step = 1d / fps[f];
                    int deadSeen = 0;
                    int seconds = 30;
                    int zeroFrames = 0;
                    int frames = 0;
                    for (; now < seconds; now += step)
                    {
                        mic.Pump(resampler);
                        if (mic.Dead(2d))
                        {
                            deadSeen++;
                        }
                        while (resampler.TakeFrame(frame))
                        {
                            frames++;
                            if (now > 1d && VoiceLevel.Rms(frame, 0, frame.Length) < 0.05f)
                            {
                                zeroFrames++;
                            }
                            output.AddRange(frame);
                        }
                    }
                    float[] all = output.ToArray();
                    int from = 16000;
                    float share = Share(all, from, all.Length - from - 1, 440f);
                    double expected = (seconds - 0.15d) * 16000d;
                    double error = Math.Abs(all.Length - expected) / expected;
                    string line = rates[r] + " Hz at " + fps[f] + " fps: " + all.Length + " samples (expected " + (int)expected + "), wraps " + mic.Wraps + ", skips " + mic.Skips + ", tone share " + share.ToString("0.000") + ", silent frames " + zeroFrames + ", dead " + deadSeen;
                    report += line + "\n";
                    Check(error < 0.01, "capture " + rates[r] + " Hz at " + fps[f] + " fps: the right amount of sound is read, nothing lost, nothing repeated (" + all.Length + " of " + (int)expected + ")");
                    Check(share > 0.97f, "capture " + rates[r] + " Hz at " + fps[f] + " fps: the tone is continuous and clean over 30 s (" + share.ToString("0.000") + ")");
                    Check(zeroFrames == 0 && deadSeen == 0 && mic.Skips == 0 && mic.Wraps >= 14, "capture " + rates[r] + " Hz at " + fps[f] + " fps: the meter never goes dead over " + mic.Wraps + " loop wraps (silent frames " + zeroFrames + ", dead " + deadSeen + ", skips " + mic.Skips + ")");
                    mic.Stop();
                }
            }
            CaptureReport = report;
            UnityEngine.Debug.Log("VOICE-CAPTURE " + report.Replace("\n", " | "));
            DeadMicrophone();
            RealMicrophone();
            OpenMicSends();
        }

        /// <summary>
        /// Open microphone and voice activation from a cold start (the fake microphone has a start-up delay), with the noise gate on like a real
        /// player's settings: open mic sends every single frame, voice activation sends from the first voiced frame on.
        /// </summary>
        private static void OpenMicSends()
        {
            for (int mode = 0; mode < 2; mode++)
            {
                FakeMicDevice device = new FakeMicDevice { deviceRate = 48000, jitterSeconds = 0.004d, amplitude = 0.05f, startDelay = 0.4d };
                double now = 0d;
                device.Clock = () => now;
                MicSource mic = new MicSource(device) { Clock = () => now };
                VoiceResampler resampler = new VoiceResampler();
                VoiceGate gate = new VoiceGate();
                NoiseGate noise = new NoiseGate();
                mic.Start(null);
                float[] frame = new float[VoiceFormat.FrameSamples];
                int taken = 0;
                int sent = 0;
                int voiced = 0;
                int voicedSent = 0;
                int firstVoiced = -1;
                int firstSent = -1;
                MicMode wanted = mode == 0 ? MicMode.OpenMic : MicMode.VoiceActivation;
                for (; now < 30d; now += 1d / 60d)
                {
                    mic.Pump(resampler);
                    while (resampler.TakeFrame(frame))
                    {
                        float rms = VoiceLevel.Rms(frame, 0, frame.Length);
                        bool send = gate.Decide(wanted, false, rms, 0.3f);
                        noise.Process(frame, 0, frame.Length);
                        bool isVoice = rms > 0.01f;
                        if (isVoice && firstVoiced < 0)
                        {
                            firstVoiced = taken;
                        }
                        if (send && firstSent < 0)
                        {
                            firstSent = taken;
                        }
                        voiced += isVoice ? 1 : 0;
                        voicedSent += isVoice && send ? 1 : 0;
                        sent += send ? 1 : 0;
                        taken++;
                    }
                }
                if (mode == 0)
                {
                    Check(taken > 1400 && sent == taken, "open mic (noise gate on, cold start): every frame is sent (" + sent + " of " + taken + ")");
                }
                else
                {
                    Check(voiced > 1300 && voicedSent == voiced && firstSent <= firstVoiced, "voice activation (noise gate on, cold start): every voiced frame is sent from the first one (" + voicedSent + " of " + voiced
                        + ", first voiced frame " + firstVoiced + ", first sent " + firstSent + ")");
                }
                mic.Stop();
            }
        }

        private static void DeadMicrophone()
        {
            FakeMicDevice device = new FakeMicDevice { deviceRate = 44100 };
            double now = 0d;
            device.Clock = () => now;
            MicSource mic = new MicSource(device) { Clock = () => now };
            VoiceResampler resampler = new VoiceResampler();
            mic.Start(null);
            for (; now < 3d; now += 0.016d)
            {
                mic.Pump(resampler);
            }
            Check(!mic.Dead(2d), "capture: a working microphone is not dead");
            device.frozen = true;
            double stopped = now;
            bool deadTooSoon = false;
            double deadAt = -1d;
            for (; now < stopped + 6d; now += 0.016d)
            {
                mic.Pump(resampler);
                if (mic.Dead(2d) && deadAt < 0d)
                {
                    deadAt = now - stopped;
                }
                deadTooSoon |= deadAt >= 0d && deadAt < 1.9d;
            }
            Check(deadAt >= 1.9d && deadAt <= 4.5d && !deadTooSoon, "capture: a microphone whose position stops (and gives no signal) is dead after about 2 seconds (" + deadAt.ToString("0.0") + " s)");
            FakeMicDevice quiet = new FakeMicDevice { deviceRate = 48000, silent = true };
            double t2 = 0d;
            quiet.Clock = () => t2;
            MicSource quietMic = new MicSource(quiet) { Clock = () => t2 };
            quietMic.Start(null);
            bool everDead = false;
            for (; t2 < 12d; t2 += 0.016d)
            {
                quietMic.Pump(resampler);
                everDead |= quietMic.Dead(2d);
            }
            Check(!everDead, "capture: a silent room (position moves, all zeros) is not 'no input'");
        }

        /// <summary>The real Microphone API of this computer, when there is one: 3 seconds, the real rate and the real position behaviour.</summary>
        private static void RealMicrophone()
        {
            string[] devices = MicSource.Devices();
            if (devices.Length == 0)
            {
                CaptureReport += "no real microphone on this computer\n";
                return;
            }
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            MicSource mic = new MicSource { Clock = () => watch.Elapsed.TotalSeconds };
            VoiceResampler resampler = new VoiceResampler();
            if (!mic.Start(null))
            {
                CaptureReport += "the real microphone could not be started\n";
                return;
            }
            float[] frame = new float[VoiceFormat.FrameSamples];
            int taken = 0;
            while (watch.Elapsed.TotalSeconds < 3d)
            {
                mic.Pump(resampler);
                while (resampler.TakeFrame(frame))
                {
                    taken++;
                }
                System.Threading.Thread.Sleep(4);
            }
            mic.Stop();
            double expected = 3d * 50d;
            string line = "real microphone '" + mic.DeviceName + "': " + mic.DeviceRate + " Hz, " + taken + " frames in 3 s (expected about " + (int)expected + "), wraps " + mic.Wraps + ", skips " + mic.Skips;
            CaptureReport += line + "\n";
            UnityEngine.Debug.Log("VOICE-REALMIC " + line);
            Check(taken >= expected * 0.8d && taken <= expected * 1.05d && mic.Skips == 0, "capture: " + line);
        }
    }
}
