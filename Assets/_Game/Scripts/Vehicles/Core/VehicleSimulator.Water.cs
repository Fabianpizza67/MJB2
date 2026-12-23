using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// A car in the water: it floats for a few seconds while the water comes in, then it goes down. Everything follows from how deep it is, so nothing has to
    /// be remembered or sent.
    /// </summary>
    public sealed partial class VehicleSimulator
    {
        /// <summary>The engine drowns when the water is this high above the wheels.</summary>
        public const float EngineDepth = 0.75f;
        private const float DeepestWater = 12f;
        private const float FloatDepth = 0.45f;
        private const float FullDepth = 1.25f;
        private const float LeakSpeed = 0.1f;
        private const float SinkSpeed = 0.7f;
        private const float WaterBrake = 55f;
        private const float WaterDrag = 1.1f;

        /// <summary>The height of the water. Without water (the default) no car floats.</summary>
        public float Water { get; set; } = float.NegativeInfinity;

        /// <summary>How far the wheels are under the water, 0 on dry land.</summary>
        public static float Depth(float height, float water)
        {
            float depth = water - height;
            return depth > 0f && depth < DeepestWater ? depth : 0f;
        }

        private void Float(ref VehicleState s, float dt)
        {
            float depth = Depth(s.position.y, Water);
            if (depth <= 0f)
            {
                return;
            }
            float drag = Mathf.Exp(-WaterDrag * Mathf.Clamp01(depth) * dt);
            s.velocity *= drag;
            s.yawRate *= drag;
            if (depth > FloatDepth && !s.grounded)
            {
                // The next step takes gravity off again before the car moves.
                float sink = (depth < FullDepth ? LeakSpeed : SinkSpeed) - VehicleTuning.Gravity * dt;
                if (s.verticalVelocity < -sink)
                {
                    s.verticalVelocity = Mathf.MoveTowards(s.verticalVelocity, -sink, WaterBrake * dt);
                }
            }
        }

        /// <summary>The heavy nose goes down first.</summary>
        private void Settle(ref VehicleState s, bool grounded, float dt)
        {
            float depth = Depth(s.position.y, Water);
            if (depth > FloatDepth && !grounded)
            {
                float nose = 16f * Mathf.Clamp01((depth - FloatDepth) / (FullDepth - FloatDepth));
                s.pitch = Mathf.MoveTowards(s.pitch, nose, 14f * dt);
                s.roll = Mathf.MoveTowards(s.roll, 0f, 20f * dt);
            }
        }
    }
}
