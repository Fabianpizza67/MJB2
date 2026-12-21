using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>
    /// Sits on the voice's audio source (before the low-pass filter) and fills the audio thread's buffer from the talker's ring, one DSP buffer
    /// at a time at the real output rate. The clip of the source is only a carrier. The output rate is read on the game thread (it changes when
    /// the sound device changes, for example when a Bluetooth headset is plugged in).
    /// </summary>
    public sealed class VoiceFilter : MonoBehaviour
    {
        public VoiceTalker talker;
        private volatile int rate = 48000;

        private void Awake()
        {
            rate = AudioSettings.outputSampleRate;
        }

        private void OnEnable()
        {
            AudioSettings.OnAudioConfigurationChanged += OnConfigurationChanged;
            rate = AudioSettings.outputSampleRate;
        }

        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnConfigurationChanged;
        }

        private void OnConfigurationChanged(bool deviceWasChanged)
        {
            rate = AudioSettings.outputSampleRate;
            // A new sound device or setting stops what was playing: a voice that is still going on starts again.
            AudioSource source = talker != null ? talker.source : null;
            if (source != null && talker.Active && !source.isPlaying)
            {
                source.Play();
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (talker == null || channels <= 0)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }
            talker.Render(data, channels, rate > 0 ? rate : 48000);
        }
    }
}
