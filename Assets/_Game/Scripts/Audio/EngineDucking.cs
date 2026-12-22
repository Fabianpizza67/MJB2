using UnityEngine;

namespace CityGame.Audio
{
    /// <summary>
    /// Turns engines down while somebody talks and back up afterwards. Going down is quick, so the first word is heard; coming back waits
    /// until the talking has really stopped, so engines do not pump between words. One value for all cars, stepped once a frame.
    /// </summary>
    public sealed class EngineDucking
    {
        /// <summary>What is left of an engine while somebody talks (about 12 dB down).</summary>
        public const float Low = 0.25f;
        public const float DownSeconds = 0.18f;
        public const float UpSeconds = 0.9f;
        public const float HoldSeconds = 0.6f;

        private float quietFor = HoldSeconds;

        /// <summary>What engines multiply their loudness with now.</summary>
        public static float Current { get; private set; } = 1f;

        /// <summary>Somebody is heard at this moment. Set by the voice chat every frame.</summary>
        public static bool VoiceHeard { get; set; }

        public float Value { get; private set; } = 1f;

        private static EngineDucking shared = new EngineDucking();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear()
        {
            shared = new EngineDucking();
            Current = 1f;
            VoiceHeard = false;
        }

        /// <summary>One step. Returns the new value.</summary>
        public float Step(bool on, bool voice, float dt)
        {
            quietFor = voice ? 0f : quietFor + dt;
            bool low = on && quietFor < HoldSeconds;
            float all = 1f - Low;
            Value = Mathf.MoveTowards(Value, low ? Low : 1f, all * dt / (low ? DownSeconds : UpSeconds));
            return Value;
        }

        /// <summary>From the car sounds, once a frame.</summary>
        public static void Tick(float dt)
        {
            Current = shared.Step(GameAudio.DuckEngines, VoiceHeard, dt);
        }
    }
}
