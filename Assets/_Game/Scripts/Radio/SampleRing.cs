using System;
using System.Threading;

namespace CityGame.Radio
{
    /// <summary>Stereo samples between the thread that decodes and the sound card's thread. One writer and one reader, no locks and no garbage.</summary>
    public sealed class SampleRing
    {
        private readonly float[] data;
        private long written;
        private long read;

        /// <param name="pairs">Room for this many stereo samples.</param>
        public SampleRing(int pairs)
        {
            data = new float[pairs * 2];
        }

        public int Capacity => data.Length / 2;

        /// <summary>Stereo samples that are ready.</summary>
        public int Ready => (int)((Volatile.Read(ref written) - Volatile.Read(ref read)) / 2);

        public int Room => Capacity - Ready;

        /// <summary>Only when nobody reads or writes.</summary>
        public void Clear()
        {
            Volatile.Write(ref read, 0L);
            Volatile.Write(ref written, 0L);
        }

        public void Write(float[] source, int pairs)
        {
            long to = written;
            int at = (int)(to % data.Length);
            int count = pairs * 2;
            int first = Math.Min(count, data.Length - at);
            Array.Copy(source, 0, data, at, first);
            Array.Copy(source, first, data, 0, count - first);
            Volatile.Write(ref written, to + count);
        }

        /// <summary>Mixes into a sound card buffer with any number of channels, the volume going from one value to the other. Returns the pairs used.</summary>
        public int Mix(float[] target, int channels, float fromVolume, float toVolume)
        {
            int wanted = target.Length / channels;
            int pairs = Math.Min(wanted, Ready);
            long from = read;
            int at = (int)(from % data.Length);
            float step = (toVolume - fromVolume) / Math.Max(1, wanted);
            float volume = fromVolume;
            for (int i = 0; i < pairs; i++)
            {
                float l = data[at] * volume;
                float r = data[at + 1] * volume;
                at += 2;
                if (at == data.Length)
                {
                    at = 0;
                }
                if (channels == 1)
                {
                    target[i] += 0.5f * (l + r);
                }
                else
                {
                    target[i * channels] += l;
                    target[i * channels + 1] += r;
                }
                volume += step;
            }
            Volatile.Write(ref read, from + pairs * 2);
            return pairs;
        }
    }
}
