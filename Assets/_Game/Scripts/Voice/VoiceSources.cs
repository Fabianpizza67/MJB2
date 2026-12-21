using System;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>Where the voice comes from: a real microphone, or a generated sound for the tests.</summary>
    public interface IVoiceSource
    {
        bool Running { get; }

        /// <summary>Starts the source. False when there is none (no microphone, or it was refused).</summary>
        bool Start(string device);

        void Stop();

        /// <summary>Puts every frame that is ready into the resampler's output; returns how many 16 kHz samples were added.</summary>
        void Pump(VoiceResampler into);
    }

    /// <summary>What the microphone code needs from the sound system: the real one (Unity) or a fake one that behaves the same way in tests.</summary>
    public interface IMicDevice
    {
        string[] Devices();
        void GetCaps(string device, out int min, out int max);

        /// <summary>Starts a looping clip. Returns false when there is none. <paramref name="rate"/> is the rate the device really gives.</summary>
        bool Start(string device, int wantedRate, int seconds, out int rate, out int samples);

        void End(string device);

        /// <summary>The write position in the loop (samples), or -1 when the device does not report one.</summary>
        int GetPosition(string device);

        /// <summary>Copies <paramref name="data"/>.Length samples from the loop, starting at <paramref name="offset"/>, wrapping around its end.</summary>
        void GetData(float[] data, int offset);
    }

    /// <summary>Unity's Microphone class.</summary>
    public sealed class UnityMicDevice : IMicDevice
    {
        private AudioClip clip;

        public string[] Devices()
        {
            try
            {
                return Microphone.devices ?? new string[0];
            }
            catch (Exception)
            {
                return new string[0];
            }
        }

        public void GetCaps(string device, out int min, out int max)
        {
            Microphone.GetDeviceCaps(device, out min, out max);
        }

        public bool Start(string device, int wantedRate, int seconds, out int rate, out int samples)
        {
            rate = wantedRate;
            samples = 0;
            clip = Microphone.Start(device, true, seconds, wantedRate);
            if (clip == null)
            {
                return false;
            }
            rate = clip.frequency;
            samples = clip.samples;
            return true;
        }

        public void End(string device)
        {
            try
            {
                Microphone.End(device);
            }
            catch (Exception)
            {
            }
            if (clip != null)
            {
                UnityEngine.Object.Destroy(clip);
                clip = null;
            }
        }

        public int GetPosition(string device)
        {
            return Microphone.GetPosition(device);
        }

        public void GetData(float[] data, int offset)
        {
            clip.GetData(data, offset);
        }
    }

    /// <summary>
    /// The system's microphone. It reads the looping clip in order, in chunks of 20 ms of the device's own rate, wrap included, and it knows its own
    /// health: whether the write position still moves and whether there is any signal. No memory is made per frame.
    /// </summary>
    public sealed class MicSource : IVoiceSource
    {
        /// <summary>The clip is this long. Two seconds give the game thread room to be late.</summary>
        public const int LoopSeconds = 2;

        private readonly IMicDevice device;
        private string deviceName;
        private bool open;
        private int readPos;
        private int length;
        private int rate;
        private float[] chunk = new float[1];
        private int chunkSize;
        private int lastPosition = -1;
        private double lastMove;
        private double lastSignal;
        private double started;

        public MicSource() : this(new UnityMicDevice())
        {
        }

        public MicSource(IMicDevice device)
        {
            this.device = device;
            Clock = () => Time.unscaledTimeAsDouble;
        }

        public Func<double> Clock;

        public bool Running => open;

        /// <summary>The rate the microphone really gives (it may differ from what was asked for).</summary>
        public int DeviceRate => rate;

        public string DeviceName => string.IsNullOrEmpty(deviceName) ? "system default" : deviceName;

        /// <summary>Samples read since the start, in the device's rate (for the diagnostics).</summary>
        public long SamplesRead { get; private set; }

        /// <summary>Times the reader fell far behind and skipped ahead.</summary>
        public int Skips { get; private set; }

        public int Wraps { get; private set; }

        /// <summary>Seconds since the write position of the microphone last moved.</summary>
        public double SecondsStalled => open ? Clock() - lastMove : 0d;

        /// <summary>Seconds since the last sample that was not (almost) zero.</summary>
        public double SecondsSilent => open ? Clock() - lastSignal : 0d;

        /// <summary>
        /// The microphone gives nothing: the position does not move AND there is no signal. A loop that wraps does not count (the position goes back
        /// to 0 for a moment), and a silent room with a moving position is a working microphone.
        /// </summary>
        public bool Dead(double seconds)
        {
            return open && Clock() - started >= seconds && SecondsStalled >= seconds && SecondsSilent >= seconds;
        }

        public static string[] Devices()
        {
            return new UnityMicDevice().Devices();
        }

        public bool Start(string name)
        {
            Stop();
            try
            {
                string[] all = device.Devices();
                if (all == null || all.Length == 0)
                {
                    return false;
                }
                deviceName = string.IsNullOrEmpty(name) || Array.IndexOf(all, name) < 0 ? null : name;
                device.GetCaps(deviceName, out int min, out int max);
                if (!device.Start(deviceName, ChooseRate(min, max), LoopSeconds, out rate, out length) || length <= 0 || rate <= 0)
                {
                    device.End(deviceName);
                    return false;
                }
                open = true;
                chunkSize = Mathf.Max(64, rate / 50);
                if (chunk.Length != chunkSize)
                {
                    chunk = new float[chunkSize];
                }
                readPos = 0;
                SamplesRead = 0;
                Skips = 0;
                Wraps = 0;
                lastPosition = -1;
                started = lastMove = lastSignal = Clock();
                return true;
            }
            catch (Exception)
            {
                open = false;
                return false;
            }
        }

        /// <summary>16 kHz when the microphone does it, else 48 kHz, else the highest it has (0, 0 means anything goes).</summary>
        public static int ChooseRate(int min, int max)
        {
            if (min == 0 && max == 0)
            {
                return VoiceFormat.SampleRate;
            }
            if (VoiceFormat.SampleRate >= min && VoiceFormat.SampleRate <= max)
            {
                return VoiceFormat.SampleRate;
            }
            return 48000 >= min && 48000 <= max ? 48000 : max;
        }

        public void Stop()
        {
            if (open)
            {
                device.End(deviceName);
                open = false;
            }
        }

        public void Pump(VoiceResampler into)
        {
            if (!open)
            {
                return;
            }
            double now = Clock();
            int position = device.GetPosition(deviceName);
            if (position < 0)
            {
                return;
            }
            if (position != lastPosition)
            {
                if (lastPosition >= 0 && position < lastPosition)
                {
                    Wraps++;
                }
                lastPosition = position;
                lastMove = now;
            }
            int available = position - readPos;
            if (available < 0)
            {
                available += length;
            }
            if (available > length - chunkSize * 6)
            {
                // Far behind (the game hung for a long moment): skip to just before now.
                Skips++;
                // Aligned to a whole chunk, so a read never crosses the end of the loop (the loop is a whole number of chunks long).
                readPos = (position - chunkSize * 4 + length) % length;
                readPos -= readPos % chunkSize;
                available = chunkSize * 4;
            }
            into.SetRateOnce(rate);
            while (available >= chunkSize)
            {
                device.GetData(chunk, readPos);
                float peak = 0f;
                for (int i = 0; i < chunkSize; i++)
                {
                    float a = chunk[i] < 0f ? -chunk[i] : chunk[i];
                    peak = a > peak ? a : peak;
                }
                if (peak > 0.00002f)
                {
                    lastSignal = now;
                }
                into.Push(chunk, chunkSize);
                readPos += chunkSize;
                if (readPos >= length)
                {
                    readPos -= length;
                }
                SamplesRead += chunkSize;
                available -= chunkSize;
            }
        }
    }

    /// <summary>
    /// A test microphone: it makes a tone (or plays a short clip of floats) in real time, so two real client programs can talk to each other
    /// without any sound hardware. Switched on with the command line flag -voicetest (see <see cref="VoiceClient"/>).
    /// </summary>
    public sealed class ToneSource : IVoiceSource
    {
        private readonly float[] chunk = new float[VoiceFormat.FrameSamples];
        private double phase;
        private double nextTime = -1d;

        public float Frequency = 220f;
        public float Amplitude = 0.3f;

        /// <summary>Makes a sound that changes like speech (a wandering pitch with harmonics, loudness about 4 times a second, noise) instead of a pure tone.</summary>
        public bool SpeechLike;
        private long produced;
        private readonly System.Random random = new System.Random(5);

        /// <summary>Plays silence instead (the tone is switched off).</summary>
        public bool Quiet;
        public Func<double> Clock = () => Time.unscaledTimeAsDouble;

        public bool Running { get; private set; }

        public bool Start(string device)
        {
            Running = true;
            nextTime = -1d;
            return true;
        }

        public void Stop()
        {
            Running = false;
        }

        public void Pump(VoiceResampler into)
        {
            if (!Running)
            {
                return;
            }
            double now = Clock();
            if (nextTime < 0d)
            {
                nextTime = now;
            }
            into.SetRateOnce(VoiceFormat.SampleRate);
            while (nextTime <= now)
            {
                double step = 2d * Math.PI * Frequency / VoiceFormat.SampleRate;
                for (int i = 0; i < chunk.Length; i++)
                {
                    if (SpeechLike && !Quiet)
                    {
                        double t = produced++ / (double)VoiceFormat.SampleRate;
                        double pitch = 160d + 60d * Math.Sin(2d * Math.PI * 0.7d * t);
                        double p = 2d * Math.PI * pitch * t;
                        double v = Math.Sin(p) + 0.5d * Math.Sin(2d * p) + 0.33d * Math.Sin(3d * p) + 0.2d * Math.Sin(5d * p);
                        chunk[i] = (float)(v * (0.7d + 0.3d * Math.Sin(2d * Math.PI * 4d * t)) * 0.2d + (random.NextDouble() - 0.5d) * 0.004d);
                        continue;
                    }
                    chunk[i] = Quiet ? 0f : (float)Math.Sin(phase) * Amplitude;
                    phase += step;
                }
                if (phase > 2d * Math.PI * 1000d)
                {
                    phase -= 2d * Math.PI * 1000d;
                }
                into.Push(chunk, chunk.Length);
                nextTime += VoiceFormat.FrameSeconds;
            }
        }
    }
}
