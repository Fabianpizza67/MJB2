using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>Active IP bans in memory (loaded from the store at start). Thread safe.</summary>
    public class IpBanList
    {
        private readonly object gate = new object();
        private readonly Dictionary<string, IpBan> bans = new Dictionary<string, IpBan>();
        private readonly Func<DateTime> clock;

        public IpBanList(Func<DateTime> clock)
        {
            this.clock = clock;
        }

        public void Set(IpBan ban)
        {
            lock (gate)
            {
                bans[ban.ip] = ban;
            }
        }

        public bool Remove(string ip)
        {
            lock (gate)
            {
                return bans.Remove(ip);
            }
        }

        /// <summary>The active ban on this address, or null.</summary>
        public IpBan Find(string ip)
        {
            lock (gate)
            {
                if (ip == null || !bans.TryGetValue(ip, out IpBan ban))
                {
                    return null;
                }
                if (ban.until.HasValue && ban.until.Value <= clock())
                {
                    bans.Remove(ip);
                    return null;
                }
                return ban;
            }
        }
    }
}
