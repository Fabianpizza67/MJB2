using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>The driving test in a car of the school: starting it, looking every second how it goes, and the end. The rules are in <see cref="DrivingTest"/>.</summary>
    public sealed partial class CarWorld
    {
        /// <summary>After the end the car waits this long, so somebody can stop and get out.</summary>
        private const double GetOutSeconds = 20d;

        public sealed class TestRun
        {
            public long owner;
            public ulong client;
            public VehicleEntry car;
            public DrivingTest test;
            public long paid;

            /// <summary>When the car goes; 0 while the test is going on.</summary>
            public double leavesAt;
        }

        private struct LeftTest
        {
            public long car;
            public long owner;
            public long paid;
        }

        private readonly List<TestRun> runs = new List<TestRun>();
        private readonly List<LeftTest> left = new List<LeftTest>();
        private double lastLook;

        /// <summary>The tests that are going on, or have a car that is still there.</summary>
        public IReadOnlyList<TestRun> Tests => runs;

        /// <summary>How the car drives now. Replaceable for the self-tests.</summary>
        public Func<TestRun, DrivingMoment> Look = LookAtCar;

        private void LoadTests(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.DrivingTests))
            {
                left.Add(new LeftTest { car = r.Long(0), owner = r.Long(1), paid = r.Long(2) });
            }
        }

        /// <summary>The server listens to red lights and accidents.</summary>
        public void Begin()
        {
            VehicleService.BoughtRule = IsBought;
            VehicleService.TestCar = IsTestCar;
            VehicleService.HitSomebody += OnHit;
            TrafficEvents.RedLightPassed += OnRed;
        }

        public void End()
        {
            VehicleService.BoughtRule = null;
            VehicleService.TestCar = null;
            VehicleService.HitSomebody -= OnHit;
            TrafficEvents.RedLightPassed -= OnRed;
        }

        private void OnHit(VehicleEntry car, float kmh)
        {
            runs.Find(r => r.car == car)?.test.HitPerson();
        }

        private void OnRed(long car, int arm, double time)
        {
            RunOf(car)?.test.RedLight();
        }

        private TestRun RunOf(long car)
        {
            return runs.Find(r => r.car.saved.id == car);
        }

        public bool IsTestCar(VehicleEntry car)
        {
            for (int i = 0; i < runs.Count; i++)
            {
                if (runs[i].car == car)
                {
                    return true;
                }
            }
            return life.Haul != null && life.Haul.IsSchool(car.saved.id);
        }

        /// <summary>The test somebody is doing, or null. One that is over does not count.</summary>
        public TestRun TestOf(long owner)
        {
            return runs.Find(r => r.owner == owner && !r.test.Over);
        }

        public string StartTest(LifePlayer player)
        {
            Licence l = LicenceOf(player.owner);
            VehicleService cars = Cars();
            if (l.Valid || !l.theory.HasValue)
            {
                return l.Valid ? "You have a driving licence already." : "Pass the theory test first.";
            }
            if (runs.Exists(r => r.owner == player.owner))
            {
                return "The car of your last test is still being put away. Wait a moment.";
            }
            int model = VehicleConfigStore.Current.ModelIndex("zeppa_uno");
            if (cars == null || model < 0)
            {
                return "There is no car now.";
            }
            if (!FreeBay(true, out Vector4 bay))
            {
                return "The car park across the street is full. Try again later.";
            }
            LifeChange change = new LifeChange();
            string no = PayTown(player, Rules.test_cents, "driving school", "Driving test", change);
            if (no != null)
            {
                return no;
            }
            VehicleEntry car = cars.Create(0, string.Empty, model, VehiclePaints.Default(VehicleConfigStore.Current.Model(model)), new Vector3(bay.x, bay.y, bay.z), bay.w, false);
            cars.GiveKey(car.saved.id, player.owner);
            if (car.net != null)
            {
                car.net.ServerSetExaminer();
            }
            runs.Add(new TestRun
            {
                owner = player.owner, client = player.client, car = car, paid = Rules.test_cents, test = new DrivingTest(DrivingSchool.Current.route, Rules.test_minor_faults)
            });
            change.Write(LifeTables.DrivingTests, car.saved.id, player.owner, (long)Rules.test_cents, life.Now());
            life.Store(change);
            life.GoTo(string.Empty);
            life.Notify(player.owner, LifeView.Task);
            return "The car with plate " + car.saved.plate + " waits in the car park across the street. Get in behind the wheel; the examiner is there already.";
        }

        private void EndTestOf(long owner, string why)
        {
            TestRun run = TestOf(owner);
            if (run != null)
            {
                run.test.Fail(why);
                Finish(run);
            }
        }

        private void TestSecond()
        {
            TidyLeft();
            double now = life.Clock();
            float dt = Mathf.Clamp((float)(now - lastLook), 0f, 2f);
            lastLook = now;
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                TestRun run = runs[i];
                if (Cars()?.FindId(run.car.saved.id) != run.car)
                {
                    run.test.Fail("The car is gone.");
                    Finish(run);
                    runs.RemoveAt(i);
                    continue;
                }
                if (run.leavesAt > 0d)
                {
                    if (now >= run.leavesAt || !InUse(run.car))
                    {
                        runs.RemoveAt(i);
                        Cars().Remove(run.car);
                    }
                    continue;
                }
                if (!run.test.Over)
                {
                    run.test.Step(Look(run), dt);
                }
                if (run.test.Say != null)
                {
                    life.TellOwner(run.owner, "Examiner: " + run.test.Say);
                    run.test.Say = null;
                }
                if (run.test.Over)
                {
                    Finish(run);
                }
                life.Notify(run.owner, LifeView.Task);
            }
        }

        /// <summary>The result, once.</summary>
        private void Finish(TestRun run)
        {
            if (run.leavesAt > 0d)
            {
                return;
            }
            run.leavesAt = life.Clock() + GetOutSeconds;
            LifeChange change = new LifeChange();
            change.Delete(LifeTables.DrivingTests, run.car.saved.id);
            if (run.test.Passed)
            {
                GiveLicence(run.owner, change);
            }
            life.Store(change);
            life.TellOwner(run.owner, run.test.Passed ? "Examiner: You passed! " + run.test.Reason + " Your driving licence is on your ID card. Please park and get out."
                : "Examiner: You did not pass. " + run.test.Reason + " Please stop and get out. You can try again at the driving school.");
            LifeWorld.Log(life.Person(run.owner).username + (run.test.Passed ? " passed the driving test. " : " failed the driving test. ") + run.test.Reason);
            life.Notify(run.owner, LifeView.Task);
        }

        /// <summary>Tests that a restart cut off: the car goes and the fee comes back.</summary>
        private void TidyLeft()
        {
            VehicleService cars = Cars();
            if (left.Count == 0 || cars == null)
            {
                return;
            }
            for (int i = 0; i < left.Count; i++)
            {
                LifeChange change = new LifeChange();
                change.Delete(LifeTables.DrivingTests, left[i].car);
                CompanyReady(WalletAccounts.Government);
                if (left[i].paid > 0 && Move(WalletAccounts.Government, MoneyKind.Bank, life.OpenAccount(left[i].owner), MoneyKind.Bank, left[i].paid, "Driving test paid back", change))
                {
                    life.Companies.BookTown(change, "driving school", -left[i].paid, 0, "Driving test paid back");
                }
                life.Store(change);
                VehicleEntry car = cars.FindId(left[i].car);
                if (car != null)
                {
                    cars.Remove(car);
                }
            }
            left.Clear();
        }

        private void TestTask(LifePlayer player, TaskView view)
        {
            TestRun run = TestOf(player.owner);
            if (run == null)
            {
                return;
            }
            Vector3 car = CarAt(run.car);
            bool started = run.test.Started;
            AddText(view, started ? "Driving test: " + run.test.ChecksDone + " of " + run.test.Checks + ", " + run.test.faults.Count + (run.test.faults.Count == 1 ? " mistake" : " mistakes")
                : "Driving test: get in the car " + run.car.saved.plate);
            view.spot = 0;
            view.prompt = string.Empty;
            view.marker = true;
            view.x = started ? run.test.Goal.x : car.x;
            view.y = car.y;
            view.z = started ? run.test.Goal.y : car.z;
        }

        private static DrivingMoment LookAtCar(TestRun run)
        {
            VehicleNet net = run.car.net;
            Vector3 at = VehicleService.PlaceOf(run.car);
            DrivingMoment m = new DrivingMoment { at = new Vector2(at.x, at.z), damage = Damage(run.car) };
            if (net == null)
            {
                return m;
            }
            m.driving = net.Driver == run.client;
            m.kmh = net.Authority != null ? Mathf.Abs(net.Authority.State.SpeedKmh) : 0f;
            m.limit = SpeedZones.City.LimitAt(at.x, at.z);
            m.belt = net.Cabin.Belted(0);
            m.lights = (net.Lamps & (VehicleLamps.Headlights | VehicleLamps.Auto)) != 0;
            // Only when it is really dark, so nobody argues about dusk.
            m.dark = DayNightCycle.Instance != null && (DayNightCycle.Instance.ClockHours < 5f || DayNightCycle.Instance.ClockHours > 22.5f);
            return m;
        }

        private static int Damage(VehicleEntry car)
        {
            int points = 0;
            byte[] parts = car.saved.damage;
            for (int i = 0; parts != null && i < parts.Length; i++)
            {
                points += 100 - parts[i];
            }
            return points;
        }
    }
}
