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
        /// <summary>What is on offer can be ordered at once, by everybody who orders for a company, and by nobody else.</summary>
        private static void FreeOrders()
        {
            Town t = Make();
            Stock(t, t.mill, Flour, 40);
            Check(t.Freight.Offer(t.P(Bob), t.mill, Flour, "0.30").Contains("cannot") && t.Freight.Offer(t.P(Ann), t.mill, Flour, "-3").Contains("price") && t.Freight.Offer(t.P(Ann), t.mill, Flour, "0.30").Contains("offer"),
                "only the own company offers, for a real price");
            long before = Cents(t);
            foreach (int amount in new[] { 0, -10, int.MinValue, 100000 })
            {
                t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, amount, FreightWay.Fetch, 0, 0);
            }
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, "milk", 5, FreightWay.Fetch, 0, 0);
            t.Freight.Buy(t.P(Bob), t.mill, t.bakery, Flour, 5, FreightWay.Fetch, 0, 0);
            t.Freight.Buy(t.P(Ann), t.bakery, t.mill, Flour, 5, FreightWay.Fetch, 0, 0);
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 5, FreightWay.Board, 0, -500);
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 5, FreightWay.Carrier, 999, 0);
            Check(Cents(t) == before && Escrow(t) == 0 && Waiting(t) == 0, "wrong numbers, wrong goods and wrong people order nothing");
            Check(!t.Freight.Deal(t.mill.id, t.bakery.id), "they never met");
            string page = t.rig.Read(Bob, "cobuy:" + t.bakery.id);
            Check(page.Contains("Molen Noord") && page.Contains("40 in stock"), "and still the offer is in the list");
            string order = t.rig.Read(Bob, "coorder:" + t.bakery.id + "." + t.mill.id + "." + Items.Find(Flour).index + ".120");
            Check(order.Contains("(3 crates)") && order.Contains("They have 40 now"), "a hundred and twenty is three crates, and the page says what is there");
            string answer = t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 40, FreightWay.Fetch, 0, 0);
            Check(Last(t) != null && Last(t).state == FreightState.Accepted && Escrow(t) == 40 * 30, "ordered without a deal, and it is on at once: " + answer);
            LifeDatabase.Same("freight, a free order", t.rig);
        }

        /// <summary>The supplier packs before anybody comes: that is not sold yet, and it is paid when a driver takes it.</summary>
        private static void PackedAhead()
        {
            Town t = Make();
            FreightOrder f = Order(t, 120, FreightWay.Board, 0, 2000);
            long before = Cents(t);
            long mill = CompanyWorld.Funds(t.mill);
            for (int i = 0; i < 3; i++)
            {
                Stand(t, Ann, t.mill);
                Check(t.Freight.StepOf(t.P(Ann)).Value.prompt.Contains("Pack crate " + (i + 1) + " of 3"), "the marker says which crate it is: " + t.Freight.StepOf(t.P(Ann)).Value.prompt);
                t.Freight.Collect(t.P(Ann), f, Store(t, t.mill));
                Check(t.Freight.CarriedBy(1) != null && t.Freight.CarriedBy(1).amount == 40, "a full crate");
                if (i < 2)
                {
                    t.Freight.PutDown(t.P(Ann));
                }
            }
            Check(f.packed == 0 && t.Freight.ReadyFor(f) == 120 && t.Freight.ToPack(f) == 0 && CompanyWorld.Funds(t.mill) == mill && Escrow(t) == f.Waiting && Things(t, Flour) == 120, "three crates stand ready and nothing is paid yet");
            Check(t.Freight.Collect(t.P(Ann), f, Store(t, t.mill)) != null && Things(t, Flour) == 120, "not a fourth");
            Stand(t, Ann, t.bakery);
            Check(t.Freight.Empty(t.P(Ann), Store(t, t.bakery)).Contains("Nobody drives") && Things(t, Flour) == 120, "a posted delivery goes with a driver");
            t.Freight.TakeRide(t.P(Cor), f);
            t.key = 3;
            t.atVehicle = Ann;
            t.Freight.Load(t.P(Ann));
            Check(f.packed == 40 && CompanyWorld.Funds(t.mill) == mill + 40 * 30, "the supplier helps to load the van of the driver: handed over and paid");
            t.atVehicle = ulong.MaxValue;
            for (int i = 0; i < 2; i++)
            {
                Stand(t, Cor, t.mill);
                t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
                Stand(t, Cor, t.bakery);
                t.Freight.Empty(t.P(Cor), Store(t, t.bakery));
            }
            Check(f.packed == 120 && f.arrived == 80 && Escrow(t) == f.Waiting, "the crates that stood ready went first");
            t.atVehicle = Cor;
            string answer = t.Freight.TakeOut(t.P(Cor), t.Freight.SpaceNear(t.P(Cor)).Value, out string page);
            t.Freight.Empty(t.P(Cor), Store(t, t.bakery));
            Check(page == null && t.Freight.Order(f.id) == null && t.rig.life.Companies.InCrates(t.bakery, Flour) == 120 && Escrow(t) == 0 && Cents(t) == before && CompanyWorld.Funds(t.mill) == mill + 3600, "all of it is there and paid once: " + answer);

            // Made ready, and then the order ends: the goods never left the supplier.
            f = Order(t, 80, FreightWay.Fetch);
            Stand(t, Ann, t.mill);
            t.Freight.Collect(t.P(Ann), f, Store(t, t.mill));
            t.Freight.Cancel(t.P(Bob), f);
            Crate c = t.Freight.CarriedBy(1);
            Check(Escrow(t) == 0 && c.freight == 0 && c.company == t.mill.id && Cents(t) == before, "cancelled: all money back, and the crate stays with the supplier");
            t.Freight.Empty(t.P(Ann), Store(t, t.mill));
            Check(t.rig.life.Companies.InCrates(t.mill, Flour) == 80 && t.Freight.CarriedBy(1) == null, "and it goes back in the storage");
            LifeDatabase.Same("freight, packed ahead", t.rig);
        }

        /// <summary>Farmers pack crates without choosing the order. Those count as well, and what is too much stays theirs.</summary>
        private static void Loose()
        {
            Town t = Make();
            FreightOrder f = Order(t, 100, FreightWay.Board, 0, 2000);
            Stock(t, t.mill, Flour, 20);
            t.Freight.TakeRide(t.P(Cor), f);
            t.key = 3;
            long mill = CompanyWorld.Funds(t.mill);
            for (int i = 0; i < 3; i++)
            {
                Stand(t, Ann, t.mill);
                t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
                t.atVehicle = Ann;
                t.Freight.Load(t.P(Ann));
            }
            Check(f.packed == 0 && t.Freight.InVehicle(t.vehicle) == 3, "three ordinary crates in the van of the driver");
            t.rig.told.Clear();
            for (int i = 0; i < 3; i++)
            {
                Stand(t, Cor, t.bakery);
                t.atVehicle = Cor;
                t.Freight.TakeOut(t.P(Cor), t.Freight.SpaceNear(t.P(Cor)).Value, out string page);
                Check(page == null && t.Freight.CarriedBy(3) != null, "the driver takes out crate " + (i + 1));
                t.Freight.Empty(t.P(Cor), Store(t, t.bakery));
            }
            Check(!t.rig.told.Exists(s => s.Contains("carries off")), "that is no theft");
            Check(t.Freight.Order(f.id) == null && t.rig.life.Companies.InCrates(t.bakery, Flour) == 100 && CompanyWorld.Funds(t.mill) == mill + 3000 && Escrow(t) == 0, "a hundred arrived and are paid");
            Check(t.Freight.InVehicle(t.vehicle) == 1 && Things(t, Flour) == 120, "and the twenty that were too much are still in the van, of the mill");
            Check(t.Freight.TakeOut(t.P(Cor), t.Freight.SpaceNear(t.P(Cor)).Value, out string choose) == null && choose == "cargo", "those do not come out by accident");
            LifeDatabase.Same("freight, loose crates", t.rig);
        }

        /// <summary>What an older version left behind can be finished after a start.</summary>
        private static void OldOrders()
        {
            Town t = Make();
            FreightOrder f = Order(t, 80, FreightWay.Fetch);
            f.state = FreightState.Asked;
            t.key = 1;
            t.atVehicle = Ann;
            for (int i = 0; i < 2; i++)
            {
                Stand(t, Ann, t.mill);
                t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
                t.Freight.Load(t.P(Ann));
            }
            Stock(t, t.mill, Flour, 40);
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
            t.Freight.CarriedBy(1).freight = 4711;
            t.Freight.PutDown(t.P(Ann));
            long before = Cents(t);
            t.Freight.Repair();
            Check(f.state == FreightState.Accepted && f.due > t.rig.now.AddHours(24), "an order that waited for an answer is on, with the full time");
            Check(t.Freight.ReadyFor(f) == 80 && t.Freight.ToPack(f) == 0 && f.packed == 0 && Cents(t) == before && Things(t, Flour) == 120, "the loaded crates found their order, and nothing is paid or lost by that");
            int free = 0;
            foreach (Crate c in t.Freight.Crates)
            {
                free += c.place == CratePlace.Ground && c.freight == 0 && c.company == t.mill.id ? 1 : 0;
            }
            Check(free == 1, "a crate of an order that is gone is an ordinary one again");
            t.atVehicle = Bob;
            for (int i = 0; i < 2; i++)
            {
                Stand(t, Bob, t.bakery);
                t.Freight.TakeOut(t.P(Bob), t.Freight.SpaceNear(t.P(Bob)).Value, out _);
                t.Freight.Empty(t.P(Bob), Store(t, t.bakery));
            }
            Check(t.Freight.Order(f.id) == null && t.rig.life.Companies.InCrates(t.bakery, Flour) == 80 && Escrow(t) == 0 && Cents(t) == before, "and it can be finished");
            LifeDatabase.Same("freight, old orders", t.rig);
        }

        /// <summary>A building always has storage, also one that was rented before that.</summary>
        private static void Storage()
        {
            Town t = Make();
            string no = t.rig.life.Companies.Found(t.P(Ann), "Winkel Noord", out Company shop);
            t.rig.life.Admin("Tester", "givecompany", new List<string> { shop.id.ToString(), "500" });
            int building = -1;
            for (int i = 0; i < ShopFloor.Rentable.Count && building < 0; i++)
            {
                building = t.rig.life.Companies.At(ShopFloor.Rentable[i]) == null ? ShopFloor.Rentable[i] : -1;
            }
            no = no ?? t.rig.life.Companies.Rent(t.P(Ann), shop, building);
            Fitting crate = shop.fittings.Find(x => x.kind == FittingKind.Crate);
            Check(no == null && crate != null && crate.placed && Store(t, shop).Room(Flour) >= 200, "a new building comes with storage: " + no);
            Stand(t, Ann, shop);
            Check(t.rig.life.Companies.PickUp(t.P(Ann), shop, crate).Contains("keeps one") && crate.placed, "and keeps it");
            LifeDatabase.Same("freight, storage", t.rig);
            shop.fittings.Remove(crate);
            t.rig.Pass(3f);
            Check(shop.Has(FittingKind.Crate, true) && Store(t, shop).Room(Flour) >= 200, "a building from before that gets it at the next start");
        }

        /// <summary>A farm harvests with stars: that is good enough for an order of the plain thing, never the other way round, and the least good goes first.</summary>
        private static void BetterGoods()
        {
            Town t = Make();
            FreightOrder f = Order(t, 60, FreightWay.Fetch);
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
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 50, FreightWay.Courier, 0, 0);
            f = Last(t);
            Check(f.state == FreightState.Accepted && f.packed == 0, "the courier waits until all of it is there");
            t.rig.Pass(12f);
            Check(f.state == FreightState.Accepted, "and waits");
            Stock(t, t.mill, Flour + ".2", 40);
            t.rig.Pass(12f);
            Check(f.state == FreightState.Riding && f.item == Flour + ".2" && f.packed == 50 && Things(t, Flour + ".2") + Things(t, Flour + ".3") == 110, "then it leaves, with the better ones too: a mixed load counts as the least of them");
        }

        private static void Fetching()
        {
            Town t = Make();
            FreightOrder f = Order(t, 60, FreightWay.Fetch);
            long before = Cents(t);
            long mill = CompanyWorld.Funds(t.mill);
            Stand(t, Bob, t.mill);
            Check(t.rig.Read(Bob, "pack").Contains("Take a crate for Bakker Zuid"), "the page at the storage has it");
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
            long bakery = CompanyWorld.Funds(t.bakery);
            t.Freight.Offer(t.P(Ann), t.mill, Flour, "0.30");
            t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, 20, FreightWay.Courier, 0, 0);
            FreightOrder f = Last(t);
            Check(CompanyWorld.Funds(t.bakery) == bakery - f.Waiting && f.fee >= 3000, "goods and courier are set apart");
            t.Freight.Refuse(t.P(Ann), f);
            Check(CompanyWorld.Funds(t.bakery) == bakery && Escrow(t) == 0 && t.Freight.Close(f, "again").Contains("already") && CompanyWorld.Funds(t.bakery) == bakery, "refused: all of it back, once");
            f = Order(t, 20, FreightWay.Board, 0, 1500);
            Check(t.Freight.Cancel(t.P(Ann), f).Contains("not your") && t.Freight.Cancel(t.P(Bob), f) != null && CompanyWorld.Funds(t.bakery) == bakery, "cancelled by the buyer: all of it back");
            f = Order(t, 20, FreightWay.Fetch);
            t.rig.now = t.rig.now.AddHours(73);
            t.rig.Pass(6f);
            Check(t.Freight.Order(f.id) == null && Escrow(t) == 0, "nobody fetched it for three days: over");
            f = Order(t, 20, FreightWay.Fetch);
            t.rig.life.Admin("Tester", "endfreight", new List<string> { f.id.ToString() });
            Check(t.Freight.Order(f.id) == null && Escrow(t) == 0, "an admin can end it");
        }

        private static void Driving()
        {
            Town t = Make();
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
            t.rig.life.config.freight.break_percent = 100f;
            long before = Cents(t);
            long bakery = CompanyWorld.Funds(t.bakery);
            long cor = t.wallet.GetBank(Wallets.PlayerAccount(Cor));
            FreightOrder f = Order(t, 40, FreightWay.Board, 0, 2000);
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
            long before = Cents(t);
            long bakery = CompanyWorld.Funds(t.bakery);
            FreightOrder f = Order(t, 100, FreightWay.Board, 0, 3000);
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
            long before = Cents(t);
            FreightOrder f = Order(t, 60, FreightWay.Courier);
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
