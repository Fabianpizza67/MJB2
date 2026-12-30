using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Haulage.EditorTools
{
    /// <summary>Freight jobs: every kind of load from the board to the pay, and that no truck, trailer, load or cent is lost or made twice.</summary>
    public static partial class SelfTestsHaul
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;
        private const long Start = 10000000;

        private static readonly Dictionary<long, VehicleEntry> partner = new Dictionary<long, VehicleEntry>();
        private static readonly Dictionary<long, float> speed = new Dictionary<long, float>();
        private static readonly Dictionary<long, ulong> driver = new Dictionary<long, ulong>();
        private static bool doors;
        private static long bunk;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "haul: " + what);
        }

        public static void Run()
        {
            Numbers();
            Board();
            Pallets();
            Late();
            Food();
            Liquid();
            Forklift();
            Crane();
            GivingUp();
            Restart();
            ForCompany();
            DayLimit();
            OwnThings();
            Hired();
            Theft();
            Hijack();
            Police();
            Bunk();
            TestRules();
            School();
        }

        private static LifeRig Open(out TestWalletService wallet, out VehicleService cars, LifeData data = null, VehicleService service = null)
        {
            wallet = LifeRig.Money(0, Start);
            LifeRig rig = new LifeRig(null, data);
            VehicleService s = service ?? new VehicleService(null, new SavedVehicles());
            cars = s;
            rig.life.Cars.Cars = () => s;
            rig.life.Cars.InUse = car => driver.ContainsKey(car.saved.id);
            HaulWorld h = rig.life.Haul;
            partner.Clear();
            speed.Clear();
            driver.Clear();
            doors = true;
            bunk = 0;
            h.PartnerOf = car => partner.TryGetValue(car.saved.id, out VehicleEntry other) ? other : null;
            h.KmhOf = car => speed.TryGetValue(car.saved.id, out float kmh) ? kmh : 0f;
            h.DriverOf = car => driver.TryGetValue(car.saved.id, out ulong who) ? who : ulong.MaxValue;
            h.YawOf = car => car.saved.yaw;
            h.DoorsOpen = car => doors;
            h.OpenDoors = (car, client) =>
            {
                doors = true;
                return null;
            };
            h.BunkOf = client => client == Ann ? bunk : 0;
            h.Seated = client => driver.ContainsValue(client);
            rig.life.config.haul.AddFleet(rig.life.config.cars, rig.life.config.company);
            rig.Join(Ann, Bob, Cor);
            TestWalletService w = wallet;
            rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            foreach (long owner in new long[] { 1, 2, 3 })
            {
                rig.life.Of(owner).onlineSeconds = 1000000;
            }
            if (data == null)
            {
                h.Admin("t", "trucklicence", new List<string> { "Ann", "give" });
            }
            rig.desk = DeskKind.HarbourDesk;
            rig.Pass(1f);
            return rig;
        }

        private static string Account(ulong who)
        {
            return Wallets.PlayerAccount(who);
        }

        private static long Escrow(TestWalletService wallet)
        {
            return wallet.GetBank(CompanyWorld.Escrow);
        }

        private static void Put(VehicleEntry car, Vector3 at, float yaw = 90f)
        {
            car.saved.x = at.x;
            car.saved.y = at.y;
            car.saved.z = at.z;
            car.saved.yaw = yaw;
        }

        /// <summary>An offer of this load on the board, whatever else hangs there.</summary>
        private static HaulOffer Offer(LifeRig rig, string cargo)
        {
            for (int i = 0; i < 200; i++)
            {
                foreach (HaulOffer o in rig.life.Haul.Offers)
                {
                    if (o.cargo.id == cargo)
                    {
                        return o;
                    }
                }
                rig.clock += 7200d;
                rig.Pass(1f);
            }
            return null;
        }

        private static HaulJob Take(LifeRig rig, string cargo, ulong who = Ann, long company = 0, bool overload = false)
        {
            HaulWorld h = rig.life.Haul;
            LifePlayer p = rig.life.Player(who);
            HaulOffer o = Offer(rig, cargo);
            Check(o != null, "the board has " + cargo);
            HaulWorld.Choice c = h.ChoiceOf(p, o);
            c.company = company;
            c.overload = overload;
            long pay = rig.life.config.haul.Pay(o.cargo, o.km, overload);
            string said = h.Take(p, o, c, rig.life.config.haul.Deposit(pay) + (c.hireTruck ? rig.life.config.haul.rent_truck_cents : 0) + (c.trailer == 0 ? rig.life.config.haul.rent_trailer_cents : 0));
            HaulJob j = h.JobOf(rig.owners[who]);
            Check(j != null, "took " + cargo + ": " + said);
            return j;
        }

        private static VehicleEntry Trailer(LifeRig rig, HaulJob j)
        {
            return rig.life.Cars.Cars().FindId(j.trailer);
        }

        /// <summary>Walks to the marker and presses E there.</summary>
        private static string Press(LifeRig rig, HaulJob j, ulong who = Ann)
        {
            rig.life.Haul.TextOf(j, Trailer(rig, j), rig.life.Player(who), out Vector3 place, out string prompt);
            Check(prompt.Length > 0, "there is something to do at the marker");
            rig.places[who] = place;
            return rig.life.Haul.UseSpot(rig.life.Player(who));
        }

        /// <summary>The hired truck couples it and drives there.</summary>
        private static void Drive(LifeRig rig, HaulJob j, Vector3 to)
        {
            VehicleEntry t = Trailer(rig, j);
            Put(t, to + new Vector3(4f, 0f, 0f));
            rig.places[Ann] = to;
        }

        private static void Load(LifeRig rig, HaulJob j)
        {
            if (!HaulWorld.InYard(VehicleService.PlaceOf(Trailer(rig, j))))
            {
                Put(Trailer(rig, j), new Vector3(954.5f, 0f, 102.3f));
            }
            for (int i = 0; i < 40 && !j.Full; i++)
            {
                Press(rig, j);
            }
            Check(j.Full && !j.carrying, "all " + j.units + " pallets are in");
        }

        // ---------------------------------------------------------------- the numbers

        private static void Numbers()
        {
            HaulRules r = new HaulRules();
            r.Limit();
            float most = 0f;
            foreach (HaulPlace p in HaulPlaces.All)
            {
                float km = HaulPlaces.Km(p);
                most = Mathf.Max(most, km);
                Check(km > 0.1f && km < 5f && p.at.sqrMagnitude > 1f, p.id + " is " + km + " km away");
            }
            Check(HaulPlaces.All.Length >= 14 && HaulPlaces.Find("station1") != null && HaulPlaces.Find("supermarket") != null, "places to bring things to");
            foreach (HaulCargo c in r.cargos)
            {
                int model = VehicleConfigStore.Current.ModelIndex("trailer_" + c.body);
                Check(model >= 0 && c.units * c.unit_kg <= VehicleConfigStore.Current.Model(model).load_kg, c.id + " may go in its trailer");
                Check(c.units * c.unit_kg * (1f + r.overload_percent / 100f) > 0f && Array.Exists(HaulPlaces.All, p => p.bodies.Contains(c.body)), "somebody wants " + c.id);
                long low = r.Pay(c, 0.3f, false);
                long high = r.Pay(c, most, false);
                Check(low >= 5000 && high <= 18000, c.id + " pays " + low + " to " + high);
                Check(high < r.day_most_cents && r.Deposit(high) <= high, "one job is never a whole day");
            }
            Check(r.Earned(10000, 100f, 10f) == 10000 && r.Earned(10000, 95f, 10f) == 10000 && r.Earned(10000, 80f, 10f) == 8000 && r.Earned(10000, 10f, 10f) == 0, "damage lowers the pay");
            Check(r.Earned(10000, 100f, -61f) == 9600 && r.Earned(10000, 100f, -36000f) == 5000, "so does being late, to a half");
            Check(r.Back(5000, 100f) == 5000 && r.Back(5000, 50f) == 2500 && r.Back(5000, 0f) == 0, "the deposit");
            LifeConfig old = new LifeConfig();
            old.cars.models = new[] { new CarPrice { model = "zeppa_uno", cents = 100 }, new CarPrice { model = "trailer_box", cents = 777 } };
            old.haul.AddFleet(old.cars, old.company);
            Check(old.cars.models.Length == 6 && old.cars.PriceOf("trailer_box") == 777 && old.cars.PriceOf("astrel_titan") == 600000 && old.cars.models[0].model == "zeppa_uno", "an older file gets the trucks, and keeps its own prices");
            old.haul.AddFleet(old.cars, old.company);
            Check(old.cars.models.Length == 6 && Array.FindAll(old.company.vehicles, v => v.model == "astrel_titan").Length == 1, "only once");
        }

        private static void Board()
        {
            LifeRig rig = Open(out _, out _);
            HaulWorld h = rig.life.Haul;
            Check(h.Offers.Count == rig.life.config.haul.offers, "the board is full");
            rig.clock += 86400d;
            rig.Pass(1f);
            Check(h.Offers.Count == rig.life.config.haul.offers, "and stays full");
            Check(rig.Read(Ann, "haulboard").Contains("Freight board") && rig.Read(Ann, "port").Contains("Freight board"), "the desk leads to it");
            Check(rig.Read(Ann, "haulboard").Contains("Orders of companies") && rig.Read(Ann, "deliveries").StartsWith("Deliveries") && !rig.Read(Ann, "rides").StartsWith("Deliveries"), "the orders of companies and the app Rides have their own page");
            Check(rig.Read(Bob, "haulboard").Contains("need a truck licence"), "without a licence it says so");
            HaulOffer o = h.Offers[0];
            string page = rig.Read(Ann, "hauloffer:" + o.id);
            Check(page.Contains("Pay:") && page.Contains("hire one") && page.Contains("deposit"), "an offer says what it costs");
            Check(rig.Choose(Bob, "hauloffer:" + o.id, "Take the job").Contains("truck licence") && h.JobOf(2) == null, "and nobody drives without one");
            rig.desk = null;
            Check(rig.Read(Ann, "haulboard").StartsWith("(closed)"), "only at the desk");
            rig.desk = DeskKind.HarbourDesk;
            string said = rig.Choose(Ann, "hauloffer:" + o.id, "Take the job");
            Check(h.JobOf(1) != null && !h.JobOf(1).overload, "taken from the page: " + said);
            Check(rig.Read(Ann, "haulboard").Contains("Give the job back"), "then the board shows the own job");
            Check(rig.Choose(Ann, "hauloffer:" + h.Offers[0].id, "Take the job").StartsWith("no row"), "one at a time");
        }

        // ---------------------------------------------------------------- every kind of load

        private static void Pallets()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            HaulWorld h = rig.life.Haul;
            HaulRules r = rig.life.config.haul;
            HaulJob j = Take(rig, "furniture");
            Check(wallet.GetBank(Account(Ann)) == Start - j.deposit - r.rent_truck_cents - r.rent_trailer_cents && Escrow(wallet) == j.deposit, "the deposit waits, the hire is paid");
            VehicleEntry t = Trailer(rig, j);
            Check(t != null && cars.HasKey(1, t.saved.id) && !cars.HasKey(2, t.saved.id) && HaulWorld.InYard(VehicleService.PlaceOf(t)), "the hired trailer stands on the yard, with a key");
            Check(h.RentOf(t.saved.id).job == j.id, "it is written down as hired");
            rig.places[Ann] = Vector3.zero;
            Check(h.UseSpot(rig.life.Player(Ann)) == "Walk to the marker first." && j.loaded == 0, "nobody loads from far away");
            Press(rig, j);
            Check(j.carrying && rig.life.Player(Ann).pallet && rig.life.StatusOf(rig.life.Player(Ann)).Marked(LifeStatus.PalletMark), "a pallet on the pallet truck");
            rig.places[Ann] = new Vector3(0f, 0f, 0f);
            rig.Pass(1f);
            Check(!j.carrying && j.loaded == 0 && !rig.life.Player(Ann).pallet, "who walks off with it loses it, and nothing is counted");
            Load(rig, j);
            Check(j.loaded == j.units && Mathf.Abs(j.Kg - 5600f) < 1f, "loaded: " + j.Kg);
            Check(h.TextOf(j, t, rig.life.Player(Ann), out _, out string none).Contains("Couple trailer") && none.Length == 0, "then it has to be coupled");
            VehicleEntry truck = Truck(rig);
            Join(truck, t);
            Check(h.TextOf(j, t, rig.life.Player(Ann), out Vector3 goal, out _).Contains("Drive to") && goal == j.place.at, "the marker is at the customer");
            Drive(rig, j, j.place.at);
            long before = wallet.GetBank(Account(Ann));
            long pay = j.pay;
            long deposit = j.deposit;
            string last = null;
            for (int i = 0; i < 40 && h.JobOf(1) != null; i++)
            {
                last = Press(rig, j);
            }
            long tax = before + pay + deposit - wallet.GetBank(Account(Ann));
            Check(h.JobOf(1) == null && last.StartsWith("Delivered: 100% good, in time") && tax >= 0 && tax < pay / 10, "delivered and paid: " + last);
            Check(Escrow(wallet) == 0 && h.EarnedToday(1) == pay, "nothing stays in the box");
            Check(h.UseSpot(rig.life.Player(Ann)) == null && wallet.GetBank(Account(Ann)) == before + pay + deposit - tax, "paid once");
            StoreReplay replay = new StoreReplay(rig);
            Check(replay.Count(HaulTables.Jobs) == 0 && replay.Count(HaulTables.Days) == 1, "and so it is stored");
        }

        private static VehicleEntry Truck(LifeRig rig)
        {
            foreach (HaulRent r in rig.life.Haul.Rents)
            {
                VehicleEntry car = rig.life.Cars.Cars().FindId(r.vehicle);
                if (VehicleConfigStore.Current.Model(car.modelIndex).IsSemi)
                {
                    return car;
                }
            }
            return null;
        }

        private static void Join(VehicleEntry truck, VehicleEntry trailer)
        {
            partner[truck.saved.id] = trailer;
            partner[trailer.saved.id] = truck;
        }

        /// <summary>Taken, loaded and at the customer.</summary>
        private static HaulJob Arrived(LifeRig rig, string cargo)
        {
            HaulJob j = Take(rig, cargo);
            Load(rig, j);
            Join(Truck(rig), Trailer(rig, j));
            Drive(rig, j, j.place.at);
            return j;
        }

        private static void Unload(LifeRig rig, HaulJob j)
        {
            for (int i = 0; i < 40 && rig.life.Haul.Jobs.Count > 0; i++)
            {
                Press(rig, j);
            }
        }

        private static void Late()
        {
            LifeRig rig = Open(out TestWalletService wallet, out _);
            HaulJob j = Arrived(rig, "bottles");
            rig.Pass(2f);
            VehicleEntry t = Trailer(rig, j);
            t.saved.damage[0] -= 20;
            rig.Pass(1f);
            Check(Mathf.Abs(j.quality - (100f - 20f * j.cargo.fragile)) < 0.1f && rig.told[rig.told.Count - 1].Contains("still good"), "a hit breaks bottles: " + j.quality);
            j.secondsLeft = -119f;
            rig.Pass(1f);
            long expected = rig.life.config.haul.Earned(j.pay, j.quality, -120f);
            Unload(rig, j);
            Check(rig.life.Haul.EarnedToday(1) == expected && expected < j.pay * 0.7f, "less pay: " + expected + " of " + j.pay);
            Check(Escrow(wallet) == 0, "the kept part of the deposit is gone from the box too");
            HaulJob again = Take(rig, "furniture");
            Load(rig, again);
            again.secondsLeft = -rig.life.config.haul.late_end_minutes * 60f;
            rig.Pass(2f);
            Check(rig.life.Haul.JobOf(1) == null && Escrow(wallet) == 0, "far too late ends it");
        }

        private static void Food()
        {
            LifeRig rig = Open(out _, out _);
            HaulJob j = Take(rig, "frozen");
            Load(rig, j);
            VehicleEntry t = Trailer(rig, j);
            float free = rig.life.config.haul.warm_free_minutes * 60f;
            rig.Pass(free - 5f);
            Check(j.quality > 99.9f, "for a short time nothing happens");
            rig.Pass(65f);
            Check(j.quality < 97.5f && j.quality > 94f, "then it goes bad: " + j.quality);
            doors = false;
            rig.places[Ann] = VehicleService.PlaceOf(t);
            Check(rig.Choose(Ann, "trailer:" + t.saved.id, "Switch the cooling on").Contains("hums") && j.cooling, "the cooling is switched on at the trailer");
            float good = j.quality;
            float tank = t.saved.fuel;
            rig.Pass(300f);
            Check(Mathf.Approximately(j.quality, good) && t.saved.fuel < tank, "cold food stays good, and it uses fuel");
            doors = true;
            rig.Pass(400f);
            Check(j.quality < good, "not with the doors open");
            Check(rig.Read(Bob, "trailer:" + t.saved.id).StartsWith("(closed)"), "from far away nobody sees anything");
            rig.places[Bob] = rig.places[Ann];
            Check(!rig.Read(Bob, "trailer:" + t.saved.id).Contains("cooling off") && rig.Read(Bob, "trailer:" + t.saved.id).Contains("something heavy"), "and a stranger cannot switch it");
        }

        private static void Liquid()
        {
            LifeRig rig = Open(out TestWalletService wallet, out _);
            HaulJob j = Take(rig, "fuel");
            Check(j.units == HaulJob.TankParts && Mathf.Abs(j.units * j.unitKg - 13000f) < 1f && j.place.id.StartsWith("station"), "a tank for a petrol station");
            Check(Press(rig, j).StartsWith("Connected"), "the hose is on");
            rig.Pass(10f);
            Check(j.loaded > 5 && j.loaded < 60, "it runs: " + j.loaded);
            Vector3 yard = VehicleService.PlaceOf(Trailer(rig, j));
            Put(Trailer(rig, j), yard + new Vector3(6f, 0f, 0f));
            rig.Pass(1f);
            Check(!j.hose && j.quality < 95f, "driving off tears the hose");
            Press(rig, j);
            rig.Pass(100f);
            Check(j.Full && !j.hose, "full, and off by itself");
            Join(Truck(rig), Trailer(rig, j));
            Drive(rig, j, j.place.at);
            Press(rig, j);
            rig.Pass(120f);
            Check(rig.life.Haul.JobOf(1) == null && rig.life.Haul.EarnedToday(1) > 0 && Escrow(wallet) == 0, "empty is delivered");
        }

        private static void Forklift()
        {
            LifeRig rig = Open(out _, out VehicleService cars);
            HaulWorld h = rig.life.Haul;
            HaulJob j = Take(rig, "machine");
            VehicleEntry t = Trailer(rig, j);
            VehicleEntry lifter = null;
            int lifters = 0;
            foreach (VehicleEntry car in cars.Entries)
            {
                if (car.saved.model == "yard_lifter")
                {
                    lifter = car;
                    lifters++;
                }
            }
            Check(lifters == 1 && !lifter.saved.locked, "one forklift on the yard, open to everybody");
            driver[lifter.saved.id] = Ann;
            Put(lifter, h.LoadAt(t));
            rig.Pass(4f);
            Check(j.lifter == lifter.saved.id && j.loaded == 0, "it is on the forks");
            lifter.saved.damage[0] -= 5;
            rig.Pass(1f);
            Check(j.quality < 100f, "a bump with the forklift counts");
            Vector3 side = VehicleService.PlaceOf(t) + new Vector3(0f, 0f, -2.8f);
            speed[lifter.saved.id] = 6f;
            Put(lifter, side);
            rig.Pass(5f);
            Check(j.loaded == 0, "not while it drives");
            speed[lifter.saved.id] = 0f;
            rig.Pass(4f);
            Check(j.Full && j.lifter == 0, "and now it stands on the trailer");
            Put(lifter, new Vector3(500f, 0f, 500f));
            driver.Remove(lifter.saved.id);
            rig.Pass(30f);
            Check(Vector3.Distance(VehicleService.PlaceOf(lifter), new Vector3(TruckYard.Lifter.x, lifter.saved.y, TruckYard.Lifter.y)) < 1f && !lifter.saved.locked, "a forklift that was driven away is back");
            Join(Truck(rig), t);
            Drive(rig, j, j.place.at);
            speed[t.saved.id] = 8f;
            rig.Pass(20f);
            Check(h.JobOf(1) != null, "they do not unload a trailer that moves");
            speed[t.saved.id] = 0f;
            rig.Pass(rig.life.config.haul.unload_seconds + 2f);
            Check(h.JobOf(1) == null && h.EarnedToday(1) > 0, "delivered");
        }

        private static void Crane()
        {
            LifeRig rig = Open(out _, out _);
            HaulWorld h = rig.life.Haul;
            HaulJob j = Take(rig, "container");
            VehicleEntry t = Trailer(rig, j);
            Check(h.TextOf(j, t, rig.life.Player(Ann), out Vector3 goal, out _).Contains("under the crane") && goal == TruckYard.UnderCrane, "a container needs the crane");
            Put(t, TruckYard.UnderCrane);
            Press(rig, j);
            Check(rig.Read(Ann, "crane").Contains("Start the crane"), "the page of the crane");
            for (int round = 0; round < 2; round++)
            {
                rig.Choose(Ann, "crane", "of 2");
                Check(j.crane != null && j.crane.Runs, "it swings");
                rig.clock += j.crane.Middle * j.crane.Length;
                rig.Choose(Ann, "crane", "Stop!");
            }
            Check(j.Full && j.quality > 99.9f, "put down well");
            HaulJob other = null;
            LifeRig bad = Open(out _, out _);
            other = Take(bad, "container");
            Put(Trailer(bad, other), TruckYard.UnderCrane);
            Press(bad, other);
            for (int round = 0; round < 2; round++)
            {
                bad.Choose(Ann, "crane", "of 2");
                bad.clock += 0.2d;
                bad.Choose(Ann, "crane", "Stop!");
            }
            Check(other.Full && other.quality < 90f, "a bad moment costs quality: " + other.quality);
        }
    }
}
