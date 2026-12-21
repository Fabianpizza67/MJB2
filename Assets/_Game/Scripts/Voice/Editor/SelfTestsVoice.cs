using System;
using CityGame.Core.EditorTools;
using UnityEngine;
using static CityGame.Core.EditorTools.SelfTests;

namespace CityGame.Voice.EditorTools
{
    /// <summary>Voice: the Opus round trip, the jitter buffer, the noise gate, the resampler and the wire format (the rest is in the other part).</summary>
    public static partial class SelfTestsVoice
    {
        public static void Run()
        {
            Opus();
            Jitter();
            Gate();
            Resampler();
            Wire();
            Relay();
            Calls();
            Acoustics();
            Persistence();
            Garbage();
            Microphone();
            Measure();
            Link();
            Capture();
        }

        private static float[] Tone(float hz, float amplitude, int samples, int rate = VoiceFormat.SampleRate)
        {
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                data[i] = (float)Math.Sin(2d * Math.PI * hz * i / rate) * amplitude;
            }
            return data;
        }

        /// <summary>The share of the total power that sits at one frequency (Goertzel).</summary>
        private static float Share(float[] data, int from, int count, float hz)
        {
            double w = 2d * Math.PI * hz / VoiceFormat.SampleRate;
            double c = 2d * Math.Cos(w);
            double s1 = 0d, s2 = 0d, total = 0d;
            for (int i = 0; i < count; i++)
            {
                double x = data[from + i];
                double s = x + c * s1 - s2;
                s2 = s1;
                s1 = s;
                total += x * x;
            }
            double power = s1 * s1 + s2 * s2 - c * s1 * s2;
            return total <= 0d ? 0f : (float)(power * 2d / count / total);
        }

        private static float RmsOf(float[] data, int from, int count)
        {
            return VoiceLevel.Rms(data, from, count);
        }

        private static float[] RoundTrip(float[] input, out int bytes)
        {
            VoiceEncoder encoder = new VoiceEncoder();
            VoiceDecoder decoder = new VoiceDecoder();
            float[] output = new float[input.Length];
            byte[] packet = new byte[VoiceFormat.MaxPacket];
            bytes = 0;
            for (int f = 0; f < input.Length / VoiceFormat.FrameSamples; f++)
            {
                int length = encoder.Encode(input, f * VoiceFormat.FrameSamples, packet);
                bytes += length;
                decoder.Decode(packet, length, false, output, f * VoiceFormat.FrameSamples);
            }
            return output;
        }

        // ---------------------------------------------------------------- opus

        private static void Opus()
        {
            float[] input = Tone(440f, 0.4f, VoiceFormat.SampleRate * 2);
            float[] output = RoundTrip(input, out int bytes);
            float kbps = bytes * 8f / 2f / 1000f;
            Check(kbps > 4f && kbps < 26f, "opus: a tone needs about 16 to 20 kbit/s at most, is " + kbps.ToString("0.0") + " kbit/s");
            int start = VoiceFormat.SampleRate / 2;
            int count = VoiceFormat.SampleRate;
            float share = Share(output, start, count, 440f);
            Check(share > 0.9f, "opus: the decoded tone is still 440 Hz (" + share.ToString("0.00") + " of its power)");
            float ratio = RmsOf(output, start, count) / RmsOf(input, start, count);
            Check(ratio > 0.8f && ratio < 1.2f, "opus: the decoded tone is as loud as the original (" + ratio.ToString("0.00") + ")");
            float[] high = RoundTrip(Tone(2000f, 0.3f, VoiceFormat.SampleRate), out _);
            Check(Share(high, 4000, 8000, 2000f) > 0.85f, "opus: a 2 kHz tone (wideband) survives too");
            float[] quiet = Tone(300f, 0.01f, VoiceFormat.SampleRate);
            float[] quietOut = RoundTrip(quiet, out _);
            float quietRatio = RmsOf(quietOut, 4000, 8000) / RmsOf(quiet, 4000, 8000);
            Check(quietRatio > 0.6f && quietRatio < 1.5f, "opus: a whisper stays a whisper, nothing makes it louder (" + quietRatio.ToString("0.00") + ")");
            VoiceEncoder encoder = new VoiceEncoder();
            VoiceDecoder decoder = new VoiceDecoder();
            byte[] packet = new byte[VoiceFormat.MaxPacket];
            float[] frame = new float[VoiceFormat.FrameSamples];
            int largest = 0;
            for (int f = 0; f < 50; f++)
            {
                largest = Math.Max(largest, encoder.Encode(input, f * VoiceFormat.FrameSamples, packet));
                decoder.Decode(packet, Math.Max(1, largest), false, frame, 0);
            }
            Check(largest > 0 && largest < 120, "opus: a frame never needs more than 120 bytes (" + largest + ")");
            decoder.Conceal(frame, 0);
            Check(RmsOf(frame, 0, frame.Length) > 0.001f, "opus: a lost frame is made up from what came before");
            bool threw = false;
            try
            {
                decoder.Decode(new byte[] { 0xFF, 0xFF, 0xFF }, 3, false, frame, 0);
            }
            catch (Exception)
            {
                threw = true;
            }
            Check(!threw, "opus: a broken packet does not throw");
        }

