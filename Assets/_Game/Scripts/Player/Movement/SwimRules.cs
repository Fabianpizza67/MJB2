using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// How somebody moves in the water. Nothing is remembered: whether somebody swims follows from how deep the feet are, so the own computer and the
    /// server always agree. Water you can stand in is walked through.
    /// </summary>
    public static class SwimRules
    {
        /// <summary>The feet hang this far under the water while floating: the eyes stay above it.</summary>
        public const float FloatDepth = 1.35f;

        /// <summary>Deeper than this somebody swims, in less water they stand.</summary>
        public const float SwimDepth = 1.15f;

        /// <summary>Under this depth of the feet the head is under the water.</summary>
        public const float HeadDepth = 1.62f;

        /// <summary>Everything lower is not water but some room far below the map.</summary>
        public const float Deepest = 12f;
        public const float SwimPace = 0.55f;
        private const float WadeDepth = 0.45f;
        private const float WadePace = 0.7f;
        private const float RiseSpeed = 1.5f;
        private const float DiveSpeed = 1.8f;
        private const float WaterBrake = 24f;
        private const float ClimbSpeed = 9.2f;
        private const float ClimbReach = 1.1f;
        private const float SplashHop = 2.2f;

        public static bool Swimming(float feet, float water)
        {
            return feet < water - SwimDepth && feet > water - Deepest;
        }

        public static bool HeadUnder(float feet, float water)
        {
            return feet < water - HeadDepth && feet > water - Deepest;
        }

        /// <summary>The part of the walking speed that is left at this depth.</summary>
        public static float Pace(float feet, float water)
        {
            return Swimming(feet, water) ? SwimPace : feet < water - WadeDepth && feet > water - Deepest ? WadePace : 1f;
        }

        /// <summary>The speed up or down after a moment in the water. Diving is held with the sprint key; jumping climbs onto an edge in front.</summary>
        public static float Vertical(in MoveState state, in MoveCommand command, float water, float gravity)
        {
            float dt = command.Seconds;
            float speed = state.verticalVelocity;
            if (command.Jump && state.position.y > water - FloatDepth - 0.3f)
            {
                return EdgeInFront(state.position, command.Yaw) ? ClimbSpeed : SplashHop;
            }
            if (speed > RiseSpeed + 0.5f)
            {
                // On the way up out of the water.
                return speed - gravity * dt;
            }
            float target = command.Sprint ? -DiveSpeed : Mathf.Clamp((water - FloatDepth - state.position.y) * 3f, -RiseSpeed, RiseSpeed);
            // The faster somebody falls in, the harder the water brakes.
            return Mathf.MoveTowards(speed, target, (WaterBrake + 4f * Mathf.Abs(speed)) * dt);
        }

        private static bool EdgeInFront(Vector3 feet, float yaw)
        {
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return Physics.Raycast(feet + Vector3.up * 1.0f, forward, ClimbReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || Physics.Raycast(feet + Vector3.up * 1.45f, forward, ClimbReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
    }
}
