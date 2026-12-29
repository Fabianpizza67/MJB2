using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>Somebody tries a car of a dealer. The deposit waits apart until the car is back.</summary>
    public sealed class TestDrive
    {
        public long car;
        public long company;
        public long driver;
        public long deposit;
        public DateTime until;

        /// <summary>What repairing the car cost at the start, -1 when that is not known any more (after a restart): then damage costs nothing.</summary>
        public long damage = -1;
        public double outFor;
        public bool warned;
    }

    /// <summary>
    /// Test drives: a key for a few minutes. The car comes back when the time is up, when the driver walks away, goes too far or leaves the game, and also after
    /// a restart of the server.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private readonly Dictionary<long, TestDrive> testDrives = new Dictionary<long, TestDrive>();
        private readonly List<TestDrive> driveList = new List<TestDrive>();

        /// <summary>Does this person sit in this car? Replaceable for the self-tests.</summary>
        public Func<ulong, VehicleEntry, bool> SitsIn = (client, car) => VehicleService.Exists && VehicleService.Current.SeatOf(client, out VehicleEntry inside) >= 0 && inside == car;

        private void LoadTestDrives(LifeData data)
        {
            foreach (LifeRow r in data.Rows(RoadTables.TestDrives))
            {
                // The server stopped during it: it is over, the car goes back in the first second.
                testDrives[r.Long(0)] = new TestDrive { car = r.Long(0), company = r.Long(1), driver = r.Long(2), deposit = r.Long(3), until = DateTime.MinValue };
            }
        }

        public TestDrive TestDriveOf(long driver)
        {
            foreach (TestDrive t in testDrives.Values)
            {
                if (t.driver == driver)
                {
                    return t;
                }
            }
            return null;
        }

        public string StartTestDrive(LifePlayer player, Company c, DealerCar d, VehicleEntry car)
        {
            string no = WhyNoSale(player, c, d, car) ?? (!d.testDrive ? c.name + " does not allow test drives with this car." : !life.Cars.HasLicence(player.owner) ? "You need a driving licence for a test drive."
                : TestDriveOf(player.owner) != null ? "You are making a test drive already." : car.saved.engineBroken ? "It does not drive now." : null);
            if (no != null)
            {
                return no;
            }
            TestDrive t = new TestDrive
            {
                car = d.car, company = c.id, driver = player.owner, deposit = Dealing.test_deposit_cents, until = life.Now().AddMinutes(Dealing.test_minutes), damage = CarService.RepairCost(car)
            };
            LifeChange change = new LifeChange();
            Ready(Escrow);
            if (t.deposit > 0 && !Move(life.WalletOf(player.client), MoneyKind.Bank, Escrow, MoneyKind.Bank, t.deposit, "Deposit for a test drive at " + c.name, change))
            {
                return "You need " + Money.Format(t.deposit) + " on your bank account for the deposit.";
            }
            testDrives[t.car] = t;
            change.Write(RoadTables.TestDrives, t.car, t.company, t.driver, t.deposit, t.until);
            life.Store(change);
            life.TellOwner(c.owner, life.NameOf(player.owner) + " makes a test drive with " + About(car) + ".");
            life.Notify(player.owner, LifeView.Task);
            life.GoTo(string.Empty);
            return "The key is yours for " + Dealing.test_minutes.ToString("0.#") + " minutes. Bring the car back whole and you have your deposit back.";
        }

        /// <summary>The end of a test drive, once: the deposit goes back (less what broke), and the car to its place.</summary>
        public bool EndTestDrive(long id, string why, bool bring)
        {
            if (!testDrives.TryGetValue(id, out TestDrive t))
            {
                return false;
            }
            Company c = Find(t.company);
            VehicleEntry car = CarService?.FindId(id);
            long broke = car != null && c != null && t.damage >= 0 ? Math.Min(t.deposit, Math.Max(0, CarService.RepairCost(car) - t.damage)) : 0;
            LifeChange change = new LifeChange();
            Ready(Escrow);
            if (t.deposit - broke > 0 && !Move(Escrow, MoneyKind.Bank, life.OpenAccount(t.driver), MoneyKind.Bank, t.deposit - broke, "Deposit of a test drive back", change))
            {
                LifeWorld.Log("WARNING: the deposit of the test drive with car " + id + " could not go back. It is tried again.");
                return false;
            }
            if (broke > 0 && Move(Escrow, MoneyKind.Bank, c.Account, MoneyKind.Bank, broke, "Damage of a test drive", change))
            {
                Book(change, c, "cars", broke, 0, t.driver, "Damage after a test drive");
            }
            testDrives.Remove(id);
            change.Delete(RoadTables.TestDrives, id);
            life.Store(change);
            DealerCar d = DealerCarOf(id);
            if (bring && d != null && car != null)
            {
                d.moved = false;
                CarService.BringTo(car, d.at + Vector3.up * 0.05f, d.yaw);
            }
            string money = t.deposit <= 0 ? string.Empty : broke > 0 ? " The damage cost " + Money.Format(broke) + " of your deposit." : " Your deposit is back.";
            life.TellOwner(t.driver, "The test drive is over: " + why + "." + money);
            life.Notify(t.driver, LifeView.Task);
            if (c != null)
            {
                life.TellOwner(c.owner, "The test drive of " + life.NameOf(t.driver) + " is over: " + why + ".");
            }
            return true;
        }

        private void TestDriveSecond()
        {
            if (testDrives.Count == 0 || CarService == null)
            {
                return;
            }
            driveList.Clear();
            driveList.AddRange(testDrives.Values);
            for (int i = 0; i < driveList.Count; i++)
            {
                TestDrive t = driveList[i];
                VehicleEntry car = CarService.FindId(t.car);
                DealerCar d = DealerCarOf(t.car);
                LifePlayer driver = PlayerOf(t.driver);
                string why = car == null || d == null ? "the car is gone" : t.until == DateTime.MinValue ? "the server started again" : driver == null ? "the driver left" : life.Now() >= t.until ? "the time is up" : null;
                if (why == null)
                {
                    Vector3 at = life.Cars.CarAt(car);
                    float away = new Vector2(at.x - d.at.x, at.z - d.at.z).magnitude;
                    t.outFor = SitsIn(driver.client, car) ? 0d : t.outFor + 1d;
                    if (!t.warned && (away > Dealing.test_metres * 0.85f || life.Now() >= t.until.AddMinutes(-1d)))
                    {
                        t.warned = true;
                        life.TellOwner(t.driver, "Bring the car back now: the test drive is almost over.");
                    }
                    why = away > Dealing.test_metres ? "the car was too far away" : t.outFor >= Dealing.test_out_seconds ? "nobody drove the car" : null;
                    if (why == null && t.outFor > 0d && away < 12f && t.until.AddMinutes(-Dealing.test_minutes).AddSeconds(20d) < life.Now() && t.outFor > 5d)
                    {
                        why = "the car is back";
                    }
                }
                if (why != null)
                {
                    EndTestDrive(t.car, why, true);
                }
                else
                {
                    life.Notify(t.driver, LifeView.Task);
                }
            }
        }

        private LifePlayer PlayerOf(long owner)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].owner == owner)
                {
                    return life.Players[i];
                }
            }
            return null;
        }

        internal void TestDriveTask(LifePlayer player, TaskView view)
        {
            TestDrive t = testDrives.Count > 0 ? TestDriveOf(player.owner) : null;
            DealerCar d = t != null ? DealerCarOf(t.car) : null;
            if (d == null || t.until == DateTime.MinValue)
            {
                return;
            }
            int left = Math.Max(0, (int)(t.until - life.Now()).TotalSeconds);
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + "Test drive: " + left / 60 + ":" + (left % 60).ToString("00") + ". Bring the car back here.";
            view.marker = true;
            view.spot = 0;
            view.prompt = string.Empty;
            view.x = d.at.x;
            view.y = d.at.y;
            view.z = d.at.z;
        }
    }
}
