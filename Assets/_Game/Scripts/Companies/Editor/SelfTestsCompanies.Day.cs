using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Freight.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Staff, pay and rent at midnight, days that were missed, the admin commands, and a whole day in which nothing may appear or get lost.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void Hire(LifeRig rig, Company c, ulong who, string name)
        {
            rig.life.Companies.Invite(c, rig.life.FindPerson(name));
            string answer = rig.Choose(who, "company", "Say yes");
            Check(c.Works(rig.owners[who]), "hired: " + answer);
        }

        private static void Midnight(LifeRig rig, int days = 1)
        {
            DateTime local = DutchTime.FromUtc(rig.now);
            rig.now += local.Date.AddDays(days).AddMinutes(1) - local;
            rig.life.Tick(1f);
        }

        private static void Working()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            string bob = Wallets.PlayerAccount(Bob);
            rig.desk = DeskKind.JobBoard;
            Check(!rig.Read(Bob, "cojobs").Contains("Anns"), "a company that is not listed is not on the board");
            rig.Choose(Ann, "costaff:" + c.id, "On the job board");
            rig.Choose(Bob, "cojobs", "Ask for work at Anns");
            Check(c.StaffOf(2).state == StaffState.Asked && !c.May(2, Rights.Restock), "asking is not working yet");
            rig.Choose(Ann, "costaff:" + c.id, "Hire Bob");
            Check(c.Works(2) && all.HasKey(2, c) && c.May(2, Rights.Restock) && !c.May(2, Rights.Prices) && !c.May(2, Rights.Manage), "hired with a key, to restock and for the register");
            Check(rig.Read(Bob, "co:" + c.id).Contains("not your company"), "somebody without office work does not see the company app");
            string role = "corole:" + c.id + "." + c.StaffOf(2).role;
            rig.Choose(Ann, role, "Set this pay", "80");
            rig.Choose(Ann, role, "Prices:");
            Check(c.StaffOf(2).pay == 8000 && c.May(2, Rights.Prices), "pay and rights of a role can be changed, for everybody who has it");

            // Next to a government job, and not counted in what the town pays at most.
            rig.life.TakeJob(2, Jobs.Port);
            Enter(rig, c, FittingKind.Register, Bob);
            rig.Choose(Bob, Key(c, FittingKind.Register), "Start working");
            Check(rig.life.Player(Bob).duty == c.Duty && rig.life.TaskOf(2).todo.Exists(t => t.Contains("At work: Anns Winkel")) && !rig.life.TaskOf(2).text.Contains("At work"), "at work at the register");
            for (int i = 0; i < 16; i++)
            {
                rig.Pass(60f);
                rig.life.Player(Bob).idle = 0f;
            }
            Check(rig.life.ClockOut(rig.life.Player(Bob)).Contains("16 minutes"), "the time counts");
            long before = wallet.GetBank(bob);
            all.PutIn(rig.life.Player(Ann), c, 20000);
            Midnight(rig);
            Check(wallet.GetBank(bob) == before + 8000 && wallet.GetBank(c.Account) == 20000 - 8000 - 2000, "paid at midnight by the company, and the rent too: " + wallet.GetBank(c.Account));
            Midnight(rig);
            Check(wallet.GetBank(bob) == before + 8000, "once");

            // Not enough money: written down, paid as soon as there is some.
            rig.life.Companies.TakeOut(rig.life.Player(Ann), c, wallet.GetBank(c.Account));
            Enter(rig, c, FittingKind.Register, Bob);
            rig.Choose(Bob, Key(c, FittingKind.Register), "Start working");
            for (int i = 0; i < 16; i++)
            {
                rig.Pass(60f);
                rig.life.Player(Bob).idle = 0f;
            }
            all.PartWays(c, c.StaffOf(2));
            Check(rig.life.Player(Bob).duty.Length == 0 && !c.Works(2) && !all.HasKey(2, c), "quitting ends the work and gives the key back");
            Midnight(rig);
            Check(c.owed.Count == 1 && c.owed[0].cents == 8000 && wallet.GetBank(bob) == before + 8000, "what cannot be paid is owed, also to somebody who left");
            Midnight(rig);
            Check(c.owed.Count == 1 && c.StaffOf(2) == null, "still once");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.Find(c.id).owed.Count == 1, "after a restart it is still owed");
            Check(all.TakeOut(rig.life.Player(Ann), c, 1).Contains("owed"), "nobody takes money out before the staff is paid");
            all.PutIn(rig.life.Player(Ann), c, 15000);
            Check(c.owed.Count == 0 && wallet.GetBank(bob) == before + 16000 && c.premises.unpaidDays == 0, "new money pays the staff first, then the rent");
            Check(all.Invite(c, rig.life.FindPerson("Ann")).Contains("owner"), "the owner is not staff");
        }

        private static void Unpaid()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            Fill(rig, c, 0, "milk", 5, "1.00");
            rig.life.Tick(1f);
            Midnight(rig);
            Midnight(rig);
            Check(c.premises != null && c.premises.unpaidDays == 2 && rig.told.Exists(t => t.Contains("could not pay the rent")), "two days without rent: still there, and the owner knows");
            all.PutIn(rig.life.Player(Ann), c, 2500);
            Check(c.premises.unpaidDays == 1 && wallet.GetBank(c.Account) == 500, "money pays whole days");
            Midnight(rig, 3);
            Check(c.premises == null && all.At(Shop) == null && LooseCrates.Of(rig, c, "milk") == 5 && c.fittings.Count == 0 && LooseCrates.Of(rig, c, FittingItem.Of(FittingKind.Shelf)) == 1 && LooseCrates.Of(rig, c, FittingItem.Of(FittingKind.Register)) == 1, "days without the server count, and at three the building is free again");
            CityGame.Freight.Crate milk = LooseCrates.Standing(rig, c).Find(x => x.item == "milk");
            rig.places[Ann] = rig.places[Bob] = milk.at;
            Check(LooseCrates.Standing(rig, c).Count == 3 && (milk.at - rig.life.Freight.DoorOf(1L).Place).magnitude < 12f, "its goods stand in a crate at the front door of the owner");
            Check(rig.life.Freight.Grab(rig.life.Player(Bob), milk.id, 99).Contains("not yours") && rig.life.Freight.Grab(rig.life.Player(Ann), milk.id, 99).Contains("pockets") && rig.Count(Ann, "milk") == 5 && LooseCrates.Of(rig, c, "milk") == 0, "only she takes them out, once");
            rig.desk = DeskKind.CompanyDesk;
            Check(all.Rent(rig.life.Player(Ann), c, Shop) == null && c.fittings.Count == 0 && LooseCrates.Of(rig, c) == 2, "renting again gives no second shelf and register: they are in the crates");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            next.life.Companies.Hour = () => 12f;
            next.now = rig.now.AddDays(2);
            wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, 100000, "test");
            long had = wallet.GetBank(c.Account);
            next.life.Tick(1f);
            Check(had - wallet.GetBank(c.Account) == 4000 && next.life.Companies.Find(c.id).premises.unpaidDays == 0, "a server that was off for two days takes two days of rent, once: " + (had - wallet.GetBank(c.Account)));
            next.life.Tick(1f);
            Check(had - wallet.GetBank(c.Account) == 4000, "and not again");
        }

        private static void Admins()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            string Say(string name, params string[] args) => rig.life.Admin("Tester", name, new List<string>(args));
            Check(LifeWorld.IsAdminCommand("companies") && Say("companies").Contains("Anns Winkel") && Say("company", "1").Contains("Marktstraat 1"), "the list and one company");
            Say("givecompany", "Anns", "Winkel", "12.50");
            Check(wallet.GetBank(c.Account) == 1250 && Say("takecompany", "1", "50").Contains("does not have") && Say("givecompany", "1", "-5").Contains("above 0"), "money can be given, and not more taken than there is");
            Say("takecompany", "1", "2.50");
            Check(wallet.GetBank(c.Account) == 1000 && Say("townmoney").Contains("Companies on 2026-12-22"), "and taken");
            Check(Say("salestax", "7,5").Contains("7.5") && rig.life.Companies.SalesTax == 7.5f && Say("townrule", "sales_tax_percent", "99").Contains("from 0 to 60") && Say("townrules").Contains("changed"),
                "the town changes the sales tax while the server runs");
            Check(new LifeRig(null, new StoreReplay(rig).data).life.Companies.SalesTax == 7.5f && Say("townrule", "sales_tax_percent", "file").Contains("5") && rig.life.Companies.SalesTax == 5f,
                "it is kept over a restart, and can follow the config file again");
            Say("freezecompany", "1");
            Fill(rig, c, 0, "milk", 5, "1.00");
            Check(c.frozen && !rig.life.Companies.IsOpen(c) && rig.life.Companies.TakeOut(rig.life.Player(Ann), c, 100).Contains("froze"), "a frozen company stands still");
            Say("unfreezecompany", "1");
            long before = wallet.GetBank(Wallets.PlayerAccount(Ann));
            Say("deletecompany", "1");
            Check(rig.life.Companies.Count == 0 && wallet.GetBank(Wallets.PlayerAccount(Ann)) == before + 1000 && rig.life.Companies.At(Shop) == null, "deleting sends the money to the owner and frees the building");
            StoreReplay stored = new StoreReplay(rig);
            Check(stored.Count(LifeTables.Companies) + stored.Count(LifeTables.Premises) + stored.Count(LifeTables.Stock) + stored.Count(LifeTables.Fittings) == 0 && stored.Count(LifeTables.CompanyLedger) > 0,
                "nothing is left of it but the books");
        }

        /// <summary>
        /// Everything together for a day. All money is counted: people, companies, the town and the outside world; the books must say the same as the accounts,
        /// and what is stored must be what is in memory. The same for goods.
        /// </summary>
        private static void WholeDay()
        {
            TestWalletService wallet = LifeRig.Money(100000, 200000);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            CompanyWorld all = rig.life.Companies;
            float hour = 6f;
            all.Hour = () => hour;
            all.Watched = b => rig.life.random.Next(2) == 0;
            all.Found(rig.life.Player(Ann), "Ochtend", out Company a);
            all.Found(rig.life.Player(Bob), "Middag", out Company b);
            all.Rent(rig.life.Player(Ann), a, Shop);
            all.Rent(rig.life.Player(Bob), b, 304);
            Company[] shops = { a, b };
            ulong[] owners = { Ann, Bob };
            for (int i = 0; i < 2; i++)
            {
                all.PutIn(rig.life.Player(owners[i]), shops[i], 100000);
                all.SetHours(rig.life.Player(owners[i]), shops[i], "6-23");
                all.SetOpen(rig.life.Player(owners[i]), shops[i], true);
            }
            Hire(rig, a, Cor, "Cor");
            rig.life.BeginDuty(rig.life.Player(Cor), a.Duty, 0);
            System.Random luck = new System.Random(17);
            string[] goods = { "apple", "milk", "sandwich", "cheese", "bread_roll" };
            int bought = 0;
            int low = 0;
            for (int step = 0; step < 34; step++)
            {
                hour = 6f + step * 0.5f;
                for (int i = 0; i < 2; i++)
                {
                    LifePlayer owner = rig.life.Player(owners[i]);
                    Company c = shops[i];
                    string item = goods[luck.Next(goods.Length)];
                    int left = LooseCrates.Of(rig, c);
                    all.BuyCrate(owner, c, item, false);
                    bought += LooseCrates.Of(rig, c) - left;
                    foreach (CityGame.Freight.Crate box in LooseCrates.Standing(rig, c))
                    {
                        rig.places[owners[i]] = box.at;
                        rig.life.Freight.Grab(owner, box.id, 999);
                    }
                    Enter(rig, c, FittingKind.Shelf, owners[i]);
                    for (int g = 0; g < goods.Length; g++)
                    {
                        all.PutGoods(owner, c, Of(c, FittingKind.Shelf), g, goods[g], luck.Next(1, 9));
                    }
                    all.SetPrice(owner, c, item, Money.Format(all.MarketPrice(item) * luck.Next(60, 110) / 100).Replace("€", string.Empty).Trim());
                }
                Company at = shops[luck.Next(2)];
                Enter(rig, at, FittingKind.Shelf, Cor);
                all.TakeGoods(rig.life.Player(Cor), at, Of(at, FittingKind.Shelf), luck.Next(5), luck.Next(1, 4));
                int then = luck.Next(4);
                if (then < 2)
                {
                    all.Checkout(rig.life.Player(Cor), at, then == 0);
                }
                else if (then == 2)
                {
                    rig.life.Leave(Cor);
                    rig.Join(Cor);
                    rig.life.BeginDuty(rig.life.Player(Cor), a.Duty, 0);
                }
                rig.life.Items.Destroy(Cor, 0, 0);
                rig.life.Player(Cor).idle = 0f;
                rig.Pass(60f);
                all.DemandStep(1800f);
                foreach (Company c in shops)
                {
                    foreach (StockPlace s in Of(c, FittingKind.Shelf).places)
                    {
                        low += s != null && (s.amount < 0 || s.reserved < 0 || s.reserved > s.amount) ? 1 : 0;
                    }
                }
            }
            all.Watched = x => false;
            rig.Pass(90f);
            Midnight(rig);
            Check(low == 0, "stock is never below zero and never promised twice");

            StoreReplay stored = new StoreReplay(rig);
            long sum = 0;
            foreach (long cents in stored.money.Values)
            {
                sum += cents;
            }
            Check(sum == 0 && stored.low >= 0, "every cent that arrives somewhere left somewhere else");
            bool same = true;
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                same &= wallet.GetCash(Wallets.PlayerAccount(who)) + wallet.GetBank(Wallets.PlayerAccount(who)) == 300000 + stored.Of(Wallets.PlayerAccount(who));
            }
            same &= wallet.GetBank(WalletAccounts.Government) == stored.Of(WalletAccounts.Government);
            Check(same, "what is stored is what everybody has");
            long townBooks = 0;
            foreach (LifeRow r in stored.Rows(LifeTables.TownLedger))
            {
                townBooks += r.Long(3);
            }
            Check(townBooks == wallet.GetBank(WalletAccounts.Government) && townBooks > 19000, "the books of the town are right: " + townBooks);
            Dictionary<long, long> books = new Dictionary<long, long>();
            foreach (LifeRow r in stored.Rows(LifeTables.CompanyLedger))
            {
                books[r.Long(1)] = (books.TryGetValue(r.Long(1), out long before) ? before : 0) + r.Long(4);
            }
            Check(books[a.id] == wallet.GetBank(a.Account) && books[b.id] == wallet.GetBank(b.Account), "the books of the companies are right: " + books[a.id] + ", " + books[b.id]);
            string day = "2026-12-22";
            Check(all.DayOf(a.id, day).npc + all.DayOf(b.id, day).npc > 0 && all.DayOf(a.id, day).npc <= 30000, "town people bought something: " + all.DayOf(a.id, day).npc + " and " + all.DayOf(b.id, day).npc);

            // The goods: everything bought is in a shop, in a pocket or sold to town people.
            long there = 0;
            foreach (Company c in shops)
            {
                there += LooseCrates.Of(rig, c);
                foreach (StockPlace s in Of(c, FittingKind.Shelf).places)
                {
                    there += s != null ? s.amount : 0;
                }
            }
            foreach (long owner in new long[] { 1, 2, 3 })
            {
                foreach (string item in goods)
                {
                    there += rig.life.Items.PackOf(owner).Count(item);
                }
            }
            long sold = 0;
            foreach (LifeRow r in stored.Rows(LifeTables.CompanyLedger))
            {
                if (r.Text(3) == "sale-town")
                {
                    sold += Things(r.Text(7));
                }
            }
            Check(there + sold == bought && bought > 100, "no thing appeared or got lost: " + bought + " bought, " + there + " there, " + sold + " sold to town people");
            LifeRig next = new LifeRig(null, stored.data);
            long again = 0;
            foreach (Company c in next.life.Companies.All)
            {
                foreach (StockPlace s in Of(c, FittingKind.Shelf).places)
                {
                    again += s != null ? s.amount : 0;
                }
                again += LooseCrates.Of(next, c);
            }
            foreach (long owner in new long[] { 1, 2, 3 })
            {
                foreach (string item in goods)
                {
                    again += next.life.Items.PackOf(owner).Count(item);
                }
            }
            Check(again == there, "and a restart changes nothing");
            LifeDatabase.Same("a whole day of a company", rig);
        }

        /// <summary>The number of things in a line of the books, like "1 milk, 2 x apple to a customer".</summary>
        private static int Things(string detail)
        {
            int n = 0;
            foreach (string part in detail.Split(new[] { ", " }, StringSplitOptions.None))
            {
                n += int.Parse(part.Split(' ')[0]);
            }
            return n;
        }
    }
}
