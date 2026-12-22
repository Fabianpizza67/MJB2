using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Network.Server;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Characters.EditorTools
{
    /// <summary>
    /// The server's character rules end to end against a store: new and older accounts, the starting money, quitting
    /// halfway, the free redo, the town hall, the barber, the ID card, atomic fees and the admin tools. Runs on the -nodb
    /// store and, through <see cref="RunOn"/>, on a local MariaDB test database.
    /// </summary>
    public static class SelfTestsCharacterService
    {
        private sealed class Rig : IDisposable
        {
            public readonly IGameStore store;
            public readonly Func<IGameStore> reopen;
            public readonly WriteQueue queue;
            public readonly DbWalletService wallet;
            public readonly CharacterService service;
            public readonly Dictionary<ulong, Vector3> where = new Dictionary<ulong, Vector3>();
            public readonly Dictionary<ulong, CivicStation> at = new Dictionary<ulong, CivicStation>();
            public readonly Dictionary<ulong, string> told = new Dictionary<ulong, string>();
            public readonly List<ulong> kicked = new List<ulong>();
            private readonly IWalletService previousWallet;

            public Rig(IGameStore store, Func<IGameStore> reopen, HashSet<string> usedNumbers = null)
            {
                this.store = store;
                this.reopen = reopen;
                queue = new WriteQueue(store);
                wallet = new DbWalletService(queue);
                previousWallet = Wallets.Current;
                Wallets.SetService(wallet);
                service = new CharacterService(new CharacterSaver(queue), usedNumbers ?? store.LoadCitizenNumbers(), CharacterSettings.Current, NameFilter.FromResources(), 5);
                service.Locate = id => where.TryGetValue(id, out Vector3 p) ? p : (Vector3?)null;
                service.CanReach = (id, station) => at.TryGetValue(id, out CivicStation s) && s == station;
                service.Place = (id, p, yaw) => where[id] = p;
                service.Tell = (id, text) => told[id] = text;
                service.Kick = (id, reason) => kicked.Add(id);
            }

            public void Store()
            {
                queue.Publish();
                if (!queue.WaitUntilStored(10000))
                {
                    throw new TimeoutException("the store did not take the changes");
                }
            }

            /// <summary>Like a login: load from the store, put the money in the wallet and hand the character to the service.</summary>
            public CharacterEntry Login(ulong clientId, long accountId, string name)
            {
                StoredPlayer player = reopen().LoadPlayer(accountId);
                string key = WalletAccounts.ForAccount(accountId);
                wallet.Load(key, player.cashCents, player.bankCents);
                bool hasSpot = player.position.exists;
                Vector3 spot = new Vector3(player.position.x, player.position.y, player.position.z);
                return service.Admit(clientId, accountId, name, key, player.character, hasSpot, spot, player.position.yaw);
            }

            public void Dispose()
            {
                queue.Dispose();
                Wallets.SetService(previousWallet);
            }
        }

        public static void Run()
        {
            MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
            RunOn(memory, () => memory, "[-nodb] ");
            HostMode();
            FailingStore();
        }

        public static void RunOn(IGameStore store, Func<IGameStore> reopen, string mode)
        {
            string unique = Guid.NewGuid().ToString("N").Substring(0, 6);
            using (Rig rig = new Rig(store, reopen))
            {
                NewAccount(rig, unique, mode);
                OlderAccount(rig, unique, mode);
                QuitHalfway(rig, unique, mode);
                TownHall(rig, unique, mode);
                Admin(rig, unique, mode);
            }
            Collision(store, reopen, unique, mode);
        }

        private static long Account(IGameStore store, string name)
        {
            store.CreateAccount(new NewAccount
            {
                username = name, email = "c@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 600000, rulesVersion = 1
            }, out long id);
            return id;
        }

        /// <summary>Gives an account money and marks it as made before character creation (what migration 002 does).</summary>
        private static void MakeOlder(Rig rig, long id, long cash, long bank)
        {
            string key = WalletAccounts.ForAccount(id);
            rig.queue.Add(new MoneyJob { from = WalletAccounts.External, fromKind = MoneyKind.Cash, to = key, toKind = MoneyKind.Cash, amountCents = cash, reason = "older account" });
            rig.queue.Add(new MoneyJob { from = WalletAccounts.External, fromKind = MoneyKind.Bank, to = key, toKind = MoneyKind.Bank, amountCents = bank, reason = "older account" });
            rig.queue.Add(new CharacterJob { accountId = id, startingGrant = true });
            rig.Store();
        }

        private static CharacterLooks Looks(byte hair)
        {
            CharacterLooks looks = CharacterLooks.Default;
            looks.hairStyle = hair;
            return looks;
        }

        private static int Count(List<string> lines, string part)
        {
            return lines.FindAll(line => line.Contains(part)).Count;
        }

        private static void NewAccount(Rig rig, string unique, string mode)
        {
            string name = "N_" + unique;
            long id = Account(rig.store, name);
            string key = WalletAccounts.ForAccount(id);
            CharacterEntry entry = rig.Login(1, id, name);
            SelfTests.Check(entry.Mode == CharacterMode.Create && rig.service.TryWaitingSpawn(1, out Vector3 wait, out _) && wait.y < -20f,
                mode + "new account: goes to the creator and waits below the city");
            SelfTests.Check(rig.service.Finish(1, "Jan3", "Jansen", Looks(3)) != null && rig.service.Finish(1, "Jan", "Kanker", Looks(3)) != null,
                mode + "new account: bad names are refused");
            CharacterLooks wrong = Looks(3);
            wrong.hairColor = 99;
            SelfTests.Check(rig.service.Finish(1, "Jan", "Jansen", wrong) != null && !entry.record.finished && rig.wallet.GetBank(key) == 0,
                mode + "new account: invalid looks are refused, nothing changes");
            SelfTests.Check(rig.service.Finish(1, "Jan", "Jansen", Looks(3)) == null && entry.Mode == CharacterMode.Playing && entry.inWorld,
                mode + "new account: finishing works");
            SelfTests.Check(rig.where.TryGetValue(1, out Vector3 placed) && (placed - CityGame.World.Harbour.Landing).magnitude < 3f, mode + "new account: walks off the ferry");
            rig.service.RefreshArea(rig.service.Find(1));
            SelfTests.Check(!rig.service.Find(1).record.arrivalDone, mode + "new account: the free redo waits until the town hall");
            rig.where[1] = rig.service.Settings.ArrivalPosition;
            rig.service.RefreshArea(rig.service.Find(1));
            SelfTests.Check(rig.wallet.GetBank(key) == 50000 && rig.wallet.GetCash(key) == 0, mode + "new account: 500,00 starting money in the bank");
            SelfTests.Check(rig.service.Finish(1, "Jan", "Jansen", Looks(3)) != null, mode + "new account: finishing twice is refused");
            rig.Store();
            StoredPlayer stored = rig.reopen().LoadPlayer(id);
            SelfTests.Check(stored.character.finished && stored.character.firstName == "Jan" && stored.character.lastName == "Jansen"
                && CitizenNumbers.IsWellFormed(stored.character.citizenNumber) && stored.character.looks.hairStyle == 3, mode + "new account: the character is stored");
            SelfTests.Check(stored.bankCents == 50000 && stored.character.startingMoneyGiven, mode + "new account: the starting money is stored with its guard");
            SelfTests.Check(Count(rig.store.RecentLog(LogKind.Money, 500), "starting money") >= 1, mode + "new account: the starting money is in the money log");

            // Free redo in the arrival area, then leaving it.
            rig.at[1] = CivicStation.WelcomeDesk;
            rig.service.RefreshArea(entry);
            SelfTests.Check(entry.FreeRedo && rig.service.Redo(1, "Piet", "Jansen", Looks(5)) == null && entry.record.firstName == "Piet"
                && rig.wallet.GetBank(key) == 50000, mode + "redo: free inside the arrival area");
            rig.where[1] = new Vector3(-35f, 0.6f, 82f);
            rig.service.RefreshArea(entry);
            SelfTests.Check(entry.record.arrivalDone && !entry.FreeRedo && rig.service.Redo(1, "Klaas", "Jansen", Looks(6)) != null && entry.record.firstName == "Piet",
                mode + "redo: refused after leaving the arrival area");
            rig.where[1] = rig.service.Settings.ArrivalPosition;
            rig.service.RefreshArea(entry);
            SelfTests.Check(!entry.FreeRedo && rig.service.Redo(1, "Klaas", "Jansen", Looks(6)) != null, mode + "redo: coming back does not make it free again");

            // Barber outside the arrival area.
            rig.at[1] = CivicStation.WelcomeDesk;
            SelfTests.Check(rig.service.Barber(1, Looks(8)) != null && rig.wallet.GetBank(key) == 50000, mode + "barber: refused away from the chair");
            rig.at[1] = CivicStation.BarberChair;
            SelfTests.Check(rig.service.Barber(1, Looks(5)) != null, mode + "barber: nothing changed is refused (no charge)");
            CharacterLooks gender = Looks(8);
            gender.gender = 2;
            SelfTests.Check(rig.service.Barber(1, gender) == null && entry.record.looks.hairStyle == 8 && entry.record.looks.gender == 0
                && rig.wallet.GetBank(key) == 47500, mode + "barber: 25,00 charged on confirm, gender stays");
            CharacterLooks wide = Looks(8);
            wide.width = 126;
            SelfTests.Check(rig.service.Barber(1, wide) != null && rig.wallet.GetBank(key) == 47500, mode + "width: outside 80 to 125 % is refused without a charge");
            wide.width = 118;
            SelfTests.Check(rig.service.Barber(1, wide) == null && entry.record.looks.width == 118 && rig.wallet.GetBank(key) == 45000, mode + "width: a change costs the same 25,00");
            SelfTests.Check(rig.service.Barber(1, wide) != null && rig.wallet.GetBank(key) == 45000, mode + "width: the same width again is not a change");
            rig.Store();
            stored = rig.reopen().LoadPlayer(id);
            SelfTests.Check(stored.character.looks.width == 118, mode + "width: stored and loaded again");
            SelfTests.Check(stored.character.looks.hairStyle == 8 && stored.bankCents == 45000 && stored.character.arrivalDone && stored.character.firstName == "Piet",
                mode + "barber and redo: stored");
            CharacterInfo info = rig.reopen().LoadCharacterInfo(name);
            SelfTests.Check(info != null && info.history.Count == 2 && info.history[0].reason == "created" && info.history[1].firstName == "Piet",
                mode + "name history: created and redo are kept");
            rig.service.Forget(1);
            CharacterEntry back = rig.Login(1, id, name);
            SelfTests.Check(back.Mode == CharacterMode.Playing && back.inWorld && !rig.service.TryWaitingSpawn(1, out _, out _),
                mode + "coming back: a finished character is in the world at once (so its place is saved and the desks help it)");
            rig.service.Forget(1);
        }

        private static void OlderAccount(Rig rig, string unique, string mode)
        {
            string name = "O_" + unique;
            long id = Account(rig.store, name);
            MakeOlder(rig, id, 12345, 67890);
            rig.queue.Add(new PositionJob { accountId = id, position = new SavedPosition { exists = true, x = 20f, y = 0.2f, z = 7f, yaw = 45f } });
            string shopId = "char_" + unique;
            rig.queue.Add(new ShopCreateJob { shopId = shopId });
            rig.queue.Add(new ShopOwnerJob { shopId = shopId, ownerAccountId = id, ownerName = name });
            rig.Store();
            CharacterEntry entry = rig.Login(2, id, name);
            SelfTests.Check(entry.Mode == CharacterMode.Create && entry.hasSavedSpot, mode + "older account: goes to the creator, its place is known");
            SelfTests.Check(rig.service.Finish(2, "Oude", "Bekende", Looks(1)) == null, mode + "older account: finishing works");
            SelfTests.Check(rig.where.TryGetValue(2, out Vector3 placed) && Vector3.Distance(placed, new Vector3(20f, 0.2f, 7f)) < 0.01f,
                mode + "older account: back at its saved position");
            string key = WalletAccounts.ForAccount(id);
            SelfTests.Check(rig.wallet.GetCash(key) == 12345 && rig.wallet.GetBank(key) == 67890, mode + "older account: no starting money, money unchanged");
            rig.Store();
            StoredPlayer stored = rig.reopen().LoadPlayer(id);
            SavedShop shop = rig.reopen().LoadShops().Find(s => s.shopId == shopId);
            SelfTests.Check(stored.cashCents == 12345 && stored.bankCents == 67890 && stored.position.exists && Mathf.Abs(stored.position.x - 20f) < 0.01f
                && shop != null && shop.ownerAccountId == id, mode + "older account: stored money, position and shop are kept");
            rig.service.Forget(2);
        }

        private static void QuitHalfway(Rig rig, string unique, string mode)
        {
            string name = "Q_" + unique;
            long id = Account(rig.store, name);
            rig.Login(3, id, name);
            rig.service.Forget(3);
            rig.Store();
            CharacterEntry again = rig.Login(4, id, name);
            SelfTests.Check(again.Mode == CharacterMode.Create && string.IsNullOrEmpty(again.record.citizenNumber) && rig.wallet.GetBank(WalletAccounts.ForAccount(id)) == 0,
                mode + "quit halfway: back in the creator at the next login, nothing given yet");
            SelfTests.Check(rig.service.Finish(4, "Half", "Weg", Looks(2)) == null && rig.wallet.GetBank(WalletAccounts.ForAccount(id)) == 50000,
                mode + "quit halfway: finishing later still gives the starting money once");
            rig.service.Forget(4);
        }

        private static void TownHall(Rig rig, string unique, string mode)
        {
            string name = "T_" + unique;
            long id = Account(rig.store, name);
            string key = WalletAccounts.ForAccount(id);
            CharacterEntry entry = rig.Login(5, id, name);
            rig.service.Finish(5, "Tina", "Hall", Looks(4));
            rig.where[5] = new Vector3(-35f, 0.6f, 82f);
            rig.service.RefreshArea(entry);
            SelfTests.Check(rig.service.TownHall(5, TownHallService.CollectId, 1, 0, null, null) != null && entry.record.card == null,
                mode + "town hall: refused away from the counter");
            rig.at[5] = CivicStation.TownHallCounter;
            SelfTests.Check(rig.service.TownHall(5, TownHallService.CollectId, 9, 0, null, null) != null, mode + "town hall: unknown pose refused");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.CollectId, 1, 0, null, null) == null && entry.record.HasValidCard && entry.record.card.version == 1
                && entry.record.card.pose == 1 && rig.wallet.GetBank(key) == 50000, mode + "ID: the first card is free");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.CollectId, 0, 0, null, null) != null, mode + "ID: a second free card is refused");
            SelfTests.Check(rig.service.DropCard(5) != null, mode + "ID: cannot drop a card that is not in the hand");
            SelfTests.Check(rig.service.Hold(5, true) && rig.service.CanShowCard(5), mode + "ID: held in the hand and can be shown");
            SelfTests.Check(rig.service.DropCard(5) == null && !entry.record.HasValidCard && entry.record.card.status == IdCardStatus.Lost && !entry.holdingCard,
                mode + "ID: dropping it loses it");
            SelfTests.Check(!rig.service.Hold(5, true) && !rig.service.CanShowCard(5), mode + "ID: a lost card cannot be held or shown");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.CollectId, 0, 0, null, null) != null, mode + "ID: a lost card is not replaced for free");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ReplaceLostId, 2, 0, null, null) == null && entry.record.card.version == 2
                && entry.record.HasValidCard && rig.wallet.GetBank(key) == 48500, mode + "ID: replacement costs 15,00");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ChangeName, 0, 0, "Tina", "Hall") != null, mode + "town hall: the same name is refused (no charge)");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ChangeName, 0, 0, "Tina", "Kut") != null && rig.wallet.GetBank(key) == 48500,
                mode + "town hall: a bad name is refused before any charge");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ChangeName, 0, 0, "Tina", "Stadhuis") == null && entry.record.lastName == "Stadhuis"
                && entry.record.card.version == 3 && entry.record.card.lastName == "Stadhuis" && rig.wallet.GetBank(key) == 43500,
                mode + "town hall: name change costs 50,00 and gives a new card");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ChangeGender, 0, 0, null, null) != null, mode + "town hall: the same gender is refused");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ChangeGender, 0, 7, null, null) != null, mode + "town hall: an unknown gender is refused");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ChangeGender, 0, 2, null, null) == null && entry.record.looks.gender == 2
                && entry.record.card.version == 4 && entry.record.card.gender == 2 && rig.wallet.GetBank(key) == 38500,
                mode + "town hall: gender change costs 50,00 and replaces the card");

            // Not enough money: nothing changes, nothing is paid (bank first, then cash).
            rig.wallet.TryTransfer(key, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 38500 - 1000, "spend");
            SelfTests.Check(rig.service.TownHall(5, TownHallService.ChangeName, 0, 0, "Arm", "Lastig") != null && entry.record.lastName == "Stadhuis"
                && rig.wallet.GetBank(key) == 1000, mode + "fees: too little money changes nothing");
            rig.Store();
            StoredPlayer stored = rig.reopen().LoadPlayer(id);
            SelfTests.Check(stored.character.card != null && stored.character.card.version == 4 && stored.character.card.status == IdCardStatus.Valid
                && stored.character.card.gender == 2 && stored.character.looks.gender == 2 && stored.character.lastName == "Stadhuis" && stored.bankCents == 1000,
                mode + "town hall: card, name, gender and money are stored");
            List<string> money = rig.store.RecentLog(LogKind.Money, 500);
            SelfTests.Check(Count(money, "lost ID") >= 1 && Count(money, "name change") >= 1 && Count(money, "gender change") >= 1, mode + "fees: every fee is in the money log");
            rig.service.Forget(5);
        }

        private static void Admin(Rig rig, string unique, string mode)
        {
            string name = "A_" + unique;
            long id = Account(rig.store, name);
            CharacterEntry entry = rig.Login(6, id, name);
            SelfTests.Check(rig.service.ForceRename(id, null, "admin") != null, mode + "admin: forcerename needs a finished character");
            rig.service.Finish(6, "Ad", "Min", Looks(2));
            SelfTests.Check(rig.service.ForceRename(id, null, "admin") == null && entry.record.mustRename, mode + "admin: forcerename marks the character");
            rig.service.Forget(6);
            rig.Store();
            entry = rig.Login(7, id, name);
            SelfTests.Check(entry.Mode == CharacterMode.Rename && rig.service.TryWaitingSpawn(7, out _, out _), mode + "admin: at the next login the player picks a new name");
            SelfTests.Check(rig.service.Rename(7, "Ad", "Min") != null && rig.service.Rename(7, "Ander", "Mens") == null && entry.Mode == CharacterMode.Playing,
                mode + "admin: the new name must differ and is free");
            rig.service.Forget(7);
            rig.Store();
            CharacterRecord offline = rig.reopen().LoadPlayer(id).character;
            SelfTests.Check(rig.service.SetName(id, offline, "Kut", "Naam", "admin") != null, mode + "admin: setname follows the name rules");
            SelfTests.Check(rig.service.SetName(id, offline, "Gekozen", "Naam", "admin") == null, mode + "admin: setname works for an offline player");
            rig.Store();
            entry = rig.Login(8, id, name);
            SelfTests.Check(entry.record.FullName == "Gekozen Naam" && entry.Mode == CharacterMode.Playing, mode + "admin: the new name is there at the next login");
            SelfTests.Check(rig.service.DeleteCharacter(id, null, "admin") == null && rig.kicked.Contains(8), mode + "admin: deletechar disconnects the online player");
            rig.service.Forget(8);
            rig.Store();
            CharacterInfo info = rig.reopen().LoadCharacterInfo(name);
            SelfTests.Check(info != null && !info.character.finished && string.IsNullOrEmpty(info.character.citizenNumber) && info.history.Count == 4
                && info.history[3].reason == "deleted", mode + "admin: deletechar resets the character and keeps the whole name history");
            entry = rig.Login(9, id, name);
            SelfTests.Check(entry.Mode == CharacterMode.Create && rig.service.Finish(9, "Nieuw", "Begin", Looks(1)) == null
                && rig.wallet.GetBank(WalletAccounts.ForAccount(id)) == 50000, mode + "starting money: never paid twice, not even after deletechar");
            rig.Store();
            SelfTests.Check(rig.reopen().LoadPlayer(id).bankCents == 50000 && Count(rig.store.RecentLog(LogKind.Money, 500), "starting money") >= 1,
                mode + "starting money: the store agrees");
            // The database itself refuses a second starting payment.
            rig.queue.Add(new CharacterJob
            {
                accountId = id, startingGrant = true,
                money = new MoneyJob { from = WalletAccounts.External, fromKind = MoneyKind.Bank, to = WalletAccounts.ForAccount(id), toKind = MoneyKind.Bank, amountCents = 50000, reason = "starting money" }
            });
            ServerLog.ExpectErrors = true;
            try
            {
                rig.Store();
            }
            finally
            {
                ServerLog.ExpectErrors = false;
            }
            SelfTests.Check(rig.reopen().LoadPlayer(id).bankCents == 50000, mode + "starting money: a second payment is refused by the store guard");
            rig.service.Forget(9);
        }

        private static void Collision(IGameStore store, Func<IGameStore> reopen, string unique, string mode)
        {
            // The first numbers seed 21 would draw are already taken: the service must draw again.
            System.Random seeded = new System.Random(21);
            HashSet<string> taken = new HashSet<string>();
            for (int i = 0; i < 3; i++)
            {
                taken.Add(CitizenNumbers.Generate(seeded, n => false));
            }
            HashSet<string> used = store.LoadCitizenNumbers();
            used.UnionWith(taken);
            using (Rig rig = new Rig(store, reopen, used))
            {
                rig.service.UseCitizenGenerator((random, isTaken) => CitizenNumbers.Generate(new System.Random(21), isTaken));
                string name = "C_" + unique;
                long id = Account(store, name);
                rig.Login(10, id, name);
                SelfTests.Check(rig.service.Finish(10, "Botsing", "Test", Looks(1)) == null, mode + "citizen numbers: finishing works with taken numbers around");
                string number = rig.service.Find(10).record.citizenNumber;
                SelfTests.Check(CitizenNumbers.IsWellFormed(number) && !taken.Contains(number) && rig.service.IsNumberUsed(number),
                    mode + "citizen numbers: a taken number is skipped and the new one is remembered");
                rig.Store();
                SelfTests.Check(reopen().LoadCitizenNumbers().Contains(number), mode + "citizen numbers: stored and loaded again at the next start");
            }
        }

        private static void HostMode()
        {
            bool before = CharacterService.HostCreator;
            try
            {
                CharacterService service = new CharacterService(null, null, CharacterSettings.Current, NameFilter.FromResources(), 9);
                CharacterService.HostCreator = false;
                CharacterEntry quick = service.Attach(100);
                SelfTests.Check(quick.Mode == CharacterMode.Playing && quick.inWorld && CitizenNumbers.IsWellFormed(quick.record.citizenNumber)
                    && AppearanceRules.Check(quick.record.looks) == null, "host mode: without the creator a valid test character is made at once");
                CharacterService.HostCreator = true;
                CharacterEntry full = service.Attach(101);
                SelfTests.Check(full.Mode == CharacterMode.Create && !full.inWorld, "host mode: with the creator switched on the player gets the creator");
            }
            finally
            {
                CharacterService.HostCreator = before;
            }
        }

        /// <summary>The store breaks in the middle of a paid change: neither the money nor the change may be stored.</summary>
        private static void FailingStore()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            using (Rig rig = new Rig(store, () => store))
            {
                long id = Account(store, "F_fail");
                CharacterEntry entry = rig.Login(20, id, "F_fail");
                rig.service.Finish(20, "Vast", "Lopen", Looks(1));
                rig.Store();
                rig.at[20] = CivicStation.TownHallCounter;
                store.FailNextCharacterJob = true;
                SelfTests.Check(rig.service.TownHall(20, TownHallService.ChangeName, 0, 0, "Nieuwe", "Naam") == null, "atomic: the change is accepted in the game");
                ServerLog.ExpectErrors = true;
                try
                {
                    rig.Store();
                }
                finally
                {
                    ServerLog.ExpectErrors = false;
                }
                StoredPlayer stored = store.LoadPlayer(id);
                CharacterInfo info = store.LoadCharacterInfo("F_fail");
                SelfTests.Check(stored.bankCents == 50000 && stored.character.lastName == "Lopen" && info.history.Count == 1,
                    "atomic: a store failure halfway stores neither the fee nor the new name");
                SelfTests.Check(Count(store.RecentLog(LogKind.Money, 100), "name change") == 0, "atomic: no money log line for the failed fee");
            }
        }
    }
}
