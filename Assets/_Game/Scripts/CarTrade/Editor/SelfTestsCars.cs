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

namespace CityGame.CarTrade.EditorTools
{
    /// <summary>The dealer, used cars, pumps and the garage: who pays what, and that a car or a cent never exists twice. The other file has the driving school.</summary>
    public static partial class SelfTestsCars
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "cars: " + what);
        }

        public static void Run()
        {
            Places();
            Dealer();
            Value();
            Market();
            MarketRaces();
            Pumping();
            PumpEdges();
            Repairs();
            Theory();
            Rules();
            Practical();
            Officers();
            Admins();
            BusyDay();
        }

        /// <summary>A world with cars that exist only as rows; a car stands where its row says.</summary>
        private static LifeRig Open(out TestWalletService wallet, out CarWorld cars, long money = 1000000, LifeData data = null, VehicleService service = null)
        {
            wallet = LifeRig.Money(money, money);
            LifeRig rig = new LifeRig(null, data).Join(Ann, Bob, Cor);
            VehicleService s = service ?? new VehicleService(null, new SavedVehicles());
            cars = rig.life.Cars;
            cars.Cars = () => s;
            cars.InUse = car => false;
            TestWalletService w = wallet;
            rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            return rig;
        }

        private static string Bank(ulong who)
        {
            return Wallets.PlayerAccount(who);
        }

        private static VehicleEntry Buy(LifeRig rig, ulong who, string model = "zeppa_uno")
        {
            LifePlayer p = rig.life.Player(who);
            p.payCash = false;
            string no = rig.life.Cars.BuyNew(p, model, 1, rig.life.config.cars.PriceOf(model), out VehicleEntry car);
            Check(car != null, "bought for the test: " + no);
            return car;
        }

        private static void PutCar(VehicleEntry car, Vector3 at)
        {
            car.saved.x = at.x;
            car.saved.y = at.y;
            car.saved.z = at.z;
        }

        private static void Places()
        {
            Check(CarLot.Bays.Count >= 6, "the car park of the dealer has places: " + CarLot.Bays.Count);
            foreach (string name in new[] { CityPlaces.Dealer, CityPlaces.Garage, CityPlaces.DrivingSchool })
            {
                Check(CityPlaces.Named(name) != null, "there is a building " + name);
            }
            foreach (CarPrice p in new CarTradeRules().models)
            {
                VehicleModelConfig m = Array.Find(VehicleConfigStore.Current.models, x => x.id == p.model);
                Check(m != null && m.tier != "police", "a model that exists is for sale: " + p.model);
            }
            Check(new CarTradeRules().PriceOf("politie") == 0, "the police car is not for sale");
            HashSet<int> ids = new HashSet<int>();
            foreach (FillingStation s in IslandData.Current.stations)
            {
                Check(ids.Add(s.id) && s.Posts > 0 && s.posts.Length % FillingStation.PostSize == 0, "station " + s.name);
            }
            Check(ids.Count == 7, "seven stations: " + ids.Count);
            LifeConfig old = new LifeConfig();
            JsonUtility.FromJsonOverwrite("{\"law\":{\"offences\":[{\"id\":\"red_light\",\"name\":\"Red\",\"cents\":1}]}}", old);
            old.Limit();
            Check(old.Offence("no_licence") != null && old.Offence("red_light").cents == 1, "a config from before knows the new offence and keeps its own prices");
        }

        private static void Dealer()
        {
            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars, 200000);
            VehicleService s = cars.Cars();
            Check(rig.Read(Ann, "dealer").StartsWith("(closed)"), "the dealer needs you at the desk");
            rig.desk = DeskKind.CarDealer;
            MenuPage page = rig.life.Open(Ann, "carmodel:zeppa_uno", out _);
            MenuRow row = page.rows.Find(r => r.act.StartsWith("buy 1 "));
            rig.life.Choose(Ann, page.key, page.serial, row.act, string.Empty, out string first);
            rig.life.Choose(Ann, page.key, page.serial, row.act, string.Empty, out string second);
            List<VehicleEntry> mine = cars.BoughtBy(1);
            Check(mine.Count == 1 && wallet.GetBank(Bank(Ann)) == 200000 - 155000, "a double click buys one car: " + first + " / " + second);
            VehicleEntry car = mine[0];
            Check(car.saved.ownerCitizen == "100000001" && s.HasKey(1, car.saved.id) && car.saved.locked && car.saved.plate.Length > 0, "plate on the citizen number, with a key, locked");
            Check(wallet.GetBank(WalletAccounts.Government) == 5000, "the town gets the money for the papers");
            wallet.TryTransfer(Bank(Ann), MoneyKind.Cash, WalletAccounts.External, MoneyKind.Bank, 200000, "test");
            string poor = cars.BuyNew(rig.life.Player(Ann), "zeppa_uno", 1, 150000, out VehicleEntry none);
            Check(none == null && cars.BoughtBy(1).Count == 1 && wallet.GetBank(Bank(Ann)) == 45000, "without money no car: " + poor);
            cars.BuyNew(rig.life.Player(Bob), "zeppa_uno", 1, 100, out none);
            Check(none == null, "a price that changed is not charged");
            cars.BuyNew(rig.life.Player(Bob), "politie", 1, 0, out none);
            Check(none == null, "no police car");
            rig.life.Player(Bob).payCash = true;
            cars.BuyNew(rig.life.Player(Bob), "zeppa_uno", 2, 150000, out none);
            Check(none != null && wallet.GetCash(Bank(Bob)) == 45000, "cash is fine too");
            float dx = car.saved.x - none.saved.x;
            float dz = car.saved.z - none.saved.z;
            Check(dx * dx + dz * dz > 4f, "every car has its own place");

            long value = cars.TradeIn(car);
            Check(value == 90000, "a new car gives 60 % back: " + value);
            Check(cars.SellBack(rig.life.Player(Bob), car.saved.id, value).Contains("not your car"), "nobody sells the car of somebody else");
            PutCar(car, new Vector3(100f, 0f, -60f));
            Check(cars.SellBack(rig.life.Player(Ann), car.saved.id, value).Contains("not near"), "the car has to be there");
            Vector4 bay = CarLot.Bays[0];
            PutCar(car, new Vector3(bay.x, bay.y, bay.z));
            string sold = cars.SellBack(rig.life.Player(Ann), car.saved.id, value);
            string again = cars.SellBack(rig.life.Player(Ann), car.saved.id, value);
            Check(wallet.GetBank(Bank(Ann)) == 45000 + 90000 && s.FindId(car.saved.id) == null && again.Contains("not here"), "sold once: " + sold + " / " + again);

            LifeRig rich = Open(out _, out CarWorld many, 100000000);
            for (int i = 0; i < 5; i++)
            {
                Buy(rich, Ann);
            }
            string full = many.BuyNew(rich.life.Player(Ann), "zeppa_uno", 1, 150000, out none);
            Check(none == null && full.Contains("5 cars"), "at most five cars");
        }

        private static void Value()
        {
            LifeRig rig = Open(out _, out CarWorld cars);
            VehicleEntry car = Buy(rig, Ann);
            Check(cars.ValueOf(car) == 150000, "new");
            rig.now = rig.now.AddDays(10);
            Check(cars.ValueOf(car) == 135000, "after ten days: " + cars.ValueOf(car));
            car.saved.damage[0] = 40;
            long repair = cars.Cars().RepairCost(car);
            Check(repair > 0 && cars.ValueOf(car) == 135000 - repair, "damage comes off");
            rig.now = rig.now.AddDays(1000);
            car.saved.damage[0] = 100;
            Check(cars.ValueOf(car) == 45000, "never below the least");
            car.saved.engineBroken = true;
            for (int i = 0; i < car.saved.damage.Length; i++)
            {
                car.saved.damage[i] = 0;
            }
            Check(cars.ValueOf(car) >= 4500, "a wreck is still worth something");
            VehicleEntry lent = cars.Cars().Create(1, "100000001", 0, 0, Vector3.zero, 0f, false);
            Check(cars.ValueOf(lent) == 0 && cars.Advertise(rig.life.Player(Ann), lent.saved.id, "100").Contains("test lot"), "a car of the test lot has no value and cannot be sold");
        }

        private static void Market()
        {
            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars);
            VehicleService s = cars.Cars();
            VehicleEntry car = Buy(rig, Ann);
            string plate = car.saved.plate;
            long id = car.saved.id;
            Check(cars.Advertise(rig.life.Player(Bob), id, "1000").Contains("not your car"), "only the owner sells");
            Check(cars.Advertise(rig.life.Player(Ann), id, "-5").Contains("price"), "a price is a price");
            rig.Choose(Ann, "carsell:" + id, "Put it up", "1000");
            Check(rig.Read(Bob, "carmarket").Contains(plate) && rig.Read(Ann, "carmarket").Contains("Nobody"), "others see it, not as an offer to yourself");
            Check(cars.BuyUsed(rig.life.Player(Ann), id, 100000).Contains("own car"), "nobody buys their own car");
            Check(cars.BuyUsed(rig.life.Player(Bob), id, 90000).Contains("changed"), "at the price that was seen");
            long ann = wallet.GetBank(Bank(Ann));
            long bob = wallet.GetBank(Bank(Bob));
            long town = wallet.GetBank(WalletAccounts.Government);
            // The seller is not even there.
            rig.life.Leave(Ann);
            string yes = rig.Choose(Bob, "carad:" + id, "Buy it");
            Check(wallet.GetBank(Bank(Bob)) == bob - 102500 && wallet.GetBank(WalletAccounts.Government) == town + 2500, "the buyer pays the price and the papers: " + yes);
            Check(wallet.GetBank(Bank(Ann)) == ann + 100000 || wallet.GetBank(WalletAccounts.ForAccount(1)) == 100000, "the seller gets the price");
            Check(car.saved.ownerAccountId == 2 && car.saved.ownerCitizen == "100000002" && car.saved.plate == plate && s.HasKey(2, id) && !s.HasKey(1, id), "owner, citizen number and key change, the plate stays");
            Check(!rig.Read(Cor, "carmarket").Contains(plate), "the advert is gone");
            StoreReplay replay = new StoreReplay(rig);
            Check(replay.Count(LifeTables.CarAdverts) == 0 && replay.Count(LifeTables.CarPapers) == 1 && replay.Count(LifeTables.CarSales) == 2, "stored: papers, no advert, two sales");

            rig.Join(Ann);
            cars.Advertise(rig.life.Player(Bob), id, "500");
            Report(rig, id);
            Check(!rig.Read(Ann, "carmarket").Contains(plate) && cars.BuyUsed(rig.life.Player(Ann), id, 50000).Contains("Too late"), "a car that is reported stolen is not sold");
            Check(cars.Advertise(rig.life.Player(Bob), id, "600").Contains("stolen"), "and not advertised");
            rig.life.CarGone(id);
            Check(!cars.IsBought(car) && new StoreReplay(rig).Count(LifeTables.CarPapers) == 0, "a car that is gone leaves nothing");
        }

        /// <summary>The owner reports the car as stolen on the phone.</summary>
        private static void Report(LifeRig rig, long car)
        {
            rig.life.SetStolen(car, true, 0);
        }

        private static void MarketRaces()
        {
            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars);
            VehicleEntry car = Buy(rig, Ann);
            long id = car.saved.id;
            cars.Advertise(rig.life.Player(Ann), id, "1000");
            MenuPage a = rig.life.Open(Bob, "carad:" + id, out _);
            MenuPage b = rig.life.Open(Cor, "carad:" + id, out _);
            string act = a.rows.Find(r => r.act.StartsWith("buy")).act;
            long before = wallet.GetBank(Bank(Ann)) + wallet.GetBank(Bank(Bob)) + wallet.GetBank(Bank(Cor)) + wallet.GetBank(WalletAccounts.Government);
            rig.life.Choose(Bob, a.key, a.serial, act, string.Empty, out string bob);
            rig.life.Choose(Cor, b.key, b.serial, act, string.Empty, out string cor);
            rig.life.Choose(Bob, a.key, a.serial, act, string.Empty, out _);
            Check(car.saved.ownerAccountId == 2 && wallet.GetBank(Bank(Cor)) == 1000000 && wallet.GetBank(Bank(Bob)) == 1000000 - 102500, "two buyers, one car: " + bob + " / " + cor);
            Check(before == wallet.GetBank(Bank(Ann)) + wallet.GetBank(Bank(Bob)) + wallet.GetBank(Bank(Cor)) + wallet.GetBank(WalletAccounts.Government), "no cent appears or gets lost");

            // Sold to the dealer while somebody looks at the advert.
            cars.Advertise(rig.life.Player(Bob), id, "1000");
            b = rig.life.Open(Cor, "carad:" + id, out _);
            cars.SellBack(rig.life.Player(Bob), id, cars.TradeIn(car));
            rig.life.Choose(Cor, b.key, b.serial, act, string.Empty, out cor);
            Check(wallet.GetBank(Bank(Cor)) == 1000000 && cars.BoughtBy(3).Count == 0, "too late after a trade-in: " + cor);

            // The buyer cannot pay the papers too.
            car = Buy(rig, Ann);
            cars.Advertise(rig.life.Player(Ann), car.saved.id, "10000");
            cor = cars.BuyUsed(rig.life.Player(Cor), car.saved.id, 1000000);
            Check(cor.Contains("You need") && car.saved.ownerAccountId == 1 && wallet.GetBank(Bank(Cor)) == 1000000, "price without the papers is not enough");
        }

        private static FillingStation Station(int id)
        {
            return Array.Find(IslandData.Current.stations, s => s.id == id);
        }

        private static int Post(FillingStation s, bool charger)
        {
            for (int i = 0; i < s.Posts; i++)
            {
                if (s.IsCharger(i) == charger)
                {
                    return i;
                }
            }
            return -1;
        }

        private static void Pumping()
        {
            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars);
            FillingStation s = Station(1);
            int post = Post(s, false);
            string key = "pump:" + s.id + "." + post;
            VehicleEntry car = Buy(rig, Ann);
            Check(rig.Read(Ann, key).StartsWith("(closed)"), "not from far away");
            rig.places[Ann] = s.PostAt(post) + new Vector3(1f, 0f, 0f);
            Check(rig.Read(Ann, key).Contains("Park the car"), "without a car there is nothing to fill");
            PutCar(car, s.PostAt(post) + new Vector3(0f, 0f, 2f));
            car.saved.fuel = 10f;
            float tank = VehicleConfigStore.Current.Model(car.modelIndex).fuel_litres;
            long bank = wallet.GetBank(Bank(Ann));
            long town = wallet.GetBank(WalletAccounts.Government);
            string start = rig.Choose(Ann, key, "Fill it up");
            rig.Pass(3f);
            Check(car.saved.fuel == 10f && wallet.GetBank(Bank(Ann)) == bank && rig.life.TaskOf(1).text.Contains("7.5 L"), "nothing is paid while it flows: " + start + " " + rig.life.TaskOf(1).text);
            Check(rig.Choose(Bob, key, "Fill it up").Contains("pump"), "somebody else is not at the pump");
            rig.places[Ann] = s.PostAt(post) + new Vector3(12f, 0f, 0f);
            rig.Pass(2f);
            Check(Mathf.Abs(car.saved.fuel - 17.5f) < 0.01f && bank - wallet.GetBank(Bank(Ann)) == 1463 && wallet.GetBank(WalletAccounts.Government) - town == 1463,
                "walking away stops it and pays for 7.5 litres: " + car.saved.fuel + ", " + (bank - wallet.GetBank(Bank(Ann))));
            rig.Pass(5f);
            Check(bank - wallet.GetBank(Bank(Ann)) == 1463, "once");

            rig.places[Ann] = s.PostAt(post) + new Vector3(1f, 0f, 0f);
            bank = wallet.GetBank(Bank(Ann));
            rig.Choose(Ann, key, "For " + Money.Format(1000));
            rig.Pass(30f);
            Check(bank - wallet.GetBank(Bank(Ann)) == 1000 && Mathf.Abs(car.saved.fuel - 17.5f - 1000f / 195f) < 0.02f, "for ten euros exactly: " + (bank - wallet.GetBank(Bank(Ann))));
            rig.Choose(Ann, key, "Fill it up");
            rig.Pass(60f);
            Check(Mathf.Abs(car.saved.fuel - tank) < 0.01f, "full, and not more: " + car.saved.fuel);
            Check(rig.Read(Ann, key).Contains("full"), "a full tank takes nothing");
            StoreReplay replay = new StoreReplay(rig);
            Check(replay.Count(LifeTables.Stations) == 1 && cars.Admin("t", "stations", new List<string>()).Contains("Havenweg"), "the books of the station");

            VehicleEntry electric = Buy(rig, Bob, "orvik_e");
            int charger = Post(s, true);
            rig.places[Bob] = s.PostAt(charger);
            PutCar(electric, s.PostAt(charger) + new Vector3(0f, 0f, 2f));
            electric.saved.charge = 5f;
            bank = wallet.GetBank(Bank(Bob));
            rig.Choose(Bob, "pump:" + s.id + "." + charger, "Charge it full");
            rig.Pass(4f);
            rig.Choose(Bob, "pump:" + s.id + "." + charger, "Stop and pay");
            Check(Mathf.Abs(electric.saved.charge - 11f) < 0.01f && bank - wallet.GetBank(Bank(Bob)) == 270, "charging: 6 kWh: " + electric.saved.charge + ", " + (bank - wallet.GetBank(Bank(Bob))));
        }

        private static void PumpEdges()
        {
            FillingStation s = Station(2);
            int post = Post(s, false);
            Vector3 at = s.PostAt(post);

            // Not enough money: as much as the account has, and never below zero.
            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars, 155500);
            VehicleEntry car = Buy(rig, Ann);
            PutCar(car, at);
            rig.places[Ann] = at;
            car.saved.fuel = 0f;
            Check(wallet.GetBank(Bank(Ann)) == 500 && cars.StartFilling(rig.life.Player(Ann), s, post, long.MaxValue) == null, "five euros is enough to start");
            rig.Pass(20f);
            Check(wallet.GetBank(Bank(Ann)) == 0 && Mathf.Abs(car.saved.fuel - 500f / 195f) < 0.02f, "it stops when the money is gone: " + car.saved.fuel);
            Check(cars.StartFilling(rig.life.Player(Ann), s, post, long.MaxValue).Contains("refused"), "and does not start again");

            // The money goes somewhere else while it flows.
            rig = Open(out wallet, out cars);
            car = Buy(rig, Ann);
            PutCar(car, at);
            rig.places[Ann] = at;
            car.saved.fuel = 0f;
            cars.StartFilling(rig.life.Player(Ann), s, post, long.MaxValue);
            rig.Pass(4f);
            wallet.TryTransfer(Bank(Ann), MoneyKind.Bank, Bank(Bob), MoneyKind.Bank, wallet.GetBank(Bank(Ann)) - 195, "test");
            rig.Pass(1f);
            Check(wallet.GetBank(Bank(Ann)) == 0 && Mathf.Abs(car.saved.fuel - 1f) < 0.02f, "only what can be paid goes into the tank: " + car.saved.fuel);

            // Leaving the game pays for what is in the tank.
            rig = Open(out wallet, out cars);
            car = Buy(rig, Ann);
            PutCar(car, at);
            rig.places[Ann] = at;
            car.saved.fuel = 0f;
            long bank = wallet.GetBank(Bank(Ann));
            cars.StartFilling(rig.life.Player(Ann), s, post, long.MaxValue);
            Check(cars.StartFilling(rig.life.Player(Bob), s, post, long.MaxValue).Contains("in use"), "one hose per pump");
            rig.Pass(2f);
            rig.life.Leave(Ann);
            Check(car.saved.fuel == 5f && bank - wallet.GetBank(Bank(Ann)) == 975, "leaving the game stops and pays");
            rig.Pass(5f);
            Check(car.saved.fuel == 5f, "and nothing flows after that");

            // Driving off.
            rig.Join(Ann);
            cars.StartFilling(rig.life.Player(Ann), s, post, long.MaxValue);
            rig.Pass(2f);
            PutCar(car, at + new Vector3(3f, 0f, 0f));
            rig.Pass(3f);
            Check(car.saved.fuel == 10f, "driving off stops it: " + car.saved.fuel);

            // The car is sold away under the hose.
            PutCar(car, at);
            bank = wallet.GetBank(Bank(Ann));
            cars.StartFilling(rig.life.Player(Ann), s, post, long.MaxValue);
            rig.Pass(1f);
            cars.Cars().Remove(car);
            rig.Pass(1f);
            Check(wallet.GetBank(Bank(Ann)) == bank, "a car that is gone costs nothing");
        }

        /// <summary>What the garage of the town asks for everything that is broken, with the call-out.</summary>
        private static long TownRepair(LifeRig rig, VehicleEntry car)
        {
            List<VehicleService.Broken> all = new List<VehicleService.Broken>();
            VehicleService.BrokenOf(car, all);
            long sum = all.Count > 0 ? rig.life.config.cars.garage_callout_cents : 0;
            for (int i = 0; i < all.Count; i++)
            {
                sum += rig.life.Companies.JobPrice(null, car, all[i].kind, 0);
            }
            return sum;
        }

        private static void Repairs()
        {
            LifeRig rig = Open(out TestWalletService wallet, out CarWorld cars);
            VehicleEntry car = Buy(rig, Ann);
            // The car service knows a player without a character by another number.
            cars.Cars().GiveKey(car.saved.id, 1);
            IslandBuilding garage = CityPlaces.Named(CityPlaces.Garage);
            Vector3 front = garage.World(new Vector3(garage.door, 0f, 6f));
            rig.desk = DeskKind.Garage;
            Check(rig.Read(Ann, "garage").Contains("no car of yours"), "the car has to stand at the garage");
            PutCar(car, front);
            Check(rig.Read(Ann, "carjobs:0." + car.saved.id).Contains("Nothing is broken"), "a whole car costs nothing, also not the visit");
            car.saved.damage[1] = 50;
            car.saved.engineBroken = true;
            CompanyWorld garages = rig.life.Companies;
            long cost = garages.JobPrice(null, car, "h1", 0) + garages.JobPrice(null, car, "h0", 0) + new CarTradeRules().garage_callout_cents;
            long bank = wallet.GetBank(Bank(Ann));
            Check(rig.Read(Bob, "garage").Contains("no car of yours"), "nobody else can have it repaired");
            string done = rig.Choose(Ann, "carjobs:0." + car.saved.id, "Repair everything");
            string again = garages.OrderAll(rig.life.Player(Ann), null, car, cost);
            rig.Pass(100f);
            Check(bank - wallet.GetBank(Bank(Ann)) == cost && car.saved.damage[1] == 100 && !car.saved.engineBroken, "repaired for the damage and the work, once: " + done + " / " + again);
        }
    }
}
