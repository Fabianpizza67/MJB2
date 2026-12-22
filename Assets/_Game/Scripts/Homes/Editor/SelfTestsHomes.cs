using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Homes.UI;
using CityGame.Net;
using CityGame.Network.Server;
using CityGame.Server;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Homes.EditorTools
{
    /// <summary>Apartments, keys, the lock, the cash machines and coming home, all without a running game.</summary>
    public static class SelfTestsHomes
    {
        private const ulong Ann = 101;
        private const ulong Bob = 102;
        private const ulong Cor = 103;

        /// <summary>A service where the test says who stands where.</summary>
        private sealed class Rig
        {
            public readonly HomeService homes;
            public readonly Dictionary<ulong, long> owners = new Dictionary<ulong, long> { { Ann, 1 }, { Bob, 2 }, { Cor, 3 } };
            public DeskKind? desk;
            public int atDoor;
            public int inside;
            public ulong inFront = ulong.MaxValue;

            public Rig(IHomePersistence persistence, SavedHomes saved, List<int> numbers = null)
            {
                homes = new HomeService(persistence, saved, new CharacterSettings(), numbers)
                {
                    OwnerOf = id => owners[id], CanReach = (id, kind) => desk == kind, AtDoor = (id, number) => atDoor == number, InsideOf = id => inside,
                    InFrontOf = id => inFront, Tell = (id, text) => { }
                };
            }
        }

        public static void Run()
        {
            IWalletService before = Wallets.Current;
            try
            {
                HandingOut();
                Door();
                Keys();
                Machines();
                Amounts();
                ComingHome();
                Beds();
                MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
                RunOn(memory, () => memory, "[-nodb] ");
                SelfTestsMigration011.CheckFile();
            }
            finally
            {
                Wallets.SetService(before);
                CashMachines.Reset();
            }
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "homes: " + what);
        }

        private static void HandingOut()
        {
            Rig rig = new Rig(null, null, new List<int> { 101, 102 });
            int warnings = 0;
            Action<string> listen = line => warnings += line.StartsWith("WARNING", StringComparison.Ordinal) ? 1 : 0;
            HomeService.Logged += listen;
            try
            {
                SavedApartment first = rig.homes.Ensure(1, "Ann");
                Check(first.number == 101 && first.locked && rig.homes.HasKey(1, 101) && rig.homes.KeysOf(1).Length == 1, "a new account gets the first door, locked, with one key");
                Check(rig.homes.Ensure(1, "Ann") == first && rig.homes.Used == 1 && rig.homes.KeysOf(1).Length == 1, "asking again changes nothing");
                Check(rig.homes.Ensure(2, "Bob").number == 102 && rig.homes.Ensure(3, "Cor") == null && rig.homes.Ensure(3, "Cor") == null && warnings == 1, "a full block gives nothing and warns once");
                Check(rig.homes.Ensure(0, "x") == null, "no account, no apartment");
                rig.homes.AdminTake("test", rig.homes.OfOwner(1));
                Check(rig.homes.OfOwner(1) == null && !rig.homes.HasKey(1, 101) && rig.homes.Ensure(3, "Cor").number == 101, "a taken apartment goes to the next one, and the old key does not fit");
                Check(rig.homes.AdminGive("test", 1, "Ann", 101).Contains("belongs to Cor") && rig.homes.AdminGive("test", 1, "Ann", 999).Contains("no apartment")
                    && rig.homes.AdminGive("test", 1, "Ann", 0).Contains("taken"), "an admin cannot give a door that is taken or not there");
            }
            finally
            {
                HomeService.Logged -= listen;
            }
            Check(DoorPlan.FlatNumbers().Count >= 48, "there are at least 48 apartments (" + DoorPlan.FlatNumbers().Count + ")");
        }

        private static void Door()
        {
            Rig rig = new Rig(null, null);
            int number = rig.homes.Ensure(1, "Ann").number;
            int empty = DoorPlan.FlatNumbers()[5];
            Check(rig.homes.WhyShut(Ann, number) == null && rig.homes.WhyShut(Bob, number) != null && rig.homes.WhyShut(Bob, empty) != null, "only the owner opens a locked door, nobody an empty one");
            rig.inside = number;
            Check(rig.homes.WhyShut(Bob, number) == null, "from the inside everybody can get out");
            rig.inside = 0;
            Check(rig.homes.ToggleLock(Ann, number).Contains("Stand at the door") && rig.homes.At(number).locked, "the lock needs somebody at the door");
            rig.atDoor = number;
            Check(rig.homes.ToggleLock(Bob, number).Contains("no key") && rig.homes.At(number).locked, "without a key the lock does not turn");
            rig.homes.ToggleLock(Ann, number);
            Check(rig.homes.WhyShut(Bob, number) == null && !rig.homes.Locks().Get(DoorPlan.Flat(number).index) && rig.homes.Locks().Get(DoorPlan.Flat(empty).index), "unlocked: anybody can open it; empty ones stay locked");
            rig.homes.ToggleLock(Ann, number);
            Check(rig.homes.WhyShut(Bob, number) != null, "and it locks again");
        }

        private static void Keys()
        {
            TestWalletService wallet = new TestWalletService();
            Wallets.SetService(wallet);
            string ann = Wallets.PlayerAccount(Ann);
            wallet.Open(ann, 700, 400);
            wallet.Open(Wallets.PlayerAccount(Bob), 0, 0);
            Rig rig = new Rig(null, null);
            int number = rig.homes.Ensure(1, "Ann").number;
            rig.homes.Ensure(2, "Bob");
            Check(rig.homes.BuyCopy(Ann, number).Contains("Walk up") && wallet.GetCash(ann) == 700, "a copy needs the locksmith");
            rig.desk = DeskKind.KeyCounter;
            Check(rig.homes.BuyCopy(Bob, number).Contains("need the key"), "a copy needs the key itself");
            Check(rig.homes.BuyCopy(Ann, number).Contains("Here is") && wallet.GetCash(ann) == 200 && wallet.GetBank(ann) == 400 && rig.homes.KeysOf(1).Length == 2, "a copy costs 5 euro, in cash when the bank has too little");
            Check(rig.homes.BuyCopy(Ann, number).Contains("do not have") && rig.homes.KeysOf(1).Length == 2 && wallet.GetCash(ann) == 200, "without money there is no copy and nothing is paid");
            Check(rig.homes.Give(Ann, number).Contains("Nobody"), "a key needs somebody to give it to");
            rig.inFront = Bob;
            rig.homes.Give(Ann, number);
            Check(rig.homes.HasKey(2, number) && rig.homes.HasKey(1, number) && rig.homes.WhyShut(Bob, number) == null, "a copy opens the same door for somebody else");
            Check(rig.homes.Drop(Ann, number).Contains("10,00") && !rig.homes.HasKey(1, number) && rig.homes.WhyShut(Ann, number) != null, "without the key the owner stands outside");
            rig.desk = DeskKind.IdDesk;
            Check(rig.homes.ReplaceLost(Ann).Contains("do not have") && rig.homes.HasKey(2, number), "a new key costs 10 euro; without it nothing changes");
            wallet.AddCash(ann, 5000, "test");
            Check(rig.homes.ReplaceLost(Ann).Contains("Here is") && wallet.GetCash(ann) == 4200 && rig.homes.HasKey(1, number) && !rig.homes.HasKey(2, number) && rig.homes.WhyShut(Bob, number) != null,
                "a new lock: the owner has a key and old copies no longer fit");
            rig.desk = DeskKind.KeyCounter;
            for (int i = 0; i < 20; i++)
            {
                rig.homes.BuyCopy(Ann, number);
            }
            Check(rig.homes.KeysOf(1).Length == HomeService.MostKeys && wallet.GetCash(ann) == 4200 - 500 * (HomeService.MostKeys - 1), "there are at most " + HomeService.MostKeys + " keys of a door, and only those are paid");
        }

        private static void Machines()
        {
            TestWalletService wallet = new TestWalletService();
            Wallets.SetService(wallet);
            string ann = Wallets.PlayerAccount(Ann);
            string bob = Wallets.PlayerAccount(Bob);
            wallet.Open(ann, 5000, 10000);
            wallet.Open(bob, 0, 3000);
            float now = 0f;
            bool near = false;
            CashMachines.Reset();
            CashMachines.CanReach = id => near;
            CashMachines.Now = () => now;
            Check(!CashMachines.Move(Ann, false, 1000, 1, out _), "machine: too far away");
            near = true;
            Check(CashMachines.Move(Ann, false, 1000, 1, out _) && wallet.GetCash(ann) == 6000 && wallet.GetBank(ann) == 9000, "machine: taking out moves bank to cash");
            Check(CashMachines.Move(Ann, false, 1000, 1, out _) && wallet.GetCash(ann) == 6000, "machine: the same request twice (a double click) happens once");
            Check(!CashMachines.Move(Ann, false, 1000, 2, out string busy) && busy.Contains("moment") && wallet.GetCash(ann) == 6000, "machine: not two within a moment");
            Check(CashMachines.Move(Bob, false, 3000, 1, out _) && wallet.GetCash(bob) == 3000 && wallet.GetBank(ann) == 9000, "machine: two players at one machine each use their own account");
            now = 10f;
            Check(CashMachines.Move(Ann, true, 6000, 3, out _) && wallet.GetCash(ann) == 0 && wallet.GetBank(ann) == 15000, "machine: putting in moves cash to the bank");
            now = 20f;
            long[] wrong = { 0, -1, long.MinValue, long.MaxValue, CashMachines.MostCents + 1, 15001 };
            uint request = 10;
            foreach (long cents in wrong)
            {
                now += 10f;
                Check(!CashMachines.Move(Ann, false, cents, request++, out _), "machine: refuses to take out " + cents);
                now += 10f;
                Check(!CashMachines.Move(Ann, true, cents, request++, out _), "machine: refuses to put in " + cents);
            }
            Check(wallet.GetCash(ann) + wallet.GetBank(ann) == 15000 && wallet.GetCash(bob) + wallet.GetBank(bob) == 3000, "machine: no money was made or lost");
        }

        private static void Amounts()
        {
            Check(CityWindow.TryCents("25", out long a) && a == 2500 && CityWindow.TryCents(" 12.50 ", out long b) && b == 1250 && CityWindow.TryCents("7,5", out long c) && c == 750, "amounts: 25, 12.50 and 7,5 are read");
            foreach (string wrong in new[] { "", "0", "-5", "1.234", "abc", "1e5", "5.", ".5", "+3", "9999999999", null })
            {
                Check(!CityWindow.TryCents(wrong, out _), "amounts: '" + wrong + "' is refused");
            }
        }

        private static void ComingHome()
        {
            DateTime now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
            SavedPosition street = new SavedPosition { exists = true, x = 5f, y = 0.2f, z = 7f };
            int number = DoorPlan.FlatNumbers()[0];
            Check(ServerHost.AtHome(street, now.AddMinutes(-14), now, number, 15f).x == 5f, "back within 15 minutes: the same place");
            SavedPosition home = ServerHost.AtHome(street, now.AddMinutes(-15), now, number, 15f);
            Check(home.exists && FlatRooms.At(new Vector3(home.x, home.y, home.z)) == number, "later: next to the own bed");
            Check(ServerHost.AtHome(street, now.AddDays(-3), now, 0, 15f).x == 5f && !ServerHost.AtHome(default, null, now, number, 15f).exists, "without an apartment or a saved place nothing changes");
        }

        private static void Beds()
        {
            int good = 0;
            List<int> numbers = DoorPlan.FlatNumbers();
            for (int i = 0; i < numbers.Count; i++)
            {
                good += FlatRooms.InBed(numbers[i], out Vector3 feet, out _) && FlatRooms.At(feet) == numbers[i] ? 1 : 0;
            }
            Check(good == numbers.Count, "every bed is in its own apartment (" + good + ")");
        }

        /// <summary>The same on a real store: what is stored comes back after a restart, and money and key go together.</summary>
        public static void RunOn(IGameStore store, Func<IGameStore> reopen, string prefix)
        {
            IWalletService before = Wallets.Current;
            WriteQueue queue = new WriteQueue(store);
            try
            {
                string unique = Guid.NewGuid().ToString("N").Substring(0, 6);
                long ann = Account(store, "Hann" + unique);
                long bob = Account(store, "Hbob" + unique);
                DbWalletService wallet = new DbWalletService(queue);
                StoredPlayer stored = store.LoadPlayer(ann);
                string account = WalletAccounts.ForAccount(ann);
                wallet.Load(account, stored.cashCents, stored.bankCents);
                Wallets.SetService(wallet);
                Network.PlayerAccounts.Set(Ann, new Network.PlayerAccounts.Entry { accountId = ann, displayName = "Ann" });
                wallet.AddCash(account, 2000, "test");
                Rig rig = new Rig(new HomeSaver(queue), store.LoadHomes());
                rig.owners[Ann] = ann;
                rig.owners[Bob] = bob;
                int number = rig.homes.Ensure(ann, "Hann" + unique).number;
                rig.homes.Ensure(bob, "Hbob" + unique);
                rig.atDoor = number;
                rig.desk = DeskKind.KeyCounter;
                rig.inFront = Bob;
                rig.homes.ToggleLock(Ann, number);
                long all = wallet.GetCash(account) + wallet.GetBank(account);
                rig.homes.BuyCopy(Ann, number);
                rig.homes.Give(Ann, number);
                Flush(queue);
                SavedHomes back = reopen().LoadHomes();
                Rig again = new Rig(null, back);
                StoredPlayer paid = reopen().LoadPlayer(ann);
                Check(again.homes.OfOwner(ann)?.number == number && !again.homes.At(number).locked && again.homes.HasKey(ann, number) && again.homes.HasKey(bob, number) && again.homes.OfOwner(bob) != null
                    && again.homes.OfOwner(ann).ownerName == "Hann" + unique, prefix + "apartment, lock, key and copy come back after a restart");
                Check(paid.cashCents + paid.bankCents == all - 500, prefix + "the copy was paid once");
                Check(again.homes.Ensure(ann, "x").number == number && again.homes.KeysOf(ann).Length == 1, prefix + "logging in again after a restart gives nothing new");
                rig.homes.AdminReset("test", rig.homes.OfOwner(ann));
                rig.homes.AdminTake("test", rig.homes.OfOwner(bob));
                Flush(queue);
                again = new Rig(null, reopen().LoadHomes());
                Check(again.homes.HasKey(ann, number) && !again.homes.HasKey(bob, number) && again.homes.At(number).locked && again.homes.OfOwner(bob) == null, prefix + "a new lock and an empty apartment are stored");

                bool refused = false;
                try
                {
                    SavedApartment second = again.homes.At(number).Copy();
                    second.id += 100000;
                    second.number = 9999;
                    store.Apply(Guid.NewGuid().ToString("N"), new List<WriteJob> { new HomeJob { change = new HomeChange { apartment = second } } });
                }
                catch (Exception)
                {
                    refused = true;
                }
                Check(refused && reopen().LoadHomes().apartments.Find(h => h.number == 9999) == null, prefix + "one account can never have two apartments");
                rig.homes.AdminTake("test", rig.homes.OfOwner(ann));
                Flush(queue);
            }
            catch (Exception e)
            {
                Check(false, prefix + "threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            }
            finally
            {
                queue.Dispose();
                Network.PlayerAccounts.Remove(Ann);
                Wallets.SetService(before);
            }
        }

        private static long Account(IGameStore store, string name)
        {
            store.CreateAccount(new NewAccount { username = name, email = "a@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 1, rulesVersion = 1 }, out long id);
            return id;
        }

        private static void Flush(WriteQueue queue)
        {
            queue.Publish();
            Check(queue.WaitUntilStored(8000), "the changes are stored");
        }
    }
}
