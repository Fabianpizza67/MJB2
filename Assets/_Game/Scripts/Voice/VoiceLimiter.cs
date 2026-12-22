using System;

namespace CityGame.Voice
{
    /// <summary>
    /// Makes a voice louder without letting it break up. The gain follows the peaks: when the boosted voice would pass the ceiling it is
    /// turned down at once and let go again slowly, so a loud word keeps its shape instead of being cut flat. What still slips over the
    /// ceiling is rounded off. Runs on the audio thread: only numbers, no memory.
    /// </summary>
    public struct VoiceLimiter
    {
        public const float Ceiling = 0.85f;
        private const float HoldSeconds = 0.012f;
        private const float ReleaseSeconds = 0.18f;

        private float peak;
        private float reduce;
        private float hold;

        public void Reset()
        {
            peak = 0f;
            reduce = 1f;
            hold = 0f;
        }

        /// <summary>One sample times the gain, never outside -1..1.</summary>
        public float Next(float sample, float gain, float releasePerSample, float secondsPerSample)
        {
            float v = sample * gain;
            float size = v < 0f ? -v : v;
            if (size >= peak)
            {
                peak = size;
                hold = HoldSeconds;
            }
            else if (hold > 0f)
            {
                hold -= secondsPerSample;
            }
            else
            {
                peak += (size - peak) * releasePerSample;
            }
            float wanted = peak > Ceiling ? Ceiling / peak : 1f;
            reduce = wanted < reduce || reduce <= 0f ? wanted : reduce + (wanted - reduce) * releasePerSample;
            return Round(v * reduce);
        }

        public static float ReleasePerSample(int rate)
        {
            return 1f - (float)Math.Exp(-1.0 / (ReleaseSeconds * rate));
        }

        /// <summary>Straight up to the ceiling, then a curve that ends at 1.</summary>
        public static float Round(float v)
        {
            float size = v < 0f ? -v : v;
            if (size <= Ceiling)
            {
                return v;
            }
            const float room = 1f - Ceiling;
            float over = (size - Ceiling) / room;
            float y = Ceiling + room * (over / (1f + over));
            return v < 0f ? -y : y;
        }
    }
}
