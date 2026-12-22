using System;
using CityGame.Economy;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What the car trade and the driving school need from the car service: bought or lent, a new owner, energy into a car, a driving test.</summary>
    public sealed partial class VehicleService
    {
        /// <summary>Was this car bought (and not lent by the test lot)? Set by the car trade.</summary>
        public static Func<VehicleEntry, bool> BoughtRule { get; set; }

        /// <summary>Is a driving test going on in this car? Then only the one with its key gets in, behind the wheel. Set by the driving school.</summary>
        public static Func<VehicleEntry, bool> TestCar { get; set; }

        /// <summary>A car hit somebody who was walking (the car, km/h).</summary>
        public static event Action<VehicleEntry, float> HitSomebody;

        public static bool IsBought(VehicleEntry entry)
        {
            return BoughtRule != null && BoughtRule(entry);
        }

        /// <summary>Cars of the test lot that somebody has.</summary>
        private int CountLent(long ownerId)
        {
            int n = 0;
            foreach (VehicleEntry entry in byId.Values)
            {
                n += entry.saved.ownerAccountId == ownerId && !IsBought(entry) ? 1 : 0;
            }
            return n;
        }

        /// <summary>The car, its plate and its key go to somebody else.</summary>
        public void Transfer(VehicleEntry entry, long owner, string citizen)
        {
            long before = entry.saved.ownerAccountId;
            entry.saved.ownerAccountId = owner;
            entry.saved.ownerCitizen = citizen ?? string.Empty;
            entry.saved.autoUnlock = false;
            GiveKey(entry.saved.id, owner);
            Save(entry);
            RaiseOwnedChanged(before);
            RaiseOwnedChanged(owner);
        }

        /// <summary>How much still goes into the tank or the battery.</summary>
        public static float Room(VehicleEntry entry, bool charger)
        {
            VehicleModelConfig model = VehicleConfigStore.Current.Model(entry.modelIndex);
            return Mathf.Max(0f, charger ? model.battery_kwh - entry.saved.charge : model.fuel_litres - entry.saved.fuel);
        }

        /// <summary>Litres or kWh that were paid go into the car, and it is stored.</summary>
        public void Fill(VehicleEntry entry, bool charger, float amount)
        {
            float room = Room(entry, charger);
            if (charger)
            {
                entry.saved.charge += Mathf.Min(amount, room);
            }
            else
            {
                entry.saved.fuel += Mathf.Min(amount, room);
            }
            AfterRepair(entry);
            Save(entry);
        }

        /// <summary>Where a car stands now, also one that is not in the world yet.</summary>
        public static Vector3 PlaceOf(VehicleEntry entry)
        {
            return entry.net != null ? entry.net.transform.position : new Vector3(entry.saved.x, entry.saved.y, entry.saved.z);
        }
    }
}