        // ---------------------------------------------------------------- jitter buffer

        private static void Jitter()
        {
            VoiceJitterBuffer jitter = new VoiceJitterBuffer(3);
            byte[] data = new byte[VoiceFormat.MaxPacket];
            byte[] got = new byte[VoiceFormat.MaxPacket];
            ushort[] order = { 0, 1, 3, 2, 4, 5, 7, 6, 8, 9, 10, 11 };
            for (int i = 0; i < order.Length; i++)
            {
                data[0] = (byte)order[i];
                jitter.Push(order[i], data, 4);
            }
            bool inOrder = true;
            int played = 0;
            for (int i = 0; i < 12; i++)
            {
                if (jitter.Next(got, out _) == JitterResult.Packet)
                {
                    inOrder &= got[0] == played;
                    played++;
                }
            }
            Check(played == 12 && inOrder, "jitter: packets that arrive out of order come out in order (" + played + " of 12)");
            Check(jitter.Lost == 0, "jitter: nothing is lost when everything arrived");

            jitter = new VoiceJitterBuffer(3);
            System.Random random = new System.Random(5);
            int dropped = 0, lostReports = 0, packets = 0;
            for (ushort seq = 0; seq < 200; seq++)
            {
                if (seq > 5 && random.Next(100) < 20)
                {
                    dropped++;
                }
                else
                {
                    data[0] = (byte)seq;
                    jitter.Push(seq, data, 4);
                }
                JitterResult r = jitter.Next(got, out _);
                lostReports += r == JitterResult.Lost ? 1 : 0;
                packets += r == JitterResult.Packet ? 1 : 0;
            }
            for (int i = 0; i < 12; i++)
            {
                JitterResult r = jitter.Next(got, out _);
                lostReports += r == JitterResult.Lost ? 1 : 0;
                packets += r == JitterResult.Packet ? 1 : 0;
            }
            Check(lostReports >= dropped - 4 && lostReports <= dropped + 1, dropped + " lost packets are reported as lost: jitter says " + lostReports);
            Check(packets + lostReports >= 190, "jitter: it keeps playing at 20 ms through the losses (" + (packets + lostReports) + " frames)");

            jitter = new VoiceJitterBuffer(3);
            for (ushort s = 0; s < 6; s++)
            {
                jitter.Push(s, data, 4);
            }
            for (int i = 0; i < 4; i++)
            {
                jitter.Next(got, out _);
            }
            jitter.Push(1, data, 4);
            Check(jitter.Late == 1, "jitter: a packet that comes after its time is thrown away");
            for (int i = 0; i < 40; i++)
            {
                jitter.Next(got, out _);
            }
            double clock = 10d;
            for (ushort s = 500; s < 508; s++)
            {
                jitter.Push(s, data, 4, clock);
                clock += 0.02d;
            }
            int fresh = 0;
            for (int i = 0; i < 6; i++)
            {
                fresh += jitter.Next(clock, got, out _) == JitterResult.Packet ? 1 : 0;
                clock += 0.02d;
            }
            Check(fresh >= 3, "jitter: the next talk (far away in numbers) starts again after a silence (" + fresh + " packets)");
        }

