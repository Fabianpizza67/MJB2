#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Economy;
using CityGame.Life;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>The online server's store for items, jobs, fines and so on: every change with its money is one job.</summary>
    public sealed class LifeSaver : ILifePersistence
    {
        private readonly WriteQueue queue;

        public LifeSaver(WriteQueue queue)
        {
            this.queue = queue;
        }

        public void Store(LifeChange change)
        {
            LifeJob job = new LifeJob { change = change };
            for (int i = 0; i < change.money.Count; i++)
            {
                MoneyMove m = change.money[i];
                job.money.Add(new MoneyJob { from = m.from, fromKind = m.fromKind, to = m.to, toKind = m.toKind, amountCents = m.amountCents, reason = m.reason, at = job.at });
            }
            queue.Add(job);
        }

        public void LogAdmin(string by, string action)
        {
            queue.Add(new AdminLogJob { admin = by, action = action });
        }
    }
}
#endif
