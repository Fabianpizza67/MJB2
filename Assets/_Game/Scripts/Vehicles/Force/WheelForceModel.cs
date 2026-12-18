using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The forces a wheel should give right now. All strengths are 0..1 of what the wheel can do.</summary>
    public struct WheelForces
    {
        /// <summary>Spring toward straight ahead.</summary>
        public float spring;
        /// <summary>Resistance against quick movement, keeps the wheel from shaking by itself.</summary>
        public float damper;
        /// <summary>A push, -1 (to the left) .. 1 (to the right).</summary>
        public float push;
        public float vibration;
        public float vibrationHz;
    }

    /// <summary>How strong each kind of force is, as the player set it (0..1).</summary>
    public struct WheelForceStrengths
    {
        public float overall;
        public float spring;
        public float tyres;
        public float road;
    }

    /// <summary>What the car and the wheel do, as far as the forces need it.</summary>
    public struct WheelForceSituation
    {
        /// <summary>m/s.</summary>
        public float speed;
        /// <summary>From the simulation: what the front tyres give back, positive to the right, weaker past their best grip.</summary>
        public float align;
        /// <summary>Front slip as a share of the best slip angle.</summary>
        public float frontSlip;
        /// <summary>0..1 how rough the ground under the front wheels is.</summary>
        public float roughness;
        /// <summary>0..1 knock from a kerb or crash that is dying away.</summary>
        public float knock;
        public float wheelAngle;
        public float lockAngle;
    }

    /// <summary>The sums behind force feedback, without hardware so the self-tests can check direction and size.</summary>
    public static class WheelForceModel
    {
        private const float SpringStill = 0.12f;
        private const float SpringSpeed = 20f;
        private const float SpringLostSliding = 0.75f;
        private const float StopDegrees = 12f;
        private const float RoadSpeed = 12f;
        private const float MetresPerBump = 0.5f;
        private const float MinHz = 8f;
        private const float MaxHz = 55f;
        private const float KnockHz = 28f;

        public static WheelForces Compute(in WheelForceSituation s, in WheelForceStrengths strength)
        {
            WheelForces f = default;
            float speed = Mathf.Abs(s.speed);
            float moving = Mathf.Clamp01(speed / SpringSpeed);
            // Past their best slip the front tyres hold less and less, and so must the wheel.
            float light = 1f - SpringLostSliding * Mathf.Clamp01((s.frontSlip - 0.8f) / 0.8f);
            f.spring = Mathf.Lerp(SpringStill, 1f, moving) * light * strength.spring * strength.overall;
            f.damper = Mathf.Lerp(0.3f, 0.12f, moving) * strength.overall;
            f.push = Mathf.Clamp(s.align * strength.tyres, -1f, 1f) * strength.overall;
            // Soft lock: past the car's own range the wheel pushes back, rising over a few degrees.
            float past = Mathf.Abs(s.wheelAngle) - s.lockAngle;
            if (s.lockAngle > 0f && past > 0f)
            {
                f.push = -Mathf.Sign(s.wheelAngle) * Mathf.Clamp01(past / StopDegrees) * strength.overall;
                f.spring = 0f;
            }
            float road = Mathf.Clamp01(s.roughness) * Mathf.Clamp01(speed / RoadSpeed);
            float knock = Mathf.Clamp01(s.knock);
            f.vibration = Mathf.Max(road, knock) * strength.road * strength.overall;
            f.vibrationHz = knock > road ? KnockHz : Mathf.Clamp(speed / MetresPerBump, MinHz, MaxHz);
            return f;
        }

        /// <summary>How rough a surface feels through the wheel, by its name in the config.</summary>
        public static float Roughness(string surface)
        {
            switch (surface)
            {
                case "cobbles": return 0.45f;
                case "grass": return 0.35f;
                case "wood": return 0.25f;
                case "paving": return 0.18f;
                default: return 0.02f;
            }
        }

        /// <summary>Knock from the ground jumping under a wheel (a kerb), 0..1. Slopes and bridges do not count.</summary>
        public static float Kerb(float heightChange, float distance)
        {
            return Mathf.Clamp01((Mathf.Abs(heightChange) - 0.015f - 0.12f * distance) / 0.1f);
        }
    }
}
