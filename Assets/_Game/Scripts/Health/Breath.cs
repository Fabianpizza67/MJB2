using CityGame.Phones;
using CityGame.Player.Movement;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>
    /// Server: how long somebody can still stay in the water. It runs out by swimming, faster under the water, and comes back on dry land. When it is gone
    /// the health goes down slowly, so there is time to reach the shore or to be pulled out.
    /// </summary>
    public sealed class Breath
    {
        /// <summary>1 = rested, 0 = exhausted.</summary>
        public float Left { get; private set; } = 1f;

        public bool InWater { get; private set; }

        /// <summary>After this moment. Returns the health that drowning costs.</summary>
        public float Tick(HealthConfig config, float seconds, bool swimming, bool under)
        {
            InWater = swimming || under;
            if (!InWater)
            {
                Left = Mathf.Min(1f, Left + seconds / config.swim_rest_seconds);
                return 0f;
            }
            Left = Mathf.Max(0f, Left - seconds / (under ? config.dive_seconds : config.swim_seconds));
            return Left > 0f ? 0f : config.drown_per_second * seconds;
        }

        /// <summary>Pulled out by somebody, or up again after a collapse.</summary>
        public void Catch(float least)
        {
            Left = Mathf.Max(Left, least);
            InWater = false;
        }
    }
}
