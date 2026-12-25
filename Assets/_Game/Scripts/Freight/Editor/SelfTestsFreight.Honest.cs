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
