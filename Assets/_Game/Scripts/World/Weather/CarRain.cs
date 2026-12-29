using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// How wet one car is. In the open air it follows the weather as before: the windows are wet in a few seconds and dry quickly, the paint dries as slowly
    /// as the street. Under a roof nothing new falls on it, and what is on it dries slowly. Only sums, so the tests use exactly what the game does.
    /// </summary>
    public struct CarRain
    {
        /// <summary>Seconds until the windows are full of drops.</summary>
        public const float GlassRise = 5f;
        /// <summary>Seconds for the windows to dry in the open air, and under a roof without wind.</summary>
        public const float GlassDry = 25f;
        public const float GlassDryInside = 120f;
        /// <summary>From this speed (m/s) the wind starts to push the drops, and from that one they only follow the wind.</summary>
        public const float WindFrom = 5f;
        public const float WindFull = 24f;

        /// <summary>0 dry to 1: drops on the windows, and water on the paint.</summary>
        public float glass;
        public float paint;
        /// <summary>Counts on while rain falls on the car: drops grow by this clock, so they stay where they are when it stops.</summary>
        public float falling;
        /// <summary>Seconds without new rain; 0 while it falls. Where a wiper passed in that time, no drop comes back.</summary>
        public float without;
        /// <summary>Metres that running drops went: downwards, up a windscreen, and along the side windows.</summary>
        public float down;
        public float up;
        public float side;
        /// <summary>0 only the weight of the drops counts, 1 only the wind.</summary>
        public float wind;

        /// <summary>For a car that comes into view: as wet as it would have been if it had stood there all the time.</summary>
        public static CarRain Now(bool raining, float cityWetness, bool covered)
        {
            CarRain r = new CarRain { falling = 40f, without = raining && !covered ? 0f : 40f };
            if (!covered)
            {
                r.paint = cityWetness;
                r.glass = raining ? 1f : Mathf.Clamp01(1f - (1f - cityWetness) * WeatherRules.DrySeconds / GlassDry);
            }
            return r;
        }

        public void Step(bool raining, bool covered, float speed, float dt)
        {
            bool wetting = raining && !covered;
            glass = Mathf.MoveTowards(glass, wetting ? 1f : 0f, dt / (wetting ? GlassRise : covered ? GlassDryInside : GlassDry));
            paint = WeatherRules.Step(paint, wetting, dt);
            if (wetting)
            {
                falling += dt;
                // Not back to nothing at once: the drops where it was wiped dry come back one by one.
                without = Mathf.MoveTowards(without, 0f, dt * 4f);
            }
            else
            {
                without = Mathf.Min(without + dt, 1000f);
            }
            float fast = Mathf.Max(0f, speed);
            wind = Mathf.InverseLerp(WindFrom, WindFull, fast);
            // Without new water the last drops slow down and stop, but the wind still pushes them.
            float feed = wetting ? 1f : Mathf.Clamp01(1f - without * 0.4f);
            down += dt * 0.11f * feed * (1f - wind);
            up += dt * (0.05f + 0.55f * wind) * Mathf.Max(feed, 0.3f) * wind;
            side += dt * (0.10f * feed + 0.75f * wind * Mathf.Max(feed, 0.3f));
        }
    }
}
