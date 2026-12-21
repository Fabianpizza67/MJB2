#if UNITY_EDITOR
using System;

namespace CityGame.Voice.EditorTools
{
    /// <summary>
    /// A microphone that behaves like the real Unity one: a looping clip, a write position that moves in blocks of 10 ms and wraps to 0, a start-up
    /// delay, a device rate that can differ from the rate that was asked for, timing jitter, and a device that can stop. The sound is a steady
    /// 440 Hz tone, so any gap or repeat in what is read can be heard in the numbers. Time is whatever <see cref="Clock"/> says.
    /// </summary>
    public sealed class FakeMicDevice : IMicDevice
    {
        public int deviceRate = 48000;

        /// <summary>true = the device gives the rate that was asked for; false = it keeps its own (like most real ones).</summary>
        public bool honourRequest;

        public double startDelay = 0.15d;
        public double jitterSeconds;
        public bool frozen;
        public bool silent;
        public float amplitude = 0.3f;
        public string[] names = { "Fake microphone" };
        public Func<double> Clock = () => 0d;

        private float[] clip = new float[0];
        private double started;
        private long generated;
        private int rate;
        private int block;
        private double frozenAt;
        private readonly Random random = new Random(11);

        public string[] Devices()
        {
            return names;
        }

        public void GetCaps(string device, out int min, out int max)
        {
            min = max = deviceRate;
        }

        public bool Start(string device, int wantedRate, int seconds, out int actualRate, out int samples)
        {
            rate = honourRequest ? wantedRate : deviceRate;
            actualRate = rate;
            samples = rate * seconds;
            clip = new float[samples];
            block = Math.Max(1, rate / 100);
            started = Clock();
            generated = 0;
            frozen = false;
            return true;
        }

        public void End(string device)
        {
        }

        private long GlobalIndex()
        {
            double now = frozen ? frozenAt : Clock();
            double elapsed = now - started - startDelay;
            if (jitterSeconds > 0d)
            {
                elapsed -= random.NextDouble() * jitterSeconds;
            }
            if (elapsed <= 0d)
            {
                return 0;
            }
            return (long)(elapsed * rate / block) * block;
        }

        public int GetPosition(string device)
        {
            if (!frozen)
            {
                frozenAt = Clock();
            }
            return (int)(GlobalIndex() % clip.Length);
        }

        public void GetData(float[] data, int offset)
        {
            long upTo = GlobalIndex();
            for (; generated < upTo; generated++)
            {
                clip[generated % clip.Length] = silent ? 0f : (float)Math.Sin(2d * Math.PI * 440d * generated / rate) * amplitude;
            }
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = clip[(offset + i) % clip.Length];
            }
        }
    }
}
#endif
