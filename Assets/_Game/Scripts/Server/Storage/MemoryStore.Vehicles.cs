using System;
using System.Collections.Generic;
using CityGame.Vehicles;

namespace CityGame.Server
{
    /// <summary>Cars, car keys and items in memory (-nodb and the self-tests), with the same all-or-nothing rules as the database.</summary>
    public sealed partial class MemoryStore
    {
        private readonly Dictionary<long, SavedVehicle> vehicles = new Dictionary<long, SavedVehicle>();
        private readonly Dictionary<long, SavedVehicleKey> vehicleKeys = new Dictionary<long, SavedVehicleKey>();
        private readonly Dictionary<string, SavedItem> items = new Dictionary<string, SavedItem>();

        /// <summary>Self-tests: the next VehicleJob or ItemJob fails after its first step, like a database that breaks halfway.</summary>
        public volatile bool FailNextVehicleJob;

        public SavedVehicles LoadVehicles()
        {
            Ping();
            lock (gate)
            {
                SavedVehicles all = new SavedVehicles();
                foreach (SavedVehicle v in vehicles.Values)
                {
                    all.vehicles.Add(v.Copy());
                }
                all.vehicles.Sort((a, b) => a.id.CompareTo(b.id));
                foreach (SavedVehicleKey k in vehicleKeys.Values)
                {
                    all.keys.Add(new SavedVehicleKey { id = k.id, vehicleId = k.vehicleId, holderAccountId = k.holderAccountId });
                }
                foreach (SavedItem item in items.Values)
                {
                    all.items.Add(new SavedItem { accountId = item.accountId, item = item.item, count = item.count });
                }
                return all;
            }
        }

        /// <summary>Applies a vehicle kind of job and returns how to undo it, or null when the job is not one of them.</summary>
        private Action ApplyVehicleJob(WriteJob job)
        {
            switch (job)
            {
                case VehicleJob car:
                    {
                        long id = car.vehicle.id;
                        vehicles.TryGetValue(id, out SavedVehicle before);
                        foreach (SavedVehicle other in vehicles.Values)
                        {
                            if (other.id != id && other.plate == car.vehicle.plate)
                            {
                                throw new InvalidOperationException("Number plate " + car.vehicle.plate + " is already used.");
                            }
                        }
                        vehicles[id] = car.vehicle.Copy();
                        Action undoCar = () =>
                        {
                            if (before != null)
                            {
                                vehicles[id] = before;
                            }
                            else
                            {
                                vehicles.Remove(id);
                            }
                        };
                        return WithMoney(car.money, undoCar);
                    }
                case VehicleDeleteJob delete:
                    {
                        vehicles.TryGetValue(delete.vehicleId, out SavedVehicle before);
                        List<SavedVehicleKey> removedKeys = new List<SavedVehicleKey>();
                        foreach (SavedVehicleKey k in vehicleKeys.Values)
                        {
                            if (k.vehicleId == delete.vehicleId)
                            {
                                removedKeys.Add(k);
                            }
                        }
                        vehicles.Remove(delete.vehicleId);
                        for (int i = 0; i < removedKeys.Count; i++)
                        {
                            vehicleKeys.Remove(removedKeys[i].id);
                        }
                        return () =>
                        {
                            if (before != null)
                            {
                                vehicles[before.id] = before;
                            }
                            for (int i = 0; i < removedKeys.Count; i++)
                            {
                                vehicleKeys[removedKeys[i].id] = removedKeys[i];
                            }
                        };
                    }
                case VehicleKeyJob key:
                    {
                        vehicleKeys.TryGetValue(key.key.id, out SavedVehicleKey before);
                        if (key.delete)
                        {
                            vehicleKeys.Remove(key.key.id);
                        }
                        else if (key.key.holderAccountId > 0)
                        {
                            if (!vehicles.ContainsKey(key.key.vehicleId))
                            {
                                throw new InvalidOperationException("A key for a car that is not stored.");
                            }
                            vehicleKeys[key.key.id] = new SavedVehicleKey { id = key.key.id, vehicleId = key.key.vehicleId, holderAccountId = key.key.holderAccountId };
                        }
                        return () =>
                        {
                            if (before != null)
                            {
                                vehicleKeys[before.id] = before;
                            }
                            else
                            {
                                vehicleKeys.Remove(key.key.id);
                            }
                        };
                    }
                case ItemJob item:
                    {
                        string slot = item.item.accountId + "/" + item.item.item;
                        items.TryGetValue(slot, out SavedItem before);
                        if (item.item.count > 0)
                        {
                            items[slot] = new SavedItem { accountId = item.item.accountId, item = item.item.item, count = item.item.count };
                        }
                        else
                        {
                            items.Remove(slot);
                        }
                        Action undoItem = () =>
                        {
                            if (before != null)
                            {
                                items[slot] = before;
                            }
                            else
                            {
                                items.Remove(slot);
                            }
                        };
                        return WithMoney(item.money, undoItem);
                    }
                default:
                    return null;
            }
        }

        /// <summary>Moves the bundled money after the first step; on failure the first step is undone before the error goes on.</summary>
        private Action WithMoney(MoneyJob money, Action undoFirst)
        {
            if (FailNextVehicleJob)
            {
                FailNextVehicleJob = false;
                undoFirst();
                throw new InvalidOperationException("Test: the store broke in the middle of a vehicle change.");
            }
            if (money == null)
            {
                return undoFirst;
            }
            try
            {
                ApplyJob(money);
            }
            catch (Exception)
            {
                undoFirst();
                throw;
            }
            return () =>
            {
                UndoMoney(money);
                undoFirst();
            };
        }
    }
}
