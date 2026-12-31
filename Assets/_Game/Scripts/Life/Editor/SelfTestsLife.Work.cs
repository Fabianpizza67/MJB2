using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Server;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>Buying, the food bank, jobs, the time on duty and the pay at midnight.</summary>
    public static partial class SelfTestsLife
    {
        static partial void More()
        {
            Buying();
            FoodBank();
            Taking();
            Duty();
            Midnight();
            MissedMidnight();
            Working();
            Law();
            Welcome();
            IdCard();
            Help();
            Stability();
        }

        private static void Buying()
        {
            TestWalletService wallet = LifeRig.Money(2000, 5000);
            string ann = Wallets.PlayerAccount(Ann);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            long bread = Array.Find(rig.life.config.shops.supermarket, p => p.item == "bread_roll").cents;
            Check(rig.Choose(Ann, "market", "Bread").Contains("Walk up") && wallet.GetBank(ann) == 5000, "nobody buys from far away");
            rig.desk = DeskKind.MarketTill;
            string answer = rig.Choose(Ann, "market", "Bread");
            Check(rig.Count(Ann, "bread_roll") == 1 && wallet.GetBank(ann) == 5000 - bread && wallet.GetCash(ann) == 2000, "bread costs its price, paid by card: " + answer);
            LifeChange last = rig.stored[rig.stored.Count - 1];
            Check(last.money.Count == 1 && last.rows.Count > 0, "money and goods are stored together");
            rig.Choose(Ann, "market", "Pay with");
            rig.Choose(Ann, "market", "How many");
            rig.Choose(Ann, "market", "Bread");
            Check(rig.Count(Ann, "bread_roll") == 3 && wallet.GetCash(ann) == 2000 - 2 * bread, "two at a time, paid with cash");

            // The same page twice: a double click buys once.
            MenuPage page = rig.life.Open(Bob, "market", out _);
            string act = page.rows.Find(r => r.text.Contains("Bread")).act;
            rig.life.Choose(Bob, "market", page.serial, act, string.Empty, out _);
            rig.life.Choose(Bob, "market", page.serial, act, string.Empty, out _);
            Check(rig.Count(Bob, "bread_roll") == 1 && wallet.GetBank(Wallets.PlayerAccount(Bob)) == 5000 - bread, "a double click buys once");
            MenuPage cors = rig.life.Open(Cor, "market", out _);
            rig.life.Choose(Cor, "market", cors.serial, "buy pistol", string.Empty, out string no);
            Check(rig.Count(Cor, "pistol") == 0 && wallet.GetBank(Wallets.PlayerAccount(Cor)) == 5000, "what is not on the list is not for sale: " + no);

            rig.Give(Cor, "backpack");
            Pack full = rig.life.Items.PackOf(3);
            while (full.Room(Items.Find("repair_kit")) > 0)
            {
                rig.Give(Cor, "repair_kit");
            }
            long before = wallet.GetBank(Wallets.PlayerAccount(Cor));
            Check(rig.Choose(Cor, "market", "Bread").Contains("full") && wallet.GetBank(Wallets.PlayerAccount(Cor)) == before, "with full pockets nothing is paid");

            wallet = LifeRig.Money(0, 10);
            rig.desk = DeskKind.CafeCounter;
            rig.Pass(1f);
            string poor = rig.Choose(Bob, "cafe", "Coffee");
            Check(rig.Count(Bob, "coffee") == 0 && wallet.GetBank(Wallets.PlayerAccount(Bob)) == 10, "without money no coffee: " + poor);
            long day = Price(rig, "bread_roll") * 2 + Price(rig, "sandwich") + Price(rig, "water") * 2 + Price(rig, "apple");
            Check(day <= rig.life.config.jobs.pay_cents * 15 / 100, "a day of food is about a tenth of a day's pay: " + day + " cents");
        }

        private static long Price(LifeRig rig, string item)
        {
            return Array.Find(rig.life.config.shops.supermarket, p => p.item == item)?.cents ?? 0;
        }

        private static void FoodBank()
        {
            LifeRig.Money(0, 50000);
            LifeRig rig = new LifeRig { desk = DeskKind.FoodBank }.Join(Ann);
            int most = rig.life.config.shops.food_bank_meals_per_day;
            for (int i = 0; i < most + 2; i++)
            {
                rig.Choose(Ann, "foodbank", "Take a meal");
            }
            Check(rig.Count(Ann, "meal_box") == most && rig.Count(Ann, "water") == most, "new players get " + most + " meals a day and no more");
            rig.life.Leave(Ann);
            rig.life.Join(Ann);
            rig.Choose(Ann, "foodbank", "Take a meal");
            Check(rig.Count(Ann, "meal_box") == most, "logging in again gives no extra meals");
            rig.now = rig.now.AddDays(1);
            rig.Choose(Ann, "foodbank", "Take a meal");
            Check(rig.Count(Ann, "meal_box") == most + 1, "the next day there is food again");
            LifeRig.Money(10000, 50000);
            LifeRig rich = new LifeRig { desk = DeskKind.FoodBank }.Join(Ann);
            rich.Choose(Ann, "foodbank", "Take a meal");
            Check(rich.Count(Ann, "meal_box") == 0, "with 600 euro or more there is no free food");
        }

        private static void Taking()
        {
            LifeRig.Money(0, 0);
            LifeRig rig = new LifeRig { desk = DeskKind.JobBoard }.Join(Ann);
            rig.Choose(Ann, "jobs", "Become harbour");
            string second = rig.Choose(Ann, "jobs", "Become police");
            Check(rig.life.HasJob(1, Jobs.Port) && !rig.life.HasJob(1, Jobs.Police), "one government job at a time: " + second);
            rig.Choose(Ann, "jobs", "Become cafe");
            rig.Choose(Ann, "jobs", "Become shop");
            rig.Choose(Ann, "jobs", "Become parcel");
            Check(rig.life.HasJob(1, Jobs.Cafe) && rig.life.HasJob(1, Jobs.Market) && rig.life.HasJob(1, Jobs.Courier), "and any number of company jobs");
            rig.Choose(Ann, "jobs", "Quit as harbour");
            rig.Choose(Ann, "jobs", "Become police");
            Check(!rig.life.HasJob(1, Jobs.Port) && rig.life.HasJob(1, Jobs.Police), "after quitting another government job is fine");
            Check(rig.life.Admin("test", "setjob", new List<string> { "Ann", "port" }).Contains("is now") && !rig.life.HasJob(1, Jobs.Police), "an admin's setjob goes before the old government job");
            Check(rig.life.Admin("test", "clearjob", new List<string> { "Ann" }).Contains("no longer") && !rig.life.HasJob(1, Jobs.Cafe), "clearjob takes them all");
        }

        private static void Duty()
        {
            LifeRig.Money(0, 0);
            LifeRig rig = new LifeRig().Join(Ann);
            rig.life.TakeJob(1, Jobs.Port);
            Check(rig.Choose(Ann, "port", "Start work").Contains("Walk up"), "work starts at the workplace");
            rig.desk = DeskKind.HarbourDesk;
            Check(rig.Choose(Ann, "post", "Start work").Length > 0 && !rig.life.OnDuty(Ann, Jobs.Courier), "not in somebody else's job");
            rig.Choose(Ann, "port", "Start work");
            Check(rig.life.OnDuty(Ann, Jobs.Port) && rig.life.Player(Ann).uniform == Jobs.Find(Jobs.Port).uniform, "at work, in uniform");
            rig.Pass(1200f);
            int minutes = rig.life.MinutesToday(1, Jobs.Port);
            Check(minutes == rig.life.config.jobs.idle_minutes, "who does nothing only gets the first minutes counted: " + minutes);
            rig.life.Player(Ann).idle = 0f;
            rig.Pass(120f);
            Check(rig.life.MinutesToday(1, Jobs.Port) == minutes + 2, "and it goes on after doing something");
            rig.Choose(Ann, "port", "Stop work");
            rig.life.Player(Ann).idle = 0f;
            rig.Pass(120f);
            Check(rig.life.MinutesToday(1, Jobs.Port) == minutes + 2 && rig.life.Player(Ann).uniform == 0, "after work the time stands still and the uniform is off");
        }

        private static void Work(LifeRig rig, ulong who, string job, int minutes)
        {
            rig.desk = Jobs.Find(job).desk;
            rig.life.ClockIn(rig.life.Player(who), job);
            for (int i = 0; i < minutes; i++)
            {
                rig.life.Player(who).idle = 0f;
                rig.Pass(60f);
            }
            rig.life.ClockOut(rig.life.Player(who));
        }

        private static void Midnight()
        {
            TestWalletService wallet = LifeRig.Money(0, 0);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            // Still the 22nd in Amsterdam at 22:00 UTC, and the 23rd from 23:00 UTC on.
            rig.now = new DateTime(2026, 12, 22, 19, 0, 0, DateTimeKind.Utc);
            foreach (string job in new[] { Jobs.Port, Jobs.Cafe, Jobs.Market })
            {
                rig.life.TakeJob(1, job);
            }
            rig.life.TakeJob(2, Jobs.Courier);
            Work(rig, Ann, Jobs.Port, 16);
            Work(rig, Ann, Jobs.Cafe, 16);
            Work(rig, Ann, Jobs.Market, 16);
            Work(rig, Bob, Jobs.Courier, 14);
            string ann = Wallets.PlayerAccount(Ann);
            rig.now = new DateTime(2026, 12, 22, 22, 59, 50, DateTimeKind.Utc);
            rig.Pass(5f);
            Check(wallet.GetBank(ann) == 0, "nothing is paid before midnight");
            rig.Pass(10f);
            Check(wallet.GetBank(ann) == rig.life.config.jobs.daily_cap_cents, "three jobs pay up to the most of a day: " + wallet.GetBank(ann));
            Check(wallet.GetBank(Wallets.PlayerAccount(Bob)) == 0, "14 minutes is not enough");
            rig.Pass(300f, 10f);
            rig.now = rig.now.AddDays(1);
            rig.Pass(5f);
            Check(wallet.GetBank(ann) == rig.life.config.jobs.daily_cap_cents, "a day is paid once");
            // Paid by hand counts for midnight too.
            Work(rig, Ann, Jobs.Port, 5);
            string forced = rig.life.Admin("test", "forcepay", new List<string> { "Ann" });
            string twice = rig.life.Admin("test", "forcepay", new List<string> { "Ann" });
            long after = wallet.GetBank(ann);
            rig.now = rig.now.AddDays(1);
            rig.Pass(5f);
            Check(after == rig.life.config.jobs.daily_cap_cents + rig.life.config.jobs.pay_cents && wallet.GetBank(ann) == after, "forcepay pays once and not again at midnight: " + forced + " / " + twice);
        }

        /// <summary>The server was off at midnight. Through the real queue, store and wallet.</summary>
        private static void MissedMidnight()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            WriteQueue queue = new WriteQueue(store);
            try
            {
                long ann = Account(store, "Pann");
                DbWalletService wallet = new DbWalletService(queue);
                Wallets.SetService(wallet);
                LifeRig rig = new LifeRig(new LifeSaver(queue), store.LoadLife());
                rig.owners[Ann] = ann;
                rig.life.WalletOf = id => WalletAccounts.ForAccount(rig.owners[id]);
                rig.Join(Ann);
                rig.now = new DateTime(2026, 12, 22, 19, 0, 0, DateTimeKind.Utc);
                rig.life.TakeJob(ann, Jobs.Port);
                Work(rig, Ann, Jobs.Port, 20);
                rig.life.Leave(Ann);
                Flush(queue);
                long start = store.LoadLife().people.Find(p => p.id == ann).bankCents;
                // Twenty minutes: a little more than the pay of the shortest day.
                const long pay = 11100;
                for (int i = 0; i < 2; i++)
                {
                    // Two starts, one and two days later. Nobody is connected.
                    wallet = new DbWalletService(queue);
                    Wallets.SetService(wallet);
                    LifeRig next = new LifeRig(new LifeSaver(queue), store.LoadLife());
                    next.owners.Clear();
                    next.life.OpenWallet = wallet.Load;
                    next.now = new DateTime(2026, 12, 24 + i, 9, 0, 0, DateTimeKind.Utc);
                    next.Pass(3f);
                    Flush(queue);
                    long now = store.LoadLife().people.Find(p => p.id == ann).bankCents;
                    Check(now == start + pay, i == 0 ? "a missed midnight is paid at the next start: " + (now - start) : "and not again at the start after that");
                }
            }
            finally
            {
                queue.Dispose();
            }
        }

        private static void Working()
        {
            LifeRig.Money(0, 0);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            foreach (string job in new[] { Jobs.Port, Jobs.Cafe, Jobs.Courier })
            {
                rig.life.TakeJob(1, job);
            }
            LifePlayer ann = rig.life.Player(Ann);
            // Crates.
            rig.life.ClockIn(ann, Jobs.Port);
            rig.places[Ann] = LifeWorld.CratePile + Vector3.right * 40f;
            rig.life.UseSpot(Ann, LifeWorld.TakeCrate);
            Check(!ann.crate, "no crate from far away");
            rig.places[Ann] = LifeWorld.CratePile;
            rig.life.UseSpot(Ann, LifeWorld.TakeCrate);
            rig.life.UseSpot(Ann, LifeWorld.PutCrate);
            Check(ann.crate, "a crate is taken on the quay and not put down there");
            rig.places[Ann] = LifeWorld.BayAt(ann.bay);
            rig.Pass(2f);
            rig.life.UseSpot(Ann, LifeWorld.PutCrate);
            Check(!ann.crate && ann.jobsDone == 1, "and put down in its bay");
            rig.life.ClockOut(ann);
            // Customers.
            rig.desk = DeskKind.CafeCounter;
            rig.Pass(30f);
            Check(rig.life.Customers.Count == 0, "no customers for work when nobody works");
            rig.life.ClockIn(ann, Jobs.Cafe);
            rig.Pass(60f);
            Check(rig.life.Customers.Count > 0, "customers come");
            ShopCustomer first = rig.life.Customers[0];
            int wants = first.wants.Count;
            string wrong = Array.Find(rig.life.config.shops.cafe, p => !first.wants.Contains(p.item)).item;
            MenuPage page = rig.life.Open(Ann, "cafe", out _);
            rig.life.Choose(Ann, "cafe", page.serial, "hand " + first.id + " " + wrong, string.Empty, out string no);
            Check(first.wants.Count == wants, "the wrong thing is not taken: " + no);
            while (first.wants.Count > 0)
            {
                page = rig.life.Open(Ann, "cafe", out _);
                rig.life.Choose(Ann, "cafe", page.serial, "hand " + first.id + " " + first.wants[0], string.Empty, out _);
            }
            Check(!new List<ShopCustomer>(rig.life.Customers).Contains(first), "a customer with everything leaves");
            rig.life.ClockOut(ann);
            rig.Pass(2f);
            Check(rig.life.Customers.Count == 0, "and the others too when the work stops");
            // Parcels.
            rig.desk = DeskKind.PostDesk;
            rig.Choose(Ann, "post", "Start work");
            rig.Choose(Ann, "post", "parcels");
            int parcels = ann.parcels.Count;
            Check(parcels == rig.life.config.jobs.parcels_per_round && rig.Read(Ann, "myjobs").Contains(ann.parcels[0].street), "parcels with an address on the phone");
            rig.places[Ann] = LifeWorld.DoorOf(ann.parcels[0]) + Vector3.forward * 20f;
            rig.life.UseSpot(Ann, LifeWorld.Deliver);
            Check(ann.parcels.Count == parcels, "a parcel is delivered at the door only");
            rig.places[Ann] = LifeWorld.DoorOf(ann.parcels[0]);
            rig.Pass(2f);
            rig.life.UseSpot(Ann, LifeWorld.Deliver);
            Check(ann.parcels.Count == parcels - 1, "and then it is gone");
        }
    }
}
