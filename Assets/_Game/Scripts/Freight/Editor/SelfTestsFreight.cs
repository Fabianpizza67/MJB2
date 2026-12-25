using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Freight.EditorTools
{
    /// <summary>Crates, orders and deliveries: whatever happens, no thing and no cent appears or gets lost.</summary>
    public static class SelfTestsFreight
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;
        private const string Flour = "flour";

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "freight: " + what);
        }

        public static void Run()
        {
            Carrying();
            Vehicles();
            FirstDeal();
            Fetching();
            Refusing();
            Driving();
            Losing();
            Late();
            Courier();
            Harbour();
            OwnCompanies();
            Restart();
            GoingOff();
            AnyDay();
        }

        /// <summary>Ann sells flour, Bob buys, Cor drives for a company of their own. All three have a building with a storage crate.</summary>
        private sealed class Town
        {
            public LifeRig rig;
            public TestWalletService wallet;
            public Company mill;
            public Company bakery;
            public Company vans;
            public long vehicle = 77;
            public ulong atVehicle = ulong.MaxValue;
            public bool locked;
            public float health = 500f;
            public long money;

            public FreightWorld Freight => rig.life.Freight;
            public LifePlayer P(ulong who) => rig.life.Player(who);
        }

        private static readonly List<int> Buildings = new List<int>();

        private static Town Make(LifeConfig config = null)
        {
            Town t = new Town { wallet = LifeRig.Money(0, 2000000) };
            t.rig = new LifeRig(null, null, config).Join(Ann, Bob, Cor);
            CompanyWorld all = t.rig.life.Companies;
            all.Hour = () => 12f;
            all.Watched = b => false;
            t.wallet.Open(Wallets.PlayerAccount(Cor), 0, 2000000);
            Buildings.Clear();
            for (int i = 0; i < ShopFloor.Rentable.Count && Buildings.Count < 3; i++)
            {
                if (ShopFloor.TypeOf(ShopFloor.Rentable[i]) == "Shop")
                {
                    Buildings.Add(ShopFloor.Rentable[i]);
                }
            }
            string no = all.Found(t.P(Ann), "Molen Noord", out t.mill) ?? all.Found(t.P(Bob), "Bakker Zuid", out t.bakery) ?? all.Found(t.P(Cor), "Vervoer West", out t.vans);
            no = no ?? all.Rent(t.P(Ann), t.mill, Buildings[0]) ?? all.Rent(t.P(Bob), t.bakery, Buildings[1]) ?? all.Rent(t.P(Cor), t.vans, Buildings[2]);
            Check(no == null, "three companies with a building: " + no);
            t.vans.type = CompanyTypes.Find("delivery");
            foreach (Company c in new[] { t.mill, t.bakery, t.vans })
            {
                t.rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "2000" });
            }
            t.rig.desk = DeskKind.KeyCounter;
            foreach ((ulong who, Company c) in new[] { (Ann, t.mill), (Ann, t.mill), (Bob, t.bakery), (Bob, t.bakery), (Cor, t.vans) })
            {
                all.BuyFitting(t.P(who), c, FittingKind.Crate);
                Fitting f = c.fittings.FindLast(x => x.kind == FittingKind.Crate);
                t.rig.places[who] = ShopFloor.World(ShopFloor.Of(c.premises.building), c.fittings[0], 1.2f);
                float x0 = 0f, z0 = 0f;
                int turn = 0;
                bool room = f != null && ShopFloor.Start(ShopFloor.Of(c.premises.building), c.fittings, FittingKind.Crate, out x0, out z0, out turn);
                string place = room ? all.Place(who, f.id, x0, z0, turn) : "no room";
                Check(f != null && f.placed, "a storage crate for " + c.name + ": " + place);
            }
            t.rig.desk = null;
            Hook(t);
            return t;
        }

        private static void Hook(Town t)
        {
            t.Freight.SpaceNear = p => p.client == t.atVehicle ? new CargoSpace { vehicle = t.vehicle, name = "van", room = 3, open = !t.locked } : (CargoSpace?)null;
            t.Freight.VehicleAt = id => Vector3.zero;
            t.Freight.VehicleHealth = id => t.health;
            t.Freight.Licence = owner => owner == 3;
        }

        private static void Stand(Town t, ulong who, Company c)
        {
            t.rig.places[who] = ShopFloor.World(ShopFloor.Of(c.premises.building), c.fittings.Find(f => f.kind == FittingKind.Crate), 1.2f);
        }

        private static void Stock(Town t, Company c, string item, int number)
        {
            LifeChange change = new LifeChange();
            Check(new PremisesStore(t.rig.life.Companies, c).Put(change, item, number, 0), "the test puts " + number + " x " + item + " in the storage of " + c.name);
            t.rig.life.Store(change);
        }

        private static IGoodsStore Store(Town t, Company c) => new PremisesStore(t.rig.life.Companies, c);

        /// <summary>Everything of one kind, wherever it is.</summary>
        private static int Things(Town t, string item)
        {
            int n = 0;
            foreach (Company c in t.rig.life.Companies.All)
            {
                n += t.rig.life.Companies.InCrates(c, item);
                n += c.boxes[0].TryGetValue(item, out Pile a) ? a.amount : 0;
                n += c.boxes[1].TryGetValue(item, out Pile b) ? b.amount : 0;
            }
            foreach (Crate c in t.Freight.Crates)
            {
                n += c.item == item ? c.amount : 0;
            }
            foreach (FreightOrder f in t.Freight.Orders)
            {
                n += f.way == FreightWay.Courier && f.item == item ? f.Travelling : 0;
            }
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                n += t.rig.Count(who, item);
            }
            return n;
        }

        private static long Escrow(Town t)
        {
            Wallets.Service.Open(CompanyWorld.Escrow, 0, 0);
            return t.wallet.GetBank(CompanyWorld.Escrow);
        }

        private static long Waiting(Town t)
        {
            long sum = 0;
            foreach (FreightOrder f in t.Freight.Orders)
            {
                sum += f.Waiting;
            }
            return sum;
        }

        /// <summary>All money of players, companies and the escrow account.</summary>
        private static long Cents(Town t)
        {
            long sum = Escrow(t);
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                sum += t.wallet.GetBank(Wallets.PlayerAccount(who)) + t.wallet.GetCash(Wallets.PlayerAccount(who));
            }
            foreach (Company c in t.rig.life.Companies.All)
            {
                sum += CompanyWorld.Funds(c);
            }
            return sum;
        }

        private static void Meet(Town t)
        {
            t.rig.places[Ann] = t.rig.places[Bob] = new Vector3(5f, 0f, 5f);
            t.rig.inFront = Bob;
            t.Freight.AskDeal(t.P(Ann), t.mill);
            t.rig.inFront = ulong.MaxValue;
            string answer = t.Freight.AcceptDeal(t.P(Bob), t.bakery);
            Check(t.Freight.Deal(t.mill.id, t.bakery.id), "a deal in person: " + answer);
        }

        /// <summary>Ann has flour on offer for 30 cents, and Bob orders some.</summary>
        private static FreightOrder Order(Town t, int amount, FreightWay way, long carrier = 0, long posted = 0)
        {
            Stock(t, t.mill, Flour, amount);
            t.Freight.Offer(t.P(Ann), t.mill, Flour, "0.30");
            string answer = t.Freight.Buy(t.P(Bob), t.bakery, t.mill, Flour, amount, way, carrier, posted);
            FreightOrder found = null;
            foreach (FreightOrder f in t.Freight.Orders)
            {
                found = f;
            }
            Check(found != null && found.state == FreightState.Asked && Escrow(t) == found.Waiting, "ordered: " + answer);
            return found;
        }

        // ---------------------------------------------------------------- crates

        private static void Carrying()
        {
            Town t = Make();
            Stock(t, t.mill, Flour, 90);
            Stand(t, Ann, t.mill);
            Stand(t, Bob, t.mill);
            Check(t.Freight.Pack(t.P(Bob), Store(t, t.mill), Flour, 40).Contains("not yours"), "somebody else cannot pack");
            Check(t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, -5).Contains("none") && t.Freight.Pack(t.P(Ann), Store(t, t.mill), "milk", 5).Contains("none"), "never less than nothing, and only what is there");
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 1000);
            Crate c = t.Freight.CarriedBy(1);
            Check(c != null && c.amount == 40 && t.P(Ann).crate && t.rig.life.Companies.InCrates(t.mill, Flour) == 50 && Things(t, Flour) == 90, "a crate of forty leaves the storage");
            Check(t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 5).Contains("full") && Things(t, Flour) == 90, "one crate at a time");
            t.Freight.PutDown(t.P(Ann));
            Check(c.place == CratePlace.Ground && !t.P(Ann).crate, "put down");
            t.rig.places[Bob] = c.at + new Vector3(20f, 0f, 0f);
            Check(t.Freight.PickUp(t.P(Bob), c.id).Contains("far"), "not from far away");
            t.rig.places[Bob] = c.at;
            t.rig.told.Clear();
            t.Freight.PickUp(t.P(Bob), c.id);
            Check(t.Freight.CarriedBy(2) == c && t.rig.told.Exists(s => s.Contains("carries off")), "anybody can take it, and the owner hears of it");
            Check(t.Freight.PickUp(t.P(Ann), c.id).Contains("gone"), "but not two people");
            Stand(t, Bob, t.bakery);
            Check(t.Freight.Empty(t.P(Bob), Store(t, t.bakery)).Contains("does not belong"), "stolen goods do not go in a storage by the crate");
            t.rig.life.Leave(Bob);
            Check(c.place == CratePlace.Ground && t.Freight.CarriedBy(2) == null && Things(t, Flour) == 90, "who leaves the game leaves the crate");
            t.rig.places[Ann] = c.at;
            t.Freight.PickUp(t.P(Ann), c.id);
            Stand(t, Ann, t.mill);
            t.Freight.Empty(t.P(Ann), Store(t, t.mill));
            Check(t.Freight.Find(c.id) == null && t.rig.life.Companies.InCrates(t.mill, Flour) == 90 && !t.P(Ann).crate, "back in the storage, and the crate is gone");
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
            t.Freight.OpenUp(t.P(Ann));
            int left = t.Freight.CarriedBy(1) != null ? t.Freight.CarriedBy(1).amount : 0;
            Check(t.rig.Count(Ann, Flour) > 0 && t.rig.Count(Ann, Flour) + left == 40 && Things(t, Flour) == 90, "opened: what fits is in the pockets");
            LifeDatabase.Same("freight, crates", t.rig);
        }

        private static void Vehicles()
        {
            Town t = Make();
            Stock(t, t.mill, Flour, 200);
            Stand(t, Ann, t.mill);
            t.atVehicle = Ann;
            for (int i = 0; i < 3; i++)
            {
                t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
                t.Freight.Load(t.P(Ann));
            }
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
            Check(t.Freight.InVehicle(t.vehicle) == 3 && t.Freight.Load(t.P(Ann)).Contains("full") && t.Freight.CarriedBy(1) != null, "three crates in this van and not a fourth");
            t.locked = true;
            t.atVehicle = Bob;
            long first = 0;
            foreach (Crate c in t.Freight.Crates)
            {
                first = c.place == CratePlace.Vehicle ? c.id : first;
            }
            Check(t.Freight.Unload(t.P(Bob), first).Contains("locked"), "a locked van stays shut");
            t.locked = false;
            t.Freight.Unload(t.P(Bob), first);
            Check(t.Freight.CarriedBy(2) != null && t.Freight.InVehicle(t.vehicle) == 2 && Things(t, Flour) == 200, "an open one can be robbed");
            t.rig.life.config.freight.break_percent = 100f;
            t.rig.Pass(7f);
            Check(t.Freight.InVehicle(t.vehicle) == 2, "nothing breaks by driving on");
            t.health = 440f;
            t.rig.Pass(2f);
            Check(t.Freight.InVehicle(t.vehicle) == 0 && Things(t, Flour) == 120, "a hard hit breaks crates: those goods are gone");
            t.atVehicle = Bob;
            t.Freight.Load(t.P(Bob));
            t.Freight.VehicleGone(t.vehicle, new Vector3(50f, 0f, 50f));
            Check(t.Freight.InVehicle(t.vehicle) == 0 && Things(t, Flour) == 120, "a vehicle that is taken away leaves its crates");
            LifeDatabase.Same("freight, vehicles", t.rig);
        }

        // ---------------------------------------------------------------- orders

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

        private static void Fetching()
        {
            Town t = Make();
            Meet(t);
            FreightOrder f = Order(t, 60, FreightWay.Fetch);
            long before = Cents(t);
            long mill = CompanyWorld.Funds(t.mill);
            Stand(t, Bob, t.mill);
            Check(t.Freight.Collect(t.P(Bob), f, Store(t, t.mill)) != null && t.Freight.CarriedBy(2) == null, "not before the supplier accepts");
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
            Check(f.driver == 3 && f.guarantee == 1500 && CompanyWorld.Funds(t.vans) == vans - 1500, "the delivery company sets the worth of the goods apart");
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
            Check(t.wallet.GetBank(Wallets.PlayerAccount(Cor)) == cor - 1200, "a driver without a company pays the guarantee themselves");
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.atVehicle = Cor;
            t.Freight.Load(t.P(Cor));
            t.Freight.Hit(t.vehicle);
            Check(t.Freight.Order(f.id) == null && Things(t, Flour) == 0, "the only crate broke: the delivery is over");
            Check(CompanyWorld.Funds(t.bakery) == bakery && t.wallet.GetBank(Wallets.PlayerAccount(Cor)) == cor - 1200 && Escrow(t) == 0 && Cents(t) == before, "the driver pays the goods, and earns nothing");
            f = Order(t, 40, FreightWay.Board, 0, 2000);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.Freight.OpenUp(t.P(Cor));
            int taken = t.rig.Count(Cor, Flour);
            Check(taken > 0 && f.lost == taken && f.guarantee == 1200 - taken * 30 && Escrow(t) == Waiting(t), "a driver who helps themselves pays for it");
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
            Check(CompanyWorld.Funds(t.bakery) == bakery - 40 * 30 - 1200, "the buyer paid forty that came and a part of the fee: " + (bakery - CompanyWorld.Funds(t.bakery)));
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

        private static void Harbour()
        {
            Town t = Make();
            GoodsRules goods = t.rig.life.config.goods;
            string bad = string.Empty;
            foreach (ItemDef def in Items.All)
            {
                long sells = t.Freight.HarbourPrice(def.id);
                long buys = t.rig.life.Companies.WholesalePrice(def.id);
                long shop = t.rig.life.Companies.MarketPrice(def.id);
                bad += sells > 0 && def.star == 1 && (buys > 0 && sells >= buys || shop > 0 && sells >= shop) ? " " + def.id : string.Empty;
            }
            Check(bad.Length == 0, "the harbour never pays what something costs:" + bad);
            goods.Of("flour").export_per_day = 50;
            Stock(t, t.mill, Flour, 100);
            Stand(t, Ann, t.mill);
            long before = CompanyWorld.Funds(t.mill);
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
            Check(t.Freight.SellToHarbour(t.P(Ann), t.mill).Contains("Walk up"), "only at the desk");
            t.rig.desk = DeskKind.Wholesale;
            Check(t.Freight.SellToHarbour(t.P(Ann), t.bakery).Contains("Carry"), "not for another company");
            t.Freight.SellToHarbour(t.P(Ann), t.mill);
            long price = t.Freight.HarbourPrice(Flour);
            Check(CompanyWorld.Funds(t.mill) == before + 40 * price && t.Freight.CarriedBy(1) == null && Things(t, Flour) == 60 && t.Freight.HarbourLeft(Flour) == 10, "a crate for " + price + " cents each");
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), Flour, 40);
            t.Freight.SellToHarbour(t.P(Ann), t.mill);
            Check(CompanyWorld.Funds(t.mill) == before + 50 * price && t.Freight.CarriedBy(1).amount == 30 && t.Freight.SellToHarbour(t.P(Ann), t.mill).Contains("enough"), "fifty a day and not one more");
            t.rig.now = t.rig.now.AddDays(1);
            Check(t.Freight.HarbourLeft(Flour) == 50, "tomorrow again");
            LifeDatabase.Same("freight, harbour", t.rig);
        }

        /// <summary>Somebody who is the supplier, the buyer and the driver at once wins nothing.</summary>
        private static void OwnCompanies()
        {
            Town t = Make();
            string no = t.rig.life.Companies.Found(t.P(Ann), "Winkel Noord", out Company other);
            Check(no == null, "a second company: " + no);
            t.rig.life.Admin("Tester", "givecompany", new List<string> { other.id.ToString(), "500" });
            t.Freight.Licence = owner => true;
            Stock(t, t.mill, Flour, 40);
            t.Freight.Offer(t.P(Ann), t.mill, Flour, "9999");
            long before = Cents(t);
            t.Freight.Buy(t.P(Ann), other, t.mill, Flour, 40, FreightWay.Fetch, 0, 0);
            Check(Cents(t) == before && Waiting(t) == 0, "too dear for its own account: nothing happens");
            t.Freight.Offer(t.P(Ann), t.mill, Flour, "10");
            t.Freight.Buy(t.P(Ann), other, t.mill, Flour, 40, FreightWay.Fetch, 0, 0);
            FreightOrder f = null;
            foreach (FreightOrder o in t.Freight.Orders)
            {
                f = o;
            }
            t.Freight.Accept(t.P(Ann), f);
            Stand(t, Ann, t.mill);
            t.Freight.Collect(t.P(Ann), f, Store(t, t.mill));
            Check(Cents(t) == before && Escrow(t) == 0 && Things(t, Flour) == 40, "buying from yourself only moves your own money");
        }

        private static void Restart()
        {
            Town t = Make();
            Meet(t);
            FreightOrder f = Order(t, 80, FreightWay.Board, 0, 2500);
            t.Freight.Accept(t.P(Ann), f);
            t.Freight.TakeRide(t.P(Cor), f);
            Stand(t, Cor, t.mill);
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            t.atVehicle = Cor;
            t.Freight.Load(t.P(Cor));
            t.Freight.Collect(t.P(Cor), f, Store(t, t.mill));
            LifeData data = LifeDatabase.Same("freight, a crash on the way", t.rig);
            if (data == null)
            {
                Debug.Log("Freight after a restart: skipped, there is no test database.");
                return;
            }
            long waiting = f.Waiting;
            LifeRig next = new LifeRig(null, data);
            next.Join(Ann, Bob, Cor);
            next.life.Companies.Hour = () => 12f;
            Town again = new Town { rig = next, wallet = t.wallet, atVehicle = Cor };
            again.mill = next.life.Companies.Find(t.mill.id);
            again.bakery = next.life.Companies.Find(t.bakery.id);
            again.vans = next.life.Companies.Find(t.vans.id);
            Hook(again);
            FreightOrder g = again.Freight.Order(f.id);
            Check(g != null && g.Waiting == waiting && g.driver == 3 && Things(again, Flour) == 80 && again.Freight.InVehicle(t.vehicle) == 1, "after a crash the order, its money and all eighty are there");
            Crate dropped = null;
            foreach (Crate c in again.Freight.Crates)
            {
                dropped = c.place == CratePlace.Ground ? c : dropped;
            }
            Check(dropped != null, "the crate that was carried stands on the ground");
            next.places[Cor] = dropped.at;
            again.Freight.PickUp(again.P(Cor), dropped.id);
            Stand(again, Cor, again.bakery);
            again.Freight.Empty(again.P(Cor), Store(again, again.bakery));
            foreach (Crate c in new List<Crate>(again.Freight.Crates))
            {
                again.Freight.Unload(again.P(Cor), c.id);
            }
            again.Freight.Empty(again.P(Cor), Store(again, again.bakery));
            Check(again.Freight.Order(f.id) == null && next.life.Companies.InCrates(again.bakery, Flour) == 80 && Escrow(again) == 0, "and the delivery is finished on the next server");
        }

        private static void GoingOff()
        {
            Town t = Make();
            Stock(t, t.mill, "tomato", 30);
            Stand(t, Ann, t.mill);
            LifeChange change = new LifeChange();
            Store(t, t.mill).Take(change, "tomato", 30, out _);
            Store(t, t.mill).Put(change, "tomato", 30, Marks.Fresh(Items.Find("tomato"), t.rig.now));
            t.rig.life.Store(change);
            t.Freight.Pack(t.P(Ann), Store(t, t.mill), "tomato", 30);
            Crate c = t.Freight.CarriedBy(1);
            Check(c.mark > Marks.Minute(t.rig.now), "the crate knows how fresh it is");
            t.Freight.PutDown(t.P(Ann));
            t.rig.life.config.freight.ground_hours = 720f;
            t.rig.now = t.rig.now.AddDays(20);
            t.rig.Pass(30f);
            Check(c.item == Items.Spoiled && c.amount == 30 && Things(t, Items.Spoiled) == 30 && Things(t, "tomato") == 0, "after weeks thirty spoiled ones are in it");
            Check(t.Freight.HarbourPrice(Items.Spoiled) == 0, "and nobody pays for those");
            LifeDatabase.Same("freight, going off", t.rig);
        }

        /// <summary>Hundreds of things in any order, by anybody: the sums stay right after every single one.</summary>
        private static void AnyDay()
        {
            Town t = Make();
            Meet(t);
            t.Freight.SetDelivery(t.P(Cor), t.vans, true, "4");
            t.Freight.Offer(t.P(Ann), t.mill, Flour, "0.30");
            Stock(t, t.mill, Flour, 400);
            t.Freight.Licence = owner => true;
            t.rig.life.config.freight.courier_minutes = 1f;
            System.Random luck = new System.Random(7);
            ulong[] who = { Ann, Bob, Cor };
            Company[] all = { t.mill, t.bakery, t.vans };
            int things = Things(t, Flour);
            string wrong = string.Empty;
            int done = 0;
            for (int i = 0; i < 900 && wrong.Length == 0; i++)
            {
                LifePlayer p = t.P(who[luck.Next(3)]);
                Company at = all[luck.Next(3)];
                Stand(t, p.client, at);
                t.atVehicle = luck.Next(3) == 0 ? p.client : ulong.MaxValue;
                List<FreightOrder> open = new List<FreightOrder>(t.Freight.Orders);
                FreightOrder f = open.Count > 0 ? open[luck.Next(open.Count)] : null;
                List<Crate> there = new List<Crate>(t.Freight.Crates);
                Crate c = there.Count > 0 ? there[luck.Next(there.Count)] : null;
                int before = Things(t, Flour);
                long outside = t.wallet.GetBank(WalletAccounts.External);
                long cents = Cents(t);
                int act = luck.Next(15);
                switch (act)
                {
                    case 0:
                    case 1: t.Freight.Buy(p, t.bakery, t.mill, Flour, luck.Next(-5, 90), (FreightWay)luck.Next(4), t.vans.id, luck.Next(-100, 3000)); break;
                    case 2:
                    case 3: t.Freight.Accept(p, f); break;
                    case 4: t.Freight.Refuse(p, f); break;
                    case 5: t.Freight.Cancel(p, f); break;
                    case 6:
                    case 7: t.Freight.TakeRide(p, f); break;
                    case 8: t.Freight.DropRide(p, f); break;
                    case 9:
                    case 10: t.Freight.Collect(p, f, Store(t, at)); break;
                    case 11: t.Freight.Empty(p, Store(t, at)); break;
                    case 12: if (luck.Next(2) == 0) { t.Freight.PutDown(p); } else { t.Freight.Load(p); } break;
                    case 13:
                        if (c != null)
                        {
                            t.rig.places[p.client] = c.at;
                            string answer = c.place == CratePlace.Vehicle ? t.Freight.Unload(p, c.id) : t.Freight.PickUp(p, c.id);
                        }
                        break;
                    default: t.rig.now = t.rig.now.AddMinutes(luck.Next(12)); t.rig.Pass(5f); break;
                }
                done++;
                long left = outside - t.wallet.GetBank(WalletAccounts.External);
                wrong = Escrow(t) != Waiting(t) ? "step " + i + " (" + act + "): the escrow account has " + Escrow(t) + " and " + Waiting(t) + " waits"
                    : Things(t, Flour) != before ? "step " + i + " (" + act + "): " + before + " things became " + Things(t, Flour) : string.Empty;
            }
            Check(wrong.Length == 0 && done == 900, "nine hundred steps in any order: goods and money are right after each one. " + wrong);
            foreach (FreightOrder f in new List<FreightOrder>(t.Freight.Orders))
            {
                t.Freight.Close(f, "the end of the test");
            }
            Check(Escrow(t) == 0 && Things(t, Flour) == things, "at the end nothing waits and all " + things + " are somewhere");
            LifeDatabase.Same("freight, any day", t.rig);
        }
    }
}
