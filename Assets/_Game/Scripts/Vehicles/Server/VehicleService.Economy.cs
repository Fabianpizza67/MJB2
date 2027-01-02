using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Everything that costs money: fuel and charging at the stations, repairs at the garage, repair kits. Money and what it buys are one
    /// unit: the wallet moves the money in memory with TryTransferBundled and the move is stored together with the car or the item, so a
    /// crash in between never loses one half. Prices come from vehicles.config.json and are always decided here, never by a client.
    /// </summary>
    public sealed partial class VehicleService
    {
        public const string RepairKitItem = "repair_kit";
        public const float StationReach = 9f;

        private readonly Dictionary<long, int> repairKits = new Dictionary<long, int>();

        private void LoadItems(List<SavedItem> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].item == RepairKitItem && items[i].count > 0)
                {
                    repairKits[items[i].accountId] = items[i].count;
                }
            }
        }

        /// <summary>The kits somebody has: those in the pockets, and those from before there were pockets that did not fit yet.</summary>
        public int RepairKits(long accountId)
        {
            return OldRepairKits(accountId) + (LifeWorld.Exists ? LifeWorld.Current.Items.PackOf(accountId).Count(Items.RepairKit) : 0);
        }

        /// <summary>The number from before the pockets existed.</summary>
        public int OldRepairKits(long accountId)
        {
            return repairKits.TryGetValue(accountId, out int n) ? n : 0;
        }

        public void SetOldRepairKits(long accountId, int count)
        {
            repairKits[accountId] = count;
            StoreKits(accountId, count, null);
        }

        /// <summary>The car a player stands next to (the driver's car first when seated), for stations and the garage.</summary>
        public VehicleEntry NearestCar(ulong clientId, Vector3 point, float reach)
        {
            if (SeatOf(clientId, out VehicleEntry inside) >= 0)
            {
                return inside;
            }
            VehicleEntry best = null;
            float bestDistance = reach * reach;
            foreach (VehicleEntry entry in byNetwork.Values)
            {
                if (entry.net == null || !entry.net.IsSpawned)
                {
                    continue;
                }
                float d = (entry.net.transform.position - point).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = entry;
                }
            }
            return best;
        }

        /// <summary>The car somebody stands beside, measured to its sides and not to its middle: the back of a truck is as near as its door.</summary>
        public VehicleEntry CarBeside(ulong clientId, Vector3 feet, float reach)
        {
            if (SeatOf(clientId, out VehicleEntry inside) >= 0)
            {
                return inside;
            }
            VehicleEntry best = null;
            float least = reach;
            foreach (VehicleEntry entry in byNetwork.Values)
            {
                if (entry.net == null || !entry.net.IsSpawned)
                {
                    continue;
                }
                VehicleModelConfig model = VehicleConfigStore.Current.Model(entry.modelIndex);
                float d = Beside(entry.net.transform.InverseTransformPoint(feet), model.width * 0.5f, model.length * 0.5f);
                if (d < least)
                {
                    least = d;
                    best = entry;
                }
            }
            return best;
        }

        /// <summary>Metres from a point to the side of a car, in its own space, seen from above. 0 inside. Far away when it is on another floor.</summary>
        public static float Beside(Vector3 local, float halfWidth, float halfLength)
        {
            float x = Mathf.Max(0f, Mathf.Abs(local.x) - halfWidth);
            float z = Mathf.Max(0f, Mathf.Abs(local.z) - halfLength);
            return Mathf.Abs(local.y) > 3f ? float.MaxValue : Mathf.Sqrt(x * x + z * z);
        }

        /// <summary>Pays for a full tank (petrol station) or a full battery (charger). Returns what to tell the player.</summary>
        public string TryRefill(ulong clientId, VehicleEntry entry, bool charger)
        {
            VehicleModelConfig model = VehicleConfigStore.Current.Model(entry.modelIndex);
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            SavedVehicle v = entry.saved;
            if (charger && !model.UsesBattery)
            {
                return "This car cannot be charged. Use a petrol station.";
            }
            if (!charger && !model.UsesFuel)
            {
                return "This car is electric. Use a charger.";
            }
            if (entry.net != null && entry.net.Authority.State.SpeedKmh > 3f)
            {
                return "Stop the car first.";
            }
            float missing = charger ? model.battery_kwh - v.charge : model.fuel_litres - v.fuel;
            if (missing < 0.05f)
            {
                return charger ? "The battery is already full." : "The tank is already full.";
            }
            long cost = Mathf.CeilToInt(missing * (charger ? prices.charge_cents_per_kwh : prices.fuel_cents_per_litre));
            string reason = (charger ? "charging " : "fuel ") + v.plate + " (" + missing.ToString("0.0") + (charger ? " kWh)" : " L)");
            if (!Pay(clientId, cost, reason, out MoneyMove move))
            {
                return "Not enough money: that costs " + Money(cost) + ".";
            }
            if (charger)
            {
                v.charge = model.battery_kwh;
            }
            else
            {
                v.fuel = model.fuel_litres;
            }
            Save(entry, move);
            Log(NameOf(clientId) + " paid " + Money(cost) + " for " + reason + ".");
            return (charger ? "Charged " : "Filled up ") + v.plate + " for " + Money(cost) + ".";
        }

        /// <summary>The garage repairs everything (nothing is ever beyond repair).</summary>
        public long RepairCost(VehicleEntry entry)
        {
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            int missing = VehicleParts.Missing(entry.saved.damage);
            long damage = missing <= 0 ? 0 : System.Math.Max(prices.repair_min_cents, (long)missing * prices.repair_cents_per_point);
            return damage + PartsCost(entry.saved.missingParts) + (entry.saved.engineBroken ? prices.engine_repair_cents : 0);
        }

        public string TryGarageRepair(ulong clientId, VehicleEntry entry)
        {
            return Repair(clientId, entry, 0, false);
        }

        /// <summary>The garage in town: the damage and a fixed amount for the work.</summary>
        public string TryGarageRepair(ulong clientId, VehicleEntry entry, long callout)
        {
            return Repair(clientId, entry, callout, false);
        }

        /// <summary>Repairs everything. <paramref name="extra"/>: what it costs on top (a mechanic who has to come).</summary>
        private string Repair(ulong clientId, VehicleEntry entry, long extra, bool comes)
        {
            long cost = RepairCost(entry);
            bool engine = entry.saved.engineBroken;
            string parts = PartNames(entry.saved.missingParts);
            if (cost <= 0 && parts.Length == 0 && !engine)
            {
                return "Nothing to repair on " + entry.saved.plate + ".";
            }
            cost += extra;
            if (!Pay(clientId, cost, "garage repair " + entry.saved.plate, out MoneyMove move))
            {
                return "Not enough money: the repair costs " + Money(cost) + ".";
            }
            entry.saved.damage = VehicleParts.Full();
            entry.saved.engineBroken = false;
            SetMissing(entry, 0);
            AfterRepair(entry);
            Save(entry, move);
            Log(NameOf(clientId) + " paid " + Money(cost) + " to repair " + entry.saved.plate + ".");
            return (comes ? "A mechanic repaired " : "Repaired ") + entry.saved.plate + " for " + Money(cost) + (parts.Length > 0 ? ", with a new " + parts : string.Empty) + ".";
        }

        public string TryBuyRepairKit(ulong clientId)
        {
            long ownerId = OwnerIdOf(clientId);
            long cost = VehicleConfigStore.Current.economy.repair_kit_cents;
            if (LifeWorld.Exists && LifeWorld.Current.Items.PackOf(ownerId).Room(Items.Find(Items.RepairKit)) < 1)
            {
                return "Your pockets are full.";
            }
            if (!Pay(clientId, cost, "repair kit", out MoneyMove move))
            {
                return "Not enough money: a repair kit costs " + Money(cost) + ".";
            }
            if (LifeWorld.Exists)
            {
                LifeChange change = new LifeChange();
                change.money.Add(move);
                LifeWorld.Current.Items.Give(ownerId, Items.RepairKit, 1, change);
                LifeWorld.Current.Items.Done(ownerId, change);
                return "Bought a repair kit for " + Money(cost) + ". You have " + RepairKits(ownerId) + ".";
            }
            int count = RepairKits(ownerId) + 1;
            repairKits[ownerId] = count;
            StoreKits(ownerId, count, move);
            return "Bought a repair kit for " + Money(cost) + ". You have " + count + ".";
        }

        /// <summary>A kit puts back up to repair_kit_restore points on every damaged part (enough to drive to a garage).</summary>
        public string TryUseRepairKit(ulong clientId, VehicleEntry entry)
        {
            long ownerId = OwnerIdOf(clientId);
            int kits = RepairKits(ownerId);
            if (kits <= 0)
            {
                return "You have no repair kit. The garage sells them.";
            }
            string gone = PartNames(entry.saved.missingParts);
            if (VehicleParts.Missing(entry.saved.damage) <= 0)
            {
                if (gone.Length > 0)
                {
                    return "A repair kit cannot replace missing parts (" + gone + "). Go to the garage.";
                }
                if (entry.saved.engineBroken)
                {
                    return "A repair kit cannot fix a broken engine. Ask the garage.";
                }
                return "Nothing to repair on " + entry.saved.plate + ".";
            }
            if (entry.net != null && entry.net.Authority.State.SpeedKmh > 3f)
            {
                return "Stop the car first.";
            }
            int restore = VehicleConfigStore.Current.economy.repair_kit_restore;
            byte[] parts = entry.saved.damage;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = (byte)Mathf.Min(100, parts[i] + restore);
            }
            int old = OldRepairKits(ownerId);
            if (old > 0)
            {
                SetOldRepairKits(ownerId, old - 1);
            }
            else
            {
                LifeChange change = new LifeChange();
                LifeWorld.Current.Items.PackOf(ownerId).Take(Items.RepairKit, 1, change);
                LifeWorld.Current.Items.Done(ownerId, change);
            }
            AfterRepair(entry);
            Save(entry);
            return "Used a repair kit on " + entry.saved.plate + ". " + (kits - 1) + " left." + (gone.Length > 0 ? " The garage can replace the missing parts." : string.Empty)
                + (entry.saved.engineBroken ? " The broken engine needs the garage." : string.Empty);
        }

        private void StoreKits(long ownerId, int count, MoneyMove move)
        {
            if (count <= 0)
            {
                repairKits.Remove(ownerId);
            }
            if (ownerId > 0)
            {
                persistence?.SaveItem(new SavedItem { accountId = ownerId, item = RepairKitItem, count = count }, move);
            }
        }

        /// <summary>An old used car: every part has this health.</summary>
        public void MakeOld(VehicleEntry entry, int health)
        {
            for (int i = 0; i < entry.saved.damage.Length; i++)
            {
                entry.saved.damage[i] = (byte)Mathf.Clamp(health, 1, 100);
            }
            entry.saved.tyreFront = Mathf.Clamp(health, 1, 100);
            entry.saved.tyreRear = entry.saved.tyreFront;
            AfterRepair(entry);
            Save(entry);
        }

        private void AfterRepair(VehicleEntry entry)
        {
            entry.dirty = true;
            if (entry.net != null)
            {
                entry.net.ServerSetStatus(StatusOf(entry, entry.net.Status.level));
            }
        }

        /// <summary>Pays from the bank when it has enough, otherwise in cash; the move is stored with what it bought.</summary>
        private static bool Pay(ulong clientId, long cents, string reason, out MoneyMove move)
        {
            move = null;
            if (cents <= 0)
            {
                return true;
            }
            CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            string account = character != null && !string.IsNullOrEmpty(character.wallet) ? character.wallet : Wallets.PlayerAccount(clientId);
            IWalletService wallet = Wallets.Service;
            MoneyKind kind = wallet.GetBank(account) >= cents ? MoneyKind.Bank : MoneyKind.Cash;
            MoneyMove bundled = null;
            bool paid = wallet.TryTransferBundled(account, kind, WalletAccounts.External, MoneyKind.Bank, cents, reason, m => bundled = m);
            move = bundled;
            return paid;
        }

        private static string Money(long cents)
        {
            return CityGame.Economy.Money.Format(cents);
        }
    }
}
