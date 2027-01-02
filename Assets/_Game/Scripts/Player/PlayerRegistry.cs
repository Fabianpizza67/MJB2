using System.Collections.Generic;
using Unity.Netcode;

namespace CityGame.Player
{
    /// <summary>Every spawned player object on this peer, by owner client id (works on clients and the server).</summary>
    public static class PlayerRegistry
    {
        private static readonly Dictionary<ulong, NetworkObject> Players = new Dictionary<ulong, NetworkObject>();

        /// <summary>Every player object known here, by connection (for looking at who stands where).</summary>
        public static IReadOnlyDictionary<ulong, NetworkObject> All => Players;

        /// <summary>The same, to go through every frame without making garbage.</summary>
        public static Dictionary<ulong, NetworkObject> Everybody => Players;

        public static void Add(ulong clientId, NetworkObject player)
        {
            Players[clientId] = player;
        }

        public static void Remove(ulong clientId, NetworkObject player)
        {
            if (Players.TryGetValue(clientId, out NetworkObject current) && current == player)
            {
                Players.Remove(clientId);
            }
        }

        public static NetworkObject Get(ulong clientId)
        {
            return Players.TryGetValue(clientId, out NetworkObject player) && player != null ? player : null;
        }
    }
}
