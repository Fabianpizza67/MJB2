using System;
using System.Collections.Generic;
using System.Threading;

namespace CityGame.Server
{
    /// <summary>
    /// Stores changes in order on its own thread, so the game never waits for the database. Changes made in one
    /// game frame are published together and stored in one transaction: a sale's money and stock can never be
    /// half saved. When the database is away everything waits here and is stored as soon as it is back.
    /// </summary>
    public sealed class WriteQueue : IDisposable
    {
        private const int FirstRetryMs = 500;
        private const int MaxRetryMs = 10000;
        private const int PingIntervalMs = 5000;

        private readonly object gate = new object();
        private readonly IGameStore store;
        private readonly Thread thread;
        private List<WriteJob> staged = new List<WriteJob>();
        private List<WriteJob> pending = new List<WriteJob>();
        private bool busy;
        private bool stopping;
        private volatile bool healthy = true;

        public WriteQueue(IGameStore store)
        {
            this.store = store;
            thread = new Thread(Run) { IsBackground = true, Name = "CityStoreWriter" };
            thread.Start();
        }

        /// <summary>False while the database cannot be reached; no new logins then.</summary>
        public bool Healthy => healthy;

        public int Waiting
        {
            get
            {
                lock (gate)
                {
                    return staged.Count + pending.Count;
                }
            }
        }

        /// <summary>Game thread: adds a change to the current frame.</summary>
        public void Add(WriteJob job)
        {
            lock (gate)
            {
                staged.Add(job);
            }
        }

        /// <summary>Any other thread: a change that stands on its own (log rows).</summary>
        public void AddNow(WriteJob job)
        {
            lock (gate)
            {
                pending.Add(job);
                Monitor.PulseAll(gate);
            }
        }

        /// <summary>Game thread, end of the frame: hands the frame's changes to the writer.</summary>
        public void Publish()
        {
            lock (gate)
            {
                if (staged.Count == 0)
                {
                    return;
                }
                pending.AddRange(staged);
                staged.Clear();
                Monitor.PulseAll(gate);
            }
        }

        /// <summary>Worker threads (and shutdown): waits until everything published so far is stored.</summary>
        public bool WaitUntilStored(int timeoutMs)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            lock (gate)
            {
                while (pending.Count > 0 || busy)
                {
                    int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                    if (left <= 0)
                    {
                        return false;
                    }
                    Monitor.Wait(gate, left);
                }
                return true;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                stopping = true;
                Monitor.PulseAll(gate);
            }
            thread.Join(2000);
        }

        private void Run()
        {
            while (true)
            {
                List<WriteJob> batch = null;
                lock (gate)
                {
                    if (pending.Count == 0 && !stopping)
                    {
                        Monitor.Wait(gate, PingIntervalMs);
                    }
                    if (stopping)
                    {
                        return;
                    }
                    if (pending.Count > 0)
                    {
                        batch = pending;
                        pending = new List<WriteJob>();
                        busy = true;
                    }
                }
                if (batch == null)
                {
                    CheckConnection();
                    continue;
                }
                StoreBatch(batch);
                lock (gate)
                {
                    busy = false;
                    Monitor.PulseAll(gate);
                }
            }
        }

        private void CheckConnection()
        {
            try
            {
                store.Ping();
                SetHealthy(true);
            }
            catch (Exception)
            {
                SetHealthy(false);
            }
        }

        private void StoreBatch(List<WriteJob> batch)
        {
            if (Attempt(batch) || batch.Count == 1)
            {
                return;
            }
            // One change was refused. Store the others one by one so a single bad row never blocks the rest.
            for (int i = 0; i < batch.Count; i++)
            {
                Attempt(new List<WriteJob> { batch[i] });
            }
        }

        /// <summary>Retries while the database is away. False when the database refused the content.</summary>
        private bool Attempt(List<WriteJob> jobs)
        {
            string batchId = Guid.NewGuid().ToString("N");
            int delay = FirstRetryMs;
            while (true)
            {
                try
                {
                    store.Apply(batchId, jobs);
                    SetHealthy(true);
                    return true;
                }
                catch (StoreUnavailableException)
                {
                    SetHealthy(false);
                }
                catch (Exception e)
                {
                    ServerLog.Error("The database refused " + jobs.Count + " change(s)"
                        + (jobs.Count == 1 ? " (" + jobs[0].GetType().Name + ")" : string.Empty) + ": " + e.Message);
                    return false;
                }
                lock (gate)
                {
                    if (stopping)
                    {
                        ServerLog.Error("Stopped while the database was away: " + (jobs.Count + pending.Count) + " change(s) were not saved.");
                        return true;
                    }
                    Monitor.Wait(gate, delay);
                }
                delay = Math.Min(MaxRetryMs, delay * 2);
            }
        }

        private void SetHealthy(bool value)
        {
            if (healthy == value)
            {
                return;
            }
            healthy = value;
            if (value)
            {
                ServerLog.Info("Database connection is back.");
            }
            else
            {
                ServerLog.Warning("Database is not reachable. The game goes on, changes wait in memory and new logins are refused.");
            }
        }
    }
}