        // ---------------------------------------------------------------- noise gate

        private static void Gate()
        {
            NoiseGate gate = new NoiseGate();
            float[] noise = Tone(200f, 0.004f, VoiceFormat.FrameSamples);
            gate.Process(noise, 0, noise.Length);
            Check(RmsOf(noise, 0, noise.Length) == 0f, "noise gate: quiet noise is cut completely");
            float[] speech = Tone(300f, 0.2f, VoiceFormat.FrameSamples);
            float before = RmsOf(speech, 0, speech.Length);
            gate.Process(speech, 0, speech.Length);
            speech = Tone(300f, 0.2f, VoiceFormat.FrameSamples);
            gate.Process(speech, 0, speech.Length);
            Check(Math.Abs(RmsOf(speech, 0, speech.Length) - before) < 0.002f, "noise gate: speech passes unchanged, nothing is made louder");
            float[] whisper = Tone(300f, 0.03f, VoiceFormat.FrameSamples);
            float whisperBefore = RmsOf(whisper, 0, whisper.Length);
            gate.Process(whisper, 0, whisper.Length);
            Check(Math.Abs(RmsOf(whisper, 0, whisper.Length) - whisperBefore) < 0.001f, "noise gate: a whisper above the gate stays as quiet as it was");

            NoiseGate closed = new NoiseGate();
            for (int i = 0; i < 20; i++)
            {
                closed.Process(Tone(200f, 0.0005f, VoiceFormat.FrameSamples), 0, VoiceFormat.FrameSamples);
            }
            // The level exactly between the two thresholds of a gate that has learned a quiet room.
            float level = (closed.OpenThreshold + closed.CloseThreshold) * 0.5f;
            float[] between = Tone(300f, level * 1.4142f, VoiceFormat.FrameSamples);
            Check(level > closed.CloseThreshold && level < closed.OpenThreshold, "noise gate: the test level lies between the two thresholds");
            closed.Process(between, 0, between.Length);
            Check(RmsOf(between, 0, between.Length) == 0f, "noise gate: a level between the thresholds does not open a closed gate");
            closed.Process(Tone(300f, 0.2f, VoiceFormat.FrameSamples), 0, VoiceFormat.FrameSamples);
            float[] again = Tone(300f, level * 1.4142f, VoiceFormat.FrameSamples);
            closed.Process(again, 0, again.Length);
            Check(RmsOf(again, 0, again.Length) > level * 0.9f, "noise gate: once open it stays open at that level (hysteresis)");
            float[] hush = null;
            for (int i = 0; i < 30; i++)
            {
                hush = Tone(200f, 0.002f, VoiceFormat.FrameSamples);
                closed.Process(hush, 0, hush.Length);
            }
            Check(RmsOf(hush, 0, hush.Length) == 0f, "noise gate: it closes after the hold time when it is quiet");

            VoiceGate vad = new VoiceGate();
            Check(!vad.Decide(MicMode.PushToTalk, false, 0.5f, 0.3f) && vad.Decide(MicMode.PushToTalk, true, 0f, 0.3f), "mic mode: push to talk follows the key only");
            Check(vad.Decide(MicMode.OpenMic, false, 0f, 0.3f), "mic mode: open mic always sends");
            vad = new VoiceGate();
            Check(!vad.Decide(MicMode.VoiceActivation, false, 0.001f, 0.45f), "mic mode: voice activation stays off below the threshold");
            Check(vad.Decide(MicMode.VoiceActivation, false, 0.2f, 0.45f), "mic mode: voice activation goes on above the threshold");
            int hold = 0;
            while (vad.Decide(MicMode.VoiceActivation, false, 0.001f, 0.45f) && hold < 100)
            {
                hold++;
            }
            Check(hold >= 10 && hold <= 20, "mic mode: voice activation holds a short while after the voice stops (" + hold + " frames)");
            Check(Math.Abs(VoiceLevel.ThresholdRms(VoiceLevel.Meter(0.1f)) - 0.1f) < 0.005f, "level meter: the threshold maps back to the same loudness");
        }

