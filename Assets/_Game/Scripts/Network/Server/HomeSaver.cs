#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Economy;
using CityGame.Homes;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>The online server's store for apartments and keys: every change, with what was paid for it, is one job.</summary>
    public sealed class HomeSaver : IHomePersistence
    {
        private readonly WriteQueue queue;

        public HomeSaver(WriteQueue queue)
        {
            this.queue = queue;
        }

        public void Store(HomeChange change)
        {
            HomeJob job = new HomeJob { change = change };
            MoneyMove money = change.money;
            if (money != null)
            {
                job.money = new MoneyJob
                {
                    from = money.from, fromKind = money.fromKind, to = money.to, toKind = money.toKind, amountCents = money.amountCents, reason = money.reason, at = job.at
                };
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
