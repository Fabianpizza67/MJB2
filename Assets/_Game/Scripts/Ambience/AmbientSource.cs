using CityGame.Audio;
using UnityEngine;

namespace CityGame.Ambience
{
    /// <summary>One place a sound comes from, with a filter for walls. Volume and filter glide; a silent loop stops and costs nothing.</summary>
    public sealed class AmbientSource
    {
        private const float Silent = 0.003f;
        private const float OpenFilter = 21000f;

        private readonly SoundGroup group;
        private readonly AudioSource source;
        private readonly AudioLowPassFilter filter;
        private float wanted;
        private float shown;
        private float cutoff = 22000f;
        private float shownCutoff = 22000f;

        public AmbientSource(Transform parent, string name, SoundGroup group, float near, float far)
        {
            this.group = group;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = near;
            source.maxDistance = far;
            source.priority = 160;
            filter = go.AddComponent<AudioLowPassFilter>();
            filter.enabled = false;
        }

        public bool Playing => source.isPlaying;
        public float Volume => source.isPlaying ? source.volume : 0f;
        public float Cutoff => shownCutoff;
        public Vector3 Position => source.transform.position;

        public void Place(Vector3 position)
        {
            source.transform.position = position;
        }

        /// <summary>How much of it comes from a direction: 1 from its place, 0 from everywhere.</summary>
        public void Direction(float blend)
        {
            source.spatialBlend = blend;
        }

        /// <summary>The loudness to glide to (before the slider), and the filter.</summary>
        public void Want(float volume, float lowPass)
        {
            wanted = volume;
            cutoff = lowPass;
        }

        /// <summary>Every frame for a loop. With a clock all players hear the same moment of the music.</summary>
        public void Step(float dt, MadeClip made, double clock = -1d)
        {
            if (wanted <= 0f && shown <= 0f)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }
                return;
            }
            shown = Mathf.MoveTowards(shown, wanted, dt * 0.8f);
            shownCutoff = Mathf.Lerp(shownCutoff, cutoff, 1f - Mathf.Exp(-6f * dt));
            float volume = shown * GameAudio.Gain(group);
            if (volume < Silent)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }
                return;
            }
            if (source.isPlaying && made.Get() is AudioClip other && source.clip != other)
            {
                source.Stop();
            }
            if (!source.isPlaying)
            {
                AudioClip clip = made.Get();
                if (clip == null)
                {
                    return;
                }
                source.clip = clip;
                source.loop = true;
                shownCutoff = cutoff;
                source.timeSamples = clock >= 0d ? (int)(clock * clip.frequency % clip.samples) : 0;
                source.Play();
            }
            source.volume = volume;
            UseFilter();
        }

        /// <summary>One sound from here. False while it is still being made.</summary>
        public bool Once(MadeClip made, float volume, float lowPass, float pitch = 1f)
        {
            AudioClip clip = made.Get();
            if (clip == null)
            {
                return false;
            }
            shownCutoff = lowPass;
            UseFilter();
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * GameAudio.Gain(group));
            return true;
        }

        private void UseFilter()
        {
            bool on = shownCutoff < OpenFilter;
            if (filter.enabled != on)
            {
                filter.enabled = on;
            }
            if (on)
            {
                filter.cutoffFrequency = shownCutoff;
            }
        }
    }
}
