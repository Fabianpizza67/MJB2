#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Economy;
using CityGame.Server;
using CityGame.Vehicles;

namespace CityGame.Network.Server
{
    /// <summary>The online server's car persistence: every change becomes one job in the current frame's write.</summary>
    public sealed class VehicleSaver : IVehiclePersistence
    {
        private readonly WriteQueue queue;

        public VehicleSaver(WriteQueue queue)
        {
            this.queue = queue;
        }

        public void SaveVehicle(SavedVehicle vehicle, MoneyMove money)
        {
            VehicleJob job = new VehicleJob { vehicle = vehicle };
            job.money = ToMoney(money, job);
            queue.Add(job);
        }

        public void DeleteVehicle(long vehicleId)
        {
            queue.Add(new VehicleDeleteJob { vehicleId = vehicleId });
        }

        public void SaveKey(SavedVehicleKey key, bool delete)
        {
            queue.Add(new VehicleKeyJob
            {
                key = new SavedVehicleKey { id = key.id, vehicleId = key.vehicleId, holderAccountId = key.holderAccountId }, delete = delete
            });
        }

        public void SaveItem(SavedItem item, MoneyMove money)
        {
            ItemJob job = new ItemJob { item = new SavedItem { accountId = item.accountId, item = item.item, count = item.count } };
            job.money = ToMoney(money, job);
            queue.Add(job);
        }

        public void LogAdmin(string by, string action)
        {
            queue.Add(new AdminLogJob { admin = by, action = action });
        }

        private static MoneyJob ToMoney(MoneyMove money, WriteJob owner)
        {
            if (money == null)
            {
                return null;
            }
            return new MoneyJob
            {
                from = money.from, fromKind = money.fromKind, to = money.to, toKind = money.toKind, amountCents = money.amountCents,
                reason = money.reason, at = owner.at
            };
        }
    }
}
#endif
