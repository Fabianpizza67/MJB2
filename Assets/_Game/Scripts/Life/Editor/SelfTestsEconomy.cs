using System;
using System.Collections.Generic;
using System.Reflection;
using CityGame.Bikes;
using CityGame.Boats;
using CityGame.CarTrade;
using CityGame.Characters;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>The real prices and pay of the game, against what they are meant to be, and the rules that came with them. The days of a company are in the other file.</summary>
    public static partial class SelfTestsEconomy
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "economy: " + what);
        }

        public static void Run()
        {
            IWalletService before = Wallets.Current;
            int start = (int)CharacterSettings.Current.starting_money_cents;
            try
            {
                Prices();
                NoProfit();
                EveryNumber();
                OtherFiles();
                Pay();
                Chief();
                Tax();
                OwnMoney();
                Newcomer();
                DearSupermarket();
                OldCar();
                Homes();
                CompanyDays();
            }
            finally
            {
                CharacterSettings.Current.starting_money_cents = start;
                Wallets.SetService(before);
            }
        }

        /// <summary>A world with the numbers of the game, not those of the other tests.</summary>
        private static LifeRig Real(out TestWalletService wallet, long money, LifeData data = null, LifeConfig config = null)
        {
            wallet = LifeRig.Money(0, money);
            LifeRig rig = new LifeRig(null, data, config ?? new LifeConfig());
            TestWalletService w = wallet;
            rig.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            rig.life.AccountOf = owner => Wallets.PlayerAccount(owner == 1 ? Ann : owner == 2 ? Bob : Cor);
            rig.life.Bikes.Spawner = (b, rent) => null;
            rig.life.Boats.Spawner = b => null;
            VehicleService cars = new VehicleService(null, new SavedVehicles());
            rig.life.Cars.Cars = () => cars;
            rig.life.Cars.InUse = car => false;
            return rig;
        }

        private static bool In(long cents, int least, int most)
        {
            return cents >= least * 100L && cents <= most * 100L;
        }

        private static void Prices()
        {
            LifeConfig c = new LifeConfig();
            c.Limit();
            CarTradeRules cars = c.cars;
            Check(cars.UsedPriceOf("zeppa_uno") == 50000, "an old used car is 500");
            foreach (string id in new[] { "zeppa_uno", "orvik_e", "lindro_familia" })
            {
                Check(In(cars.PriceOf(id), 750, 1500), "a cheap new car is 750 to 1,500: " + id);
            }
            Check(In(cars.PriceOf("lindro_sedan"), 2500, 3500) && In(cars.PriceOf("astrel_terra"), 2500, 3500), "a middle car is 2,500 to 3,500");
            Check(In(cars.PriceOf("corvane_halden"), 5000, 6000) && In(cars.PriceOf("corvane_eq"), 5000, 6000), "the high end is 5,000 to 6,000");
            Check(cars.PriceOf("velcore_fulmine") == 1000000, "the supercar is 10,000");
            Check(c.water.PriceOf("rowboat") == 25000 && c.water.PriceOf("motorboat") == 150000 && c.water.PriceOf("yacht") == 1500000, "boats: 250, 1,500 and 15,000");
            Check(c.housing.row_house.rent_cents == 4000 && c.housing.detached.rent_cents == 4000 && c.housing.flat.rent_cents == 2000 && c.housing.small_flat.rent_cents < 2000
                && c.housing.small_flat.price_cents < c.housing.flat.price_cents, "rent: houses 40, apartments 20, and small ones are cheaper to rent and to buy");
            Check(c.start.money_cents == 50000 && c.start.free_bike.Length > 0, "a new player has 500 and an old bike");
            Check(cars.trade_in_percent == 60f && c.bikes.trade_in_percent == 60f && c.water.boat_trade_in_percent == 60f && c.company.vehicle_trade_percent == 60f, "everything gives 60 % back");
            Check(c.medical.doctor_least_cents == 10000 && c.medical.doctor_most_cents == 20000 && c.medical.chief_most_cents == 85000, "a doctor earns 100 to 200, the chief of the hospital up to 850");
        }

        /// <summary>Whatever the dealers sell, they give less for it, also right away and also after a repair.</summary>
        private static void NoProfit()
        {
            LifeRig rig = Real(out _, 100000000);
            rig.Join(Ann, Bob, Cor);
            CarWorld cars = rig.life.Cars;
            CarTradeRules rules = rig.life.config.cars;
            foreach (bool old in new[] { false, true })
            {
                foreach (CarPrice p in old ? rules.used : rules.models)
                {
                    cars.Buy(rig.life.Player(Ann), p.model, old, 1, p.cents, out VehicleEntry car);
                    long back = car != null ? cars.TradeIn(car) : long.MaxValue;
                    long repair = car != null ? cars.Cars().RepairCost(car) : 0;
                    Check(car != null && back <= p.cents * 60L / 100L && back > 0, (old ? "used " : string.Empty) + p.model + " costs " + p.cents + " and gives " + back + " back");
                    if (car != null)
                    {
                        car.saved.damage = VehicleParts.Full();
                        Check(cars.TradeIn(car) - back <= repair, "repairing it first brings nothing extra");
                        cars.Cars().Remove(car);
                    }
                }
            }
            // Somebody who paid the old high price does not get more than a new one is worth now.
            cars.Buy(rig.life.Player(Bob), "velcore_fulmine", false, 1, 1000000, out VehicleEntry dear);
            Check(cars.Admin("test", "carvalue", new List<string> { dear.saved.plate, "40000" }) != null && cars.ValueOf(dear) == 4000000 && cars.TradeIn(dear) == 600000,
                "a car that was dearer once gives 60 % of the price of now: " + cars.TradeIn(dear));
        }

        /// <summary>Every amount can be changed by an admin, goes back to the file, and survives a restart.</summary>
        private static void EveryNumber()
        {
            LifeConfig config = new LifeConfig();
            LifeRig rig = Real(out _, 0, null, config);
            List<MoneyNumbers.Entry> all = MoneyNumbers.Of(config);
            HashSet<string> names = new HashSet<string>();
            string wrong = string.Empty;
            for (int i = 0; i < all.Count; i++)
            {
                MoneyNumbers.Entry e = all[i];
                double file = e.get();
                double other = file >= 2d || file + 1d > e.most ? file - 1d : file + 1d;
                rig.life.TownRules.Set("test", e.name, other.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                bool ok = names.Add(e.name) && e.name.Length <= MoneyNumbers.LongestName && Math.Abs(e.get() - other) < 0.006d;
                rig.life.TownRules.Set("test", e.name, "file");
                wrong += ok && Math.Abs(e.get() - file) < 0.006d ? string.Empty : " " + e.name;
            }
            Check(all.Count > 150 && wrong.Length == 0, all.Count + " numbers can all be changed and put back:" + wrong);
            // Nothing with money is forgotten: each amount in the file is in this list or, with another name, in the town rules.
            foreach (string name in new[] { "start_money", "jobs_pay", "jobs_daily_cap", "jobs_police_chief_most", "cars_models_zeppa_uno", "cars_used_zeppa_uno", "bikes_bikes_granny", "water_boats_yacht", "housing_flat_rent",
                "housing_small_flat_price", "company_founding", "company_rent_per_day", "company_vehicles_lindro_vrachter_buy", "goods_bread", "shops_cafe_coffee", "law_offences_speeding", "farm_rent_per_day", "freight_courier_start",
                "haul_per_km", "haul_rent_truck", "haul_course", "haul_start_minutes", "haul_offer_minutes", "haul_rent_wait_minutes", "haul_late_end_minutes", "haul_warm_free_minutes", "haul_fetch_minutes", "haul_victim_wait_hours",
                "haul_thief_wait_hours", "haul_forget_hours", "haul_unload_seconds" })
            {
                Check(names.Contains(name), "the list has " + name);
            }
            rig.life.TownRules.Set("test", "cars_models_zeppa_uno", "777");
            Check(config.cars.PriceOf("zeppa_uno") == 77700 && rig.life.TownRules.List("cars_").Contains("cars_models_zeppa_uno\t777\tchanged"), "a new price counts at once");
            LifeRig next = Real(out _, 0, new StoreReplay(rig).data);
            Check(next.life.config.cars.PriceOf("zeppa_uno") == 77700, "and after a restart");
            Check(rig.life.TownRules.Set("test", "jobs_pay", "-5").StartsWith("Give a number") && !rig.life.TownRules.List().Contains("cars_"), "no pay below nothing, and the short list stays short");
            Check(rig.life.TownRules.List().Contains(IncomeTax.PercentRule) && rig.life.TownRules.List().Contains(TownRuleBook.SalesTax), "both taxes are with the rules for a council");
        }

        /// <summary>Fuel, repairs and fees live in other files, but can be set here too.</summary>
        private static void OtherFiles()
        {
            VehicleEconomyConfig cars = VehicleConfigStore.Current.economy;
            int fuel = cars.fuel_cents_per_litre;
            long fee = CharacterSettings.Current.fee_name_change_cents;
            try
            {
                LifeRig rig = Real(out _, 0);
                Check(cars.fuel_cents_per_litre == fuel, "without a number here the other file counts");
                rig.life.TownRules.Set("test", "services_fuel_per_litre", "3.21");
                rig.life.TownRules.Set("test", "services_fee_name_change", "12");
                rig.life.TownRules.Set("test", "start_money", "650");
                Check(cars.fuel_cents_per_litre == 321 && CharacterSettings.Current.fee_name_change_cents == 1200 && CharacterSettings.Current.starting_money_cents == 65000, "fuel, a fee and the starting money can be changed");
                rig.life.TownRules.Set("test", "services_fuel_per_litre", "file");
                Check(cars.fuel_cents_per_litre == fuel, "and go back to the file");
            }
            finally
            {
                cars.fuel_cents_per_litre = fuel;
                CharacterSettings.Current.fee_name_change_cents = fee;
            }
        }

        // ---------------------------------------------------------------- pay and tax

        private static void Work(LifeRig rig, ulong who, string job, int minutes)
        {
            rig.desk = Jobs.Find(job).desk;
            string answer = rig.life.ClockIn(rig.life.Player(who), job);
            Check(rig.life.OnDuty(who, job), "at work as " + job + ": " + answer);
            for (int i = 0; i < minutes; i++)
            {
                rig.life.Player(who).idle = 0f;
                rig.Pass(60f);
            }
            rig.life.ClockOut(rig.life.Player(who));
        }

        private static void NextDay(LifeRig rig)
        {
            rig.now = rig.now.AddDays(1);
            rig.Pass(2f);
        }

        private static void Pay()
        {
            JobRules jobs = new JobRules();
            Check(jobs.PayFor(14 * 60) == 0 && jobs.PayFor(15 * 60) == 10000 && jobs.PayFor(60 * 60) == 20000 && jobs.PayFor(600 * 60) == 20000, "a day of work: nothing, 100, and 200 from an hour on");
            LifeRig rig = Real(out TestWalletService wallet, 0);
            rig.Join(Ann, Bob, Cor);
            rig.life.TakeJob(1, Jobs.Port);
            rig.life.TakeJob(1, Jobs.Courier);
            rig.life.TakeJob(2, Jobs.Cafe);
            Work(rig, Ann, Jobs.Port, 60);
            Work(rig, Ann, Jobs.Courier, 60);
            Work(rig, Bob, Jobs.Cafe, 16);
            NextDay(rig);
            Check(wallet.GetBank(Wallets.PlayerAccount(Ann)) == 20000 && wallet.GetBank(Wallets.PlayerAccount(Bob)) == 10200, "two full jobs still pay 200, a short day 102: " + wallet.GetBank(Wallets.PlayerAccount(Ann)));
            // Without any money there is food, and work that starts at once.
            LifeRig broke = Real(out TestWalletService none, 0);
            broke.Join(Cor);
            broke.desk = DeskKind.FoodBank;
            Check(broke.Read(Cor, "foodbank").Length > 0 && !broke.Read(Cor, "foodbank").StartsWith("(closed)"), "the food bank helps somebody without money: " + broke.Read(Cor, "foodbank"));
            Check(broke.life.TakeJob(3, Jobs.Port).StartsWith("Welcome"), "and the harbour has work without a licence, a course or money");
        }

        private static void Chief()
        {
            LifeRig rig = Real(out TestWalletService wallet, 0);
            rig.Join(Ann, Bob);
            string ann = Wallets.PlayerAccount(Ann);
            rig.life.TakeJob(1, Jobs.Police);
            rig.life.TakeJob(2, Jobs.Police);
            rig.desk = DeskKind.PoliceLocker;
            Check(rig.Read(Ann, "locker").Contains("you have 0") && rig.life.Police.Act(rig.life.Player(Ann), "chief") == null, "a new officer cannot become chief");
            for (int day = 0; day < rig.life.config.jobs.police_chief_after_days; day++)
            {
                Work(rig, Ann, Jobs.Police, 15);
                NextDay(rig);
            }
            rig.desk = DeskKind.PoliceLocker;
            string made = rig.Choose(Ann, "locker", "Become the chief");
            Check(rig.life.Police.IsChief(1), "after a week of work somebody can: " + made);
            rig.life.Police.Act(rig.life.Player(Bob), "chief");
            Check(rig.life.Police.Chief() == 1 && rig.Read(Bob, "locker").Contains("is the chief of police"), "there is only one");
            long first = 0;
            long last = 0;
            for (int day = 0; day < 16; day++)
            {
                long before = wallet.GetBank(ann);
                Work(rig, Ann, Jobs.Police, 15);
                NextDay(rig);
                last = wallet.GetBank(ann) - before;
                first = day == 0 ? last : first;
            }
            // 850 is 250 above what is free of tax, so 12.50 goes to the town.
            Check(first == 50000 && last == 85000 - 1250, "the pay grows from 500 to 850, with tax on what is above 600: " + first + " to " + last);
            LifeRig next = Real(out _, 0, new StoreReplay(rig).data);
            Check(next.life.Police.Chief() == 1 && next.life.Police.PayFor(1, Jobs.Police) == 85000, "a restart keeps the chief and the pay");
            rig.now = rig.now.AddDays(rig.life.config.jobs.police_chief_absent_days + 1);
            rig.Pass(70f);
            Check(rig.life.Police.Chief() == 0 && rig.life.HasJob(1, Jobs.Police), "a chief who stays away is an officer again");
            rig.life.Admin("test", PoliceChief.Command, new List<string> { "Bob" });
            Check(rig.life.Police.IsChief(2), "an admin can choose somebody");
            rig.life.QuitJob(2, Jobs.Police);
            rig.life.TakeJob(2, Jobs.Police);
            Check(rig.life.Police.Chief() == 0, "who quits is no chief any more, also when they come back");
        }

        private static void Tax()
        {
            Check(IncomeTaxRules.On(60000, 0, 60000, 5d) == 0 && IncomeTaxRules.On(70000, 0, 60000, 5d) == 500 && IncomeTaxRules.On(10000, 60000, 60000, 5d) == 500 && IncomeTaxRules.On(20000, 50000, 60000, 5d) == 500,
                "only what is above 600 on a day is taxed, however it comes in");
            LifeRig rig = Real(out TestWalletService wallet, 100000);
            rig.Join(Ann);
            string day = DutchTime.Day(rig.now);
            LifeChange change = new LifeChange();
            Check(rig.life.Tax.Earned(1, 50000, change) == 0 && rig.life.Tax.Earned(1, 50000, change) == 2000 && wallet.GetBank(Wallets.PlayerAccount(Ann)) == 98000 && wallet.GetBank(WalletAccounts.Government) == 2000,
                "the tax goes to the town");
            rig.life.Store(change);
            Check(rig.life.Tax.EarnedOn(1, day, out long paid) == 100000 && paid == 2000, "what somebody earned today is known");
            LifeRig next = Real(out _, 100000, new StoreReplay(rig).data);
            next.Join(Ann);
            Check(next.life.Tax.Earned(1, 10000, day, new LifeChange()) == 500, "also after a restart");
            rig.life.TownRules.Set("test", IncomeTax.PercentRule, "10");
            rig.life.TownRules.Set("test", IncomeTax.FreeRule, "0");
            Check(rig.life.Tax.Earned(1, 1000, new LifeChange()) == 100, "the town can change the percent and the free part");
        }

        /// <summary>What an owner put in comes back without tax; only profit is income.</summary>
        private static void OwnMoney()
        {
            LifeRig rig = Real(out TestWalletService wallet, 500000);
            rig.Join(Ann);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            all.Found(ann, "Anns Winkel", out Company c);
            rig.Pass(1f);
            all.PutIn(ann, c, 300000);
            all.TakeOut(ann, c, 300000);
            string day = DutchTime.Day(rig.now);
            Check(wallet.GetBank(Wallets.PlayerAccount(Ann)) == 495000 && rig.life.Tax.EarnedOn(1, day, out _) == 0, "moving own money in and out is no income");
            all.PutIn(ann, c, 100000);
            Check(CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, 100000, "test", new LifeChange()), "customers");
            all.TakeOut(ann, c, 200000);
            Check(rig.life.Tax.EarnedOn(1, day, out long tax) == 100000 && tax == 2000, "profit is: 1,000 earned, 20 tax, but " + tax);
            all.PutIn(ann, c, 50000);
            all.Remove(c, "test");
            Check(rig.life.Tax.EarnedOn(1, day, out tax) == 100000, "own money also comes back when the company stops");
            // A company from before: what is in the account counts as own money.
            LifeRig old = Real(out wallet, 0);
            old.Join(Ann);
            old.life.OpenWallet = (a, b, d) => { };
            wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, Wallets.PlayerAccount(Ann), MoneyKind.Bank, 10000, "test");
            old.life.Companies.Found(old.life.Player(Ann), "Oude Zaak", out c);
            CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, 200000, "test", new LifeChange());
            TestWalletService same = wallet;
            LifeRig later = Real(out _, 0, new StoreReplay(old).Without(PayTables.CompanyOwn));
            Wallets.SetService(same);
            later.Join(Ann);
            later.Pass(1f);
            c = later.life.Companies.Find(c.id);
            later.life.Companies.TakeOut(later.life.Player(Ann), c, 200000);
            Check(later.life.Tax.EarnedOn(1, day, out _) == 0, "what a company had before this update is taken out without tax");
        }

        // ---------------------------------------------------------------- the first days

        private static void Newcomer()
        {
            LifeRig rig = Real(out TestWalletService wallet, 50000);
            rig.life.IsNewcomer = id => id == Ann;
            rig.life.InOwnFlat = id => false;
            rig.Join(Ann, Bob);
            rig.life.Arrived(Ann);
            rig.life.Arrived(Ann);
            rig.life.Arrived(Bob);
            BikeWorld bikes = rig.life.Bikes;
            Check(bikes.OwnedBy(1).Count == 1 && bikes.OwnedBy(2).Count == 0, "only somebody new gets an old bike, and only one");
            BikeEntry b = bikes.OwnedBy(1)[0];
            Check(bikes.TradeIn(b) == 0 && b.locked && rig.told.Exists(t => t.Contains("old bike")), "the shop gives nothing for it: " + rig.told.Find(t => t.Contains("old bike")));
            rig.places[Ann] = BikePlaces.ShopDesk;
            b.place = BikePlace.Shed;
            bikes.Sell(rig.life.Player(Ann), b.id, 0);
            Check(bikes.OwnedBy(1).Count == 0 && wallet.GetBank(Wallets.PlayerAccount(Ann)) == 50000, "it can be given away, for no money");
        }

        private static void OldCar()
        {
            LifeRig rig = Real(out TestWalletService wallet, 60000);
            rig.Join(Ann);
            rig.desk = DeskKind.CarDealer;
            Check(rig.Read(Ann, "dealer").Contains("Used, old"), "the dealer has an old used car");
            string answer = rig.Choose(Ann, "carmodel:old-zeppa_uno", "Buy it in");
            List<VehicleEntry> mine = rig.life.Cars.BoughtBy(1);
            Check(mine.Count == 1 && mine[0].saved.damage[0] == 80 && wallet.GetBank(Wallets.PlayerAccount(Ann)) == 60000 - 52500, "somebody with 600 buys it, with the papers: " + answer);
        }

        private static void Homes()
        {
            int[] count = new int[4];
            foreach (HomeSpot spot in HomeBook.All)
            {
                count[(int)spot.type]++;
            }
            Check(count[(int)HomeType.Small] == 4 && count[(int)HomeType.Flat] == 12 && count[(int)HomeType.Row] > 200 && count[(int)HomeType.Detached] == 10,
                "small apartments, apartments, row houses and detached houses: " + string.Join(", ", count));
            LifeRig rig = Real(out _, 50000);
            rig.Join(Ann);
            rig.life.Housing.CountIncome(1, 0);
            HousingRules rules = rig.life.config.housing;
            foreach (HomeType type in HomeBook.Types)
            {
                HomeTypeRules t = rules.Of((int)type);
                long day = (long)(t.price_cents * (1d - rules.loan_down_percent / 100d) * (1d + rules.loan_interest_percent / 100d)) / rules.loan_days;
                Check(day > t.rent_cents, "a loan for a " + type + " costs more in a day than its rent, but ends: " + day);
            }
        }
    }
}
