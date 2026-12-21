using CityGame.Settings;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>The numbers of how voices change on the way: how loud they get with distance, and what a wall or a closed car window does.</summary>
    public static class VoiceAcoustics
    {
        public const float WallGain = 0.35f;
        public const float WallCutoff = 700f;
        public const float WindowGain = 0.5f;
        public const float WindowCutoff = 1500f;
        public const float Clear = 22000f;
        public const float CheckSeconds = 0.2f;

        /// <summary>The most voices that are decoded and heard at once on this quality level.</summary>
        public static int MaxTalkers(GraphicsPreset preset)
        {
            return preset == GraphicsPreset.Low ? 4 : 8;
        }

        /// <summary>
        /// What stands between the talker and the listener. Inside the same car nothing does. On Low there is no muffle effect: whatever would be
        /// muffled is simply not heard (<paramref name="blocked"/>).
        /// </summary>
        public static void Muffle(GraphicsPreset preset, bool sameCar, bool wall, bool listenerCarClosed, bool talkerCarClosed, out float gain, out float cutoff, out bool blocked)
        {
            gain = 1f;
            cutoff = Clear;
            blocked = false;
            if (sameCar)
            {
                return;
            }
            bool shut = wall || listenerCarClosed || talkerCarClosed;
            if (!shut)
            {
                return;
            }
            if (preset == GraphicsPreset.Low)
            {
                blocked = true;
                gain = 0f;
                return;
            }
            if (wall)
            {
                gain *= WallGain;
                cutoff = Mathf.Min(cutoff, WallCutoff);
            }
            if (listenerCarClosed)
            {
                gain *= WindowGain;
                cutoff = Mathf.Min(cutoff, WindowCutoff);
            }
            if (talkerCarClosed)
            {
                gain *= WindowGain;
                cutoff = Mathf.Min(cutoff, WindowCutoff);
            }
        }

        /// <summary>The loudness curve of a voice: a natural fall (about 1 / distance from 1.5 m) that reaches silence at the range.</summary>
        public static AnimationCurve Rolloff()
        {
            return new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.06f, 1f), new Keyframe(0.12f, 0.5f), new Keyframe(0.24f, 0.25f), new Keyframe(0.48f, 0.11f),
                new Keyframe(0.8f, 0.03f), new Keyframe(1f, 0f));
        }

        /// <summary>The same curve as numbers, for tests: the gain at a distance in metres for a range.</summary>
        public static float GainAt(float metres, float range)
        {
            float x = Mathf.Clamp01(metres / range);
            AnimationCurve curve = Rolloff();
            return curve.Evaluate(x);
        }
    }
}
