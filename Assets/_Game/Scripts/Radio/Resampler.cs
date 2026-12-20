namespace CityGame.Radio
{
    /// <summary>Changes the sample rate with a smooth curve through four samples, and makes stereo of mono. Goes on seamlessly between blocks.</summary>
    public sealed class Resampler
    {
        private readonly float[] left = new float[4];
        private readonly float[] right = new float[4];
        private double at;

        public void Reset()
        {
            at = 0.0;
            for (int i = 0; i < 4; i++)
            {
                left[i] = right[i] = 0f;
            }
        }

        /// <summary>The most stereo samples one block can become.</summary>
        public static int MaxOutput(int count, int from, int to)
        {
            return (int)((long)count * to / from) + 2;
        }

        /// <summary>Returns the number of stereo samples (pairs) written.</summary>
        public int Run(float[] input, int count, int channels, int from, int to, float[] output)
        {
            double step = (double)from / to;
            int written = 0;
            for (int i = 0; i < count; i++)
            {
                left[0] = left[1];
                left[1] = left[2];
                left[2] = left[3];
                left[3] = input[i * channels];
                right[0] = right[1];
                right[1] = right[2];
                right[2] = right[3];
                right[3] = channels > 1 ? input[i * channels + 1] : left[3];
                for (; at < 1.0; at += step)
                {
                    float t = (float)at;
                    output[written * 2] = Curve(left, t);
                    output[written * 2 + 1] = Curve(right, t);
                    written++;
                }
                at -= 1.0;
            }
            return written;
        }

        private static float Curve(float[] p, float t)
        {
            float a = 0.5f * (p[3] - p[0]) + 1.5f * (p[1] - p[2]);
            float b = p[0] - 2.5f * p[1] + 2f * p[2] - 0.5f * p[3];
            float c = 0.5f * (p[2] - p[0]);
            return ((a * t + b) * t + c) * t + p[1];
        }
    }
}
