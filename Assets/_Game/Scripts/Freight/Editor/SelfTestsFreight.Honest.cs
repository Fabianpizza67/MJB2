using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Freight.EditorTools
{
    /// <summary>Orders that are meant to go wrong: mad prices, full storages, prices that change and companies that stop halfway.</summary>
    public static partial class SelfTestsFreight
    {
        private static FreightOrder Last(Town t)
        {
            FreightOrder last = null;
            foreach (FreightOrder f in t.Freight.Orders)
            {
                last = last == null || f.id > last.id ? f : last;
            }
            return last;
        }

        /// <summary>Somebody has the supplier and the buyer, and lets another company drive: the price between those two is only a number.</summary>
        private static void MadPrices()
        {
            Town t = Make();
            t.bakery.owner = t.mill.owner;
            t.Freight.SetDelivery(t.P(Cor), t.vans, true, "5");
            long water = t.rig.life.Companies.WorthOf("water");
            Stock(t, t.mill, "water", 2);
            t.Freight.Offer(t.P(Ann), t.mill, "water", "900");
            long vans = CompanyWorld.Funds(t.vans);
            long before = Cents(t);
            t.Freight.Buy(t.P(Ann), t.bakery, t.mill, "water", 2, FreightWay.Carrier, t.vans.id, 0);
            FreightOrder f = Last(t);
            t.Freight.Accept(t.P(Ann), f);
            Check(t.rig.Read(Cor, "rides").Contains("guarantee " + Money.Format(water * 2)), "the driver sees the guarantee before saying yes");
            t.Freight.TakeRide(t.P(Cor), f);
            Check(water > 0 && f.guarantee == 2 * water && vans - CompanyWorld.Funds(t.vans) == 2 * water, "two bottles of water for 900 euros each: the guarantee is what water is worth: " + f.guarantee);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.rig.now = t.rig.now.AddMinutes(60);
            t.rig.Pass(6f);
            Check(vans - CompanyWorld.Funds(t.vans) == 2 * water && Escrow(t) == 0 && Cents(t) == before, "a delivery company can never lose more than that");

            // The other way: dear goods for a cent do not become cheap for a driver who keeps them.
            t.Freight.PutDown(t.P(Cor));
            long pie = t.rig.life.Companies.WorthOf("apple_pie.3");
            Stock(t, t.mill, "apple_pie.3", 5);
            t.Freight.Offer(t.P(Ann), t.mill, "apple_pie.3", "0.01");
            long bakery = CompanyWorld.Funds(t.bakery);
            t.Freight.Buy(t.P(Ann), t.bakery, t.mill, "apple_pie.3", 5, FreightWay.Board, 0, 100);
            f = Last(t);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.rig.now = t.rig.now.AddMinutes(60);
            t.rig.Pass(6f);
            Check(pie > 100 && CompanyWorld.Funds(t.bakery) == bakery - 5 + 5 * pie, "five pies for a cent each that never came: the buyer gets what they are worth: " + (CompanyWorld.Funds(t.bakery) - bakery));
            LifeDatabase.Same("freight, mad prices", t.rig);
        }

        /// <summary>The storage of the buyer is full: that is not the fault of whoever brings it.</summary>
        private static void FullStorage()
        {
            Town t = Make();
            Meet(t);
            FreightOrder f = Order(t, 40, FreightWay.Board, 0, 2000);
            long cor = t.wallet.GetBank(Wallets.PlayerAccount(Cor));
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            int room = Store(t, t.bakery).Room("apple");
            Stock(t, t.bakery, "apple", room);
            Check(room > 0 && Store(t, t.bakery).Room(Flour) == 0, "nothing fits in the bakery any more");
            Stand(t, Cor, t.bakery);
            string answer = t.Freight.Empty(t.P(Cor), Store(t, t.bakery));
            Check(t.Freight.Order(f.id) == null && t.wallet.GetBank(Wallets.PlayerAccount(Cor)) == cor + 2000 && Escrow(t) == 0, "the driver gets the pay and the guarantee: " + answer);
            Check(t.bakery.boxes[1].TryGetValue(Flour, out Pile there) && there.amount == 40 && Things(t, Flour) == 40, "and the flour waits for the bakery at the harbour");
            LifeDatabase.Same("freight, a full storage", t.rig);
        }

        /// <summary>Nobody pays a price that was not on the page when they chose.</summary>
        private static void NewPrices()
        {
            Town t = Make();
            Meet(t);
            t.Freight.SetDelivery(t.P(Cor), t.vans, true, "5");
            Stock(t, t.mill, Flour, 60);
            t.Freight.Offer(t.P(Ann), t.mill, Flour, "0.30");
            string key = "coorder:" + t.bakery.id + "." + t.mill.id + "." + Items.Find(Flour).index + ".20";
            string Late(string text, string typed, Action between)
            {
                MenuPage page = t.rig.life.Open(Bob, key, out string no);
                Check(page != null, "the page with the order opens: " + no);
                MenuRow row = page.rows.Find(r => r.act.Length > 0 && r.text.Contains(text));
                between();
                t.rig.life.Choose(Bob, page.key, page.serial, row.act, typed, out string said);
                return said;
            }
            string fetch = Late("Fetch it yourself", string.Empty, () => t.Freight.Offer(t.P(Ann), t.mill, Flour, "9"));
            string post = Late("Post it", "5", () => t.Freight.Offer(t.P(Ann), t.mill, Flour, "0.30"));
            string brought = Late("Brought by", string.Empty, () => t.Freight.SetDelivery(t.P(Cor), t.vans, true, "150"));
            Check(fetch.Contains("changed") && post.Contains("changed") && brought.Contains("changed") && Escrow(t) == 0 && Last(t) == null, "a price that changed in the meantime is not paid: " + fetch + " " + post + " " + brought);
            string yes = Late("Brought by", string.Empty, () => { });
            Check(Last(t) != null && Last(t).unit == 30 && Last(t).fee >= 15000 && Escrow(t) == Last(t).Waiting, "the price on the page is: " + yes);
            yes = Late("Post it", "12.50", () => { });
            Check(Last(t).way == FreightWay.Board && Last(t).fee == 1250, "also when it is posted for drivers: " + yes);
        }

        /// <summary>A company goes while something is on the way: no money stays behind in an account that nobody can open.</summary>
        private static void Stopping()
        {
            Town t = Make();
            CompanyWorld all = t.rig.life.Companies;
            Meet(t);
            t.Freight.SetDelivery(t.P(Cor), t.vans, true, "5");
            FreightOrder f = Order(t, 50, FreightWay.Carrier, t.vans.id);
            long before = Cents(t);
            t.Freight.Accept(t.P(Ann), f);
            long vans = CompanyWorld.Funds(t.vans);
            t.Freight.TakeRide(t.P(Cor), f);
            all.GiveUp(t.vans, "test");
            foreach (Fitting x in t.vans.fittings)
            {
                x.placed = false;
            }
            string no = all.Stop(t.P(Cor), t.vans);
            Check(all.Find(t.vans.id) != null && no.Contains("deliveries"), "a company with a driver on the way does not stop: " + no);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            long bob = t.wallet.GetBank(Wallets.PlayerAccount(Bob));
            long bakery = CompanyWorld.Funds(t.bakery);
            t.rig.life.Admin("Tester", "deletecompany", new List<string> { t.bakery.id.ToString() });
            Check(all.Find(t.bakery.id) == null && t.Freight.Order(f.id) == null && Escrow(t) == 0 && Cents(t) == before, "an admin takes the buyer away: nothing waits any more, and no cent is gone");
            Check(CompanyWorld.Funds(t.vans) == vans, "whoever was driving gets the whole guarantee back");
            Check(t.wallet.GetBank(Wallets.PlayerAccount(Bob)) == bob + bakery + 10 * 30 + f.fee && t.wallet.GetBank(t.bakery.Account) == 0, "and the owner what was not used: " + (t.wallet.GetBank(Wallets.PlayerAccount(Bob)) - bob));

            // The delivery company goes while its driver has the goods: the buyer gets what they are worth.
            t = Make();
            Meet(t);
            t.Freight.SetDelivery(t.P(Cor), t.vans, true, "5");
            f = Order(t, 40, FreightWay.Carrier, t.vans.id);
            before = Cents(t);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            bakery = CompanyWorld.Funds(t.bakery);
            t.rig.life.Admin("Tester", "deletecompany", new List<string> { t.vans.id.ToString() });
            Check(Escrow(t) == 0 && Cents(t) == before && CompanyWorld.Funds(t.bakery) == bakery + 40 * Worth + f.fee, "a delivery company that is taken away pays for what it had: " + (CompanyWorld.Funds(t.bakery) - bakery));
            LifeDatabase.Same("freight, companies that stop", t.rig);
        }

        /// <summary>Own goods go to the market and back in crates, but nobody has a delivery brought there.</summary>
        private static void AtTheMarket()
        {
            Town t = Make();
            CompanyWorld all = t.rig.life.Companies;
            Meet(t);
            t.rig.places[Ann] = MarketPlan.Front(0, 0.6f);
            t.rig.places[Bob] = MarketPlan.Front(1, 0.6f);
            t.rig.Choose(Ann, "stall:0", "Rent it for");
            t.rig.Choose(Bob, "stall:1", "Rent it for");
            MarketStall mill = all.Stall(0);
            MarketStall bakery = all.Stall(1);
            Check(mill != null && bakery != null, "both have a stall");
            Stock(t, t.mill, Flour, 40);
            Stand(t, Ann, t.mill);
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
            t.rig.places[Ann] = MarketPlan.Front(0, 0.6f);
            IGoodsStore near = all.StoreNear(t.rig.places[Ann], 4f);
            Check(near != null && near.Company == t.mill && !near.Main, "in front of the stall, the stall is the store that is near");
            Check(t.rig.Read(Ann, "freight").Contains("Put what is in it on the stall of Molen Noord"), "and the page says so");
            string answer = t.Freight.Empty(t.P(Ann), near);
            int there = 0;
            foreach (StockPlace s in mill.table.places)
            {
                there += s != null && s.item == Flour ? s.amount : 0;
            }
            Check(t.Freight.CarriedBy(1) == null && there == 40, "a crate is emptied on the stall: " + answer);
            all.SetPrice(t.P(Ann), t.mill, Flour, "0.40");
            t.rig.places[Bob] = MarketPlan.Front(0, 0.6f);
            t.rig.Choose(Bob, "stall:0", "flour");
            Check(mill.table.places[0].reserved == 1, "Bob has one in the basket");
            answer = t.Freight.Pack(t.P(Ann), near, Flour, 40);
            Crate c = t.Freight.CarriedBy(1);
            Check(c != null && c.amount == 39 && mill.table.places[0].amount == 1 && mill.table.places[0].reserved == 1, "and packed again, without what is in the basket of a customer: " + answer);
            t.rig.Choose(Bob, "stall:0", "Put everything back");
            t.Freight.Empty(t.P(Ann), near);

            // Somebody else's stall, and a delivery.
            t.rig.places[Ann] = MarketPlan.Front(1, 0.6f);
            t.Freight.Pack(t.P(Ann), near, Flour, 10);
            Check(t.Freight.Empty(t.P(Ann), all.StoreNear(t.rig.places[Ann], 4f)).Contains("does not belong here"), "not on the stall of somebody else");
            t.rig.places[Ann] = MarketPlan.Front(0, 0.6f);
            t.Freight.Empty(t.P(Ann), near);
            FreightOrder f = Order(t, 20, FreightWay.Fetch);
            t.Freight.Accept(t.P(Ann), f);
            t.rig.places[Bob] = MarketPlan.Front(0, 0.6f);
            Check(!t.rig.Read(Bob, "pack").Contains("to fetch") && t.Freight.Collect(t.P(Bob), f, near) != null && t.Freight.CarriedBy(2) == null, "an order is fetched at the storage, not at the stall");
            Stand(t, Bob, t.mill);
            t.Freight.Collect(t.P(Bob), f, Store(t, t.mill));
            Check(t.Freight.CarriedBy(2) != null, "there it can be fetched");
            t.rig.places[Bob] = MarketPlan.Front(1, 0.6f);
            answer = t.Freight.Empty(t.P(Bob), all.StoreNear(t.rig.places[Bob], 4f));
            Check(t.Freight.CarriedBy(2) == null && bakery.table.places[0].item == Flour && bakery.table.places[0].amount == 20, "what Bob fetched is Bob's, and may go to the own stall at once: " + answer);

            // Somebody else brings it: they have to go to the building.
            f = Order(t, 15, FreightWay.Board, 0, 500);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.rig.places[Cor] = MarketPlan.Front(1, 0.6f);
            answer = t.Freight.Empty(t.P(Cor), all.StoreNear(t.rig.places[Cor], 4f));
            Check(answer.Contains("not to the market") && t.Freight.CarriedBy(3) != null, "a delivery is not brought to a stall: " + answer);
            Stand(t, Cor, t.bakery);
            t.Freight.Empty(t.P(Cor), Store(t, t.bakery));
            Check(all.InCrates(t.bakery, Flour) == 15 && t.Freight.CarriedBy(3) == null, "but to the bakery");
            int flour = 0;
            foreach (MarketStall stall in new[] { mill, bakery })
            {
                foreach (StockPlace s in stall.table.places)
                {
                    flour += s != null && s.item == Flour ? s.amount : 0;
                }
            }
            Check(Things(t, Flour) + flour == 75 && Escrow(t) == 0, "and all flour is still there: " + (Things(t, Flour) + flour));
            LifeDatabase.Same("freight at the market", t.rig);
        }

        /// <summary>Crates cost nothing to make, so there is an end to them.</summary>
        private static void Limits()
        {
            Town t = Make();
            Stock(t, t.mill, Flour, 30);
            Stand(t, Ann, t.mill);
            t.rig.life.config.freight.most_crates_company = 2;
            for (int i = 0; i < 2; i++)
            {
                t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 1);
                t.Freight.PutDown(t.P(Ann));
            }
            string no = t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 1);
            Check(no.Contains("too many") && t.Freight.CarriedBy(1) == null && Things(t, Flour) == 30, "one company cannot fill the town with crates: " + no);
            t.rig.life.config.freight.most_crates_company = 100;
            t.rig.life.config.freight.most_crates = 2;
            Check(t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 1).Contains("too many"), "and all of them together neither");
        }
    }
}
