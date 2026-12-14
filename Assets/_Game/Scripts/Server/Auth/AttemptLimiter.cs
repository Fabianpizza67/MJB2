using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>
    /// Counts failed attempts per key (an address or a username). The first few are free; after that every
    /// failure blocks the key for longer: 15 s, 30 s, 1 min ... up to 15 minutes. A key is forgotten after
    /// half an hour without failures. Thread safe.
    /// </summary>
    public class AttemptLimiter
    {
        public const int FirstBlockSeconds = 15;
        public const int MaxBlockSeconds = 15 * 60;
        private const int ForgetSeconds = 30 * 60;
        private const int PruneAbove = 5000;

        private class Entry
        {
            public int failures;
            public DateTime blockedUntil;
            public DateTime lastFailure;
        }

        private readonly object gate = new object();
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private readonly int freeAttempts;
        private readonly Func<DateTime> clock;

        public AttemptLimiter(int freeAttempts, Func<DateTime> clock)
        {
            this.freeAttempts = freeAttempts;
            this.clock = clock;
        }

        /// <summary>
        /// Starts an attempt: returns 0 and counts it as failed up front (so parallel guesses all count), or
        /// returns the seconds to wait. Call <see cref="Undo"/> or <see cref="Reset"/> when it was no failure.
        /// </summary>
        public int Begin(string key)
        {
            DateTime now = clock();
            lock (gate)
            {
                if (!entries.TryGetValue(key, out Entry entry))
                {
                    Prune(now);
                    entry = new Entry();
                    entries.Add(key, entry);
                }
                if (entry.blockedUntil > now)
                {
                    return (int)Math.Ceiling((entry.blockedUntil - now).TotalSeconds);
                }
                if ((now - entry.lastFailure).TotalSeconds > ForgetSeconds)
                {
                    entry.failures = 0;
                }
                entry.failures++;
                entry.lastFailure = now;
                if (entry.failures >= freeAttempts)
                {
                    int doublings = Math.Min(entry.failures - freeAttempts, 10);
                    entry.blockedUntil = now.AddSeconds(Math.Min(MaxBlockSeconds, FirstBlockSeconds << doublings));
                }
                return 0;
            }
        }

        /// <summary>The attempt was fine after all: takes back this one, earlier failures stay.</summary>
        public void Undo(string key)
        {
            lock (gate)
            {
                if (entries.TryGetValue(key, out Entry entry))
                {
                    entry.failures = Math.Max(0, entry.failures - 1);
                    entry.blockedUntil = DateTime.MinValue;
                }
            }
        }

        /// <summary>Forgets everything about the key (correct password given).</summary>
        public void Reset(string key)
        {
            lock (gate)
            {
                entries.Remove(key);
            }
        }

        private void Prune(DateTime now)
        {
            if (entries.Count < PruneAbove)
            {
                return;
            }
            List<string> old = new List<string>();
            foreach (KeyValuePair<string, Entry> pair in entries)
            {
                if ((now - pair.Value.lastFailure).TotalSeconds > ForgetSeconds)
                {
                    old.Add(pair.Key);
                }
            }
            for (int i = 0; i < old.Count; i++)
            {
                entries.Remove(old[i]);
            }
        }
    }
}
