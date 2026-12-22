using System;
using CityGame.Audio;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The phone's sounds, all made in code the first time they are heard: a silly rubber-duck ringback for the caller, a ringtone, a
    /// short ping and a hang-up tone. Mono, 22 kHz, about 0.5 MB in all.
    /// </summary>
    public static class PhoneSounds
    {
        private const int Rate = 22050;

        private static AudioSource source;
        private static float loopVolume;
        private static AudioClip ringback;
        private static AudioClip ringtone;
        private static AudioClip ping;
        private static AudioClip hangUp;

        public static void Ping()
        {
            ping = ping != null ? ping : Make("PhonePing", 0.28f, t => (Tone(1320f, t) + 0.5f * Tone(1980f, t)) * 0.5f * Mathf.Exp(-t * 14f));
            Source().PlayOneShot(ping, 0.6f * GameAudio.Gain(SoundGroup.Phone));
        }

        /// <summary>The sound that belongs to a step of a call.</summary>
        public static void Call(CallPhase phase, bool silent)
        {
            StopLoop();
            if (phase == CallPhase.Outgoing)
            {
                ringback = ringback != null ? ringback : Make("PhoneRingback", 2.6f, Ringback);
                Loop(ringback, 0.5f);
            }
            else if (phase == CallPhase.Incoming && !silent)
            {
                ringtone = ringtone != null ? ringtone : Make("PhoneRingtone", 2.4f, Ringtone);
                Loop(ringtone, 0.7f);
            }
            else if (phase == CallPhase.Ended)
            {
                hangUp = hangUp != null ? hangUp : Make("PhoneHangUp", 0.5f, t => 0.4f * Tone(425f, t) * (t % 0.25f < 0.14f ? 1f : 0f));
                Source().PlayOneShot(hangUp, 0.5f * GameAudio.Gain(SoundGroup.Phone));
            }
        }

        public static void StopAll()
        {
            StopLoop();
            if (source != null)
            {
                UnityEngine.Object.Destroy(source.gameObject);
                source = null;
            }
        }

        private static void Loop(AudioClip clip, float volume)
        {
            AudioSource s = Source();
            s.clip = clip;
            s.loop = true;
            loopVolume = volume;
            UseVolume();
            s.Play();
        }

        private static void StopLoop()
        {
            if (source != null)
            {
                source.Stop();
                source.clip = null;
                source.volume = 1f;
            }
        }

        /// <summary>A ringing phone follows its slider at once.</summary>
        private static void UseVolume()
        {
            if (source != null && source.loop && source.clip != null)
            {
                source.volume = loopVolume * GameAudio.Gain(SoundGroup.Phone);
            }
        }

        private static AudioSource Source()
        {
            if (source == null)
            {
                GameObject go = new GameObject("PhoneSounds") { hideFlags = HideFlags.HideInHierarchy };
                UnityEngine.Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.bypassListenerEffects = true;
                GameAudio.Changed -= UseVolume;
                GameAudio.Changed += UseVolume;
            }
            return source;
        }

        // ---------------------------------------------------------------- made sounds

        /// <summary>"Wack-wack... wiiip": two duck quacks and a slide whistle, then a pause.</summary>
        private static float Ringback(float t)
        {
            return Quack(t, 0.05f, 300f) + Quack(t, 0.38f, 250f) + Whistle(t, 0.8f);
        }

        private static float Quack(float t, float start, float pitch)
        {
            float at = t - start;
            if (at < 0f || at > 0.24f)
            {
                return 0f;
            }
            float envelope = Mathf.Sin(Mathf.PI * at / 0.24f);
            float phase = pitch * at - 260f * at * at;
            // A buzzing reed with a moving honk on top.
            float reed = Mathf.Repeat(phase, 1f) < 0.35f ? 1f : -0.5f;
            return 0.32f * envelope * reed * (0.6f + 0.4f * Tone(1150f - 1500f * at, at));
        }

        private static float Whistle(float t, float start)
        {
            float at = t - start;
            if (at < 0f || at > 0.55f)
            {
                return 0f;
            }
            float envelope = Mathf.Clamp01(at * 20f) * Mathf.Clamp01((0.55f - at) * 12f);
            return 0.3f * envelope * Mathf.Sin(2f * Mathf.PI * (520f * at + 900f * at * at + 1.4f * Mathf.Sin(2f * Mathf.PI * 1.6f * at)));
        }

        private static readonly float[] Notes = { 784f, 988f, 1175f, 988f, 1319f, 1175f };

        private static float Ringtone(float t)
        {
            int note = (int)(t / 0.16f);
            if (note >= Notes.Length)
            {
                return 0f;
            }
            float at = t - note * 0.16f;
            return (Tone(Notes[note], at) + 0.4f * Tone(Notes[note] * 2f, at)) * 0.4f * Mathf.Clamp01(at * 200f) * Mathf.Exp(-at * 12f);
        }

        private static float Tone(float hz, float t)
        {
            return Mathf.Sin(2f * Mathf.PI * hz * t);
        }

        private static AudioClip Make(string name, float seconds, Func<float, float> sample)
        {
            float[] data = new float[Mathf.RoundToInt(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
