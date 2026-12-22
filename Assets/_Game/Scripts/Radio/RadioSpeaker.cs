using UnityEngine;

namespace CityGame.Radio
{
    /// <summary>Hands the sound of a <see cref="RadioStream"/> to Unity. Sits behind an AudioSource without a clip of its own.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class RadioSpeaker : MonoBehaviour
    {
        private volatile RadioStream stream;
        private volatile float volume;
        private volatile float left = 1f;
        private volatile float right = 1f;

        public void Use(RadioStream next)
        {
            stream = next;
        }

        public void SetVolume(float value)
        {
            volume = value;
        }

        /// <summary>From which side the sound comes: -1 left, 0 the middle, 1 right.</summary>
        public void SetSide(float side)
        {
            left = side > 0f ? 1f - side : 1f;
            right = side < 0f ? 1f + side : 1f;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            stream?.Mix(data, channels, volume);
            float l = left;
            float r = right;
            if (channels < 2 || l == 1f && r == 1f)
            {
                return;
            }
            for (int i = 0; i + 1 < data.Length; i += channels)
            {
                data[i] *= l;
                data[i + 1] *= r;
            }
        }
    }
}
