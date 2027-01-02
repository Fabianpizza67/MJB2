using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Cars in a real store, run on the -nodb store and on the MariaDB test copy: a car, its key and a repair kit come back from a
    /// fresh store object (as after a restart), a parked car comes back where it was last saved after a crash, the pump, garage and
    /// kit payments are stored with what they bought, and a refused car save also refuses its payment.
    /// Every account, plate and car id is new, so it also runs on a copy of real data; the test cars are removed afterwards.
    /// </summary>
    public static class SelfTestsVehicleStore
    {
        private const string Kit = VehicleService.RepairKitItem;

        public static void RunOn(IGameStore store, Func<IGameStore> reopen, string prefix)
        {
            WriteQueue queue = new WriteQueue(store);
            List<long> made = new List<long>();
            VehicleSaver saver = new VehicleSaver(queue);
            try
            {
                System.Random random = new System.Random(Environment.TickCount);
                HashSet<string> used = new HashSet<string>();
                long nextId = 0;
                foreach (SavedVehicle existing in store.LoadVehicles().vehicles)
                {
                    used.Add(existing.plate);
                    nextId = Math.Max(nextId, existing.id);
                }
                nextId = Math.Max(nextId, 900000000L) + 1 + random.Next(1000);
                string unique = Guid.NewGuid().ToString("N").Substring(0, 6);
                long owner = Account(store, "Vcar" + unique);
                long other = Account(store, "Vkey" + unique);
                SelfTests.Check(owner > 0 && other > 0, prefix + "cars: test accounts made");

                // Saving and loading, with the key and a repair kit.
                SavedVehicle car = Car(nextId, owner, VehiclePlates.Next(random, used));
                used.Add(car.plate);
                made.Add(car.id);
                saver.SaveVehicle(car, null);
                saver.SaveKey(new SavedVehicleKey { id = car.id, vehicleId = car.id, holderAccountId = other }, false);
                saver.SaveItem(new SavedItem { accountId = owner, item = Kit, count = 2 }, null);
                Flush(queue);
                car.fuel = 33f;
                car.damage[VehicleParts.Front] = 40;
                car.x = 120.5f;
                car.yaw = 271f;
                car.missingParts = 0x21;
                car.autoUnlock = true;
                car.interior = "1,4,2,1,6,7,1";
                car.engineBroken = true;
                car.tyreFront = 62.5f;
                car.tyreRear = 17.25f;
                saver.SaveVehicle(car.Copy(), null);
                Flush(queue);
                SavedVehicles loaded = reopen().LoadVehicles();
                SavedVehicle back = Find(loaded, car.id);
                SelfTests.Check(back != null && back.plate == car.plate && back.model == car.model && back.paint == car.paint && back.ownerAccountId == owner
                    && back.ownerCitizen == car.ownerCitizen && Mathf.Approximately(back.fuel, 33f) && back.damage[VehicleParts.Front] == 40
                    && Mathf.Abs(back.x - 120.5f) < 0.01f && Mathf.Abs(back.yaw - 271f) < 0.1f
                    && back.missingParts == 0x21 && back.autoUnlock && back.interior == "1,4,2,1,6,7,1" && back.engineBroken
                    && back.tyreFront == 62.5f && back.tyreRear == 17.25f,
                    prefix + "cars: a car comes back from a fresh store with its place, fuel, damage, missing parts, auto-unlock, interior, broken engine, tyres, paint and owner");
                SelfTests.Check(KeyHolder(loaded, car.id) == other, prefix + "cars: the key comes back with its holder");
                SelfTests.Check(Items(loaded, owner) == 2, prefix + "cars: repair kits come back as an item of the account");

                // A crash: the last change was never handed to the database. The car comes back where it was last saved.
                car.x = 500f;
                saver.SaveVehicle(car.Copy(), null);
                queue.Dispose();
                queue = null;
                SavedVehicle afterCrash = Find(reopen().LoadVehicles(), car.id);
                SelfTests.Check(afterCrash != null && Mathf.Abs(afterCrash.x - 120.5f) < 0.01f && Mathf.Approximately(afterCrash.fuel, 33f),
                    prefix + "crash: a parked car comes back at the place it was last saved");
                car.x = 120.5f;
                queue = new WriteQueue(store);
                saver = new VehicleSaver(queue);

                // Pump, garage and a bought kit: the money is stored with the fuel, the repair and the kit.
                string account = WalletAccounts.ForAccount(owner);
                DbWalletService wallet = new DbWalletService(queue);
                StoredPlayer start = store.LoadPlayer(owner);
                wallet.Load(account, start.cashCents, start.bankCents);
                wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, account, MoneyKind.Bank, 50000, "test money");
                Flush(queue);
                long bankBefore = reopen().LoadPlayer(owner).bankCents;
                car.fuel = 60f;
                bool fuelPaid = wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 6000, "fuel " + car.plate,
                    move => saver.SaveVehicle(car.Copy(), move));
                car.damage = VehicleParts.Full();
                bool repairPaid = wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 12000, "garage repair " + car.plate,
                    move => saver.SaveVehicle(car.Copy(), move));
                bool kitPaid = wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 2500, "repair kit",
                    move => saver.SaveItem(new SavedItem { accountId = owner, item = Kit, count = 3 }, move));
                Flush(queue);
                IGameStore fresh = reopen();
                SavedVehicles paid = fresh.LoadVehicles();
                SavedVehicle repaired = Find(paid, car.id);
                SelfTests.Check(fuelPaid && repairPaid && kitPaid && fresh.LoadPlayer(owner).bankCents == bankBefore - 20500,
                    prefix + "wallet: pump, garage and kit payments are stored (" + (bankBefore - fresh.LoadPlayer(owner).bankCents) + " cents)");
                SelfTests.Check(repaired != null && Mathf.Approximately(repaired.fuel, 60f) && VehicleParts.Missing(repaired.damage) == 0 && Items(paid, owner) == 3,
                    prefix + "wallet: the fuel, the repair and the kit are stored with their payments");

                // A refused car save (its plate is taken by another car) also refuses the payment bundled with it.
                SavedVehicle clash = Car(nextId + 1, owner, car.plate);
                made.Add(clash.id);
                ServerLog.ExpectErrors = true;
                bool clashPaid;
                try
                {
                    clashPaid = wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 6000, "fuel clash",
                        move => saver.SaveVehicle(clash, move));
                    Flush(queue);
                }
                finally
                {
                    ServerLog.ExpectErrors = false;
                }
                IGameStore afterClash = reopen();
                SelfTests.Check(clashPaid && afterClash.LoadPlayer(owner).bankCents == bankBefore - 20500 && Find(afterClash.LoadVehicles(), clash.id) == null,
                    prefix + "atomic: a car save the database refuses stores neither the car nor its payment");

                // Removing a car removes its key.
                saver.DeleteVehicle(car.id);
                Flush(queue);
                made.Remove(car.id);
                SavedVehicles gone = reopen().LoadVehicles();
                SelfTests.Check(Find(gone, car.id) == null && KeyHolder(gone, car.id) == 0, prefix + "cars: removing a car removes its key");
            }
            finally
            {
                if (queue == null)
                {
                    queue = new WriteQueue(store);
                    saver = new VehicleSaver(queue);
                }
                for (int i = 0; i < made.Count; i++)
                {
                    saver.DeleteVehicle(made[i]);
                }
                ServerLog.ExpectErrors = true;
                try
                {
                    queue.Publish();
                    queue.WaitUntilStored(10000);
                }
                finally
                {
                    ServerLog.ExpectErrors = false;
                    queue.Dispose();
                }
            }
        }

        private static SavedVehicle Car(long id, long owner, string plate)
        {
            return new SavedVehicle
            {
                id = id, ownerAccountId = owner, ownerCitizen = "987654321", model = "lindro_sedan", plate = plate, paint = 5,
                x = 1f, y = 2f, z = 3f, yaw = 90f, fuel = 10f, charge = 0f
            };
        }

        private static long Account(IGameStore store, string name)
        {
            store.CreateAccount(new NewAccount
            {
                username = name, email = "v@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 600000, rulesVersion = 1
            }, out long id);
            return id;
        }

        private static void Flush(WriteQueue queue)
        {
            queue.Publish();
            if (!queue.WaitUntilStored(10000))
            {
                throw new TimeoutException("the store did not take the changes");
            }
        }

        private static SavedVehicle Find(SavedVehicles all, long id)
        {
            foreach (SavedVehicle v in all.vehicles)
            {
                if (v.id == id)
                {
                    return v;
                }
            }
            return null;
        }

        private static long KeyHolder(SavedVehicles all, long vehicleId)
        {
            foreach (SavedVehicleKey k in all.keys)
            {
                if (k.vehicleId == vehicleId)
                {
                    return k.holderAccountId;
                }
            }
            return 0;
        }

        private static int Items(SavedVehicles all, long accountId)
        {
            foreach (SavedItem item in all.items)
            {
                if (item.accountId == accountId && item.item == Kit)
                {
                    return item.count;
                }
            }
            return 0;
        }
    }
}
