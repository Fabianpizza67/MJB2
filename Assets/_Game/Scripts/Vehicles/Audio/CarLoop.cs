using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>One repeating sound of a car. Makes its source when it is first heard, stops it when silent, and only tells Unity about real changes.</summary>
    public sealed class CarLoop
    {
        private const float Silent = 0.004f;
        private const int OwnPriority = 40;

        private readonly GameObject owner;
        private readonly float minDistance;
        private readonly float maxDistance;
        private readonly int priority;
        private AudioSource source;
        private AudioClip clip;
        private bool playing;
        private bool inside;
        private float volume;
        private float pitch;

        public CarLoop(GameObject owner, float minDistance, float maxDistance, int priority)
        {
            this.owner = owner;
            this.minDistance = minDistance;
            this.maxDistance = maxDistance;
            this.priority = priority;
        }

        public bool Playing => playing;
        public float Volume => playing ? volume : 0f;
        public float Pitch => pitch;
        public AudioClip Clip => playing ? clip : null;

        /// <summary>Where in its clip it is, in samples (two loops of one engine are kept in step with this).</summary>
        public int Place
        {
            get => playing ? source.timeSamples : 0;
            set => source.timeSamples = value;
        }

        /// <summary>Plays this clip this loud and fast; too soft to hear stops it. True when it began or changed clip just now.</summary>
        public bool Play(AudioClip wanted, float wantedVolume, float wantedPitch)
        {
            if (wanted == null || wantedVolume < Silent)
            {
                Stop();
                return false;
            }
            if (source == null)
            {
                source = Make(owner, true, minDistance, maxDistance, priority);
                SetInside(source, inside, priority);
                volume = pitch = -1f;
            }
            if (Mathf.Abs(wantedVolume - volume) > 0.003f)
            {
                volume = wantedVolume;
                source.volume = wantedVolume;
            }
            if (Mathf.Abs(wantedPitch - pitch) > 0.0015f)
            {
                pitch = wantedPitch;
                source.pitch = wantedPitch;
            }
            if (playing && ReferenceEquals(clip, wanted))
            {
                return false;
            }
            clip = wanted;
            source.clip = wanted;
            source.Play();
            playing = true;
            return true;
        }

        public void Stop()
        {
            if (playing)
            {
                playing = false;
                if (source != null)
                {
                    source.Stop();
                }
            }
        }

        public void Inside(bool value)
        {
            inside = value;
            if (source != null)
            {
                SetInside(source, value, priority);
            }
        }

        public static AudioSource Make(GameObject owner, bool loop, float minDistance, float maxDistance, int priority)
        {
            AudioSource source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            // Doppler is worked out from the synced speed: cars on screen move in small steps, which Unity's own would turn into warbling.
            source.dopplerLevel = 0f;
            source.priority = priority;
            return source;
        }

        /// <summary>Your own car is all around you and skips the filter for what is outside (see <see cref="CabinSound"/>).</summary>
        public static void SetInside(AudioSource source, bool inside, int priority)
        {
            source.bypassListenerEffects = inside;
            source.spatialBlend = inside ? 0.25f : 1f;
            source.priority = inside ? OwnPriority : priority;
        }
    }
}
