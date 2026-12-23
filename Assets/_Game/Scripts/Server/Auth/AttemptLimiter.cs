using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>
    /// Counts failed attempts per key (an address or a username). The first few are free; after that every
    /// failure blocks the key for longer: 15 s, 30 s, 1 min ... up to 15 minutes. A key is forgotten after
    /// half an hour without failures. With a <see cref="Window"/> it is stricter: so many failures within a time, then one long block.
    /// Thread safe.
    /// </summary>
    public class AttemptLimiter
    {
        public const int FirstBlockSeconds = 15;
        public const int MaxBlockSeconds = 15 * 60;
        private const int ForgetSeconds = 30 * 60;
        private const int PruneAbove = 5000;

        /// <summary>"At most this many failures in this time, then blocked for so long."</summary>
        public struct Window
        {
            public int tries;
            public int windowSeconds;
            public int blockSeconds;
        }

        private class Entry
        {
            public DateTime firstFailure;
            public int failures;
            public DateTime blockedUntil;
            public DateTime lastFailure;
        }

        private readonly object gate = new object();
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private readonly int freeAttempts;
        private readonly Func<DateTime> clock;
        private readonly Func<Window> window;

        public AttemptLimiter(int freeAttempts, Func<DateTime> clock)
        {
            this.freeAttempts = freeAttempts;
            this.clock = clock;
        }

        /// <summary>The numbers are asked for at every attempt, so they can change while the server runs.</summary>
        public AttemptLimiter(Func<Window> window, Func<DateTime> clock)
        {
            this.window = window;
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
                if (window != null)
                {
                    CountInWindow(entry, now);
                    return 0;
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

        private void CountInWindow(Entry entry, DateTime now)
        {
            Window rule = window();
            bool blockIsOver = entry.blockedUntil != DateTime.MinValue;
            if (entry.failures == 0 || blockIsOver || (now - entry.firstFailure).TotalSeconds >= rule.windowSeconds)
            {
                entry.failures = 0;
                entry.firstFailure = now;
                entry.blockedUntil = DateTime.MinValue;
            }
            entry.failures++;
            entry.lastFailure = now;
            if (entry.failures >= rule.tries)
            {
                entry.blockedUntil = now.AddSeconds(rule.blockSeconds);
            }
        }

        /// <summary>How many failures count for this key now.</summary>
        public int Failures(string key)
        {
            lock (gate)
            {
                return entries.TryGetValue(key, out Entry entry) ? entry.failures : 0;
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
                    // With a window, a good attempt may not lift a block that the bad ones next to it have earned.
                    if (window == null || entry.failures < window().tries)
                    {
                        entry.blockedUntil = DateTime.MinValue;
                    }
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

        /// <summary>Forgets every key.</summary>
        public void Clear()
        {
            lock (gate)
            {
                entries.Clear();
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
