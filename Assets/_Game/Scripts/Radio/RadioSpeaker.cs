using UnityEngine;

namespace CityGame.Radio
{
    /// <summary>Hands the sound of a <see cref="RadioStream"/> to Unity. Sits behind an AudioSource without a clip of its own.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class RadioSpeaker : MonoBehaviour
    {
        private volatile RadioStream stream;
        private volatile float volume;

        public void Use(RadioStream next)
        {
            stream = next;
        }

        public void SetVolume(float value)
        {
            volume = value;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            stream?.Mix(data, channels, volume);
        }
    }
}
