using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>One player in the game (or just connecting). Changed only on the game thread.</summary>
    public class OnlineSession
    {
        public long accountId;
        public string username;

        /// <summary>The address seen at login. The game connection itself only shows the proxy.</summary>
        public string ip;

        public volatile bool isAdmin;

        /// <summary>May make a few invite codes. No admin rights.</summary>
        public volatile bool isInviter;
        public ulong clientId;
        public DateTime connectedAt;

        /// <summary>True once the player is really in the world (false while the character loads).</summary>
        public bool entered;

        /// <summary>Position loaded from the store; valid until the player has been placed.</summary>
        public CityGame.Net.SavedPosition savedPosition;

        /// <summary>Health loaded from the store.</summary>
        public float savedHealth;
    }

    /// <summary>Who is online. One session per account, at most max players. Thread safe: the auth API reads it too.</summary>
    public class OnlineSessions
    {
        public enum ReserveResult
        {
            Ok,
            AlreadyOnline,
            Full
        }

        private readonly object gate = new object();
        private readonly Dictionary<long, OnlineSession> byAccount = new Dictionary<long, OnlineSession>();
        private readonly int maxPlayers;

        public OnlineSessions(int maxPlayers)
        {
            this.maxPlayers = maxPlayers;
        }

        public int MaxPlayers => maxPlayers;

        public int Count
        {
            get
            {
                lock (gate)
                {
                    return byAccount.Count;
                }
            }
        }

        public bool IsFull => Count >= maxPlayers;

        public bool IsOnline(long accountId)
        {
            lock (gate)
            {
                return byAccount.ContainsKey(accountId);
            }
        }

        public ReserveResult Reserve(OnlineSession session)
        {
            lock (gate)
            {
                if (byAccount.ContainsKey(session.accountId))
                {
                    return ReserveResult.AlreadyOnline;
                }
                if (byAccount.Count >= maxPlayers)
                {
                    return ReserveResult.Full;
                }
                byAccount.Add(session.accountId, session);
                return ReserveResult.Ok;
            }
        }

        public void Release(OnlineSession session)
        {
            lock (gate)
            {
                if (byAccount.TryGetValue(session.accountId, out OnlineSession current) && current == session)
                {
                    byAccount.Remove(session.accountId);
                }
            }
        }

        public OnlineSession FindClient(ulong clientId)
        {
            lock (gate)
            {
                foreach (OnlineSession session in byAccount.Values)
                {
                    if (session.clientId == clientId)
                    {
                        return session;
                    }
                }
                return null;
            }
        }

        public OnlineSession FindName(string username)
        {
            lock (gate)
            {
                foreach (OnlineSession session in byAccount.Values)
                {
                    if (string.Equals(session.username, username, StringComparison.OrdinalIgnoreCase))
                    {
                        return session;
                    }
                }
                return null;
            }
        }

        public List<OnlineSession> Snapshot()
        {
            lock (gate)
            {
                return new List<OnlineSession>(byAccount.Values);
            }
        }
    }
}
