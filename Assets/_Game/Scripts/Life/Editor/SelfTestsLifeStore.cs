using System;
using System.Collections.Generic;
using CityGame.Boats;
using CityGame.Characters;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Network.Server;
using CityGame.Network.Server.EditorTools;
using CityGame.Server;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>
    /// What the memory store of the other tests cannot show: the SQL of every table of daily life is complete, and on the MariaDB test database a copied
    /// boat key and a car that was towed out of the water, each with what was paid, are there for a server that starts afresh.
    /// </summary>
    public static class SelfTestsLifeStore
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const long Funds = 10000000;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "life store: " + what);
        }

        public static void Run()
        {
            Statements();
            ServerConfig config = SelfTestsStore.FindTestDatabase(out string why);
            if (config == null)
            {
                Debug.Log("Life store: MariaDB skipped: " + why);
                return;
            }
            MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
            store.Prepare();
            string unique = Guid.NewGuid().ToString("N").Substring(0, 8);
            long ann = Account(store, "La_" + unique);
            long bob = Account(store, "Lb_" + unique);
            PlayerAccounts.Set(Ann, new PlayerAccounts.Entry { accountId = ann, displayName = "Ann" });
            PlayerAccounts.Set(Bob, new PlayerAccounts.Entry { accountId = bob, displayName = "Bob" });
            // The car service asks here which account somebody has. Without it, it makes up a negative number for the owner.
            CharacterService people = CharacterService.Begin(null, null);
            people.Admit(Ann, ann, "Ann", WalletAccounts.ForAccount(ann), new CharacterRecord(), false, Vector3.zero, 0f);
            people.Admit(Bob, bob, "Bob", WalletAccounts.ForAccount(bob), new CharacterRecord(), false, Vector3.zero, 0f);
            try
            {
                using (WriteQueue queue = new WriteQueue(store))
                {
                    foreach (long id in new[] { ann, bob })
                    {
                        queue.Add(new MoneyJob { from = WalletAccounts.External, fromKind = MoneyKind.Bank, to = WalletAccounts.ForAccount(id), toKind = MoneyKind.Bank, amountCents = Funds, reason = "test funds" });
                    }
                    Flush(queue);
                    Func<MySqlStore> reopen = () => new MySqlStore(config, ServerHost.MigrationsFolder);
                    BoatKey(queue, reopen, ann, bob);
                    Tow(queue, reopen, ann);
                }
            }
            finally
            {
                CharacterService.End();
                PlayerAccounts.Clear();
                Wallets.SetService(null);
            }
        }

        private static void Statements()
        {
            foreach (LifeTable table in LifeTables.All)
            {
                string sql = MySqlStore.LifeSql(new RowChange { table = table, values = new object[table.columns.Length] }).TrimEnd();
                Check(table.once ? sql.EndsWith(")", StringComparison.Ordinal) : sql.Contains(" ON DUPLICATE KEY UPDATE ") && !sql.EndsWith("UPDATE", StringComparison.Ordinal),
                    "the statement of " + table.name + " is complete: " + sql);
            }
        }

        private static long Account(MySqlStore store, string name)
        {
            store.CreateAccount(new NewAccount { username = name, email = "a@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 1, rulesVersion = 1 }, out long id);
            return id;
        }

        private static void Flush(WriteQueue queue)
        {
            queue.Publish();
            Check(queue.WaitUntilStored(20000), "MariaDB takes the changes");
        }

        private static LifeRig Open(WriteQueue queue, LifeData data, long ann, long bob)
        {
            LifeRig.Money(0, Funds);
            LifeRig rig = new LifeRig(new LifeSaver(queue), data);
            rig.owners[Ann] = ann;
            rig.owners[Bob] = bob;
            rig.life.Boats.Spawner = b => null;
            rig.life.AccountOf = owner => WalletAccounts.ForAccount(owner);
            rig.Join(Ann, Bob);
            rig.life.Player(Ann).payCash = false;
            rig.places[Ann] = BoatPlaces.Dealer;
            rig.places[Bob] = BoatPlaces.Dealer;
            rig.inFront = Bob;
            return rig;
        }

        private static void BoatKey(WriteQueue queue, Func<MySqlStore> reopen, long ann, long bob)
        {
            LifeRig rig = Open(queue, reopen().LoadLife(), ann, bob);
            WaterRules prices = rig.life.config.water;
            string bought = rig.life.Boats.Buy(rig.life.Player(Ann), "rowboat", 1, prices.PriceOf("rowboat"), out BoatEntry boat);
            Check(boat != null, "a boat is bought: " + bought);
            string given = rig.life.Boats.GiveKey(rig.life.Player(Ann), boat.id, prices.boat_key_cents);
            Flush(queue);
            BoatEntry back = Open(queue, reopen().LoadLife(), ann, bob).life.Boats.Find(boat.id);
            Check(back != null && back.owner == ann && back.keys.Contains(bob), "after a restart the copied boat key still works: " + given);
            Check(reopen().LoadPlayer(ann).bankCents == Funds - prices.PriceOf("rowboat") - prices.boat_key_cents, "and boat and key are paid once");
            rig.life.Boats.TakeKeys(rig.life.Player(Ann), boat.id);
            Flush(queue);
            back = Open(queue, reopen().LoadLife(), ann, bob).life.Boats.Find(boat.id);
            Check(back != null && back.keys.Count == 0, "a key that was taken back is gone");
        }

        private static void Tow(WriteQueue queue, Func<MySqlStore> reopen, long ann)
        {
            long before = reopen().LoadPlayer(ann).bankCents;
            LifeRig.Money(0, before);
            VehicleService cars = new VehicleService(new VehicleSaver(queue), reopen().LoadVehicles());
            long owner = VehicleService.OwnerIdOf(Ann);
            Check(owner == ann, "the owner of the car is the account: " + owner + " and " + ann);
            VehicleEntry car = cars.Create(owner, "100000001", 0, 1, new Vector3(-240f, -5f, -20f), 0f, true);
            Flush(queue);
            SavedVehicle wet = Car(reopen, car.saved.id);
            Check(wet != null && wet.ownerAccountId == ann && wet.y < -4f, "a car in the water is stored where it lies, with its owner");
            long cents = new LifeConfig().water.tow_cents;
            string first = cars.TryTow(Ann, car.saved.id, cents);
            string again = cars.TryTow(Ann, car.saved.id, cents);
            Flush(queue);
            SavedVehicle dry = Car(reopen, car.saved.id);
            Check(dry != null && dry.ownerAccountId == ann && dry.y > -0.1f && Mathf.Abs(dry.x - car.saved.x) < 0.01f && Mathf.Abs(dry.z - car.saved.z) < 0.01f, "after a restart the towed car stands on its parking place: " + first);
            Check(reopen().LoadPlayer(ann).bankCents == before - cents, "and the tow is paid once: " + again);
            cars.Remove(car);
            Flush(queue);
        }

        private static SavedVehicle Car(Func<MySqlStore> reopen, long id)
        {
            return reopen().LoadVehicles().vehicles.Find(v => v.id == id);
        }
    }
}