        // ---------------------------------------------------------------- resampler

        private static void Resampler()
        {
            foreach (int rate in new[] { 48000, 44100, 16000, 32000 })
            {
                VoiceResampler resampler = new VoiceResampler();
                resampler.SetRate(rate);
                float[] input = Tone(500f, 0.3f, rate, rate);
                float[] chunk = new float[rate / 50];
                float[] output = new float[VoiceFormat.SampleRate];
                float[] frame = new float[VoiceFormat.FrameSamples];
                int written = 0;
                for (int at = 0; at + chunk.Length <= input.Length; at += chunk.Length)
                {
                    Array.Copy(input, at, chunk, 0, chunk.Length);
                    resampler.Push(chunk, chunk.Length);
                    while (resampler.TakeFrame(frame) && written + frame.Length <= output.Length)
                    {
                        Array.Copy(frame, 0, output, written, frame.Length);
                        written += frame.Length;
                    }
                }
                Check(written >= VoiceFormat.SampleRate - VoiceFormat.FrameSamples * 3, "resampler " + rate + " Hz: one second in gives about one second of 16 kHz out (" + written + ")");
                Check(written > 4000 && Share(output, 800, written - 1600, 500f) > 0.95f, "resampler " + rate + " Hz: the tone is still 500 Hz");
                Check(written > 4000 && Math.Abs(RmsOf(output, 800, written - 1600) - 0.3f / Mathf.Sqrt(2f)) < 0.03f, "resampler " + rate + " Hz: the loudness is kept");
            }
        }

        // ---------------------------------------------------------------- wire

        private static void Wire()
        {
            byte[] message = new byte[VoiceFormat.MaxServerMessage + 32];
            byte[] payload = new byte[VoiceFormat.MaxPacket];
            byte[] read = new byte[VoiceFormat.MaxPacket];
            for (int i = 0; i < 40; i++)
            {
                payload[i] = (byte)(i * 3);
            }
            int size = VoiceUp.Write(message, VoiceUp.NearFlag | VoiceUp.CallFlag, 65530, payload, 40);
            bool ok = VoiceUp.TryRead(message, size, read, out VoiceUp up);
            Check(ok && up.flags == 3 && up.sequence == 65530 && up.length == 40 && read[39] == 117, "wire: a packet to the server reads back the same");
            Check(!VoiceUp.TryRead(message, size - 1, read, out _), "wire: a cut packet is refused");
            size = VoiceDown.Write(message, VoiceKind.Speaker, 0, 123456u, 7, 99u, payload, 40);
            ok = VoiceDown.TryRead(message, size, read, out VoiceDown down);
            Check(ok && down.kind == VoiceKind.Speaker && down.talker == 123456u && down.sequence == 7 && down.holder == 99u && down.length == 40 && read[5] == 15, "wire: a packet to a client reads back the same, with the phone it comes from");
            size = VoiceDown.Write(message, VoiceKind.Near, 1, 5u, 9, 0u, payload, 0);
            Check(VoiceDown.TryRead(message, size, read, out down) && down.length == 0, "wire: an end packet has no sound");
            Check(!VoiceUp.TryRead(new byte[] { 1, 0, 0, 200 }, 4, read, out _), "wire: a length that is too big is refused");
        }
    }
}
