using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Freight.EditorTools
{
    /// <summary>The way of an order: the first deal, fetching, refusing, driving, losing, being late and the courier.</summary>
    public static partial class SelfTestsFreight
    {
        private static void FirstDeal()
        {
            Town t = Make();
            Stock(t, t.mill, Flour, 40);
            Check(t.Freight.Offer(t.P(Bob), t.mill, Flour, "0.30").Contains("cannot") && t.Freight.Offer(t.P(Ann), t.mill, Flour, "-3").Contains("price") && t.Freight.Offer(t.P(Ann), t.mill, Flour, "0.30").Contains("offer"), "only the company itself sets a price, and a real one");
            Check(t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 10, FreightWay.Fetch, 0, 0).Contains("in person"), "no order without a deal");
            t.rig.inFront = Bob;
            t.Freight.AskDeal(t.P(Ann), t.mill);
            t.rig.places[Ann] = Vector3.zero;
            t.rig.places[Bob] = new Vector3(60f, 0f, 0f);
            Check(t.Freight.AcceptDeal(t.P(Bob), t.bakery).Contains("in person") && !t.Freight.Deal(t.mill.id, t.bakery.id), "not from far away");
            t.rig.clock += 100d;
            t.rig.places[Bob] = Vector3.zero;
            Check(t.Freight.AcceptDeal(t.P(Bob), t.bakery).Contains("too long"), "and not much later");
            Meet(t);
            Check(!t.Freight.Deal(t.mill.id, t.vans.id), "only between those two");
            long before = Cents(t);
            foreach (int amount in new[] { 0, -10, int.MinValue, 100000 })
            {
                t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, amount, FreightWay.Fetch, 0, 0);
            }
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, "milk", 5, FreightWay.Fetch, 0, 0);
            t.Freight.Buy(t.P(Bob), t.mill, t.bakery, Flour, 5, FreightWay.Fetch, 0, 0);
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 5, FreightWay.Board, 0, -500);
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 5, FreightWay.Carrier, 999, 0);
            Check(Cents(t) == before && Escrow(t) == 0 && Waiting(t) == 0, "wrong numbers, wrong goods and wrong people order nothing");
        }

        /// <summary>A farm harvests with stars: that is good enough for an order of the plain thing, never the other way round, and the least good goes first.</summary>
        private static void BetterGoods()
        {
            Town t = Make();
            Meet(t);
            FreightOrder f = Order(t, 60, FreightWay.Fetch);
            t.Freight.Accept(t.P(Ann), f);
            LifeChange change = new LifeChange();
            IGoodsStore mill = Store(t, t.mill);
            foreach (KeyValuePair<string, int> pair in mill.Goods)
            {
                mill.Take(change, pair.Key, pair.Value, out _);
            }
            t.rig.life.Store(change);
            Stand(t, Bob, t.mill);
            Check(t.Freight.Collect(t.P(Bob), f, mill).Contains("none of it") && f.packed == 0, "nothing there, nothing fetched");
            Stock(t, t.mill, Flour + ".3", 30);
            Stock(t, t.mill, Flour + ".2", 40);
            t.Freight.Collect(t.P(Bob), f, mill);
            Check(t.Freight.CarriedBy(2) != null && t.Freight.CarriedBy(2).item == Flour + ".2" && f.packed == 40, "two stars go for an order of plain flour, before three stars");
            Stand(t, Bob, t.bakery);
            t.Freight.Empty(t.P(Bob), Store(t, t.bakery));
            Stand(t, Bob, t.mill);
            t.Freight.Collect(t.P(Bob), f, mill);
            Check(t.Freight.Order(f.id) == null && Escrow(t) == 0 && Things(t, Flour + ".3") == 30 && Things(t, Flour + ".2") == 40, "the rest has three stars; nothing is lost or paid twice");
            Stand(t, Bob, t.bakery);
            t.Freight.Empty(t.P(Bob), Store(t, t.bakery));
            f = Order(t, 10, FreightWay.Courier);
            LifeChange away = new LifeChange();
            Check(mill.Take(away, Flour, 10, out _), "the plain flour of this order is gone again");
            t.rig.life.Store(away);
            Check(t.Freight.Accept(t.P(Ann), f) == "Accepted." && f.item == Flour + ".3" && Things(t, Flour + ".3") == 30, "the courier takes the better ones too");
        }

        private static void Fetching()
        {
            Town t = Make();
            Meet(t);
            FreightOrder f = Order(t, 60, FreightWay.Fetch);
            long before = Cents(t);
            long mill = CompanyWorld.Funds(t.mill);
            Stand(t, Bob, t.mill);
            Check(t.Freight.Collect(t.P(Bob), f, Store(t, t.mill)) != null && t.Freight.CarriedBy(2) == null, "not before the supplier accepts");
            Check(t.rig.Read(Bob, "pack").Contains("accepts it"), "and the page says what it waits for");
            Check(t.Freight.Accept(t.P(Bob), f).Contains("cannot"), "the buyer cannot accept for the supplier");
            t.Freight.Accept(t.P(Ann), f);
            Check(t.Freight.Accept(t.P(Ann), f).Contains("cannot"), "once");
            t.Freight.Collect(t.P(Bob), f, Store(t, t.mill));
            Check(CompanyWorld.Funds(t.mill) == mill + 40 * 30 && Escrow(t) == 20 * 30, "forty of sixty are paid when they leave");
            Stand(t, Bob, t.bakery);
            t.Freight.Empty(t.P(Bob), Store(t, t.bakery));
            Stand(t, Bob, t.mill);
            t.Freight.Collect(t.P(Bob), f, Store(t, t.mill));
            Check(t.Freight.Order(f.id) == null && Escrow(t) == 0 && CompanyWorld.Funds(t.mill) == mill + 1800, "all fetched: the order is over and paid once");
            Stand(t, Bob, t.bakery);
            t.Freight.Empty(t.P(Bob), Store(t, t.bakery));
            Check(t.rig.life.Companies.InCrates(t.bakery, Flour) == 60 && t.rig.life.Companies.InCrates(t.mill, Flour) == 0 && Cents(t) == before, "sixty in the bakery, and all money is still there");
            LifeDatabase.Same("freight, fetching", t.rig);
        }

        private static void Refusing()
        {
            Town t = Make();
            Meet(t);
            long bakery = CompanyWorld.Funds(t.bakery);
            FreightOrder f = Order(t, 20, FreightWay.Courier);
            Check(CompanyWorld.Funds(t.bakery) == bakery - f.Waiting && f.fee >= 3000, "goods and courier are set apart");
            t.Freight.Refuse(t.P(Ann), f);
            Check(CompanyWorld.Funds(t.bakery) == bakery && Escrow(t) == 0 && t.Freight.Close(f, "again").Contains("already") && CompanyWorld.Funds(t.bakery) == bakery, "refused: all of it back, once");
            f = Order(t, 20, FreightWay.Board, 0, 1500);
            Check(t.Freight.Cancel(t.P(Ann), f).Contains("not your") && t.Freight.Cancel(t.P(Bob), f) != null && CompanyWorld.Funds(t.bakery) == bakery, "cancelled by the buyer: all of it back");
            f = Order(t, 20, FreightWay.Fetch);
            t.rig.now = t.rig.now.AddHours(25);
            t.rig.Pass(6f);
            Check(t.Freight.Order(f.id) == null && Escrow(t) == 0, "nobody answered for a day: over");
            f = Order(t, 20, FreightWay.Fetch);
            t.rig.life.Admin("Tester", "endfreight", new List<string> { f.id.ToString() });
            Check(t.Freight.Order(f.id) == null && Escrow(t) == 0, "an admin can end it");
        }

        private static void Driving()
        {
            Town t = Make();
            Meet(t);
            Check(t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 5, FreightWay.Carrier, t.vans.id, 0) != null && Waiting(t) == 0, "no price, no delivery company");
            t.Freight.SetDelivery(t.P(Cor), t.vans, true, "5");
            t.Freight.SetDelivery(t.P(Cor), t.vans, false, "2");
            Check(t.Freight.SetDelivery(t.P(Ann), t.mill, true, "5").Contains("Only") && t.Freight.SetDelivery(t.P(Cor), t.vans, true, "-5").Contains("Type"), "only a delivery company, and a real price");
            long before = Cents(t);
            long vans = CompanyWorld.Funds(t.vans);
            long bakery = CompanyWorld.Funds(t.bakery);
            FreightOrder f = Order(t, 50, FreightWay.Carrier, t.vans.id);
            long fee = f.fee;
            Check(fee >= 500 && fee == t.Freight.Fee(FreightWay.Carrier, t.vans.id, 0, t.mill, t.bakery), "the price is known before ordering: " + fee);
            Check(t.Freight.TakeRide(t.P(Cor), f).Contains("faster"), "not before the supplier accepts");
            t.Freight.Accept(t.P(Ann), f);
            Check(t.Freight.TakeRide(t.P(Bob), f).Contains("licence"), "no licence, no delivery");
            t.Freight.TakeRide(t.P(Cor), f);
            Check(f.driver == 3 && f.guarantee == 50 * Worth && CompanyWorld.Funds(t.vans) == vans - 50 * Worth, "the delivery company sets the worth of the goods apart");
            t.Freight.DropRide(t.P(Cor), f);
            Check(f.driver == 0 && CompanyWorld.Funds(t.vans) == vans, "given back");
            t.Freight.TakeRide(t.P(Cor), f);
            for (int i = 0; i < 2; i++)
            {
                Stand(t, Cor, t.mill);
                t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
                Check(t.Freight.Cancel(t.P(Bob), f).Contains("too late") && t.Freight.DropRide(t.P(Cor), f).Contains("not possible"), "on the way there is no way back");
                Check(t.Freight.Empty(t.P(Cor), Store(t, t.mill)).Contains("has to go"), "and it only goes to the buyer");
                Stand(t, Cor, t.bakery);
                t.Freight.Empty(t.P(Cor), Store(t, t.bakery));
            }
            Check(t.Freight.Order(f.id) == null && t.rig.life.Companies.InCrates(t.bakery, Flour) == 50 && Escrow(t) == 0, "fifty delivered in two crates");
            Check(CompanyWorld.Funds(t.vans) == vans + fee && CompanyWorld.Funds(t.bakery) == bakery - 1500 - fee && Cents(t) == before, "the fee is paid once and the guarantee is back");
            LifeDatabase.Same("freight, driving", t.rig);
        }

        private static void Losing()
        {
            Town t = Make();
            Meet(t);
            t.rig.life.config.freight.break_percent = 100f;
            long before = Cents(t);
            long bakery = CompanyWorld.Funds(t.bakery);
            long cor = t.wallet.GetBank(Wallets.PlayerAccount(Cor));
            FreightOrder f = Order(t, 40, FreightWay.Board, 0, 2000);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Check(t.wallet.GetBank(Wallets.PlayerAccount(Cor)) == cor - 40 * Worth, "a driver without a company pays the guarantee themselves");
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.atVehicle = Cor;
            t.Freight.Load(t.P(Cor));
            t.Freight.Hit(t.vehicle);
            Check(t.Freight.Order(f.id) == null && Things(t, Flour) == 0, "the only crate broke: the delivery is over");
            Check(CompanyWorld.Funds(t.bakery) == bakery - 1200 + 40 * Worth && t.wallet.GetBank(Wallets.PlayerAccount(Cor)) == cor - 40 * Worth && Escrow(t) == 0 && Cents(t) == before,
                "the driver pays what the goods are worth, and earns nothing");
            f = Order(t, 40, FreightWay.Board, 0, 2000);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.Freight.OpenUp(t.P(Cor));
            int taken = t.rig.Count(Cor, Flour);
            Check(taken > 0 && f.lost == taken && f.guarantee == (40 - taken) * Worth && Escrow(t) == Waiting(t), "a driver who helps themselves pays for it");
            LifeDatabase.Same("freight, losing", t.rig);
        }

        private static void Late()
        {
            Town t = Make();
            Meet(t);
            long before = Cents(t);
            long bakery = CompanyWorld.Funds(t.bakery);
            FreightOrder f = Order(t, 100, FreightWay.Board, 0, 3000);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            for (int i = 0; i < 2; i++)
            {
                Stand(t, Cor, t.mill);
                t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
                if (i == 0)
                {
                    Stand(t, Cor, t.bakery);
                    t.Freight.Empty(t.P(Cor), Store(t, t.bakery));
                }
            }
            Crate kept = t.Freight.CarriedBy(3);
            t.rig.now = t.rig.now.AddMinutes(46);
            t.rig.Pass(6f);
            Check(t.Freight.Order(f.id) == null && Escrow(t) == 0 && Cents(t) == before, "too late: everything is settled");
            Check(CompanyWorld.Funds(t.bakery) == bakery - 80 * 30 + 40 * Worth - 1200, "the buyer paid what was packed and a part of the fee, and gets the worth of what never came: " + (bakery - CompanyWorld.Funds(t.bakery)));
            Check(kept.freight == 0 && Things(t, Flour) == 100, "the crate that was kept is paid by who kept it");
        }

        private static void Courier()
        {
            Town t = Make();
            Meet(t);
            FreightOrder f = Order(t, 60, FreightWay.Courier);
            long before = Cents(t);
            t.Freight.Accept(t.P(Ann), f);
            Check(f.Travelling == 60 && t.rig.life.Companies.InCrates(t.mill, Flour) == 0 && Things(t, Flour) == 60, "the courier has them");
            Check(t.Freight.Cancel(t.P(Bob), f).Contains("too late"), "and drives");
            t.rig.now = t.rig.now.AddMinutes(20);
            t.rig.Pass(6f);
            Check(t.rig.life.Companies.InCrates(t.bakery, Flour) == 0, "slowly");
            t.rig.now = t.rig.now.AddMinutes(40);
            t.rig.Pass(12f);
            Check(t.rig.life.Companies.InCrates(t.bakery, Flour) == 60 && t.Freight.Order(f.id) == null && Escrow(t) == 0 && Cents(t) == before - f.fee, "delivered, and only the courier's pay left the town");
            LifeDatabase.Same("freight, courier", t.rig);
        }
    }
}
