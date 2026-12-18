using CityGame.Phones;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>How much an accident hurts. All numbers come from the "health" part of player.config.json.</summary>
    public static class HealthRules
    {
        /// <summary>Hit by a car: grows with the square of the speed, so next to nothing at walking pace.</summary>
        public static float CarHit(HealthConfig config, float kmh)
        {
            return kmh < config.car_hit_min_kmh ? 0f : (float)(config.car_hit_per_kmh_squared * kmh * kmh);
        }

        /// <summary>In a car that crashes: only above the threshold. The speed is the one lost in the hit, as the car damage uses it.</summary>
        public static float Crash(HealthConfig config, float kmh)
        {
            return Mathf.Max(0f, (float)((kmh - config.crash_min_kmh) * config.crash_per_kmh));
        }

        public static float Fall(HealthConfig config, float metres)
        {
            return Mathf.Max(0f, (metres - config.fall_min_m) * config.fall_per_m);
        }
    }
}
