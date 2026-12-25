using System;
using System.Collections.Generic;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Boats.EditorTools
{
    /// <summary>Boats: who pays what, that a boat or a cent never exists twice, keys, rentals that end in every way, and how a boat moves.</summary>
    public static class SelfTestsBoats
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "boats: " + what);
        }

        public static void Run()
        {
            Motion();
            Places();
            Dealer();
            Keys();
            Renting();
            RentingEnds();
            Pump();
            Lost();
            Admins();
        }

        private static LifeRig Open(out TestWalletService wallet, out BoatWorld boats, long money = 10000000, LifeData data = null)
        {
            wallet = LifeRig.Money(money, money);
            LifeRig rig = new LifeRig(null, data);
            boats = rig.life.Boats;
            boats.Spawner = b => null;
            boats.Storm = () => 0f;
            rig.life.PutBeside = (id, at) => rig.places[id] = at;
            TestWalletService w = wallet;
            rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            rig.life.AccountOf = owner => Wallets.PlayerAccount(owner == 1 ? Ann : owner == 2 ? Bob : Cor);
            rig.Join(Ann, Bob, Cor);
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                rig.life.Player(who).payCash = false;
                rig.places[who] = BoatPlaces.Dealer;
            }
            return rig;
        }

        private static long Bank(TestWalletService wallet, ulong who)
        {
            return wallet.GetBank(Wallets.PlayerAccount(who));
        }

        private static BoatEntry Buy(LifeRig rig, ulong who, string model)
        {
            string answer = rig.life.Boats.Buy(rig.life.Player(who), model, 1, rig.life.config.water.PriceOf(model), out BoatEntry b);
            Check(b != null, "bought for the test: " + answer);
            return b;
        }

        private static void Motion()
        {
            foreach (BoatSpec spec in BoatSpec.All)
            {
                BoatPose s = default;
                float used = 0f;
                for (int i = 0; i < 60 * 40; i++)
                {
                    used += BoatMotion.Step(ref s, spec, 1f, 0f, true, 1f / 60f, p => true);
                }
                Check(s.speed > spec.topSpeed * 0.9f && s.speed <= spec.topSpeed && s.z > 40f && Mathf.Abs(s.x) < 0.01f, spec.id + " reaches its speed: " + s.speed);
                Check(spec.UsesFuel ? Mathf.Abs(used - spec.litresPerMinute * 40f / 60f) < 0.05f : used == 0f, spec.id + " uses " + used + " L in 40 s");
                Func<BoatPose, bool> wall = p => p.z < 1000f;
                for (int i = 0; i < 60 * 600; i++)
                {
                    BoatMotion.Step(ref s, spec, 1f, 0.05f, true, 1f / 60f, wall);
                    if (!wall(s))
                    {
                        break;
                    }
                }
                Check(wall(s), spec.id + " never goes through a wall");
                for (int i = 0; i < 60 * 120; i++)
                {
                    BoatMotion.Step(ref s, spec, 0f, 0f, true, 1f / 60f, p => true);
                }
                Check(s.speed == 0f, spec.id + " comes to rest");
                Check(spec.Places <= BoatCrew.Max && Resources.Load<GameObject>(BoatNet.PrefabResource) != null, spec.id + " has seats and a prefab");
                Check(BoatMesh.Build(spec, BoatPaints.Colours[1]).ToMesh("t").vertexCount > 100, spec.id + " has a model");
            }
            foreach (BoatSpec spec in BoatSpec.All)
            {
                // Along a pier on the right, with a post of it just in front of the bow, and steering away.
                Func<BoatPose, bool> pier = p => ClearOfPier(p, spec);
                BoatPose s = new BoatPose { x = -spec.width * 0.5f - spec.length * 0.045f, yaw = 4f };
                Check(pier(s), spec.id + " starts next to the pier");
                bool inside = false;
                for (int i = 0; i < 60 * 25; i++)
                {
                    BoatMotion.Step(ref s, spec, 1f, s.yaw < 90f || s.yaw > 320f ? -1f : 0f, true, 1f / 60f, pier);
                    inside |= !pier(s);
                }
                Check(!inside && s.x < -spec.width * 2f && s.z > spec.length, spec.id + " gets away from a pier: " + s.x + ", " + s.z);
            }
            BoatPose dry = default;
            for (int i = 0; i < 60 * 30; i++)
            {
                BoatMotion.Step(ref dry, BoatSpec.Of("motorboat"), 1f, 0f, false, 1f / 60f, p => true);
            }
            Check(dry.speed > 0.8f && dry.speed < 2f, "without petrol one can still paddle: " + dry.speed);
        }

        private static bool ClearOfPier(BoatPose p, BoatSpec spec)
        {
            Vector3 ahead = p.Forward;
            Vector3 right = new Vector3(ahead.z, 0f, -ahead.x);
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = new Vector3(p.x, 0f, p.z) + ahead * (spec.length * (i < 2 ? 0.5f : -0.5f)) + right * (spec.width * (i % 2 == 0 ? 0.5f : -0.5f));
                if (corner.x > 0f)
                {
                    return false;
                }
            }
            Vector3 post = new Vector3(-0.2f - p.x, 0f, spec.length * 0.5f + 0.3f - p.z);
            return Mathf.Abs(Vector3.Dot(post, ahead)) > spec.length * 0.5f || Mathf.Abs(Vector3.Dot(post, right)) > spec.width * 0.5f;
        }

        private static void Places()
        {
            LifeRig rig = Open(out _, out BoatWorld boats);
            foreach (BoatSpec spec in BoatSpec.All)
            {
                Check(boats.FreeBerth(spec, null, out BoatPose at) && CoastData.SeaDepth(at.x, at.z) > spec.draft + 0.3f, "a berth deep enough for " + spec.id);
                BoatPrice price = rig.life.config.water.Find(spec.id);
                Check(price != null && price.rent_cents_per_minute > 0, "a price for " + spec.id);
                int buy = spec.id == "rowboat" ? 25000 : spec.id == "motorboat" ? 150000 : 1500000;
                int rent = spec.id == "rowboat" ? 25 : spec.id == "motorboat" ? 75 : 300;
                Check(price != null && price.cents == buy && price.rent_cents_per_minute == rent, "the agreed price of " + spec.id);
            }
            rig.places[Ann] = Vector3.zero;
            Check(rig.Read(Ann, "boatdealer").StartsWith("(closed)") && rig.Read(Ann, "boatrent").StartsWith("(closed)") && rig.Read(Ann, "boatpump").StartsWith("(closed)"), "the desks need you there");
        }

        private static void Dealer()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BoatWorld boats, 30000);
            LifePlayer ann = rig.life.Player(Ann);
            string no = boats.Buy(ann, "motorboat", 0, rig.life.config.water.PriceOf("motorboat"), out BoatEntry b);
            Check(b == null && Bank(wallet, Ann) == 30000 && boats.OwnedBy(1).Count == 0, "no money, no boat: " + no);
            Check(boats.Buy(ann, "rowboat", 0, 1, out b).Contains("price has changed") && b == null, "a price that was not shown is refused");
            Check(boats.Buy(ann, "submarine", 0, 0, out b) != null && b == null, "an unknown boat is refused");
            MenuPage page = rig.life.Open(Ann, "boatdealer:rowboat", out _);
            MenuRow row = page.rows.Find(r => r.act.StartsWith("buy"));
            rig.life.Choose(Ann, page.key, page.serial, row.act, "", out _);
            rig.life.Choose(Ann, page.key, page.serial, row.act, "", out _);
            Check(boats.OwnedBy(1).Count == 1 && Bank(wallet, Ann) == 30000 - 25000, "a double click buys one boat");
            b = boats.OwnedBy(1)[0];
            Check(b.locked && BoatWorld.Moored(b) && BoatWorld.AtMarina(b), "it lies locked in the marina");
            Check(boats.TradeIn(b) == 15000, "selling pays less than buying");
            Check(boats.Sell(rig.life.Player(Bob), b.id, 15000).Contains("not your boat") && Bank(wallet, Bob) == 30000, "somebody else cannot sell it");
            Check(boats.Sell(ann, b.id, 25000).Contains("something else") && boats.Find(b.id) != null, "a made up price is refused");
            Check(new StoreReplay(rig).Count(LifeTables.Boats) == 1, "stored with the money");
            BoatWorld again = new BoatWorld(rig.life, new StoreReplay(rig).data);
            Check(again.Find(b.id) != null && again.Find(b.id).owner == 1 && again.Find(b.id).cents == 25000 && again.Find(b.id).locked, "the next server knows it");
            b.pose.x = 0f;
            Check(boats.Sell(ann, b.id, 15000).Contains("not in the marina"), "a boat somewhere else is not sold");
            b.pose.x = 715f;
            boats.Enter(Ann, b);
            Check(boats.Sell(ann, b.id, 15000).Contains("on board"), "nor one with people on it");
            boats.Exit(Ann, true);
            boats.Sell(ann, b.id, 15000);
            boats.Sell(ann, b.id, 15000);
            Check(Bank(wallet, Ann) == 20000 && boats.OwnedBy(1).Count == 0 && new StoreReplay(rig).Count(LifeTables.Boats) == 0, "sold once: " + Bank(wallet, Ann));

            rig = Open(out wallet, out boats);
            for (int i = 0; i < 3; i++)
            {
                Buy(rig, Ann, "yacht");
            }
            long bank = Bank(wallet, Ann);
            boats.Buy(rig.life.Player(Ann), "rowboat", 0, 25000, out b);
            Check(b == null && Bank(wallet, Ann) == bank, "three boats at most");
            Buy(rig, Bob, "yacht");
            Buy(rig, Bob, "yacht");
            Buy(rig, Bob, "yacht");
            bank = Bank(wallet, Cor);
            no = boats.Buy(rig.life.Player(Cor), "yacht", 0, 1500000, out b);
            Check(b == null && no.Contains("full") && Bank(wallet, Cor) == bank, "a full marina takes no money");
            HashSet<string> places = new HashSet<string>();
            foreach (BoatEntry e in boats.All)
            {
                Check(places.Add(e.pose.x + "," + e.pose.z), "every boat has its own berth");
            }
        }

        private static void Keys()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BoatWorld boats);
            BoatEntry b = Buy(rig, Ann, "motorboat");
            Check(boats.Enter(Bob, b).Contains("locked"), "a locked boat stays closed for others");
            Check(boats.ToggleLock(rig.life.Player(Bob), b.id).Contains("not your"), "others cannot unlock it");
            boats.ToggleLock(rig.life.Player(Ann), b.id);
            boats.Enter(Bob, b);
            Check(b.crew.SeatOf(Bob) == 1, "a passenger never gets the helm");
            boats.Enter(Ann, b);
            Check(b.crew.Driver == Ann && b.crew.Count == 2, "the owner steers");
            b.pose.speed = 8f;
            Check(boats.Exit(Bob, false).Contains("Slow down") && b.crew.Count == 2, "not off a fast boat");
            b.pose.speed = 0f;
            boats.Exit(Ann, false);
            boats.Exit(Bob, false);
            Check(b.crew.Count == 0, "both are off");
            rig.inFront = Bob;
            long bank = Bank(wallet, Ann);
            boats.GiveKey(rig.life.Player(Ann), b.id, 1000);
            Check(BoatWorld.HasKey(b, 2) && bank - Bank(wallet, Ann) == 1000, "a key costs what was said");
            Check(boats.GiveKey(rig.life.Player(Ann), b.id, 1000).Contains("already") && bank - Bank(wallet, Ann) == 1000, "not twice");
            Check(new BoatWorld(rig.life, new StoreReplay(rig).data).Find(b.id).keys.Contains(2), "the key is stored");
            boats.Enter(Bob, b);
            Check(b.crew.Driver == Bob, "with a key one steers");
            Check(boats.Sell(rig.life.Player(Bob), b.id, boats.TradeIn(b)).Contains("not your boat"), "but a key is no ownership");
            boats.Exit(Bob, true);
            boats.TakeKeys(rig.life.Player(Ann), b.id);
            Check(!BoatWorld.HasKey(b, 2) && new StoreReplay(rig).Count(LifeTables.BoatKeys) == 0, "and it can be taken back");
            b.pose = new BoatPose { x = -246f, z = -9f };
            boats.Enter(Ann, b);
            boats.Exit(Ann, true);
            Check(BoatWorld.Moored(b), "left next to a public dock it is tied up there");
        }

        private static void Renting()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BoatWorld boats, 100000);
            rig.places[Ann] = BoatPlaces.Rental;
            LifePlayer ann = rig.life.Player(Ann);
            MenuPage page = rig.life.Open(Ann, "boatrent", out _);
            MenuRow row = page.rows.Find(r => r.act.StartsWith("rent 1"));
            rig.life.Choose(Ann, page.key, page.serial, row.act, "", out _);
            rig.life.Choose(Ann, page.key, page.serial, row.act, "", out _);
            Check(Bank(wallet, Ann) == 100000 - 750 && boats.RentalOf(1) != null, "a double click rents one boat: " + Bank(wallet, Ann));
            BoatEntry b = boats.RentalOf(1).boat;
            Check(boats.Rent(ann, "rowboat", 250).Contains("already"), "one rental at a time");
            Check(boats.Sell(ann, b.id, 0).Contains("not your boat") && boats.ToggleLock(ann, b.id).Contains("not your") && boats.GiveKey(ann, b.id, 1000).Contains("not your"), "a rented boat is not sold, locked or shared");
            Check(new StoreReplay(rig).Count(LifeTables.Boats) == 0 && new StoreReplay(rig).Count(LifeTables.BoatRentals) == 1, "only the rental is stored");
            rig.Pass(130f);
            b.pose.x = 100f;
            Check(boats.Return(ann).Contains("not in the marina") && boats.RentalOf(1) != null, "it has to come back to the marina");
            b.pose.x = 715f;
            boats.Return(ann);
            boats.Return(ann);
            Check(Bank(wallet, Ann) == 100000 - 750 + 7 * 75 && boats.RentalOf(1) == null && boats.Find(b.id) == null, "7 whole minutes come back, once: " + Bank(wallet, Ann));
            Check(new StoreReplay(rig).Count(LifeTables.BoatRentals) == 0, "nothing is left in the store");
        }

        private static void RentingEnds()
        {
            // The money runs out: 10 minutes and one more.
            LifeRig rig = Open(out TestWalletService wallet, out BoatWorld boats, 825);
            wallet.TryTransfer(Wallets.PlayerAccount(Ann), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Bank, wallet.GetCash(Wallets.PlayerAccount(Ann)), "test");
            boats.Rent(rig.life.Player(Ann), "motorboat", 750);
            BoatEntry b = boats.RentalOf(1).boat;
            boats.Enter(Ann, b);
            rig.Pass(605f);
            Check(boats.RentalOf(1) != null && Bank(wallet, Ann) == 0, "the 11th minute is paid by itself");
            rig.Pass(60f);
            Check(boats.RentalOf(1) == null && Bank(wallet, Ann) == 0 && b.crew.Count == 0 && boats.Find(b.id) == null, "without money the rental ends and nobody is left on a boat that is gone");

            // The server stops: the next one pays back, once.
            rig = Open(out wallet, out boats, 100000);
            boats.Rent(rig.life.Player(Ann), "yacht", 3000);
            rig.Pass(61f);
            StoreReplay replay = new StoreReplay(rig);
            BoatWorld next = new BoatWorld(rig.life, replay.data) { Spawner = x => null, Storm = () => 0f };
            next.Second();
            next.Second();
            Check(Bank(wallet, Ann) == 100000 - 3000 + 8 * 300, "a restart pays the unused minutes back once: " + Bank(wallet, Ann));
            Check(new StoreReplay(rig).Count(LifeTables.BoatRentals) == 0, "and the row is gone");

            // Gone for long.
            rig = Open(out wallet, out boats, 100000);
            boats.Rent(rig.life.Player(Bob), "rowboat", 250);
            BoatEntry row = boats.RentalOf(2).boat;
            boats.Enter(Bob, row);
            rig.life.Leave(Bob);
            Check(row.crew.Count == 0, "who disconnects is off the boat");
            rig.Pass(310f);
            Check(boats.RentalOf(2) == null && Bank(wallet, Bob) == 100000 - 250 + 4 * 25, "after five minutes away it ends, the rest is paid back: " + Bank(wallet, Bob));

            boats.Storm = () => 1f;
            Check(boats.Rent(rig.life.Player(Ann), "rowboat", 250).Contains("storm") && Bank(wallet, Ann) == 100000, "no small boats in a storm");
        }

        private static void Pump()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BoatWorld boats);
            BoatEntry b = Buy(rig, Ann, "motorboat");
            rig.places[Ann] = BoatPlaces.Pump;
            b.pose.x = 0f;
            Check(rig.Read(Ann, "boatpump").Contains("alongside"), "a boat far away gets nothing");
            b.pose.x = 738f;
            b.pose.z = 157f;
            b.fuel = 10f;
            long bank = Bank(wallet, Ann);
            boats.Fuel(rig.life.Player(Ann), 2100);
            Check(Mathf.Abs(b.fuel - 20f) < 0.01f && bank - Bank(wallet, Ann) == 2100, "10 L for 21.00: " + b.fuel);
            boats.Fuel(rig.life.Player(Ann), 999999);
            Check(Mathf.Abs(b.fuel - 60f) < 0.01f && bank - Bank(wallet, Ann) == 2100 + 8400, "full, and not a cent more: " + (bank - Bank(wallet, Ann)));
            Check(boats.Fuel(rig.life.Player(Ann), 999999).Contains("full") && bank - Bank(wallet, Ann) == 10500, "a full tank costs nothing");
            Check(boats.Fuel(rig.life.Player(Bob), 1000).Contains("Bring your boat"), "not into the boat of somebody else");
        }

        private static void Lost()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BoatWorld boats);
            LifePlayer ann = rig.life.Player(Ann);
            BoatEntry b = Buy(rig, Ann, "motorboat");
            boats.Enter(Ann, b);
            boats.Storm = () => 1f;
            rig.life.config.water.capsize_percent_per_minute = 100;
            rig.Pass(200f);
            Check(!b.sunk, "tied up in the marina nothing happens in a storm");
            b.pose = OpenSea();
            rig.Pass(50f);
            Check(!b.sunk && rig.told.Exists(t => t.Contains("too high")), "at sea there is a warning and time to get away");
            for (int i = 0; i < 40 && !b.sunk; i++)
            {
                rig.Pass(60f);
            }
            Check(b.sunk && b.crew.Count == 0, "then it goes over and everybody is in the water");
            Check(boats.Enter(Ann, b) != null && boats.Sell(ann, b.id, boats.TradeIn(b)).Contains("bottom"), "a wreck is not sailed or sold");
            boats.Storm = () => 0f;
            long cents = rig.life.config.water.RecoveryOf("motorboat");
            Check(cents == 3000, "getting it back costs " + cents);
            Check(boats.Recover(rig.life.Player(Bob), b.id, cents).Contains("not your"), "only the owner gets it back");
            StoreReplay sunk = new StoreReplay(rig);
            Check(new BoatWorld(rig.life, sunk.data).Find(b.id).sunk, "it is still on the bottom after a restart");
            long bank = Bank(wallet, Ann);
            string first = rig.Choose(Ann, "tow", "Bring it back");
            string second = boats.Recover(ann, b.id, cents);
            Check(!b.sunk && BoatWorld.AtMarina(b) && bank - Bank(wallet, Ann) == cents, "the page brings it back and takes the fee once: " + first + " / " + second);
            b.pose = OpenSea();
            boats.Recover(ann, b.id, cents);
            Check(BoatWorld.Moored(b) && bank - Bank(wallet, Ann) == 2 * cents, "a boat left at sea comes back the same way");
            wallet.TryTransfer(Wallets.PlayerAccount(Ann), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Bank, wallet.GetCash(Wallets.PlayerAccount(Ann)), "test");
            wallet.TryTransfer(Wallets.PlayerAccount(Ann), MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, Bank(wallet, Ann), "test");
            b.pose = OpenSea();
            boats.Recover(ann, b.id, cents);
            Check(!BoatWorld.Moored(b) && Bank(wallet, Ann) == 0, "without money it stays where it is");

            boats.Rent(rig.life.Player(Cor), "rowboat", 250);
            BoatEntry rented = boats.RentalOf(3).boat;
            boats.Enter(Cor, rented);
            boats.Capsize(rented);
            Check(boats.RentalOf(3) == null && rented.crew.Count == 0 && new StoreReplay(rig).Count(LifeTables.BoatRentals) == 0, "a rented boat that goes over ends the rental");
            rig.Pass(30f);
            Check(boats.Find(rented.id) == null, "and the wreck goes away");
        }

        private static BoatPose OpenSea()
        {
            return new BoatPose { x = 0f, z = CoastData.Limits.yMin + 30f };
        }

        private static void Admins()
        {
            LifeRig rig = Open(out TestWalletService wallet, out BoatWorld boats);
            Check(rig.life.Admin("t", "giveboat", new List<string> { "Bob", "yacht" }).Contains("Bob has boat"), "an admin gives a boat");
            BoatEntry b = boats.OwnedBy(2)[0];
            Check(boats.TradeIn(b) == 0, "a gift is worth nothing at the dealer");
            b.sunk = true;
            string id = b.id.ToString();
            rig.life.Admin("t", "returnboat", new List<string> { id });
            Check(!b.sunk && rig.life.Admin("t", "boats", new List<string>()).Contains("Bob\tyacht\tmarina"), "brings it back");
            rig.life.Admin("t", "removeboat", new List<string> { id });
            Check(boats.OwnedBy(2).Count == 0 && new StoreReplay(rig).Count(LifeTables.Boats) == 0, "and takes it away");
            boats.Rent(rig.life.Player(Ann), "rowboat", 250);
            rig.life.Admin("t", "endrental", new List<string> { "Ann" });
            Check(boats.RentalOf(1) == null && Bank(wallet, Ann) == 10000000, "ending a rental pays back");
            Check(LifeWorld.IsAdminCommand("giveboat") && rig.life.Admin("t", "removeboat", new List<string> { "-1" }).Contains("no boat"), "odd numbers are refused");
        }
    }
}
