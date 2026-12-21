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

        /// <summary>
        /// Jumping out of a car that moves at this speed: nothing at a walking pace or slowly, more and more above that. Below the safe speed a
        /// player never dies from it (at least 1 health is left); above it a fall at full speed can be deadly.
        /// </summary>
        public static float JumpOut(HealthConfig config, float kmh)
        {
            float damage = Mathf.Max(0f, (float)((kmh - config.jump_out_min_kmh) * config.jump_out_per_kmh));
            if (kmh < config.jump_out_safe_kmh)
            {
                damage = Mathf.Min(damage, config.max_health - 1f);
            }
            return damage;
        }

        public static float Fall(HealthConfig config, float metres)
        {
            return Mathf.Max(0f, (metres - config.fall_min_m) * config.fall_per_m);
        }
    }
}
