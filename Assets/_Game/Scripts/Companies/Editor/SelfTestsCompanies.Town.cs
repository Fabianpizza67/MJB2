using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Town people as customers (prices, stars, nobody online, the limits) and as hired workers.</summary>
    public static partial class SelfTestsCompanies
    {
        private const string Tuesday = "2026-12-22";

        /// <summary>A number of minutes with a shelf that never gets empty. Returns how many things the town people bought.</summary>
        private static int Busy(LifeRig rig, Company c, string item, long price, int minutes)
        {
            CompanyWorld all = rig.life.Companies;
            int sales = 0;
            StockPlace s = new StockPlace { item = item, amount = 100000, price = price };
            Of(c, FittingKind.Shelf).places[0] = s;
            for (int i = 0; i < minutes * 2; i++)
            {
                all.DemandStep(30f);
            }
            sales = 100000 - s.amount;
            Of(c, FittingKind.Shelf).places[0] = null;
            return sales;
        }

        private static void Demand()
        {
            int[] sold = new int[4];
            long[] prices = { 261, 250, 200, 140 };
            for (int i = 0; i < prices.Length; i++)
            {
                LifeRig rig = Open(out _, out Company c, 500000);
                sold[i] = Busy(rig, c, "sandwich", prices[i], 180);
            }
            Check(sold[0] == 0 && sold[1] > 0 && sold[2] > sold[1] * 3 / 2 && sold[3] > sold[2] * 5 / 4, "dearer is fewer people, and above what it is worth nobody: " + string.Join(", ", sold) + " sandwiches for "
                + string.Join(", ", prices) + " cents");

            // Stars: worth more, and more wanted at the same distance from what they are worth.
            LifeRig plain = Open(out _, out Company one, 500000);
            LifeRig better = Open(out _, out Company three, 500000);
            long worth1 = plain.life.Companies.MarketPrice("tomato_soup");
            long worth3 = better.life.Companies.MarketPrice("tomato_soup.3");
            Check(worth3 > worth1 && worth1 > 0, "three stars are worth more: " + worth1 + " and " + worth3);
            int had1 = Busy(plain, one, "tomato_soup", worth1 * 9 / 10, 180);
            int had3 = Busy(better, three, "tomato_soup.3", worth3 * 9 / 10, 180);
            long money1 = plain.life.Companies.DayOf(one.id, Tuesday).npc;
            long money3 = better.life.Companies.DayOf(three.id, Tuesday).npc;
            Check(money3 > money1 * 5 / 4 && had3 > 0, "and people like them more: " + had1 + " for " + money1 + " and " + had3 + " for " + money3);
            Fitting shelf = Of(one, FittingKind.Shelf);
            shelf.places[0] = new StockPlace { item = "tomato_soup", amount = 5, price = worth1 / 2 };
            float alone = plain.life.Companies.Pull(one);
            shelf.places[1] = new StockPlace { item = "tomato_soup.2", amount = 5, price = plain.life.Companies.MarketPrice("tomato_soup.2") };
            Check(Math.Abs(plain.life.Companies.Pull(one) - alone) < 0.0001f, "the same thing with other stars is not more choice");

            LifeRig rich = Open(out _, out Company best, 500000);
            for (int step = 0; step < 24 * 8; step++)
            {
                Of(best, FittingKind.Shelf).places[0] = new StockPlace { item = "tomato_soup.3", amount = 20, price = worth3 / 2 };
                rich.life.Companies.DemandStep(1800f);
            }
            long full = rich.life.Companies.DayOf(best.id, Tuesday).npc;
            Check(full <= 30000 && full > 25000, "goods with stars stay under the same limit of a shop: " + full);

            // More shops of one owner do not mean more limits without end.
            LifeRig rig2 = Open(out _, out Company first, 500000);
            CompanyWorld chain = rig2.life.Companies;
            List<Company> shops = new List<Company> { first };
            for (int i = 0; i < 5; i++)
            {
                chain.Found(rig2.life.Player(Ann), "Filiaal " + (char)('a' + i) + "x", out Company more);
                chain.Rent(rig2.life.Player(Ann), more, Shop + 1 + i);
                chain.SetOpen(rig2.life.Player(Ann), more, true);
                shops.Add(more);
            }
            long Total()
            {
                long sum = 0;
                for (int i = 0; i < shops.Count; i++)
                {
                    sum += chain.DayOf(shops[i].id, Tuesday).npc;
                }
                return sum;
            }
            void FillAll()
            {
                for (int step = 0; step < 24 * 8; step++)
                {
                    for (int i = 0; i < shops.Count; i++)
                    {
                        if (shops[i].premises != null)
                        {
                            Of(shops[i], FittingKind.Shelf).places[0] = new StockPlace { item = "sandwich", amount = 20, price = 150 };
                        }
                    }
                    chain.DemandStep(1800f);
                }
            }
            FillAll();
            long reached = Total();
            Check(reached <= 60000 && reached > 55000, "six shops of one owner together stay under their own limit: " + reached);
            Of(first, FittingKind.Shelf).places[0] = null;
            chain.GiveUp(first, "test");
            long gone = chain.DayOf(first.id, Tuesday).npc;
            Check(chain.Stop(rig2.life.Player(Ann), first).Contains("stopped"), "one of them stops");
            shops.RemoveAt(0);
            FillAll();
            Check(Total() + gone <= 60000, "stopping one does not start the day again: " + (Total() + gone));
            LifeRig next = new LifeRig(null, new StoreReplay(rig2).data);
            Check(next.life.Companies.TownSpent(Tuesday) == Total() + gone, "and a restart does not either");
            Check(rig2.life.Admin("Tester", "townrule", new List<string> { "town_spend_owner_euros", "900" }).Contains("900"), "the town can change that limit while it runs");
            FillAll();
            Check(Total() + gone > 60000 && Total() + gone <= 90000, "and it counts at once: " + (Total() + gone));
        }

        private static void Offline()
        {
            // The same three hours: somebody there, nobody there, and only staff there.
            int[] sold = new int[3];
            for (int i = 0; i < 3; i++)
            {
                LifeRig rig = Open(out _, out Company c, 500000);
                if (i == 2)
                {
                    Hire(rig, c, Bob, "Bob");
                }
                if (i > 0)
                {
                    rig.life.Leave(Ann);
                }
                Check(rig.life.Companies.Attended(c) == (i != 1), "somebody of the company is here: " + (i != 1));
                sold[i] = Busy(rig, c, "bread_roll", 40, 180);
            }
            Check(sold[1] > sold[0] * 6 / 100 && sold[1] < sold[0] * 14 / 100, "nobody online: about a tenth of the customers: " + sold[1] + " of " + sold[0]);
            Check(sold[2] > sold[0] * 8 / 10, "one of the staff online is enough: " + sold[2]);

            // Also the most of a day is only a tenth then.
            LifeRig quiet = Open(out _, out Company alone, 500000);
            quiet.life.Leave(Ann);
            for (int i = 0; i < 40; i++)
            {
                Busy(quiet, alone, "bread_roll", 40, 15);
            }
            long day = quiet.life.Companies.DayOf(alone.id, Tuesday).npc;
            Check(day <= 3000 && day > 2500, "and at most a tenth of the limit of a day: " + day);

            // A second online gives nothing that was missed.
            quiet.Join(Ann);
            Of(alone, FittingKind.Shelf).places[0] = new StockPlace { item = "bread_roll", amount = 1000, price = 40 };
            quiet.Pass(1f);
            quiet.life.Leave(Ann);
            long after = quiet.life.Companies.DayOf(alone.id, Tuesday).npc;
            Check(after - day <= 120, "logging in for a second does not bring the customers that stayed away: " + (after - day));
            quiet.Pass(12f);
            Check(!quiet.life.Companies.Attended(alone), "and that second does not count as being there for minutes");

            // A lost connection.
            LifeRig lost = Open(out _, out Company shop, 500000);
            lost.Pass(600f, 5f);
            lost.life.Leave(Ann);
            lost.Pass(200f);
            Check(lost.life.Companies.Attended(shop), "after a lost connection it stays normal for some minutes");
            lost.Pass(120f);
            Check(!lost.life.Companies.Attended(shop), "but not longer");
            Check(lost.life.Admin("Tester", "townrule", new List<string> { "offline_customers_percent", "0" }).Contains("0"), "the town can change the part that comes");
            Check(Busy(lost, shop, "bread_roll", 40, 60) == 0, "nobody at all, when it says so");
        }

        /// <summary>A bakery with a storage crate; town workers there make two apple pies of three apples in five minutes.</summary>
        private static LifeRig Bakery(out TestWalletService wallet, out Company c, int apples)
        {
            LifeRig rig = Open(out wallet, out c, 500000);
            CompanyWorld all = rig.life.Companies;
            rig.life.config.company.workers.recipes = new[] { new WorkerRecipe("bakery", "apple_pie", 2, 5f, new WorkerNeed { item = "apple", number = 3 }) };
            // Nobody buys, so the goods can be counted.
            rig.life.config.company.npc_city_cents_per_day = 0;
            c.type = CompanyTypes.Find(CompanyTypes.Bakery);
            LifeChange kind = new LifeChange();
            all.PutIn(rig.life.Player(Ann), c, 100000);
            all.BuyFitting(rig.life.Player(Ann), c, FittingKind.Crate);
            Fitting crate = Of(c, FittingKind.Crate);
            float x = 0f, z = 0f;
            ShopFloor.Find(ShopFloor.Of(Shop), c.fittings, FittingKind.Crate, ref x, ref z, 0);
            if (!crate.placed)
            {
                all.Place(Ann, crate.id, x, z, 0);
            }
            Check(crate.placed, "the bakery has a storage crate");
            rig.life.Store(kind);
            for (int left = apples; left > 0; left -= 30)
            {
                int part = Math.Min(left, 30);
                rig.Give(Ann, "apple", part);
                all.PutGoods(rig.life.Player(Ann), c, crate, 0, "apple", part);
            }
            Check(all.InCrates(c, "apple") == apples, "with apples in it");
            return rig;
        }

        private static int All(CompanyWorld all, Company c, string item)
        {
            int n = all.InCrates(c, item);
            foreach (StockPlace s in Of(c, FittingKind.Shelf).places)
            {
                n += s != null && s.item == item ? s.amount : 0;
            }
            return n;
        }

        /// <summary>Work on the fields is done by the farms: they get the minutes, and only time with something to do is paid.</summary>
        private static void FieldHands()
        {
            LifeRig rig = Bakery(out _, out Company c, 3);
            CompanyWorld all = rig.life.Companies;
            c.type = CompanyTypes.Find("farm");
            bool Says(string text)
            {
                return rig.Read(Ann, "coworkers:" + c.id).Contains(text) || rig.life.Open(Ann, "coworkers:" + c.id, out _).rows.Exists(r => r.text.Contains(text));
            }
            all.WorkersFarm = null;
            Check(!Says("look after the fields") && Says("stays with your own people"), "without farm work the page does not promise it");
            float minutes = 0f;
            float part = 1f;
            all.WorkersFarm = (company, more) =>
            {
                minutes += company == c ? more : 0f;
                return more * part;
            };
            Check(Says("look after the fields"), "and with it, it does");
            all.HireWorkers(rig.life.Player(Ann), c, true);
            all.WorkerStep(600f);
            long bill = c.workers.Bill;
            Check(Math.Abs(minutes - 10f) < 0.01f && Math.Abs(c.workers.seconds - 600d) < 0.5d && bill > 0, "ten minutes go to the fields and are paid: " + minutes + " for " + bill);
            part = 0f;
            all.WorkerStep(600f);
            Check(Math.Abs(minutes - 20f) < 0.01f && c.workers.Bill == bill, "nothing to do there costs nothing: " + c.workers.Bill);
            part = 0.5f;
            all.WorkerStep(600f);
            Check(Math.Abs(c.workers.seconds - 900d) < 0.5d, "and when it was done half way, half of the time is paid: " + c.workers.seconds);
            part = 0f;
            minutes -= 10f;
            rig.life.Leave(Ann);
            rig.clock += 1000d;
            all.WorkerStep(600f);
            Check(Math.Abs(minutes - 25f) < 0.01f, "half as many minutes while nobody is online: " + minutes);
        }

        private static void HiredHands()
        {
            LifeRig rig = Bakery(out TestWalletService wallet, out Company c, 31);
            CompanyWorld all = rig.life.Companies;
            string wrong = string.Empty;
            foreach (WorkerRecipe r in new WorkerRules().recipes)
            {
                long goods = 0;
                foreach (WorkerNeed n in r.needs)
                {
                    wrong += Items.Find(n.item) == null ? " " + n.item : string.Empty;
                    goods += all.WorthOf(n.item) * n.number;
                }
                double hour = (all.MarketPrice(r.product) * r.amount - goods) * 60d / r.minutes;
                bool pays = Items.Find(r.product) != null && CompanyTypes.Exists(r.company) && hour > all.WorkerDayCents(c) / 8d && hour < all.WorkerDayCents(c) / 8d * 3d;
                wrong += pays ? string.Empty : " " + r.product + " (" + hour.ToString("0") + " an hour)";
            }
            Check(wrong.Length == 0, "everything in the built-in table exists, and earns a little more than the workers cost:" + wrong);
            all.WorkerStep(3600f);
            Check(All(all, c, "apple_pie") == 0 && c.workers.Bill == 0, "with the switch off nothing is made");
            Check(all.HireWorkers(rig.life.Player(Bob), c, true).Contains("Only the boss"), "somebody else cannot hire them");
            Check(rig.Read(Ann, "coworkers:" + c.id).Contains("3 x apple") || rig.life.Open(Ann, "coworkers:" + c.id, out _).rows.Exists(r => r.text.Contains("3 x apple")), "the page says what they make");
            string answer = rig.Choose(Ann, "coworkers:" + c.id, "Hire town workers");
            Check(c.workers.hired, "hired: " + answer);
            long best = 0;
            foreach (CompanyRole role in c.roles)
            {
                best = Math.Max(best, role.pay);
            }
            Check(all.WorkerDayCents(c) > best && all.WorkerDayCents(c) >= 9000, "a day of them is dearer than the best role: " + all.WorkerDayCents(c) + " and " + best);

            // One piece: five minutes, in one stored change.
            all.WorkerStep(299f);
            Check(All(all, c, "apple_pie") == 0 && all.InCrates(c, "apple") == 31, "not before its time");
            int stored = rig.stored.Count;
            all.WorkerStep(2f);
            LifeChange made = rig.stored.Find(x => rig.stored.IndexOf(x) >= stored && x.rows.Exists(r => r.table == LifeTables.Workers));
            Check(All(all, c, "apple_pie") == 2 && all.InCrates(c, "apple") == 28 && made != null && made.rows.FindAll(r => r.table == LifeTables.Stock).Count >= 2, "three apples became two pies, in one stored change");
            Check(Items.Find("apple_pie").star == 1 && All(all, c, "apple_pie.2") + All(all, c, "apple_pie.3") == 0, "plain ones, never with more stars");

            // Until the apples run out: 31 apples are ten times two pies, and one apple stays.
            for (int i = 0; i < 80; i++)
            {
                all.WorkerStep(60f);
            }
            Check(All(all, c, "apple_pie") == 20 && all.InCrates(c, "apple") == 1, "they stop when the apples run out: " + All(all, c, "apple_pie") + " pies, " + all.InCrates(c, "apple") + " apple");
            Check(Of(c, FittingKind.Shelf).places[0] != null && Of(c, FittingKind.Shelf).places[0].item == "apple_pie" && Of(c, FittingKind.Shelf).places[0].price > 0, "they put the pies on the shelf, and not the apples");
            double worked = c.workers.seconds;
            long bill = c.workers.Bill;
            all.WorkerStep(7200f);
            Check(Math.Abs(c.workers.seconds - worked) < 0.5d && c.workers.Bill == bill, "and waiting for goods costs nothing");
            Check(worked >= 3000d && worked < 3500d && bill == (long)Math.Ceiling(all.WorkerDayCents(c) * worked / 28800d - 0.0001d), "paid for the time they worked: " + worked + " seconds for " + bill);

            // Midnight.
            long before = wallet.GetBank(c.Account);
            long wages = all.DayOf(c.id, "2026-12-23").wages;
            all.SetOpen(rig.life.Player(Ann), c, false);
            Midnight(rig);
            long rent = rig.life.config.company.rent_per_day_cents;
            Check(before - wallet.GetBank(c.Account) == bill + rent && all.DayOf(c.id, "2026-12-23").wages - wages == bill && c.workers.hired && c.workers.Bill == 0, "paid once at midnight, in the books: " + (before - wallet.GetBank(c.Account)));
            before = wallet.GetBank(c.Account);
            rig.Pass(30f);
            Check(wallet.GetBank(c.Account) == before, "and not twice");

            // Closed is closed, and slower without the boss.
            rig.Give(Ann, "apple", 30);
            all.PutGoods(rig.life.Player(Ann), c, Of(c, FittingKind.Crate), 0, "apple", 30);
            all.WorkerStep(600f);
            Check(all.InCrates(c, "apple") == 31, "nobody works while the shop is closed");
            all.SetOpen(rig.life.Player(Ann), c, true);
            rig.life.Leave(Ann);
            rig.clock += 1000d;
            Check(!all.Attended(c), "nobody of the company is online");
            all.WorkerStep(599f);
            Check(all.InCrates(c, "apple") == 31, "alone they are half as fast");
            all.WorkerStep(2f);
            Check(all.InCrates(c, "apple") == 28, "but they go on");

            // A restart: what was made and what has to be paid is there, and the time that the server was off is not.
            StoreReplay replay = new StoreReplay(rig);
            LifeRig next = new LifeRig(null, replay.data);
            next.now = rig.now.AddHours(5);
            Company again = next.life.Companies.Find(c.id);
            next.life.Companies.Hour = () => 12f;
            Check(again.workers.hired && again.workers.Bill > 0 && again.workers.Bill <= c.workers.Bill && All(next.life.Companies, again, "apple_pie") == All(all, c, "apple_pie")
                && next.life.Companies.InCrates(again, "apple") == 28, "after a restart everything is as it was: " + again.workers.Bill + " of " + c.workers.Bill);
            next.life.config.company.workers.recipes = rig.life.config.company.workers.recipes;
            next.life.config.company.npc_city_cents_per_day = 0;
            again.type = c.type;
            next.life.Tick(1f);
            next.life.Companies.WorkerStep(598f);
            int still = next.life.Companies.InCrates(again, "apple");
            next.life.Companies.WorkerStep(4f);
            Check(still == 28 && next.life.Companies.InCrates(again, "apple") == 25, "the five hours without a server are not worked, and then they go on: " + still + " and " + next.life.Companies.InCrates(again, "apple"));
            LifeDatabase.Same("town workers", rig);

            // No money: they leave, and first want what they had to get.
            rig = Bakery(out wallet, out c, 30);
            all = rig.life.Companies;
            all.HireWorkers(rig.life.Player(Ann), c, true);
            all.WorkerStep(1800f);
            bill = c.workers.Bill;
            Check(all.TakeOut(rig.life.Player(Ann), c, wallet.GetBank(c.Account)).Contains("pay of today"), "what the town workers earned today cannot be taken out");
            Spend(wallet, c, wallet.GetBank(c.Account));
            Midnight(rig);
            Check(!c.workers.hired && c.workers.owed == bill && bill > 0 && wallet.GetBank(c.Account) == 0, "they leave when they are not paid: " + c.workers.owed);
            int pies = All(all, c, "apple_pie");
            all.WorkerStep(3600f);
            Check(All(all, c, "apple_pie") == pies, "and make nothing any more");
            Check(all.HireWorkers(rig.life.Player(Ann), c, true).Contains("first") && !c.workers.hired, "they do not come back for nothing");
            Check(rig.life.Admin("Tester", "companyworkers", new List<string> { c.id.ToString() }).Contains("OWED"), "an admin sees it");
            all.PutIn(rig.life.Player(Ann), c, 100000);
            before = wallet.GetBank(c.Account);
            all.HireWorkers(rig.life.Player(Ann), c, true);
            Check(c.workers.hired && c.workers.owed == 0 && before - wallet.GetBank(c.Account) == bill, "with the old bill paid they do");
            rig.life.Admin("Tester", "townrule", new List<string> { "town_workers", "0" });
            all.HireWorkers(rig.life.Player(Ann), c, false);
            Check(all.HireWorkers(rig.life.Player(Ann), c, true).Contains("nobody") && !c.workers.hired, "the town can end this for everybody");

            // The stock limit, and every cent and thing accounted for.
            rig = Bakery(out wallet, out c, 60);
            all = rig.life.Companies;
            rig.life.config.company.workers.most_stock = 10;
            all.HireWorkers(rig.life.Player(Ann), c, true);
            all.WorkerStep(36000f);
            Check(All(all, c, "apple_pie") == 10 && all.InCrates(c, "apple") == 45, "they do not make more than is needed: " + All(all, c, "apple_pie"));
            Midnight(rig);
            StoreReplay end = new StoreReplay(rig);
            long sum = 0;
            foreach (long cents in end.money.Values)
            {
                sum += cents;
            }
            long books = 0;
            foreach (LifeRow r in end.Rows(LifeTables.CompanyLedger))
            {
                books += r.Long(1) == c.id ? r.Long(4) : 0;
            }
            Check(sum == 0 && end.low >= 0 && books == wallet.GetBank(c.Account), "no cent too much, and the books are right: " + books);
            LifeDatabase.Same("town workers with a limit", rig);
        }
    }
}
