using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Buying from shelves, two people at once, leaving in the middle, wholesale and the town people.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void Buying()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            Fill(rig, c, 0, "sandwich", 5, "2.00");
            StockPlace s = Of(c, FittingKind.Shelf).places[0];
            string bob = Wallets.PlayerAccount(Bob);
            Enter(rig, c, FittingKind.Register, Bob);
            Check(rig.Choose(Bob, Key(c, FittingKind.Register), "card") == "no row with card", "nothing to pay without a basket");
            Enter(rig, c, FittingKind.Shelf, Bob);
            rig.Choose(Bob, Key(c, FittingKind.Shelf), "Sandwich");
            rig.Choose(Bob, Key(c, FittingKind.Shelf), "Sandwich");
            Check(s.amount == 5 && s.Free == 3 && rig.Count(Bob, "sandwich") == 0 && wallet.GetBank(bob) == 50000, "what is taken is set apart, not sold");
            all.SetPrice(rig.life.Player(Ann), c, "sandwich", "9.00");
            Enter(rig, c, FittingKind.Register, Bob);
            long town = wallet.GetBank(WalletAccounts.Government);
            MenuPage till = rig.life.Open(Bob, Key(c, FittingKind.Register), out _);
            Check(till.text.Contains(Money.Format(400)), "the price from the moment it was taken counts: " + till.text);
            string act = till.rows.Find(r => r.text.Contains("card")).act;
            rig.life.Choose(Bob, till.key, till.serial, act, string.Empty, out string answer);
            rig.life.Choose(Bob, till.key, till.serial, act, string.Empty, out _);
            Check(rig.Count(Bob, "sandwich") == 2 && wallet.GetBank(bob) == 49600 && s.amount == 3 && s.reserved == 0, "a double click pays once: " + answer);
            Check(wallet.GetBank(WalletAccounts.Government) - town == 20 && wallet.GetBank(c.Account) == 400 - 20 - Money.CardFee(400), "the company gets it without the tax and the card fee");
            LifeChange sale = rig.stored.FindLast(x => x.money.Count > 0);
            Check(sale.money.Count == 3 && sale.rows.Exists(r => r.table == LifeTables.Stock) && sale.rows.Exists(r => r.table == LifeTables.Slots) && sale.rows.Exists(r => r.table == LifeTables.CompanyLedger),
                "goods, money, tax and the books are one stored change");
            Enter(rig, c, FittingKind.Shelf, Bob);
            all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 0, 1);
            Check(all.Checkout(rig.life.Player(Bob), c, true).Contains("cash") && wallet.GetCash(bob) == 49100 && s.amount == 2, "cash has no fee");
            all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 0, 1);
            wallet.TryTransfer(bob, MoneyKind.Cash, WalletAccounts.External, MoneyKind.Bank, 49000, "test");
            Check(all.Checkout(rig.life.Player(Bob), c, true).Contains("do not have") && s.amount == 2 && s.reserved == 1 && rig.Count(Bob, "sandwich") == 3, "without the money nothing happens");

            // Full pockets.
            all.EmptyBasket(Bob, null);
            while (rig.life.Items.PackOf(2).Room(Items.Find("repair_kit")) > 0)
            {
                rig.Give(Bob, "repair_kit");
            }
            while (rig.life.Items.PackOf(2).Room(Items.Find("sandwich")) > 1)
            {
                rig.Give(Bob, "sandwich");
            }
            Check(all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 0, 2).Contains("cannot carry") && s.reserved == 0, "nobody takes more than fits");
            LifeDatabase.Same("buying in a shop", rig);
        }

        private static void TwoAtOnce()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            Fill(rig, c, 0, "milk", 1, "1.00");
            Fitting shelf = Of(c, FittingKind.Shelf);
            string key = Key(c, FittingKind.Shelf);
            MenuPage bobs = rig.life.Open(Bob, key, out _);
            MenuPage cors = rig.life.Open(Cor, key, out _);
            rig.life.Choose(Bob, key, bobs.serial, "take 0", string.Empty, out string first);
            rig.life.Choose(Cor, key, cors.serial, "take 0", string.Empty, out string second);
            Check(all.BasketOf(Bob) != null && all.BasketOf(Cor) == null && shelf.places[0].reserved == 1, "two grab the last one: one gets it: " + first + " / " + second);
            Check(all.TakeBack(rig.life.Player(Ann), c, shelf, 0, 5).Contains("nothing"), "the owner cannot take it out of the basket");
            all.DemandStep(86400f);
            Check(shelf.places[0].amount == 1 && all.TownSpent("2026-12-22") == 0, "and the town people neither");
            all.Checkout(rig.life.Player(Bob), c, false);
            all.Checkout(rig.life.Player(Cor), c, false);
            Check(shelf.places[0].amount == 0 && rig.Count(Bob, "milk") == 1 && rig.Count(Cor, "milk") == 0 && wallet.GetBank(Wallets.PlayerAccount(Cor)) == 50000, "one is sold, once");
            Check(rig.life.Do(Cor, key, "take 0").Contains("faster"), "an empty place gives nothing");
        }

        /// <summary>A choice that a changed client could send on a page it has open.</summary>
        private static string Do(this LifeWorld life, ulong who, string key, string act)
        {
            MenuPage page = life.Open(who, key, out string no);
            if (page == null)
            {
                return no;
            }
            life.Choose(who, key, page.serial, act, string.Empty, out string answer);
            return answer;
        }

        private static void Interrupted()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            Fill(rig, c, 0, "soda", 5, "1.00");
            StockPlace s = Of(c, FittingKind.Shelf).places[0];
            all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 0, 2);
            StoreReplay crash = new StoreReplay(rig);
            LifeRig after = new LifeRig(null, crash.data);
            Check(after.life.Companies.Find(c.id).FittingOf(Of(c, FittingKind.Shelf).id).places[0].amount == 5 && after.life.Items.PackOf(2).Count("soda") == 0, "a crash with a full basket loses and doubles nothing");
            rig.life.Leave(Bob);
            Check(s.amount == 5 && s.reserved == 0 && wallet.GetBank(c.Account) == 0, "after a broken connection it is back on the shelf");
            rig.Join(Bob);
            all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 0, 2);
            rig.places[Bob] = UnityEngine.Vector3.zero;
            rig.Pass(2f);
            Check(s.reserved == 0 && all.BasketOf(Bob) == null && rig.Count(Bob, "soda") == 0, "walking out without paying puts it back");
            Enter(rig, c, FittingKind.Shelf, Bob);
            all.TakeGoods(rig.life.Player(Bob), c, Of(c, FittingKind.Shelf), 0, 2);
            all.GiveUp(c, "test");
            Check(all.BasketOf(Bob) == null && c.boxes[0]["soda"] == 5 && c.premises == null, "a shop that closes for good takes the baskets with it, all five go to the storage");
        }

        private static void Wholesaling()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, 100000);
            CompanyWorld all = rig.life.Companies;
            all.PutIn(rig.life.Player(Ann), c, 40000);
            Check(all.WholesalePrice("bread_roll") == 36 && all.WholesalePrice("coffee") == 0, "wholesale is sixty percent of the supermarket");
            string key = "wholesale:" + c.id;
            Check(rig.Choose(Ann, key, "Bread roll").Contains("Walk up"), "only at the desk");
            rig.desk = DeskKind.Wholesale;
            Check(rig.Read(Bob, key).Contains("do not order"), "only for companies");
            string answer = rig.Choose(Ann, key, "Bread roll");
            Check(wallet.GetBank(c.Account) == 40000 - 360 && c.boxes[1]["bread_roll"] == 10, "a crate of ten: " + answer);
            for (int i = 0; i < 8; i++)
            {
                answer = rig.Choose(Ann, key, "Bread roll");
            }
            Check(c.boxes[1]["bread_roll"] == 60 && wallet.GetBank(c.Account) == 40000 - 6 * 360 && answer.Contains("today"), "six crates of one thing a day: " + answer);
            rig.Choose(Ann, key, "Take what fits");
            Check(rig.Count(Ann, "bread_roll") == 60 && c.boxes[1].Count == 0, "taken along in the pockets");
            Check(rig.Choose(Ann, key + ".b", "Soda").Contains("crate") && c.orders.Count == 0, "no delivery without a storage crate");
            all.BuyFitting(rig.life.Player(Ann), c, FittingKind.Crate);
            Fitting crate = Of(c, FittingKind.Crate);
            crate.placed = true;
            for (int i = 1; i < crate.places.Length; i++)
            {
                crate.places[i] = new StockPlace { item = "cheese", amount = 60 };
            }
            crate.places[0] = new StockPlace { item = "soda", amount = 55 };
            long before = wallet.GetBank(c.Account);
            rig.Choose(Ann, key + ".b", "Soda");
            Check(before - wallet.GetBank(c.Account) == 660 + 33 && c.orders.Count == 1, "delivery is five percent more: " + (before - wallet.GetBank(c.Account)));
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.Find(c.id).orders.Count == 1, "an order is kept over a restart");
            rig.Pass(590f, 10f);
            Check(c.orders.Count == 1 && crate.places[0].amount == 55, "it takes ten minutes");
            rig.Pass(20f, 10f);
            Check(c.orders.Count == 0 && crate.places[0].amount == 60 && c.boxes[1]["soda"] == 5, "what does not fit in the crate waits at the desk");
            rig.now = rig.now.AddDays(1);
            Check(rig.Read(Ann, key).Contains("6 crates left"), "tomorrow there is more");
            LifeDatabase.Same("wholesale", rig);
        }

        private static void Town()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, 500000);
            CompanyWorld all = rig.life.Companies;
            Check(all.Pull(c) == 0f, "an empty shop draws nobody");
            Fill(rig, c, 0, "sandwich", 5, "2.61");
            all.DemandStep(86400f);
            Check(all.Pull(c) == 0f && wallet.GetBank(c.Account) == 0, "nobody pays more than in the supermarket");
            all.SetPrice(rig.life.Player(Ann), c, "sandwich", "2.60");
            float dear = all.Pull(c);
            all.SetPrice(rig.life.Player(Ann), c, "sandwich", "1.80");
            Check(all.Pull(c) > dear && dear > 0f, "cheaper draws more people");
            StockPlace s = Of(c, FittingKind.Shelf).places[0];
            for (int i = 0; i < 40; i++)
            {
                all.DemandStep(3600f);
            }
            Check(s.amount == 0 && s.reserved == 0 && all.DayOf(c.id, "2026-12-22").npc == 5 * 180, "they buy what there is and never more: " + s.amount);
            Check(wallet.GetBank(c.Account) == 900 - all.DayOf(c.id, "2026-12-22").tax, "for the price on the shelf, without the tax");

            // A shop that is always full reaches its limit and stays under it, and so does the whole town. One owner may have more here than normal.
            rig.life.config.company.npc_owner_cents_per_day = 1000000;
            Company[] shops = new Company[8];
            for (int i = 0; i < shops.Length; i++)
            {
                all.Found(rig.life.Player(Ann), "Keten " + (char)('a' + i) + "x", out shops[i]);
                Check(all.Rent(rig.life.Player(Ann), shops[i], Shop + 1 + i) == null, "a chain of shops");
                all.SetOpen(rig.life.Player(Ann), shops[i], true);
            }
            for (int step = 0; step < 24 * 12; step++)
            {
                for (int i = 0; i < shops.Length; i++)
                {
                    Of(shops[i], FittingKind.Shelf).places[0] = new StockPlace { item = "sandwich", amount = 20, price = 160 };
                    Of(shops[i], FittingKind.Shelf).places[1] = new StockPlace { item = "cheese", amount = 20, price = 150 };
                }
                all.DemandStep(1800f);
            }
            long most = 0;
            for (int i = 0; i < shops.Length; i++)
            {
                most = Math.Max(most, all.DayOf(shops[i].id, "2026-12-22").npc);
            }
            long town = all.TownSpent("2026-12-22");
            Check(most <= 30000 && most > 10000 && town <= 150000 && town > 100000, "never over the limits: one shop " + most + ", the town " + town);
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.TownSpent("2026-12-22") == town, "and a restart does not start the day again");

            // Closed is closed.
            rig = Open(out wallet, out c);
            Fill(rig, c, 0, "milk", 5, "1.00");
            rig.life.Companies.Hour = () => 23.5f;
            rig.life.Companies.DemandStep(86400f);
            Check(Of(c, FittingKind.Shelf).places[0].amount == 5, "nobody buys outside the hours");

            // Somebody who is seen: the goods are set apart first and paid at the till.
            rig.life.Companies.Hour = () => 12f;
            rig.life.Companies.Watched = b => true;
            rig.life.Companies.DemandStep(86400f);
            StockPlace milk = Of(c, FittingKind.Shelf).places[0];
            int held = milk.reserved;
            Check(rig.life.Companies.Visits.Count == 1 && held > 0 && milk.amount == 5 && wallet.GetBank(c.Account) == 0, "a customer who is seen walks first");
            rig.Pass(60f);
            // Others may have come in since: only what they hold is set apart.
            int carried = 0;
            foreach (ShopVisit v in rig.life.Companies.Visits)
            {
                carried += v.basket.Things;
            }
            Check(milk.amount < 5 && milk.reserved == carried && wallet.GetBank(c.Account) > 0, "and pays at the till");
            rig.life.Companies.DemandStep(86400f);
            rig.life.Admin("test", "freezecompany", new List<string> { "Anns", "Winkel" });
            long got = wallet.GetBank(c.Account);
            rig.Pass(60f);
            Check(milk.reserved == 0 && wallet.GetBank(c.Account) == got && c.frozen, "a frozen shop sells nothing any more");
        }
    }
}
