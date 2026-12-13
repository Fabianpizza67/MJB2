using UnityEngine;

namespace CityGame.World
{
    /// <summary>Pure weather maths, shared by server, clients and self-tests.</summary>
    public static class WeatherRules
    {
        /// <summary>Seconds of rain to go from dry to soaked (fast).</summary>
        public const float RiseSeconds = 25f;

        /// <summary>Seconds from soaked to dry after the rain: about 3 in-game minutes (game time runs at real time).</summary>
        public const float DrySeconds = 180f;

        /// <summary>The wetness after <paramref name="seconds"/> of rain or of drying.</summary>
        public static float Step(float wetness, bool raining, float seconds)
        {
            return raining
                ? Mathf.Min(1f, wetness + seconds / RiseSeconds)
                : Mathf.Max(0f, wetness - seconds / DrySeconds);
        }

        public static WeatherKind StateFor(bool raining, float wetness)
        {
            if (raining)
            {
                return WeatherKind.Raining;
            }
            return wetness > 0f ? WeatherKind.Wet : WeatherKind.Dry;
        }
    }
}
