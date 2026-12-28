using CityGame.Phones;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>
    /// The health of one player, without anything of Unity's networking: damage, slow recovery, collapsing at zero and getting up again.
    /// </summary>
    public sealed class HealthState
    {
        private float quietSeconds;
        private float collapsedSeconds;

        public HealthState(HealthConfig config, float start)
        {
            // Nobody comes back with nothing left.
            Value = start > 0f ? Mathf.Min(start, config.max_health) : config.respawn_health;
        }

        public float Value { get; private set; }

        public bool Collapsed { get; private set; }

        /// <summary>Lies on the ground until somebody helps (see MedicalWorld), not only for a few seconds.</summary>
        public bool Waits { get; set; }

        /// <summary>True when this was the hit that made the player collapse.</summary>
        public bool Damage(float amount)
        {
            if (Collapsed || !(amount > 0f))
            {
                return false;
            }
            quietSeconds = 0f;
            Value = Mathf.Max(0f, Value - amount);
            if (Value > 0f)
            {
                return false;
            }
            Collapsed = true;
            collapsedSeconds = 0f;
            return true;
        }

        /// <summary>An admin sets it. True when it made the player collapse.</summary>
        public bool Set(HealthConfig config, float value)
        {
            if (Collapsed)
            {
                return false;
            }
            if (!(value > 0f))
            {
                return Damage(Value);
            }
            Value = Mathf.Min(value, config.max_health);
            return false;
        }

        /// <summary>Time passes. True when a collapsed player must get up at the arrival area now (call <see cref="GetUp"/>).</summary>
        public bool Tick(HealthConfig config, float seconds, bool fed, float cap = float.MaxValue)
        {
            if (Collapsed)
            {
                if (Waits)
                {
                    return false;
                }
                collapsedSeconds += seconds;
                return collapsedSeconds >= config.collapse_seconds;
            }
            quietSeconds += seconds;
            if (quietSeconds > config.regen_wait_seconds && Value < cap)
            {
                Value += config.regen_per_second * (fed ? config.regen_fed_factor : 1f) * Mathf.Min(seconds, quietSeconds - config.regen_wait_seconds);
            }
            Value = Mathf.Min(Value, config.max_health);
            return false;
        }

        public void GetUp(HealthConfig config, float value = 0f)
        {
            Collapsed = false;
            Waits = false;
            quietSeconds = 0f;
            Value = value > 0f ? Mathf.Min(value, config.max_health) : config.respawn_health;
        }
    }
}
