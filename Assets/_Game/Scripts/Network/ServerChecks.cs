using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>Server-side helpers to validate requests against where a player really is.</summary>
    public static class ServerChecks
    {
        public const float EyeHeight = 1.65f;

        /// <summary>Default reach for interactions: a bit more than the client's ray so latency never blocks honest players.</summary>
        public const float InteractReach = 3.5f;

        public static bool TryGetPlayer(ulong clientId, out NetworkObject player)
        {
            player = null;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                return false;
            }
            if (!manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return false;
            }
            player = client.PlayerObject;
            return true;
        }

        /// <summary>True when the player's eye is within maxDistance of the collider's bounds.</summary>
        public static bool CanReach(ulong clientId, Collider target, float maxDistance = InteractReach)
        {
            if (target == null || !TryGetPlayer(clientId, out NetworkObject player))
            {
                return false;
            }
            Vector3 eye = player.transform.position + Vector3.up * EyeHeight;
            Vector3 closest = target.bounds.ClosestPoint(eye);
            return (closest - eye).sqrMagnitude <= maxDistance * maxDistance;
        }

        /// <summary>True when the player's feet are within maxDistance of a point (ignoring height).</summary>
        public static bool IsNearFlat(ulong clientId, Vector3 point, float maxDistance)
        {
            if (!TryGetPlayer(clientId, out NetworkObject player))
            {
                return false;
            }
            Vector3 delta = player.transform.position - point;
            delta.y = 0f;
            return delta.sqrMagnitude <= maxDistance * maxDistance;
        }
    }
}
