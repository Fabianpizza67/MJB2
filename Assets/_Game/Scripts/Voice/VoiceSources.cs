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

    /// <summary>The system's microphone through Unity. Reads in chunks of 20 ms of the device's own rate, no memory is made per frame.</summary>
    public sealed class MicSource : IVoiceSource
    {
        private AudioClip clip;
        private string device;
        private int readPos;
        private int rate;
        private float[] chunk = new float[1];
        private int chunkSize;

        public bool Running => clip != null;
        public int DeviceRate => rate;

        public static string[] Devices()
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

        public bool Start(string name)
        {
            Stop();
            try
            {
                string[] all = Microphone.devices;
                if (all == null || all.Length == 0)
                {
                    return false;
                }
                device = string.IsNullOrEmpty(name) || Array.IndexOf(all, name) < 0 ? null : name;
                Microphone.GetDeviceCaps(device, out int min, out int max);
                rate = ChooseRate(min, max);
                clip = Microphone.Start(device, true, 1, rate);
                if (clip == null)
                {
                    return false;
                }
                rate = clip.frequency;
                chunkSize = Mathf.Max(64, rate / 50);
                if (chunk.Length != chunkSize)
                {
                    chunk = new float[chunkSize];
                }
                readPos = 0;
                return true;
            }
            catch (Exception)
            {
                clip = null;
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
            if (clip != null)
            {
                try
                {
                    Microphone.End(device);
                }
                catch (Exception)
                {
                }
                UnityEngine.Object.Destroy(clip);
                clip = null;
            }
        }

        public void Pump(VoiceResampler into)
        {
            if (clip == null)
            {
                return;
            }
            int position = Microphone.GetPosition(device);
            if (position < 0)
            {
                return;
            }
            int length = clip.samples;
            int available = (position - readPos + length) % length;
            if (available > length / 2 + chunkSize)
            {
                // Far behind (the game hung for a moment): skip to just before now.
                readPos = (position - chunkSize * 4 + length) % length;
                available = chunkSize * 4;
            }
            into.SetRateOnce(rate);
            while (available >= chunkSize)
            {
                clip.GetData(chunk, readPos);
                into.Push(chunk, chunkSize);
                readPos = (readPos + chunkSize) % length;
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
