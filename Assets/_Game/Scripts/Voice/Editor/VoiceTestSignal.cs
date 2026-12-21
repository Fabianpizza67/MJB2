using System;

namespace CityGame.Voice.EditorTools
{
    /// <summary>Test sounds: continuous speech-like sound at any loudness (pitch wanders, loudness changes about 4 times a second, a little noise).</summary>
    public static class VoiceTestSignal
    {
        /// <summary>Fills one frame. <paramref name="scale"/> 1 gives a loud voice (loudest syllables about 0.2 rms); 0.1 is a quiet microphone.</summary>
        public static void Speech(float[] frame, int rate, long firstSample, float scale, Random random)
        {
            for (int i = 0; i < frame.Length; i++)
            {
                double t = (firstSample + i) / (double)rate;
                double pitch = 160d + 60d * Math.Sin(2d * Math.PI * 0.7d * t);
                double phase = 2d * Math.PI * pitch * t;
                double v = Math.Sin(phase) + 0.5d * Math.Sin(2d * phase) + 0.33d * Math.Sin(3d * phase) + 0.2d * Math.Sin(5d * phase);
                double envelope = 0.7d + 0.3d * Math.Sin(2d * Math.PI * 4d * t);
                frame[i] = (float)(v * envelope * 0.2d * scale + (random.NextDouble() - 0.5d) * 0.002d);
            }
        }

        /// <summary>Real speech has pauses: this one talks for 3.5 s and is quiet (only noise) for 0.5 s, over and over.</summary>
        public static void SpeechWithPauses(float[] frame, int rate, long firstSample, float scale, Random random)
        {
            double t = firstSample / (double)rate;
            if (t % 4d > 3.5d)
            {
                for (int i = 0; i < frame.Length; i++)
                {
                    frame[i] = (float)((random.NextDouble() - 0.5d) * 0.002d);
                }
                return;
            }
            Speech(frame, rate, firstSample, scale, random);
        }
    }
}
