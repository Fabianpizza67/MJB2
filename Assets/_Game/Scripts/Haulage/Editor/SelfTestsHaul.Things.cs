using System;
using System.Collections.Generic;
using CityGame.CarTrade;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Haulage.EditorTools
{
    /// <summary>This file: giving up, restarts, companies, hired and own things, theft, the police, the bunk and the truck licence.</summary>
    public static partial class SelfTestsHaul
    {
        private static void GivingUp()
        {
            LifeRig rig = Open(out TestWalletService wallet, out _);
            HaulRules r = rig.life.config.haul;
            HaulJob j = Take(rig, "furniture");
            rig.Choose(Ann, "haulboard", "Give the job back");
            Check(rig.life.Haul.JobOf(1) == null && wallet.GetBank(Account(Ann)) == Start - r.rent_truck_cents - r.rent_trailer_cents && Escrow(wallet) == 0, "given back in time: only the hire is gone");
            j = Take(rig, "furniture");
            Load(rig, j);
            long before = wallet.GetBank(Account(Ann));
            rig.Choose(Ann, "haulboard", "Give up");
            Check(rig.life.Haul.JobOf(1) == null && wallet.GetBank(Account(Ann)) == before && Escrow(wallet) == 0, "given up later: the deposit is gone");
        }

        private static void Restart()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            HaulJob j = Take(rig, "vegetables");
            Press(rig, j);
            Press(rig, j);
            Press(rig, j);
            Check(j.loaded == 1 && j.carrying, "one inside, one in the hands");
            int count = Count(cars);
            long bank = wallet.GetBank(Account(Ann));
            long box = Escrow(wallet);
            StoreReplay replay = new StoreReplay(rig);
            LifeRig later = Open(out TestWalletService after, out _, replay.data, cars);
            HaulJob same = later.life.Haul.JobOf(1);
            Check(same != null && same.id == j.id && same.loaded == 1 && !same.carrying && same.pay == j.pay && same.deposit == j.deposit && same.trailer == j.trailer, "after a crash the job is as it was, the pallet back on the yard");
            Check(Count(cars) == count, "no truck, trailer or forklift more or less: " + Count(cars));
            Check(replay.money.TryGetValue(CompanyWorld.Escrow, out long stored) && stored == box, "the deposit is stored with it");
            after.Open(CompanyWorld.Escrow, 0, 0);
            if (after.GetBank(CompanyWorld.Escrow) < box)
            {
                after.TryTransfer(Wallets.External, MoneyKind.Bank, CompanyWorld.Escrow, MoneyKind.Bank, box - after.GetBank(CompanyWorld.Escrow), "as it was stored");
            }
            Load(later, same);
            Join(Truck(later), Trailer(later, same));
            Drive(later, same, same.place.at);
            Unload(later, same);
            Check(later.life.Haul.JobOf(1) == null && Escrow(after) == 0 && later.life.Haul.EarnedToday(1) > 0, "and it can be finished");

            LifeRig gone = Open(out _, out VehicleService empty, replay.data);
            gone.Pass(2f);
            Check(gone.life.Haul.JobOf(1) == null && Count(empty) == 1, "a job whose trailer does not exist ends, with the deposit back");
            Check(bank > 0, "money was read");

            LifeRig away = Open(out TestWalletService w, out _);
            HaulJob forgotten = Take(away, "furniture");
            away.life.Leave(Ann);
            string account = away.life.OpenAccount(1);
            long left = w.GetBank(account);
            float seconds = forgotten.secondsLeft;
            away.Pass(300f);
            Check(away.life.Haul.JobOf(1) == forgotten && forgotten.secondsLeft == seconds, "the time stands still while the driver is away");
            away.now = away.now.AddHours(100);
            away.Pass(2f);
            Check(away.life.Haul.JobOf(1) == null && w.GetBank(account) == left + forgotten.deposit, "after some days it is closed and the deposit is back");
        }

        private static int Count(VehicleService cars)
        {
            int n = 0;
            foreach (VehicleEntry car in cars.Entries)
            {
                n += car != null ? 1 : 0;
            }
            return n;
        }

        private static void ForCompany()
        {
            LifeRig rig = Open(out TestWalletService wallet, out _);
            CompanyWorld all = rig.life.Companies;
            string no = all.Found(rig.life.Player(Ann), "Vracht Ann", out Company c);
            Check(c != null, "a company: " + no);
            HaulOffer o = Offer(rig, "furniture");
            HaulWorld.Choice choice = rig.life.Haul.ChoiceOf(rig.life.Player(Ann), o);
            choice.company = c.id;
            long cost = rig.life.config.haul.Deposit(rig.life.config.haul.Pay(o.cargo, o.km, false)) + rig.life.config.haul.rent_truck_cents + rig.life.config.haul.rent_trailer_cents;
            Check(rig.life.Haul.Take(rig.life.Player(Ann), o, choice, cost).Contains("account of the company") && rig.life.Haul.JobOf(1) == null, "a company without money cannot");
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "2000" });
            long own = wallet.GetBank(Account(Ann));
            long before = CompanyWorld.Funds(c);
            HaulJob j = Take(rig, "furniture", Ann, c.id);
            Check(CompanyWorld.Funds(c) == before - cost && wallet.GetBank(Account(Ann)) == own, "the company pays the deposit and the hire");
            Load(rig, j);
            Join(Truck(rig), Trailer(rig, j));
            Drive(rig, j, j.place.at);
            Unload(rig, j);
            Check(CompanyWorld.Funds(c) == before - cost + j.pay + j.deposit && wallet.GetBank(Account(Ann)) == own, "and gets the pay");
            Check(rig.life.Haul.EarnedToday(HaulTables.Company(c.id)) == j.pay && rig.life.Haul.EarnedToday(1) == 0, "counted for the company");
        }

        private static void DayLimit()
        {
            LifeRig rig = Open(out _, out _);
            HaulRules r = rig.life.config.haul;
            rig.life.Haul.Admin("t", "haulday", new List<string> { "Ann", ((r.day_most_cents - 1000) / 100).ToString() });
            HaulJob j = Arrived(rig, "furniture");
            Unload(rig, j);
            Check(rig.life.Haul.EarnedToday(1) == r.day_most_cents && rig.life.Haul.RoomToday(1) == 0, "never more than the most for a day");
            HaulOffer o = rig.life.Haul.Offers[0];
            Check(rig.Choose(Ann, "hauloffer:" + o.id, "Take the job").Contains("enough for today"), "then the board says it is enough");
            rig.now = rig.now.AddDays(1);
            Check(rig.life.Haul.RoomToday(1) == r.day_most_cents, "tomorrow again");
        }

        private static void OwnThings()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            wallet.TryTransfer(Wallets.External, MoneyKind.Bank, Account(Ann), MoneyKind.Bank, Start, "for the test");
            CarWorld dealer = rig.life.Cars;
            LifePlayer ann = rig.life.Player(Ann);
            string said = dealer.BuyNew(ann, "astrel_titan", 1, PriceOf("astrel_titan"), out VehicleEntry truck);
            Check(truck != null && said.Contains("truck yard") && HaulWorld.InYard(VehicleService.PlaceOf(truck)), "a bought truck stands on the yard: " + said);
            dealer.BuyNew(ann, "trailer_box", 1, PriceOf("trailer_box"), out VehicleEntry trailer);
            Check(trailer != null && HaulWorld.InYard(VehicleService.PlaceOf(trailer)) && Vector3.Distance(VehicleService.PlaceOf(trailer), VehicleService.PlaceOf(truck)) > 5f, "a trailer too, on another place");
            HaulOffer o = Offer(rig, "furniture");
            HaulWorld.Choice c = rig.life.Haul.ChoiceOf(ann, o);
            Check(!c.hireTruck && c.trailer == trailer.saved.id, "the own things are chosen by themselves");
            long before = wallet.GetBank(Account(Ann));
            HaulJob j = Take(rig, "furniture");
            Check(j.trailer == trailer.saved.id && wallet.GetBank(Account(Ann)) == before - j.deposit, "no hire for own things");
            Check(rig.life.Cars.LoadOf(trailer.saved.id) != null && rig.life.Companies.VehicleBusy(trailer.saved.id) != null, "it cannot be sold with the job in it");
            Load(rig, j);
            Join(truck, trailer);
            Drive(rig, j, j.place.at);
            Unload(rig, j);
            rig.Pass(1000f);
            Check(cars.FindId(truck.saved.id) == truck && cars.FindId(trailer.saved.id) == trailer && rig.life.Cars.LoadOf(trailer.saved.id) == null, "own things are never fetched");
        }

        private static long PriceOf(string model)
        {
            LifeConfig config = TestPrices.Make();
            config.Limit();
            return config.cars.PriceOf(model);
        }

        private static void Hired()
        {
            LifeRig rig = Open(out _, out VehicleService cars);
            HaulWorld h = rig.life.Haul;
            HaulJob j = Arrived(rig, "furniture");
            VehicleEntry truck = Truck(rig);
            VehicleEntry trailer = Trailer(rig, j);
            driver[truck.saved.id] = Bob;
            Unload(rig, j);
            Check(h.JobOf(1) == null && h.RentOf(truck.saved.id).job == 0, "the hire is over with the job");
            rig.Pass(rig.life.config.haul.rent_wait_minutes * 60f + 5f);
            Check(cars.FindId(truck.saved.id) != null && cars.FindId(trailer.saved.id) != null, "nothing is taken away from under somebody");
            HaulOffer o = Offer(rig, "furniture");
            HaulJob next = Take(rig, "furniture");
            Check(o != null && next.trailer == trailer.saved.id && h.RentOf(truck.saved.id).job == next.id, "the same truck and trailer go along on the next job");
            driver.Clear();
            h.Admin("t", "endhaul", new List<string> { "Ann" });
            rig.Pass(rig.life.config.haul.rent_wait_minutes * 60f + 5f);
            Check(cars.FindId(truck.saved.id) == null && cars.FindId(trailer.saved.id) == null && Count(cars) == 1, "left alone they are fetched; the forklift stays");
            Check(new StoreReplay(rig).Count(HaulTables.Rents) == 1, "and that is stored");
        }

        private static void Theft()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            HaulWorld h = rig.life.Haul;
            h.Begin();
            try
            {
                HaulJob j = Take(rig, "furniture");
                VehicleEntry t = Trailer(rig, j);
                t.saved.locked = false;
                Check(h.WhyNotCouple(Bob, t).Contains("nothing in it"), "an empty trailer is of no use to a thief");
                Load(rig, j);
                Check(h.WhyNotCouple(Ann, t) == null && h.WhyNotCouple(Bob, t) == null, "who has the key may, and an unlocked load can be stolen");
                t.saved.locked = true;
                Check(h.WhyNotCouple(Bob, t).Contains("lock"), "a lock helps");
                t.saved.locked = false;
                rig.life.Of(2).onlineSeconds = 10;
                Check(h.WhyNotCouple(Bob, t).Contains("new here"), "not by somebody who is new");
                rig.life.Of(2).onlineSeconds = 1000000;
                rig.life.Of(1).onlineSeconds = 10;
                Check(h.WhyNotCouple(Bob, t).Contains("new here"), "and not from somebody who is new");
                rig.life.Of(1).onlineSeconds = 1000000;

                Steal(rig, j, t, cars);
                Check(j.thief == 2 && rig.life.IsStolen(t.saved.id) && h.TextOf(j, t, rig.life.Player(Ann), out _, out _).Contains("Somebody took"), "stolen, and the driver knows");
                float seconds = j.secondsLeft;
                rig.Pass(5f);
                Check(j.secondsLeft == seconds, "the clock of the job stands still");
                Check(rig.Read(Ann, "haulboard").Contains("minutes"), "the harbour can fetch it later");
                rig.now = rig.now.AddMinutes(rig.life.config.haul.fetch_minutes + 1f);
                rig.Choose(Ann, "haulboard", "brought back");
                Check(!j.Stolen && j.Full && t.saved.locked && HaulWorld.InYard(VehicleService.PlaceOf(t)) && !rig.life.IsStolen(t.saved.id), "fetched back with everything in it");
                t.saved.locked = false;
                Check(h.WhyNotCouple(Cor, t).Contains("not long ago"), "the same driver is not robbed twice");
                rig.now = rig.now.AddHours(rig.life.config.haul.victim_wait_hours + 1f);
                rig.life.Leave(Ann);
                Check(h.WhyNotCouple(Bob, t).Contains("away"), "nor while they are away");
                rig.life.Join(Ann);
                rig.desk = DeskKind.HarbourDesk;

                Steal(rig, j, t, cars);
                Put(t, ChopYard.Bell + new Vector3(12f, 0f, 0f));
                rig.places[Bob] = ChopYard.Bell;
                long ann = wallet.GetBank(Account(Ann));
                long gets = h.StolenCents(j);
                string said = rig.Choose(Bob, "chop", "Sell the load");
                Check(gets > 0 && gets < j.pay / 2 && wallet.GetCash(Account(Bob)) == gets, "a part of the pay, in cash: " + said);
                Check(wallet.GetBank(Account(Ann)) == ann + j.deposit && Escrow(wallet) == 0 && h.JobOf(1) == null, "the driver has the whole deposit back");
                Check(cars.FindId(t.saved.id) == t && HaulWorld.InYard(VehicleService.PlaceOf(t)), "and the trailer is back on the yard");
                Check(h.SellStolen(rig.life.Player(Bob), gets).Contains("No load") && wallet.GetCash(Account(Bob)) == gets, "sold once");
                HaulJob other = Take(rig, "furniture");
                VehicleEntry t2 = Trailer(rig, other);
                Load(rig, other);
                t2.saved.locked = false;
                rig.now = rig.now.AddHours(1);
                Check(h.WhyNotCouple(Bob, t2) != null, "and not again soon");
                LifeRig later = Open(out _, out _, new StoreReplay(rig).data, cars);
                Check(later.life.Haul.WhyNotCouple(Bob, t2) != null, "also not after a restart");
            }
            finally
            {
                h.End();
            }
        }

        /// <summary>What the coupling of the server does, without a network: Bob couples it.</summary>
        /// <summary>A gun at the window: the driver gets out, and truck and load go with somebody else.</summary>
        private static void Hijack()
        {
            LifeRig rig = Open(out TestWalletService wallet, out _);
            HaulWorld h = rig.life.Haul;
            HaulJob j = Take(rig, "furniture");
            VehicleEntry t = Trailer(rig, j);
            Load(rig, j);
            VehicleEntry truck = Truck(rig);
            Join(truck, t);
            driver[truck.saved.id] = Ann;
            rig.life.CarNear = client => client == Bob ? truck : null;
            rig.life.Crime.PutOut = (car, client) => driver.Remove(car.saved.id);
            rig.places[Bob] = VehicleService.PlaceOf(truck);
            Check(!rig.Read(Bob, "person").Contains("get out"), "nobody gets out for bare hands");
            rig.Give(Bob, Items.Shotgun);
            Pack pack = rig.life.Items.PackOf(2);
            for (int i = 0; i < Pack.Most; i++)
            {
                rig.life.Player(Bob).heldSlot = pack.ItemAt(i) == Items.Shotgun ? i : rig.life.Player(Bob).heldSlot;
            }
            rig.Choose(Bob, "person", "get out");
            speed[truck.saved.id] = 40f;
            rig.Pass(8f);
            Check(driver.ContainsKey(truck.saved.id) && !j.Stolen, "a driver who drives away keeps everything");
            speed[truck.saved.id] = 0f;
            rig.Choose(Bob, "person", "get out");
            rig.Pass(8f);
            Check(!driver.ContainsKey(truck.saved.id) && j.thief == 2 && rig.life.Cars.Theft.MayDrive(2, truck.saved.id), "whoever stays gets out, and truck and load are gone");
            Check(rig.life.Crime.IsSafe(1) && rig.life.IsStolen(truck.saved.id), "the driver is left alone after that, and the truck is known as stolen");
            Put(t, ChopYard.Bell + new Vector3(12f, 0f, 0f));
            rig.places[Bob] = ChopYard.Bell;
            rig.Choose(Bob, "chop", "Sell the load");
            Check(wallet.GetCash(Account(Bob)) == rig.life.Crime.DirtyOf(2) && wallet.GetCash(Account(Bob)) > 0, "the buyer pays for the load, with money that is not clean");
        }

        private static void Steal(LifeRig rig, HaulJob j, VehicleEntry t, VehicleService cars)
        {
            Check(rig.life.Haul.WhyNotCouple(Bob, t) == null, "it can be taken");
            rig.life.Haul.Coupled(t, Bob);
        }

        private static void Police()
        {
            LifeRig rig = Open(out _, out _);
            HaulWorld h = rig.life.Haul;
            LifePlayer cor = rig.life.Player(Cor);
            HaulJob j = Take(rig, "groceries", Ann, 0, true);
            Load(rig, j);
            VehicleEntry t = Trailer(rig, j);
            VehicleEntry truck = Truck(rig);
            Join(truck, t);
            driver[truck.saved.id] = Ann;
            Check(h.TooHeavy(t, out float kg, out float most) == kg > most && kg > 0f, "the weight is known: " + kg + " of " + most);
            rig.places[Cor] = VehicleService.PlaceOf(truck);
            Check(rig.Read(Cor, "truckcheck:" + truck.saved.plate).StartsWith("(closed)"), "only for the police");
            cor.duty = Jobs.Police;
            string page = rig.Read(Cor, "truckcheck:" + truck.saved.plate);
            Check(page.Contains("Truck licence since") && page.Contains("Papers: ") && !page.Contains("NOT the one"), "an officer sees the licence and the papers");
            HaulJob heavy = j;
            heavy.unitKg = 5000f;
            Check(h.TooHeavy(t, out _, out _) && rig.Choose(Cor, "truckcheck:" + truck.saved.plate, "too heavy").Contains("fine is written"), "too heavy is a fine");
            Check(rig.Choose(Cor, "truckcheck:" + truck.saved.plate, "too heavy").Contains("less than an hour"), "once an hour");
            Check(rig.life.OpenFines(1).Count == 1, "for the driver");
            driver[truck.saved.id] = Bob;
            page = rig.Read(Cor, "truckcheck:" + truck.saved.plate);
            Check(page.Contains("NO truck licence") && page.Contains("NOT the one"), "somebody else behind the wheel");
            rig.Choose(Cor, "truckcheck:" + truck.saved.plate, "without a truck licence");
            rig.Choose(Cor, "truckcheck:" + truck.saved.plate, "without papers");
            Check(rig.life.OpenFines(2).Count == 2, "two fines for them");
            Vector2 scales = HaulPlaces.Scales[0];
            rig.life.config.haul.scales_percent = 100f;
            driver[truck.saved.id] = Ann;
            speed[truck.saved.id] = 40f;
            Put(t, new Vector3(scales.x, 0f, scales.y));
            rig.Pass(5f);
            Check(j.weighed && rig.life.OpenFines(1).Count == 2, "the scales in the road, once");
        }

        private static void Bunk()
        {
            LifeRig rig = Open(out _, out VehicleService cars);
            VehicleEntry truck = cars.Create(1, "10000001", VehicleConfigStore.Current.ModelIndex("astrel_titan"), 0, new Vector3(966f, 0f, 100f), 90f, false);
            bunk = truck.saved.id;
            rig.Pass(1f);
            rig.life.Leave(Ann);
            StoreReplay slept = new StoreReplay(rig);
            Check(slept.Count(HaulTables.Beds) == 1, "logging out in the bunk is stored");
            bunk = 0;
            rig.life.Join(Ann);
            Check(new StoreReplay(rig).Count(HaulTables.Beds) == 0, "and counts once");
            rig.Pass(1f);
            rig.life.Leave(Ann);
            Check(new StoreReplay(rig).Count(HaulTables.Beds) == 0, "not when they were up");
        }

        // ---------------------------------------------------------------- the truck licence

        private static TruckMoment Moment(Vector2 at, bool coupled, Vector2 trailer, float yaw = 90f, bool back = false)
        {
            return new TruckMoment { truck = new DrivingMoment { at = at, driving = true, belt = true, kmh = 20f, limit = 50 }, coupled = coupled, trailer = trailer, trailerYaw = yaw, reversing = back };
        }

        /// <summary>Coupled and driven round, up to the parking.</summary>
        private static TruckTest Driven()
        {
            HaulRules r = new HaulRules();
            TruckTest t = new TruckTest(HaulWorld.Route, r.test_minor_faults, new Vector3(954.5f, 102.3f, 90f), r.park_side_metres, r.park_deep_metres, r.park_degrees);
            Vector2 at = new Vector2(966f, 96.5f);
            t.Step(Moment(at, false, new Vector2(954.5f, 102.3f)), 1f);
            Check(t.At == TruckTest.Part.Couple, "first the trailer");
            t.Step(Moment(at, true, at), 1f);
            for (int i = 0; i + 3 <= HaulWorld.Route.Length && t.At == TruckTest.Part.Road; i += 3)
            {
                Vector2 to = new Vector2(HaulWorld.Route[i], HaulWorld.Route[i + 1]);
                while ((to - at).magnitude > 0.1f && t.At == TruckTest.Part.Road)
                {
                    at = Vector2.MoveTowards(at, to, 6f);
                    t.Step(Moment(at, true, at), 1f);
                }
            }
            return t;
        }

        private static void TestRules()
        {
            TruckTest t = Driven();
            Check(t.At == TruckTest.Part.Park && t.Faults == 0, "a clean round over the road: " + t.At + " " + t.Reason);
            Vector2 bay = new Vector2(954.5f, 102.3f);
            for (int i = 0; i < 4; i++)
            {
                t.Step(Moment(bay, true, bay + new Vector2(6f - i, 0f), 90f, true), 1f);
            }
            t.Step(Moment(bay, false, bay + new Vector2(0f, -3f)), 1f);
            Check(!t.Over && t.Say.Contains("side"), "not between the lines: " + t.Say);
            t.Step(Moment(bay, true, bay), 1f);
            t.Step(Moment(bay, false, bay + new Vector2(0.8f, 0.4f), 96f), 1f);
            Check(t.Passed, "corrected and passed");

            t = Driven();
            t.Step(Moment(bay, true, bay), 1f);
            t.Step(Moment(bay, false, bay), 1f);
            Check(!t.Over && t.Say.Contains("back it in"), "driving in forwards does not count");
            t = Driven();
            for (int i = 0; i < TruckTest.Tries; i++)
            {
                t.Step(Moment(bay, true, bay), 1f);
                t.Step(Moment(bay, false, bay + new Vector2(0f, 9f)), 1f);
            }
            Check(t.Over && !t.Passed, "three tries");
            t = new TruckTest(HaulWorld.Route, 5, new Vector3(954.5f, 102.3f, 90f), 1f, 2f, 10f);
            t.Step(Moment(new Vector2(966f, 96.5f), true, bay), 1f);
            t.HitPerson();
            t.Step(Moment(new Vector2(966f, 96.5f), true, bay), 1f);
            Check(t.Over && !t.Passed && t.Reason.Contains("hit somebody"), "hitting somebody ends it");
        }

        private static void School()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleService cars);
            HaulWorld h = rig.life.Haul;
            HaulRules r = rig.life.config.haul;
            LifePlayer bob = rig.life.Player(Bob);
            rig.desk = DeskKind.DrivingSchool;
            Check(rig.Read(Bob, "school").Contains("Truck licence") && rig.Read(Bob, "truckschool").Contains("normal driving licence"), "first a normal licence");
            Check(h.TakeCourse(bob).Contains("normal driving licence"), "no way around it");
            rig.life.Cars.GiveLicence(2, new LifeChange());
            Check(h.StartTest(bob) == "Take the course first.", "the course comes first");
            rig.Choose(Bob, "truckschool", "Take the course");
            Check(wallet.GetBank(Account(Bob)) == Start - r.course_cents, "the course is paid");
            int before = Count(cars);
            string said = rig.Choose(Bob, "truckschool", "Start the driving test");
            HaulWorld.TruckRun run = h.TestOf(2);
            Check(run != null && Count(cars) == before + 2 && h.IsSchool(run.truck.saved.id) && h.IsSchool(run.trailer.saved.id) && rig.life.Cars.IsTestCar(run.truck), "a truck and a trailer of the school: " + said);
            StoreReplay cut = new StoreReplay(rig);
            LifeRig later = Open(out TestWalletService after, out _, cut.data, cars);
            later.life.Haul.Second();
            Check(Count(cars) == before && later.life.Haul.TestOf(2) == null && after.GetBank(Account(Bob)) == Start + r.test_cents, "a restart puts them away and pays the test back");

            rig = Open(out wallet, out cars);
            h = rig.life.Haul;
            rig.life.Cars.GiveLicence(2, new LifeChange());
            rig.desk = DeskKind.DrivingSchool;
            h.TakeCourse(rig.life.Player(Bob));
            h.StartTest(rig.life.Player(Bob));
            run = h.TestOf(2);
            Vector2 at = new Vector2(966f, 96.5f);
            Vector2 bay = new Vector2(run.test.bay.x, run.test.bay.y);
            TruckMoment now = Moment(at, true, at);
            h.Look = x => now;
            driver[run.truck.saved.id] = Bob;
            rig.Pass(1f);
            for (int i = 0; i + 3 <= HaulWorld.Route.Length && run.test.At == TruckTest.Part.Road; i += 3)
            {
                Vector2 to = new Vector2(HaulWorld.Route[i], HaulWorld.Route[i + 1]);
                while ((to - at).magnitude > 0.1f && run.test.At == TruckTest.Part.Road)
                {
                    at = Vector2.MoveTowards(at, to, 6f);
                    now = Moment(at, true, at);
                    rig.Pass(1f);
                }
            }
            now = Moment(bay, true, bay, 90f, true);
            rig.Pass(3f);
            now = Moment(bay, false, bay);
            rig.Pass(1f);
            Check(h.HasLicence(2), "passed, and the licence is there: " + run.test.Reason);
            driver.Clear();
            rig.Pass(3f);
            Check(Count(cars) == 1 && !h.IsSchool(run.truck.saved.id), "the school takes its truck and trailer back");
            Check(new StoreReplay(rig).Count(HaulTables.Tests) == 0 && new StoreReplay(rig).Count(HaulTables.Licences) == 2, "stored");
        }
    }
}
