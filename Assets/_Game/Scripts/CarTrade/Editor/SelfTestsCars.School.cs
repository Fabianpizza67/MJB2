using System;
using System.Collections.Generic;
using CityGame.Companies.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.CarTrade.EditorTools
{
    /// <summary>The driving school: theory, the rules of the driving test, the licence, and a busy day in which no money may appear or get lost.</summary>
    public static partial class SelfTestsCars
    {
        private static void Theory()
        {
            DrivingSchool school = DrivingSchool.Current;
            Check(school.questions.Length >= 25, "enough questions: " + school.questions.Length);
            foreach (TheoryQuestion q in school.questions)
            {
                Check(q.answers.Length >= 2 && q.answers.Length <= 4 && new HashSet<string>(q.answers).Count == q.answers.Length, "question: " + q.text);
            }
            Check(new CarTradeRules().RightAnswersNeeded(15) == 12, "80 % of 15 is 12");

            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars);
            LifePlayer ann = rig.life.Player(Ann);
            rig.desk = DeskKind.DrivingSchool;
            Check(cars.StartTheory(ann).Contains("course first"), "first the course");
            rig.Choose(Ann, "school", "Take the course");
            Check(cars.TakeCourse(ann).Contains("already") && wallet.GetBank(Bank(Ann)) == 990000 && wallet.GetBank(WalletAccounts.Government) == 10000, "the course is paid once");
            Check(cars.StartTest(ann).Contains("theory"), "no driving without theory");
            Exam(rig, cars, 11);
            Check(cars.StartTest(ann).Contains("theory"), "11 right is not enough");
            Exam(rig, cars, 12);
            Check(rig.Read(Ann, "school").Contains("Step 3"), "12 right is enough");

            // A second click on the same answer does not count for the next question.
            rig.desk = DeskKind.DrivingSchool;
            cars.TakeCourse(rig.life.Player(Bob));
            cars.StartTheory(rig.life.Player(Bob));
            cars.AnswerTheory(rig.life.Player(Bob), 0, 0);
            cars.AnswerTheory(rig.life.Player(Bob), 0, 0);
            Check(cars.ExamOf(2).At == 1, "a double click answers one question");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            next.Join(Ann);
            next.desk = DeskKind.DrivingSchool;
            Check(next.Read(Ann, "school").Contains("Step 3"), "the theory is kept after a restart");
        }

        private static void Exam(LifeRig rig, CarWorld cars, int right)
        {
            LifePlayer p = rig.life.Player(Ann);
            cars.StartTheory(p);
            for (int i = 0; i < 15; i++)
            {
                TheoryExam e = cars.ExamOf(1);
                int good = e.RightAnswer;
                cars.AnswerTheory(p, i, i < right ? good : (good + 1) % e.Answers);
            }
            Check(cars.ExamOf(1) == null, "the exam is over after 15 questions");
        }

        private static DrivingTest Fresh()
        {
            DrivingTest t = new DrivingTest(DrivingSchool.Current.route, 4);
            t.Step(Good(new Vector2(733f, 26f)), 1f);
            return t;
        }

        private static DrivingMoment Good(Vector2 at)
        {
            return new DrivingMoment { at = at, kmh = 45f, limit = 50, driving = true, belt = true, lights = true };
        }

        /// <summary>Drives the whole route in steps of a second and stops when it is over.</summary>
        private static int Drive(DrivingTest t, Func<int, DrivingMoment, DrivingMoment> change)
        {
            float[] r = DrivingSchool.Current.route;
            int second = 0;
            for (int i = 0; i + 6 <= r.Length && !t.Over; i += 3)
            {
                Vector2 a = new Vector2(r[i], r[i + 1]);
                Vector2 b = new Vector2(r[i + 3], r[i + 4]);
                float length = (b - a).magnitude;
                for (float d = 0f; d < length && !t.Over; d += 12.5f)
                {
                    second++;
                    t.Step(change(second, Good(Vector2.Lerp(a, b, d / length))), 1f);
                }
            }
            if (!t.Over)
            {
                t.Step(Good(new Vector2(r[r.Length - 3], r[r.Length - 2])), 1f);
            }
            return second;
        }

        private static void Rules()
        {
            float[] r = DrivingSchool.Current.route;
            for (int i = 0; i < r.Length; i += 3)
            {
                Check(new Vector2(r[i] - r[Math.Max(0, i - 3)], r[i + 1] - r[Math.Max(1, i - 2)]).magnitude < 120f, "no gap in the route at " + i / 3);
                Check(i < 3 || i >= r.Length - 3 || SpeedZones.City.LimitAt(r[i], r[i + 1]) > 0, "the route is on roads at " + r[i] + ", " + r[i + 1]);
            }
            DrivingTest t = Fresh();
            int seconds = Drive(t, (s, m) => m);
            Check(t.Passed && t.faults.Count == 0 && t.ChecksDone == t.Checks, "a clean drive passes in " + seconds + " seconds: " + t.Reason);

            t = Fresh();
            Drive(t, (s, m) => { m.kmh = s % 20 < 4 && s < 70 ? 60f : 45f; return m; });
            Check(t.Passed && t.faults.Count >= 2 && t.faults.Count <= 4, "a few small mistakes are fine: " + t.faults.Count);
            t = Fresh();
            Drive(t, (s, m) => { m.kmh = 60f; return m; });
            Check(t.Over && !t.Passed && t.Reason.Contains("mistakes"), "too many are not: " + t.Reason);
            t = Fresh();
            Drive(t, (s, m) => { m.kmh = s == 30 ? 75f : 45f; return m; });
            Check(!t.Passed && t.Reason.Contains("75"), "much too fast ends it: " + t.Reason);
            t = Fresh();
            Drive(t, (s, m) => { m.damage = s > 20 ? 30 : 0; return m; });
            Check(!t.Passed && t.Reason.Contains("damaged"), "serious damage");
            t = Fresh();
            Drive(t, (s, m) => { m.damage = s > 20 ? 5 : 0; return m; });
            Check(t.Passed && t.faults.Count == 1, "a scratch is one mistake");
            t = Fresh();
            Drive(t, (s, m) => { m.belt = s > 6; return m; });
            Check(t.Passed && t.faults.Count == 1, "a late belt is one mistake: " + t.faults.Count);
            t = Fresh();
            Drive(t, (s, m) => { m.dark = true; m.lights = false; return m; });
            Check(!t.Passed, "in the dark without lights");
            t = Fresh();
            Drive(t, (s, m) => { m.at += s > 20 ? new Vector2(0f, 90f) : Vector2.zero; return m; });
            Check(!t.Passed && t.Reason.Contains("route"), "leaving the route: " + t.Reason);
            t = Fresh();
            Drive(t, (s, m) => { m.driving = s < 20; return m; });
            Check(!t.Passed && t.Reason.Contains("left the car"), "leaving the car");
            t = Fresh();
            t.RedLight();
            Check(t.Over && !t.Passed, "a red light");
            t = Fresh();
            t.HitPerson();
            Check(t.Over && !t.Passed, "hitting somebody");
            t.Step(Good(new Vector2(733f, 21f)), 1f);
            Check(!t.Passed, "what is over stays over");
            t = Fresh();
            t.Step(Good(new Vector2(r[r.Length - 3], r[r.Length - 2])), 1f);
            Check(!t.Passed, "the end is not the end without the way there");
        }

        private static LifeRig Ready(out TestWalletService wallet, out CarWorld cars, VehicleService service = null)
        {
            LifeRig rig = Open(out wallet, out cars, 1000000, null, service);
            rig.desk = DeskKind.DrivingSchool;
            cars.TakeCourse(rig.life.Player(Ann));
            Exam(rig, cars, 15);
            return rig;
        }

        private static void Practical()
        {
            LifeRig rig = Ready(out TestWalletService wallet, out CarWorld cars);
            VehicleService s = cars.Cars();
            LifePlayer ann = rig.life.Player(Ann);
            DrivingMoment now = new DrivingMoment();
            cars.Look = run => now;
            string start = cars.StartTest(ann);
            Check(cars.Tests.Count == 1 && wallet.GetBank(Bank(Ann)) == 985000, "the test is paid and there is a car: " + start);
            VehicleEntry car = cars.Tests[0].car;
            Check(car.saved.ownerAccountId == 0 && s.HasKey(1, car.saved.id) && cars.IsTestCar(car) && !cars.IsBought(car), "the car is of the school; the student has the key");
            cars.StartTest(ann);
            Check(cars.Tests.Count == 1 && wallet.GetBank(Bank(Ann)) == 985000, "one test at a time");
            rig.Pass(3f);
            Check(rig.life.TaskOf(1).marker && rig.life.TaskOf(1).text.Contains(car.saved.plate), "the marker shows the car");
            float[] r = DrivingSchool.Current.route;
            now = Good(new Vector2(733f, 26f));
            rig.Pass(1f);
            for (int i = 0; i + 6 <= r.Length; i += 3)
            {
                for (float f = 0f; f < 1f; f += 0.1f)
                {
                    now = Good(Vector2.Lerp(new Vector2(r[i], r[i + 1]), new Vector2(r[i + 3], r[i + 4]), f));
                    rig.Pass(1f);
                }
            }
            now = Good(new Vector2(r[r.Length - 3], r[r.Length - 2]));
            rig.Pass(1f);
            Check(cars.HasLicence(1), "passed: " + rig.told[rig.told.Count - 1]);
            rig.Pass(3f);
            Check(cars.Tests.Count == 0 && s.FindId(car.saved.id) == null, "the car of the school is gone");
            StoreReplay replay = new StoreReplay(rig);
            Check(replay.Count(LifeTables.DrivingTests) == 0, "no test is left in the store");
            LifeRig next = new LifeRig(null, replay.data);
            Check(next.life.Cars.HasLicence(1) && !next.life.Cars.HasLicence(2) && next.life.Cars.LicenceLine(1).StartsWith("Driving licence since"), "the licence is kept");

            // Leaving the game ends the test; the next one costs again.
            rig = Ready(out wallet, out cars);
            now = Good(new Vector2(733f, 26f));
            cars.Look = run => now;
            cars.StartTest(rig.life.Player(Ann));
            rig.Pass(2f);
            rig.life.Leave(Ann);
            rig.Pass(2f);
            Check(cars.Tests.Count == 0 && !cars.HasLicence(1), "leaving the game ends the test");

            // A restart in the middle: the car goes, the fee comes back, once.
            rig.Join(Ann);
            s = cars.Cars();
            cars.StartTest(rig.life.Player(Ann));
            car = cars.Tests[0].car;
            replay = new StoreReplay(rig);
            Check(replay.Count(LifeTables.DrivingTests) == 1, "a test that is going on is stored");
            next = new LifeRig(null, replay.data);
            next.life.Cars.Cars = () => s;
            string account = WalletAccounts.ForAccount(1);
            TestWalletService w = wallet;
            next.life.OpenWallet = (a, cash, bank) => w.Open(a, cash, bank);
            long before = wallet.GetBank(account);
            long town = wallet.GetBank(WalletAccounts.Government);
            next.Pass(3f);
            Check(s.FindId(car.saved.id) == null && wallet.GetBank(account) == before + 5000 && wallet.GetBank(WalletAccounts.Government) == town - 5000, "after a restart the car is gone and the fee is back: "
                + (wallet.GetBank(account) - before));
        }

        private static void Officers()
        {
            LifeRig rig = Open(out _, out CarWorld cars);
            rig.life.config.cars.police_requires_licence = true;
            string no = rig.life.TakeJob(1, Jobs.Police);
            Check(!rig.life.HasJob(1, Jobs.Police) && no.Contains("driving licence"), "no licence, no police job: " + no);
            rig.life.Admin("t", "givelicence", new List<string> { "Ann" });
            rig.life.TakeJob(1, Jobs.Police);
            Check(rig.life.HasJob(1, Jobs.Police), "with a licence it is fine");
            rig.life.Admin("t", "takelicence", new List<string> { "Ann" });
            Check(rig.life.ClockIn(rig.life.Player(Ann), Jobs.Police).Contains("driving licence"), "without it no work either");
            rig.life.config.cars.police_requires_licence = false;
            Check(!(rig.life.ClockIn(rig.life.Player(Ann), Jobs.Police) ?? string.Empty).Contains("licence"), "the switch turns it off");
        }

        private static void Admins()
        {
            LifeRig rig = Open(out _, out CarWorld cars);
            VehicleEntry lent = cars.Cars().Create(1, "100000001", 0, 0, Vector3.zero, 0f, false);
            Check(LifeWorld.IsAdminCommand("carvalue") && rig.life.Admin("t", "carvalue", new List<string> { lent.saved.plate, "1200" }).Contains("bought car") && cars.ValueOf(lent) == 120000, "a car of before gets papers");
            cars.Advertise(rig.life.Player(Ann), lent.saved.id, "900");
            Check(rig.life.Admin("t", "caradverts", new List<string>()).Contains(lent.saved.plate), "adverts");
            rig.life.Admin("t", "endadvert", new List<string> { lent.saved.plate });
            Check(!rig.life.Admin("t", "caradverts", new List<string>()).Contains(lent.saved.plate) && rig.life.Admin("t", "boughtcars", new List<string>()).Contains(lent.saved.plate), "ended");
            rig.life.Admin("t", "givelicence", new List<string> { "Bob" });
            Check(rig.life.Admin("t", "licences", new List<string>()).Contains("Bob\tlicence"), "licences");
            Check(rig.life.Admin("t", "givelicence", new List<string> { "Nobody" }).Contains("no player"), "somebody who is not there");
            Check(rig.life.Admin("t", "carsales", new List<string>()).StartsWith("Cars bought"), "sales");
        }

        private static long Everything(TestWalletService w)
        {
            long all = w.GetBank(WalletAccounts.Government);
            foreach (ulong who in new[] { Ann, Bob, Cor })
            {
                all += w.GetBank(Bank(who)) + w.GetCash(Bank(who));
            }
            return all;
        }

        /// <summary>Three people buy, sell, fill up and repair at random; at the end every cent and every car is where the books say.</summary>
        private static void BusyDay()
        {
            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars, 5000000);
            VehicleService s = cars.Cars();
            FillingStation station = Station(1);
            int post = Post(station, false);
            IslandBuilding garage = CityPlaces.Named(CityPlaces.Garage);
            System.Random luck = new System.Random(17);
            ulong[] who = { Ann, Bob, Cor };
            long outside = 0;
            long start = Everything(wallet);
            wallet.Moved += m =>
            {
                outside += (m.to == WalletAccounts.External ? m.amountCents : 0) - (m.from == WalletAccounts.External ? m.amountCents : 0);
            };
            long repairs = 0;
            int wrong = 0;
            for (int step = 0; step < 400; step++)
            {
                ulong id = who[luck.Next(3)];
                LifePlayer p = rig.life.Player(id);
                List<VehicleEntry> mine = cars.BoughtBy(p.owner);
                VehicleEntry car = mine.Count > 0 ? mine[luck.Next(mine.Count)] : null;
                switch (luck.Next(7))
                {
                    case 0:
                        p.payCash = luck.Next(2) == 0;
                        string model = luck.Next(2) == 0 ? "zeppa_uno" : "lindro_familia";
                        cars.BuyNew(p, model, luck.Next(5), rig.life.config.cars.PriceOf(model), out _);
                        break;
                    case 1 when car != null:
                        PutCar(car, new Vector3(730f, 0f, 30f));
                        cars.SellBack(p, car.saved.id, cars.TradeIn(car));
                        break;
                    case 2 when car != null:
                        cars.Advertise(p, car.saved.id, luck.Next(100, 3000).ToString());
                        break;
                    case 3:
                        foreach (VehicleEntry other in new List<VehicleEntry>(s.Entries))
                        {
                            for (int euros = 100; euros < 3000 && other.saved.ownerAccountId != p.owner; euros++)
                            {
                                if (cars.BuyUsed(p, other.saved.id, euros * 100).StartsWith("Too late"))
                                {
                                    break;
                                }
                            }
                        }
                        break;
                    case 4 when car != null:
                        PutCar(car, station.PostAt(post));
                        rig.places[id] = station.PostAt(post);
                        car.saved.fuel = luck.Next(20);
                        cars.StartFilling(p, station, post, luck.Next(2) == 0 ? long.MaxValue : 1000);
                        rig.Pass(luck.Next(1, 25));
                        cars.StopFilling(id);
                        break;
                    case 5 when car != null:
                        car.saved.damage[luck.Next(car.saved.damage.Length)] = (byte)luck.Next(100);
                        PutCar(car, garage.World(new Vector3(garage.door, 0f, 5f)));
                        s.GiveKey(car.saved.id, p.owner);
                        long cost = TownRepair(rig, car);
                        long had = wallet.GetBank(Bank(id)) + wallet.GetCash(Bank(id));
                        rig.life.config.garage.town_job_seconds = 1f;
                        rig.life.Companies.OrderAll(p, null, car, cost);
                        rig.Pass(12f);
                        repairs += had - wallet.GetBank(Bank(id)) - wallet.GetCash(Bank(id));
                        break;
                    default:
                        rig.now = rig.now.AddHours(luck.Next(12));
                        break;
                }
                PutAway(s, luck);
                foreach (VehicleEntry e in s.Entries)
                {
                    // The forklift of the truck yard is of nobody.
                    wrong += e.saved.ownerAccountId != 0 && (!cars.IsBought(e) || !s.HasKey(e.saved.ownerAccountId, e.saved.id)) ? 1 : 0;
                }
            }
            Check(wrong == 0, "every car has papers and its owner the key");
            Check(Everything(wallet) + outside == start, "the money of everybody, the town and the outside is the same as before: " + (Everything(wallet) + outside - start));
            StoreReplay replay = new StoreReplay(rig);
            int count = 0;
            foreach (VehicleEntry e in s.Entries)
            {
                count += e.saved.ownerAccountId != 0 ? 1 : 0;
            }
            Check(count > 0 && replay.Count(LifeTables.CarPapers) == count && replay.low >= 0, "as many papers stored as there are cars: " + count);
            long books = replay.Of(WalletAccounts.External);
            Check(books == outside && replay.Of(WalletAccounts.Government) == wallet.GetBank(WalletAccounts.Government), "what is stored is what happened: " + books + " and " + outside);
            long papersMoney = 0;
            long trade = 0;
            int sales = 0;
            foreach (LifeRow row in replay.Rows(LifeTables.CarSales))
            {
                sales++;
                trade += row.Text(2) == "new" ? row.Long(7) : row.Text(2) == "tradein" ? -row.Long(7) : 0;
                papersMoney += row.Long(8);
            }
            long earned = 0;
            foreach (LifeRow row in replay.Rows(LifeTables.Stations))
            {
                earned += row.Long(4);
            }
            Check(trade + repairs == replay.Of(WalletAccounts.External) && papersMoney + earned == wallet.GetBank(WalletAccounts.Government) && sales > 30, "the books of sales and stations add up, " + sales + " sales: " + trade + " and " + repairs + " is " + replay.Of(WalletAccounts.External) + ", " + papersMoney + " and " + earned + " is " + wallet.GetBank(WalletAccounts.Government));
        }

        /// <summary>Cars do not stay on the places of the dealer.</summary>
        private static void PutAway(VehicleService s, System.Random luck)
        {
            foreach (VehicleEntry e in s.Entries)
            {
                PutCar(e, new Vector3(luck.Next(-100, 100), 0f, -60f));
            }
        }
    }
}
