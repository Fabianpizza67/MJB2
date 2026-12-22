using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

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

        /// <summary>This computer has said something since it came in, so its first look at the world is over.</summary>
        public bool heard;

        private long heardAt;
        private int leaveAsked;

        /// <summary>When this computer last said something (OnlineSessions.Now). Written by the game thread, read by the login service.</summary>
        public long HeardAt
        {
            get => Interlocked.Read(ref heardAt);
            set => Interlocked.Exchange(ref heardAt, value);
        }

        /// <summary>The account logged in again while this connection was dead: the game thread ends it.</summary>
        public bool LeaveAsked
        {
            get => Volatile.Read(ref leaveAsked) != 0;
            set => Volatile.Write(ref leaveAsked, value ? 1 : 0);
        }

        /// <summary>The server is ending this connection since then (OnlineSessions.Now), 0 = not.</summary>
        public long endingSince;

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

        /// <summary>Something that was already on its way may still arrive this long after a connection died.</summary>
        private const int OnItsWayMs = 200;
        private const int LookMs = 50;
        private const int LeaveMs = 5000;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private readonly object gate = new object();
        private readonly Dictionary<long, OnlineSession> byAccount = new Dictionary<long, OnlineSession>();
        private readonly int maxPlayers;

        public OnlineSessions(int maxPlayers)
        {
            this.maxPlayers = maxPlayers;
        }

        public int MaxPlayers => maxPlayers;

        /// <summary>Milliseconds on a clock that never jumps.</summary>
        public static long Now => Clock.ElapsedMilliseconds;

        /// <summary>After this much silence a new login may take the place of the old connection. 0 = never (there is no game thread that ends it).</summary>
        public int TakeOverSilenceMs { get; set; }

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

        private OnlineSession FindAccount(long accountId)
        {
            lock (gate)
            {
                return byAccount.TryGetValue(accountId, out OnlineSession session) ? session : null;
            }
        }

        /// <summary>
        /// For the login service, on its own thread and only after the right password: is the account free, or can it be freed because its old connection
        /// is dead? A living connection says something twice a second, so it is recognised within a moment. False = really in the game somewhere else.
        /// </summary>
        public bool FreeForLogin(long accountId)
        {
            long asked = Now;
            OnlineSession old = FindAccount(accountId);
            if (old == null)
            {
                return true;
            }
            if (TakeOverSilenceMs <= 0)
            {
                return false;
            }
            while (Now - old.HeardAt < TakeOverSilenceMs)
            {
                if (old.HeardAt > asked + OnItsWayMs)
                {
                    return false;
                }
                Thread.Sleep(LookMs);
                if (FindAccount(accountId) != old)
                {
                    return !IsOnline(accountId);
                }
            }
            old.LeaveAsked = true;
            long until = Now + LeaveMs;
            while (FindAccount(accountId) == old && Now < until)
            {
                Thread.Sleep(LookMs);
            }
            return !IsOnline(accountId);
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
                session.HeardAt = Now;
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
