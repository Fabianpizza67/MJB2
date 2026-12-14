using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace CityGame.Server
{
    /// <summary>What a session token stands for. The address comes from the login request, never from the game connection.</summary>
    public class LoginTicket
    {
        public long accountId;
        public string username;
        public string ip;
        public bool isAdmin;
        public DateTime expiresAt;
    }

    /// <summary>
    /// Session tokens: 256 random bits, valid for 60 seconds and for one connection. Only the SHA-256 of a token
    /// is kept, so even a memory dump does not reveal usable tokens. One token per account. Thread safe.
    /// </summary>
    public class SessionTokens
    {
        public const int LifetimeSeconds = 60;
        public const int TokenBytes = 32;

        private readonly object gate = new object();
        private readonly Dictionary<string, LoginTicket> tickets = new Dictionary<string, LoginTicket>();
        private readonly Func<DateTime> clock;

        public SessionTokens(Func<DateTime> clock)
        {
            this.clock = clock;
        }

        public string Issue(long accountId, string username, string ip, bool isAdmin)
        {
            byte[] bytes = new byte[TokenBytes];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }
            string token = ToHex(bytes);
            DateTime now = clock();
            lock (gate)
            {
                RemoveWhere(ticket => ticket.accountId == accountId || ticket.expiresAt <= now);
                tickets.Add(Fingerprint(token), new LoginTicket
                {
                    accountId = accountId, username = username, ip = ip, isAdmin = isAdmin, expiresAt = now.AddSeconds(LifetimeSeconds)
                });
            }
            return token;
        }

        /// <summary>Uses the token up. Null when it is unknown, already used or expired.</summary>
        public LoginTicket Consume(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length != TokenBytes * 2)
            {
                return null;
            }
            string key = Fingerprint(token);
            lock (gate)
            {
                if (!tickets.TryGetValue(key, out LoginTicket ticket))
                {
                    return null;
                }
                tickets.Remove(key);
                return ticket.expiresAt > clock() ? ticket : null;
            }
        }

        /// <summary>Drops unused tokens of a banned account or address.</summary>
        public void Revoke(long accountId, string ip)
        {
            lock (gate)
            {
                RemoveWhere(ticket => ticket.accountId == accountId || (ip != null && ticket.ip == ip));
            }
        }

        private void RemoveWhere(Predicate<LoginTicket> match)
        {
            List<string> old = new List<string>();
            foreach (KeyValuePair<string, LoginTicket> pair in tickets)
            {
                if (match(pair.Value))
                {
                    old.Add(pair.Key);
                }
            }
            for (int i = 0; i < old.Count; i++)
            {
                tickets.Remove(old[i]);
            }
        }

        private static string Fingerprint(string token)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(Encoding.ASCII.GetBytes(token)));
            }
        }

        private static string ToHex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
