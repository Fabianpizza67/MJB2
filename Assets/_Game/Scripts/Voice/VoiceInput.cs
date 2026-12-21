using System;

namespace CityGame.Voice
{
    public enum MicMode
    {
        PushToTalk = 0,
        OpenMic = 1,
        VoiceActivation = 2
    }

    /// <summary>The loudness of a frame (root mean square) and a 0 to 1 meter value for it. No automatic gain: loud stays loud, quiet stays quiet.</summary>
    public static class VoiceLevel
    {
        public static float Rms(float[] frame, int offset, int count)
        {
            double sum = 0d;
            for (int i = 0; i < count; i++)
            {
                float v = frame[offset + i];
                sum += v * v;
            }
            return (float)Math.Sqrt(sum / Math.Max(1, count));
        }

        /// <summary>-60 dB is 0, 0 dB is 1.</summary>
        public static float Meter(float rms)
        {
            if (rms <= 0.001f)
            {
                return 0f;
            }
            float db = 20f * (float)Math.Log10(rms);
            return Math.Max(0f, Math.Min(1f, (db + 60f) / 60f));
        }

        /// <summary>The meter value as a threshold in rms.</summary>
        public static float ThresholdRms(float meter)
        {
            return (float)Math.Pow(10d, (meter * 60f - 60f) / 20f);
        }
    }

    /// <summary>
    /// A noise gate that learns the noise of the room. It opens when a frame is a few times louder than that noise (and never below a small
    /// fixed level), closes again only below a lower level after a hold of half a second, so quiet microphones and the soft ends of words are
    /// not cut into short bursts. It only switches the sound off or on, it never makes anything louder.
    /// The old gate opened at a fixed 0.012: a microphone whose speech stays near that level was heard only in short bursts.
    /// </summary>
    public sealed class NoiseGate
    {
        public const float MinOpenRms = 0.004f;
        public const float MaxFloor = 0.003f;
        public const float MinFloor = 0.0002f;
        public const float OpenFactor = 3.5f;
        public const float CloseFactor = 0.6f;
        public const int HoldFrames = 15;

        private int hold;
        private bool open;
        private float gain;
        private float floor = 0.002f;

        public bool Open => open;

        /// <summary>The level of the room noise the gate has learned (rms).</summary>
        public float NoiseFloor => floor;

        public float OpenThreshold => Math.Max(MinOpenRms, floor * OpenFactor);
        public float CloseThreshold => OpenThreshold * CloseFactor;

        public void Reset()
        {
            open = false;
            hold = 0;
            gain = 0f;
            floor = 0.002f;
        }

        /// <summary>Applies the gate to one frame in place. Returns true when it is open at the end of it.</summary>
        public bool Process(float[] frame, int offset, int count)
        {
            float rms = VoiceLevel.Rms(frame, offset, count);
            if (rms < floor)
            {
                floor += (rms - floor) * 0.2f;
            }
            else if (!open)
            {
                floor += (rms - floor) * 0.002f;
            }
            floor = Math.Max(MinFloor, Math.Min(MaxFloor, floor));
            if (rms >= OpenThreshold)
            {
                open = true;
                hold = HoldFrames;
            }
            else if (open && rms < CloseThreshold)
            {
                if (--hold <= 0)
                {
                    open = false;
                }
            }
            else if (open)
            {
                hold = HoldFrames;
            }
            float target = open ? 1f : 0f;
            if (gain == target)
            {
                if (target == 0f)
                {
                    Array.Clear(frame, offset, count);
                }
                return open;
            }
            // A short ramp, so there is no click.
            int ramp = Math.Min(count, 32);
            float step = (target - gain) / ramp;
            for (int i = 0; i < ramp; i++)
            {
                gain += step;
                frame[offset + i] *= gain;
            }
            gain = target;
            if (target == 0f)
            {
                Array.Clear(frame, offset + ramp, count - ramp);
            }
            return open;
        }
    }

    /// <summary>Decides, frame by frame, whether the microphone is sent: push to talk, open mic or the voice activation threshold with a hold.</summary>
    public sealed class VoiceGate
    {
        public const int ActivationHoldFrames = 15;

        private int hold;

        public void Reset()
        {
            hold = 0;
        }

        public bool Decide(MicMode mode, bool keyDown, float rms, float thresholdMeter)
        {
            switch (mode)
            {
                case MicMode.PushToTalk:
                    return keyDown;
                case MicMode.OpenMic:
                    return true;
                default:
                    if (VoiceLevel.Meter(rms) >= thresholdMeter && rms > 0.0005f)
                    {
                        hold = ActivationHoldFrames;
                        return true;
                    }
                    if (hold > 0)
                    {
                        hold--;
                        return true;
                    }
                    return false;
            }
        }
    }

    /// <summary>
    /// Turns what a microphone gives (any rate) into 16 kHz frames of 320 samples. Each output sample is the average of the input it covers,
    /// which also takes the highest frequencies away. Allocation free after the constructor.
    /// </summary>
    public sealed class VoiceResampler
    {
        private readonly float[] ring = new float[VoiceFormat.FrameSamples * 8];
        private int head;
        private int tail;
        private int stored;
        private double step = 1d;
        private double phase;
        private double sum;
        private double weight;

        public int Available => stored;

        private int rateSet;

        /// <summary>Sets the rate of the input if it is not that already.</summary>
        public void SetRateOnce(int inputRate)
        {
            if (rateSet != inputRate)
            {
                rateSet = inputRate;
                SetRate(inputRate);
            }
        }

        public void SetRate(int inputRate)
        {
            step = inputRate / (double)VoiceFormat.SampleRate;
            phase = 0d;
            sum = 0d;
            weight = 0d;
        }

        public void Reset()
        {
            head = tail = stored = 0;
            phase = sum = weight = 0d;
        }

        public void Push(float[] input, int count)
        {
            for (int i = 0; i < count; i++)
            {
                double left = 1d;
                float v = input[i];
                while (left > 0d)
                {
                    double room = step - phase;
                    double part = Math.Min(left, room);
                    sum += v * part;
                    weight += part;
                    phase += part;
                    left -= part;
                    if (phase >= step - 1e-9)
                    {
                        Put((float)(sum / weight));
                        sum = 0d;
                        weight = 0d;
                        phase = 0d;
                    }
                }
            }
        }

        private void Put(float v)
        {
            if (stored == ring.Length)
            {
                // The reader is late: throw the oldest frame away rather than grow.
                tail = (tail + VoiceFormat.FrameSamples) % ring.Length;
                stored -= VoiceFormat.FrameSamples;
            }
            ring[head] = v;
            head = (head + 1) % ring.Length;
            stored++;
        }

        public bool TakeFrame(float[] frame)
        {
            if (stored < VoiceFormat.FrameSamples)
            {
                return false;
            }
            for (int i = 0; i < VoiceFormat.FrameSamples; i++)
            {
                frame[i] = ring[tail];
                tail = (tail + 1) % ring.Length;
            }
            stored -= VoiceFormat.FrameSamples;
            return true;
        }
    }
}
