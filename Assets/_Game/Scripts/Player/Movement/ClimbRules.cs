using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// Climbing: hold the jump key and walk against a wall, a fence or a low roof whose edge can be reached with the hands, or up a ladder or a drainpipe.
    /// Nothing is remembered: it follows from where somebody stands and looks, so the own computer and the server always agree.
    /// </summary>
    public static class ClimbRules
    {
        /// <summary>The hands reach this far above the feet.</summary>
        public const float Reach = 2.35f;
        public const float WallSpeed = 2.4f;
        public const float LineSpeed = 1.9f;
        public const float DownSpeed = -2.1f;
        private const float WallNear = 0.62f;
        private const float LineNear = 0.75f;
        private static readonly float[] Heights = { 0.03f, 0.45f, 0.95f, 1.45f, 1.95f };

        /// <summary>The speed up or down while climbing, 0 when there is nothing to climb here.</summary>
        public static float Speed(Vector3 feet, in MoveCommand command)
        {
            bool forward = command.Move.y > 0.3f;
            Vector3 way = Quaternion.Euler(0f, command.Yaw, 0f) * Vector3.forward;
            float line = ClimbPlan.At(feet, LineNear, out Vector3 wall);
            if (line > feet.y)
            {
                bool faces = Vector3.Dot(way, wall) > 0.5f;
                if (forward && faces)
                {
                    return LineSpeed;
                }
                if (!forward && command.Move.y < 0.1f)
                {
                    return DownSpeed;
                }
            }
            return forward && Ledge(feet, way) ? WallSpeed : 0f;
        }

        /// <summary>Something in front of the body, with free space at the height of the hands.</summary>
        private static bool Ledge(Vector3 feet, Vector3 way)
        {
            if (Hits(feet + Vector3.up * Reach, way, WallNear + 0.25f))
            {
                return false;
            }
            for (int i = 0; i < Heights.Length; i++)
            {
                if (Hits(feet + Vector3.up * Heights[i], way, WallNear))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Hits(Vector3 from, Vector3 way, float metres)
        {
            return Physics.Raycast(from, way, out RaycastHit hit, metres, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !(hit.collider is CharacterController)
                && Mathf.Abs(hit.normal.y) < 0.6f;
        }

        /// <summary>This speed is only ever reached by climbing.</summary>
        public static bool IsClimbing(float verticalVelocity, bool grounded)
        {
            return !grounded && (verticalVelocity == WallSpeed || verticalVelocity == LineSpeed || verticalVelocity == DownSpeed);
        }
    }
}
