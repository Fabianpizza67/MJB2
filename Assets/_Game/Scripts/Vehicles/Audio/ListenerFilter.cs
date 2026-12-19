using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Volume and a simple one-pole low-pass over everything the listener hears, except sources that bypass listener effects.</summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class ListenerFilter : MonoBehaviour
    {
        private const int MostChannels = 8;

        private readonly float[] held = new float[MostChannels];
        private volatile float volume = 1f;
        private volatile float keep;
        private float sampleRate = 48000f;

        private void Awake()
        {
            sampleRate = Mathf.Max(8000, AudioSettings.outputSampleRate);
        }

        public void Set(float wantedVolume, float cutoff)
        {
            volume = wantedVolume;
            keep = cutoff >= sampleRate * 0.4f ? 0f : Mathf.Exp(-2f * Mathf.PI * cutoff / sampleRate);
        }

        /// <summary>Runs on the audio thread: only numbers, no allocations.</summary>
        private void OnAudioFilterRead(float[] data, int channels)
        {
            float gain = volume;
            float k = keep;
            int count = channels < MostChannels ? channels : MostChannels;
            for (int c = 0; c < count; c++)
            {
                float y = held[c];
                for (int i = c; i < data.Length; i += channels)
                {
                    y = data[i] * (1f - k) + y * k;
                    data[i] = y * gain;
                }
                held[c] = y > -1e-9f && y < 1e-9f ? 0f : y;
            }
        }
    }
}
