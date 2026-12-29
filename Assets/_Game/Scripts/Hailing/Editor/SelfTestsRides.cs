using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Hailing.EditorTools
{
    /// <summary>Rides in somebody's own car: ordering, waving, the meter, paying once, and people who leave.</summary>
    public static class SelfTestsRides
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static readonly Dictionary<ulong, (int, VehicleEntry)> Seats = new Dictionary<ulong, (int, VehicleEntry)>();

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "rides: " + what);
        }

        /// <summary>Ann drives, with a car and a licence. Bob and Cor are customers.</summary>
        public static LifeRig Open(out TestWalletService wallet, out VehicleEntry car)
        {
            wallet = LifeRig.Money(10000, 10000);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            VehicleService cars = new VehicleService(null, new SavedVehicles());
            rig.life.Cars.Cars = () => cars;
            rig.life.Cars.CarAt = v => new Vector3(v.saved.x, v.saved.y, v.saved.z);
            car = cars.Create(1, "100000001", VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 0, new Vector3(100f, 0f, 0f), 0f, false);
            cars.GiveKey(car.saved.id, 1);
            Seats.Clear();
            rig.life.Hailing.Seat = who => Seats.TryGetValue(who, out (int, VehicleEntry) s) ? s : (-1, null);
            rig.places[Ann] = new Vector3(100f, 0f, 0f);
            rig.places[Bob] = new Vector3(130f, 0f, 0f);
            rig.places[Cor] = new Vector3(900f, 0f, 0f);
            return rig;
        }

        private static void Drive(LifeRig rig, VehicleEntry car, float metres, float step = 20f)
        {
            for (float m = 0f; m < metres; m += step)
            {
                car.saved.x += step;
                rig.Pass(1f);
            }
        }

        public static void Run()
        {
            Prices();
            Ordering();
            Waving();
            Leaving();
        }

        private static void Prices()
        {
            LifeRig rig = Open(out _, out _);
            HailWorld r = rig.life.Hailing;
            Check(r.PriceOf(10d) == 0 && r.PriceOf(500d) == 500 && r.PriceOf(4000d) == 1300 && r.PriceOf(100000d) == 10000, "start 3, 2.50 a kilometre, at least 5, at most 100");
            Check(HailWorld.Find("hospital", out Vector3 at, out string name) && at != Vector3.zero && name.Length > 0 && !HailWorld.Find("xqzv", out _, out _) && !HailWorld.Find("a", out _, out _), "places are found by name: " + name);
        }

        private static void Ordering()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleEntry car);
            HailWorld rides = rig.life.Hailing;
            string bob = Wallets.PlayerAccount(Bob);
            string ann = Wallets.PlayerAccount(Ann);
            Check(rig.Choose(Bob, "rides", "I tell the driver").Contains("Nobody drives") && rides.All.Count == 0, "without drivers there is no ride, also not of the town");
            Check(rig.Choose(Ann, "rides", "Drive for others").Contains("licence"), "a driver needs a licence");
            rig.life.Admin("Tester", "givelicence", new List<string> { "Ann" });
            rig.life.Admin("Tester", "givelicence", new List<string> { "Cor" });
            Check(rides.SwitchDriving(rig.life.Player(Cor), true).Contains("car of your own"), "and a car of their own");
            rig.Choose(Ann, "rides", "Drive for others");
            Check(rides.Drives(1), "Ann drives");
            string asked = rig.Choose(Bob, "rides", "I tell the driver");
            Check(rides.All.Count == 1 && rides.Order(rig.life.Player(Bob), null, "", false).Contains("already"), "Bob ordered once: " + asked);
            string took = rig.Choose(Ann, "rides", "Bob");
            Ride r = rides.OfDriver(1);
            TaskView view = new TaskView();
            rides.FillTask(rig.life.Player(Ann), view);
            Check(r != null && view.marker && Mathf.Abs(view.x - 130f) < 0.1f, "the driver sees where the customer is: " + took);
            Drive(rig, car, 200f);
            Check(r.metres == 0d && !r.riding, "the way to the customer is free");
            Seats[Ann] = (0, car);
            Seats[Bob] = (1, car);
            long start = wallet.GetBank(bob);
            rig.Pass(1f);
            Check(r.riding, "the meter starts when they sit in the car together");
            Drive(rig, car, 4000f);
            Check(r.metres > 3950d && r.metres < 4050d && wallet.GetBank(bob) == start, "the server counts the metres: " + r.metres);
            car.saved.x += 5000f;
            rig.Pass(1f);
            Check(r.metres < 4050d, "a jump through the city is not driving");
            long price = rides.PriceOf(r);
            long before = wallet.GetBank(ann);
            Seats.Remove(Bob);
            rig.Pass(5f);
            Check(rides.All.Count == 1, "somebody who gets out for a moment has not arrived");
            rig.Pass(rig.life.config.rides.out_seconds + 1f);
            Check(rides.All.Count == 0 && wallet.GetBank(bob) == start - price && wallet.GetBank(ann) == before + price && price == 1300, "paid by card at the end, once: " + price);
            rig.Pass(30f);
            Check(wallet.GetBank(bob) == start - price && rig.stored.Exists(c => c.rows.Exists(w => w.table == RoadTables.Rides)), "and written down");
            LifeDatabase.Same("rides", rig);
        }

        private static void Waving()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleEntry car);
            HailWorld rides = rig.life.Hailing;
            rig.life.Admin("Tester", "givelicence", new List<string> { "Ann" });
            rides.Waved(Bob);
            Check(rides.All.Count == 0, "waving at nobody does nothing");
            rides.SwitchDriving(rig.life.Player(Ann), true);
            rides.Waved(Bob);
            Check(rides.All.Count == 0, "a driver who walks is no ride");
            Seats[Ann] = (0, car);
            rides.Waved(Cor);
            Check(rides.All.Count == 0, "too far away to be seen");
            rides.Waved(Bob);
            Check(rides.All.Count == 1 && rides.All[0].wave, "the driver close by sees it");
            Seats[Bob] = (2, car);
            rig.Pass(1f);
            Check(rides.OfDriver(1) != null && rides.OfDriver(1).riding, "getting in is enough");
            wallet.TryTransfer(Wallets.PlayerAccount(Bob), MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, wallet.GetBank(Wallets.PlayerAccount(Bob)) - 200, "spent");
            long ann = wallet.GetBank(Wallets.PlayerAccount(Ann));
            Drive(rig, car, 1000f);
            Seats.Remove(Bob);
            rig.Pass(rig.life.config.rides.out_seconds + 1f);
            Check(wallet.GetBank(Wallets.PlayerAccount(Bob)) == 0 && wallet.GetBank(Wallets.PlayerAccount(Ann)) == ann + 200, "nobody pays more than they have");
            // Friends in the car of a driver who did not ask for a ride pay nothing.
            Seats[Cor] = (1, car);
            Drive(rig, car, 1000f);
            Check(rides.All.Count == 0, "a friend who rides along pays nothing");
        }

        private static void Leaving()
        {
            LifeRig rig = Open(out TestWalletService wallet, out VehicleEntry car);
            HailWorld rides = rig.life.Hailing;
            rig.life.Admin("Tester", "givelicence", new List<string> { "Ann" });
            rides.SwitchDriving(rig.life.Player(Ann), true);
            Vector3 goal = new Vector3(1130f, 0f, 0f);
            rides.Order(rig.life.Player(Bob), goal, "the test place", false);
            rides.Take(rig.life.Player(Ann), rides.All[0].id);
            Seats[Ann] = (0, car);
            Seats[Bob] = (1, car);
            Drive(rig, car, 12000f);
            Ride r = rides.OfDriver(1);
            Check(rides.PriceOf(r) == rides.PriceOf(1000d * 1.8d + 500d), "a long detour is not paid: " + rides.PriceOf(r));
            long price = rides.PriceOf(r);
            long ann = wallet.GetBank(Wallets.PlayerAccount(Ann));
            rig.life.Leave(Bob);
            Check(rides.All.Count == 0 && wallet.GetBank(Wallets.PlayerAccount(Ann)) == ann + price, "a customer who leaves the game has paid until there");
            rides.Order(rig.life.Player(Cor), null, "", false);
            rides.Take(rig.life.Player(Ann), rides.All[0].id);
            rig.life.Leave(Ann);
            Check(rides.All.Count == 1 && rides.All[0].driver == 0 && rides.Drivers == 0, "without the driver the order is open again");
            rig.now = rig.now.AddMinutes(6d);
            rig.Pass(2f);
            Check(rides.All.Count == 0, "and ends when nobody comes");
        }
    }
}
