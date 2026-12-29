using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The sums of one car that hangs behind another: its front follows the bar, its rear wheels follow its front.</summary>
    public static class TowBar
    {
        /// <summary>Metres between the two cars.</summary>
        public const float Length = 1.1f;

        /// <summary>The rear wheels, as a part of the length behind the middle.</summary>
        private const float RearPart = 0.3f;

        /// <summary>The end of the bar behind the car that pulls.</summary>
        public static Vector3 Hitch(Vector3 position, float yaw, float carLength)
        {
            return position - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (carLength * 0.5f + Length);
        }

        /// <summary>Where the pulled car stands now, over the ground. The height is for the caller.</summary>
        public static void Follow(Vector3 hitch, Vector3 position, float yaw, float carLength, out Vector3 newPosition, out float newYaw)
        {
            Vector3 rear = position - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (carLength * RearPart);
            Vector2 along = new Vector2(hitch.x - rear.x, hitch.z - rear.z);
            newYaw = along.sqrMagnitude > 0.01f ? Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg : yaw;
            Vector3 forward = Quaternion.Euler(0f, newYaw, 0f) * Vector3.forward;
            newPosition = new Vector3(hitch.x, position.y, hitch.z) - forward * (carLength * 0.5f);
        }
    }
}
