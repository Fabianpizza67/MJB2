using System.Collections.Generic;

namespace CityGame.Network
{
    /// <summary>
    /// Server: which registered account belongs to which connection. Filled only by the online server; in a
    /// development host session it stays empty and players are known by their connection id.
    /// </summary>
    public static class PlayerAccounts
    {
        public struct Entry
        {
            public long accountId;
            public string displayName;
            public bool isAdmin;
            public bool isInviter;
        }

        private static readonly Dictionary<ulong, Entry> ByClient = new Dictionary<ulong, Entry>();

        public static void Set(ulong clientId, Entry entry)
        {
            ByClient[clientId] = entry;
        }

        public static void Remove(ulong clientId)
        {
            ByClient.Remove(clientId);
        }

        public static void Clear()
        {
            ByClient.Clear();
        }

        public static bool TryGet(ulong clientId, out Entry entry)
        {
            return ByClient.TryGetValue(clientId, out entry);
        }

        /// <summary>The name other players see ("Player 3" without accounts).</summary>
        public static string DisplayName(ulong clientId)
        {
            return ByClient.TryGetValue(clientId, out Entry entry) ? entry.displayName : "Player " + clientId;
        }
    }
}
