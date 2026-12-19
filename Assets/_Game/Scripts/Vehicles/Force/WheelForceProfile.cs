using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What differs per maker when forces are sent. UNVERIFIED on real hardware: typical values from the makers' documentation.</summary>
    public sealed class WheelForceProfile
    {
        public readonly string name;
        public readonly int vendor;
        /// <summary>
        /// True: the game works out the pull to the middle itself and sends it as part of the constant force. Direct drive bases let the player
        /// turn the spring of games down in the maker's own program (often it stands at zero), and then a spring effect does nothing.
        /// </summary>
        public readonly bool springInForce;
        /// <summary>The strongest push, 0..1. Lower for direct drive, where full strength can hurt.</summary>
        public readonly float most;

        private WheelForceProfile(string name, int vendor, bool springInForce, float most)
        {
            this.name = name;
            this.vendor = vendor;
            this.springInForce = springInForce;
            this.most = most;
        }

        private static readonly WheelForceProfile[] All =
        {
            new WheelForceProfile("Moza (direct drive)", WheelProfiles.Moza, true, 0.8f),
            new WheelForceProfile("Fanatec", WheelProfiles.Fanatec, true, 0.8f),
            new WheelForceProfile("Thrustmaster", WheelProfiles.Thrustmaster, false, 1f),
            new WheelForceProfile("Logitech", WheelProfiles.Logitech, false, 1f)
        };

        private static readonly WheelForceProfile Other = new WheelForceProfile("other", 0, true, 0.8f);

        public static WheelForceProfile For(int vendor)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].vendor == vendor)
                {
                    return All[i];
                }
            }
            return Other;
        }
    }

    /// <summary>What the force feedback page shows. Filled by the force thread, read by the page.</summary>
    public sealed class WheelForceStatus
    {
        public volatile bool ready;
        public volatile bool supported;
        public volatile string state = "not started";
        public volatile string device = "-";
        public volatile string effects = "-";
        public volatile string playing = "-";
        public volatile string motor = "-";
        public volatile string errorAt = string.Empty;
        public volatile int error;
        /// <summary>The push that is sent now, -1 (left) .. 1 (right).</summary>
        public volatile float now;

        public void Error(string step, int result)
        {
            errorAt = step;
            error = result;
        }
    }

    /// <summary>
    /// The last step before the wheel: forces grow over a short time and never jump to full strength, they may always drop quickly, and they
    /// stay below the maker's limit. Also turns the pull to the middle into a push for wheels without a usable spring.
    /// </summary>
    public struct WheelForceLimiter
    {
        /// <summary>Share of full strength per second.</summary>
        public const float Rise = 6f;
        public const float Fall = 25f;
        public const float MostVibration = 0.5f;

        private float push;
        private float spring;
        private float damper;
        private float vibration;

        public WheelForces Next(in WheelForces wanted, float dt, bool springInForce, float most)
        {
            float target = Mathf.Clamp(wanted.push + (springInForce ? wanted.centre : 0f), -most, most);
            push = Toward(push, target, dt);
            spring = Toward(spring, springInForce ? 0f : Mathf.Clamp(wanted.spring, 0f, most), dt);
            damper = Toward(damper, Mathf.Clamp01(wanted.damper), dt);
            vibration = Toward(vibration, Mathf.Clamp(wanted.vibration, 0f, MostVibration), dt);
            return new WheelForces { push = push, spring = spring, damper = damper, vibration = vibration, vibrationHz = wanted.vibrationHz };
        }

        /// <summary>Towards nothing fast, away from it slowly; a change of side goes through nothing first.</summary>
        private static float Toward(float now, float target, float dt)
        {
            if (float.IsNaN(target))
            {
                return 0f;
            }
            if (now * target < 0f || Mathf.Abs(target) < Mathf.Abs(now))
            {
                return Mathf.MoveTowards(now, now * target < 0f ? 0f : target, Fall * dt);
            }
            return Mathf.MoveTowards(now, target, Rise * dt);
        }
    }
}
