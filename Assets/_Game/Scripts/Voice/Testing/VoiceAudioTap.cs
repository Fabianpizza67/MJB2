#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>Sits behind the audio source and sees what really goes to the output: a run of zeros is a hole in the sound.</summary>
    public sealed class VoiceAudioTap : MonoBehaviour
    {
        public const float Silent = 0.0001f;
        public const double DropoutMs = 5d;

        public volatile bool Measuring;
        public long Frames;
        public long SilentFrames;
        public long LongestRun;
        public int Dropouts;
        public int Dropouts20;
        public long Calls;
        public int ChunkFrames;
        private long run;
        private long dropoutFrames;
        public int OutputRate = 48000;

        public long DropoutFrames => dropoutFrames;

        private void Awake()
        {
            OutputRate = AudioSettings.outputSampleRate;
        }

        public void Clear()
        {
            Frames = SilentFrames = LongestRun = Calls = 0;
            Dropouts = Dropouts20 = 0;
            run = dropoutFrames = 0;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            ChunkFrames = frames;
            if (!Measuring)
            {
                run = 0;
                return;
            }
            Calls++;
            long minRun = (long)(DropoutMs * OutputRate / 1000d);
            long run20 = (long)(20d * OutputRate / 1000d);
            for (int i = 0; i < frames; i++)
            {
                float v = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float a = data[i * channels + c];
                    v = a < 0f ? (-a > v ? -a : v) : (a > v ? a : v);
                }
                Frames++;
                if (v < Silent)
                {
                    run++;
                    SilentFrames++;
                    if (run > LongestRun)
                    {
                        LongestRun = run;
                    }
                    if (run == minRun)
                    {
                        Dropouts++;
                        dropoutFrames += minRun;
                    }
                    else if (run > minRun)
                    {
                        dropoutFrames++;
                    }
                    if (run == run20)
                    {
                        Dropouts20++;
                    }
                }
                else
                {
                    run = 0;
                }
            }
        }
    }
}
#endif
