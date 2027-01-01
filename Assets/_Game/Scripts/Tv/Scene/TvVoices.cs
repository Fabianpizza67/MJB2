using CityGame.Settings;
using CityGame.Voice;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>The voices of one channel, out of the nearest television that shows it. A few at the same time; behind a wall they are muffled.</summary>
    internal sealed class TvVoices
    {
        public const float Hear = 13f;

        private sealed class Speaker
        {
            public VoiceTalker talker;
            public ushort id;
        }

        private readonly Speaker[] speakers = new Speaker[4];
        private bool behind;
        private float nextCheck;

        /// <summary>Somebody on television speaks now.</summary>
        public bool Sounds { get; private set; }

        /// <summary>Packets of voices that came, for measuring.</summary>
        public static int Came { get; private set; }

        private static int Most => QualityTier.Current == GraphicsPreset.Low ? 2 : 4;

        public void Receive(ushort id, ushort sequence, byte[] data, int length)
        {
            Came++;
            if (Core.HeadlessMode.Active)
            {
                return;
            }
            float now = Time.unscaledTime;
            Speaker free = null;
            for (int i = 0; i < Most; i++)
            {
                Speaker s = speakers[i] ?? (speakers[i] = new Speaker());
                if (s.talker != null && s.talker.Active && s.id == id)
                {
                    s.talker.Receive(sequence, data, length, now);
                    return;
                }
                free = free == null && (s.talker == null || !s.talker.Active) ? s : free;
            }
            if (free == null)
            {
                return;
            }
            free.talker = free.talker ?? VoiceTalker.Create(Hear, VoiceAcoustics.Rolloff());
            free.id = id;
            free.talker.Begin(id, VoiceKind.Near, 0, now);
            free.talker.Receive(sequence, data, length, now);
            free.talker.source.Play();
        }

        /// <summary>Every frame: <paramref name="at"/> is the nearest screen, in the room of the listener or not.</summary>
        public void Step(Vector3? at, Vector3 ears)
        {
            float now = Time.unscaledTime;
            Sounds = false;
            for (int i = 0; i < speakers.Length; i++)
            {
                VoiceTalker t = speakers[i]?.talker;
                if (t == null || !t.Active)
                {
                    continue;
                }
                if (!at.HasValue || t.Idle(now) || i >= Most)
                {
                    t.End();
                    t.source.Stop();
                    continue;
                }
                if (now >= nextCheck)
                {
                    nextCheck = now + 0.4f;
                    behind = Physics.Linecast(ears, at.Value, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && (hit.point - at.Value).sqrMagnitude > 0.5f
                        && hit.collider.GetComponentInParent<Unity.Netcode.NetworkObject>() == null;
                }
                Sounds = true;
                t.root.transform.position = at.Value;
                VoiceAcoustics.Muffle(QualityTier.Current, false, behind, false, false, out float gain, out float cutoff, out bool blocked);
                t.Gain = Mathf.MoveTowards(t.Gain, gain, 4f * Time.unscaledDeltaTime);
                t.source.volume = blocked ? 0f : Mathf.Min(1f, VoiceSettings.OutputVolume) * 0.85f * t.Gain;
                t.filter.Boost = Mathf.Max(1f, VoiceSettings.OutputVolume);
                t.lowPass.cutoffFrequency = cutoff;
                t.Pump(now);
            }
        }

        public void Free()
        {
            for (int i = 0; i < speakers.Length; i++)
            {
                if (speakers[i]?.talker != null)
                {
                    speakers[i].talker.End();
                    Object.Destroy(speakers[i].talker.root);
                    speakers[i] = null;
                }
            }
        }
    }
}
