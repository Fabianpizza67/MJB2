using System.Collections.Generic;
using CityGame.CarTrade;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Garages: ordering work, the bars of the mechanic, parts, tuning, the garage of the town, towing, fines, and that no money or car gets lost.</summary>
    public static partial class SelfTestsCompanies
    {
        /// <summary>The suite of its own.</summary>
        public static void RunGarage()
        {
            GarageWork();
            GarageTuning();
            GarageMoneyBack();
            GarageOfTheTown();
            GarageTyres();
            Towing();
            TuningFines();
            Bar();
        }

        /// <summary>Ann has a garage with Bob as mechanic at work; the car of Cor stands in front of it, damaged.</summary>
        private static LifeRig OpenGarage(out TestWalletService wallet, out Company c, out VehicleEntry car, long money = 300000)
        {
            wallet = LifeRig.Money(money, money);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            CompanyWorld all = rig.life.Companies;
            all.Hour = () => 12f;
            all.Watched = b => false;
            string no = all.Found(rig.life.Player(Ann), "Garage Ann", out c, CompanyTypes.Garage) ?? all.Rent(rig.life.Player(Ann), c, Shop);
            Check(no == null && c.Can(Ability.Repairs), "a garage is there: " + no);
            Enter(rig, c, FittingKind.Shelf, Ann, Bob, Cor);
            all.SetOpen(rig.life.Player(Ann), c, true);
            Hire(rig, c, Bob, "Bob");
            VehicleService cars = new VehicleService(null, new SavedVehicles());
            rig.life.Cars.Cars = () => cars;
            rig.life.Cars.InUse = v => false;
            rig.life.Cars.CarAt = v => new Vector3(v.saved.x, v.saved.y, v.saved.z);
            IslandBuilding b = ShopFloor.Of(Shop);
            Vector3 front = b.World(new Vector3(b.door, 0f, 8f));
            car = cars.Create(3, "10000003", VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 0, front, b.yaw, true);
            cars.GiveKey(car.saved.id, 3);
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "2000" });
            return rig;
        }

        private static void Parts(Company c, LifeRig rig, string item, int number)
        {
            LifeChange change = new LifeChange();
            rig.life.Companies.PutInCrates(change, c, item, number, 0);
            rig.life.Store(change);
        }

        /// <summary>Somebody stands where a job on the car asks for it.</summary>
        private static void StandBy(LifeRig rig, ulong who, VehicleEntry car, string kind)
        {
            rig.places[who] = new Vector3(car.saved.x, car.saved.y, car.saved.z) + Quaternion.Euler(0f, car.saved.yaw, 0f) * VehicleService.PlaceOn(car, kind);
        }

        /// <summary>All bars of one job. <paramref name="good"/>: pressed in the middle, else far too late.</summary>
        private static string Press(LifeRig rig, ulong who, string key, bool good)
        {
            string answer = string.Empty;
            for (int i = 0; i < rig.life.config.garage.work_rounds; i++)
            {
                rig.Choose(who, key, "Start");
                MenuPage page = rig.life.Open(who, key, out _);
                rig.clock += good ? page.bar * page.barAt : page.bar * 0.99f;
                answer = rig.Choose(who, key, "Now!");
            }
            return answer;
        }

        private static long MoneyOfAll(TestWalletService wallet, Company c)
        {
            return wallet.GetBank(c.Account) + wallet.GetBank(CompanyWorld.Escrow) + wallet.GetBank(WalletAccounts.Government) + wallet.GetBank(Wallets.PlayerAccount(Ann)) + wallet.GetBank(Wallets.PlayerAccount(Bob))
                + wallet.GetBank(Wallets.PlayerAccount(Cor));
        }

        private static void GarageWork()
        {
            LifeRig rig = OpenGarage(out TestWalletService wallet, out Company c, out VehicleEntry car);
            CompanyWorld all = rig.life.Companies;
            string cor = Wallets.PlayerAccount(Cor);
            car.saved.damage[VehicleParts.WheelFrontLeft] = 20;
            car.saved.damage[VehicleParts.Front] = 80;
            Check(!all.GarageWorks(c) && all.TownGarageWorks && rig.Read(Cor, "cargarage:" + c.id).Contains("No mechanic is at work"), "nobody is at work yet: the garage of the town helps");
            rig.life.BeginDuty(rig.life.Player(Bob), c.Duty, 0);
            Check(all.GarageWorks(c) && !all.TownGarageWorks && all.WhyNoTownGarage().Contains(c.name), "with a mechanic at work the garage of the town sends people there");
            string key = "carjobs:" + c.id + "." + car.saved.id;
            Check(rig.Read(Cor, "cargarage:" + c.id).Contains("2 things are broken"), "the customer sees the car with what is broken");
            Check(rig.Read(Bob, key).StartsWith("(closed)"), "somebody without the key cannot order for it");
            long wheel = all.JobPrice(c, car, "h5", 0);
            long front = all.JobPrice(c, car, "h1", 0);
            Check(wheel == 80 * 17 + 250 && front == 20 * 17 + 250, "the damage and the work: " + wheel + ", " + front);
            long bank = wallet.GetBank(cor);
            long town = wallet.GetBank(c.Account);
            Check(all.OrderJob(rig.life.Player(Cor), c, car, "h5", 0, wheel - 1).Contains("changed") && all.OrderJob(rig.life.Player(Cor), c, car, "x9", 0, 1) == null && wallet.GetBank(cor) == bank, "not for another price than the one shown, and nothing that does not exist");
            string paid = rig.Choose(Cor, key, "Repair everything");
            Check(wallet.GetBank(cor) == bank - wheel - front && wallet.GetBank(CompanyWorld.Escrow) == wheel + front && wallet.GetBank(c.Account) == town && all.MoneyInJobs() == wheel + front, "paid, and the money waits apart: " + paid);
            Check(rig.Choose(Cor, key, "Repair") == "no row with Repair" || all.OrderJob(rig.life.Player(Cor), c, car, "h5", 0, wheel).Contains("already"), "nothing is ordered twice");
            LifeDatabase.Same("garage orders", rig);

            // The mechanic.
            string work = "carwork:" + c.id + "." + car.saved.id;
            StandBy(rig, Bob, car, "h8");
            Check(all.WorkInstead(Bob, car) == string.Empty && all.WorkInstead(Cor, car) == null && all.WorkInstead(Ann, car) == null, "F at the car gives a mechanic at work the list, and everybody else a seat");
            Check(rig.Choose(Bob, work, "front left wheel").Contains("tyre"), "without a tyre in the storage nothing happens");
            Parts(c, rig, "tyre", 2);
            Check(rig.Choose(Bob, work, "front left wheel").Contains("on the left side"), "at the wrong side of the car nothing happens");
            StandBy(rig, Bob, car, "h5");
            rig.Choose(Bob, work, "front left wheel");
            string bad = Press(rig, Bob, work, false);
            Check(bad.Contains("try it again") && car.saved.damage[5] == 20 && all.InCrates(c, "tyre") == 2 && wallet.GetBank(c.Account) == town, "bad work costs only time: " + bad);
            rig.Choose(Bob, work, "front left wheel");
            string good = Press(rig, Bob, work, true);
            long tax = CompanyRules.Part(wheel, rig.life.config.company.tax_percent);
            Check(good.Contains("Done") && car.saved.damage[5] == 100 && all.InCrates(c, "tyre") == 1 && wallet.GetBank(c.Account) == town + wheel - tax && all.MoneyInJobs() == front, "good work: the wheel is new, a tyre is used, the money is in: " + good);
            Check(all.FinishJob(rig.life.Player(Bob), c, car, new CarJob { id = 999, company = c.id, car = car.saved.id, customer = 3, kind = "h5", price = wheel }).Contains("whole"), "a job is never paid twice");
            StandBy(rig, Bob, car, "h1");
            rig.Choose(Bob, work, "Repair: front");
            good = Press(rig, Bob, work, true);
            Check(car.saved.damage[1] == 100 && all.MoneyInJobs() == front - front && rig.Read(Cor, key).Contains("Nothing is broken"), "a small dent needs no part: " + good);
            Check(rig.Read(Bob, "cogarage:" + c.id).Contains("No car waits"), "the list of the garage is empty");
            LifeDatabase.Same("garage work", rig);
        }

        private static void GarageTuning()
        {
            LifeRig rig = OpenGarage(out TestWalletService wallet, out Company c, out VehicleEntry car);
            CompanyWorld all = rig.life.Companies;
            rig.life.BeginDuty(rig.life.Player(Bob), c.Duty, 0);
            LifePlayer cor = rig.life.Player(Cor);
            GarageRules g = rig.life.config.garage;
            Check(all.JobPrice(c, car, "t0", 3) == g.TuningCents("spoiler_3") + 250 && all.JobPrice(c, car, "t3", 0) == g.remove_cents + 250 && all.JobPrice(c, car, CompanyWorld.PaintJob, 4) == g.paint_cents + 250, "the list prices with the work");
            string page = rig.Read(Cor, "cartune:" + c.id + "." + car.saved.id + ".t0");
            Check(page.Contains("Big wing: +") && page.Contains("kg pressed on the road"), "a spoiler says what it does: " + page.Replace("\n", " / "));
            page = rig.Read(Cor, "cartune:" + c.id + "." + car.saved.id + ".t4");
            Check(page.Contains("very loud. NOT ALLOWED"), "a loud exhaust says that it is not allowed");
            rig.life.Cars.Cars().GiveKey(car.saved.id, 2);
            rig.places[Bob] = rig.places[Cor];
            Check(all.OrderJob(rig.life.Player(Bob), c, car, "t0", 3, all.JobPrice(c, car, "t0", 3)).Contains("Only the owner"), "somebody with a key has no other parts put on");
            string yes = all.OrderJob(cor, c, car, "t0", 3, all.JobPrice(c, car, "t0", 3)) + all.OrderJob(cor, c, car, "t3", 2, all.JobPrice(c, car, "t3", 2)) + all.OrderJob(cor, c, car, "paint", 6, all.JobPrice(c, car, "paint", 6));
            Check(all.JobsOn(c.id, car.saved.id).Count == 3, "three things ordered: " + yes);
            Parts(c, rig, "body_kit", 3);
            Parts(c, rig, "engine_kit", 2);
            Parts(c, rig, "paint_can", 2);
            VehicleTuning before = VehicleService.NumbersOf(car, VehicleService.TuningOf(car));
            foreach (CarJob j in all.JobsOn(c.id, car.saved.id))
            {
                all.FinishJob(rig.life.Player(Bob), c, car, j);
            }
            VehicleTuning after = VehicleService.NumbersOf(car, VehicleService.TuningOf(car));
            Check(car.saved.paint == 6 && VehicleService.TuningOf(car)[TuningPart.Spoiler] == 3 && VehicleService.TuningOf(car)[TuningPart.Engine] == 2, "the car has another colour, a wing and a better engine");
            Check(after.downforceK > before.downforceK && after.power > before.power, "and drives with other numbers");
            Check(all.InCrates(c, "body_kit") == 0 && all.InCrates(c, "engine_kit") == 0 && all.InCrates(c, "paint_can") == 0 && wallet.GetBank(CompanyWorld.Escrow) == 0, "the parts are used and no money waits any more");
            Check(rig.Choose(Ann, "cogarageprices:" + c.id, "For every job", "4.50").Contains("from now on") && all.PricesOf(c).labour == 450 && all.SetGaragePrice(c, "repair", "1000").Contains("Between") && all.SetGaragePrice(c, "repair", "150%") != null
                && all.PricesOf(c).repair == 150f, "the owner sets what the garage asks, within limits");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.PricesOf(next.life.Companies.Find(c.id)).labour == 450, "also after a restart");
        }

        private static void GarageMoneyBack()
        {
            LifeRig rig = OpenGarage(out TestWalletService wallet, out Company c, out VehicleEntry car);
            CompanyWorld all = rig.life.Companies;
            LifePlayer cor = rig.life.Player(Cor);
            string bank = Wallets.PlayerAccount(Cor);
            long start = wallet.GetBank(bank);
            car.saved.damage[2] = 10;
            all.OrderJob(cor, c, car, "h2", 0, all.JobPrice(c, car, "h2", 0));
            rig.Choose(Cor, "carjobs:" + c.id + "." + car.saved.id, "Cancel");
            Check(wallet.GetBank(bank) == start && all.MoneyInJobs() == 0, "cancelled: all of it is back");
            all.OrderJob(cor, c, car, "h2", 0, all.JobPrice(c, car, "h2", 0));
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            next.owners[Cor] = 3;
            next.life.Cars.Cars = rig.life.Cars.Cars;
            Check(next.life.Companies.JobsOn(c.id, car.saved.id).Count == 1 && next.life.Companies.MoneyInJobs() == all.MoneyInJobs(), "work that was paid is still there after a restart");
            rig.life.Cars.Cars().RepairOne(car, "h2", 100);
            rig.Pass(4f);
            Check(wallet.GetBank(bank) == start && all.MoneyInJobs() == 0, "repaired somewhere else: the money is back");
            all.OrderJob(cor, c, car, "t0", 1, all.JobPrice(c, car, "t0", 1));
            car.saved.ownerAccountId = 1;
            rig.Pass(4f);
            Check(wallet.GetBank(bank) == start && VehicleService.TuningOf(car).IsStandard, "the car has another owner: nothing is changed, the money is back");
            car.saved.ownerAccountId = 3;
            all.OrderJob(cor, c, car, "t0", 1, all.JobPrice(c, car, "t0", 1));
            rig.now = rig.now.AddHours(25d);
            rig.Pass(4f);
            Check(wallet.GetBank(bank) == start, "not done within a day: the money is back");
            all.OrderJob(cor, c, car, "t0", 1, all.JobPrice(c, car, "t0", 1));
            long sum = MoneyOfAll(wallet, c);
            all.Remove(c, "Tester");
            Check(wallet.GetBank(bank) == start && wallet.GetBank(CompanyWorld.Escrow) == 0 && MoneyOfAll(wallet, c) == sum, "a garage that stops pays back, and no cent appears or goes");
            LifeDatabase.Same("garage money back", rig);
        }

        private static void GarageOfTheTown()
        {
            LifeRig rig = OpenGarage(out TestWalletService wallet, out Company c, out VehicleEntry car);
            CompanyWorld all = rig.life.Companies;
            IslandBuilding b = CityPlaces.Named(CityPlaces.Garage);
            Vector3 front = b.World(new Vector3(b.door, 0f, 6f));
            car.saved.x = front.x;
            car.saved.y = front.y;
            car.saved.z = front.z;
            car.saved.damage[3] = 40;
            car.saved.damage[4] = 40;
            rig.desk = DeskKind.Garage;
            string key = "carjobs:0." + car.saved.id;
            long one = all.JobPrice(null, car, "h3", 0);
            Check(one == CompanyRules.Part(60 * 17, 150f) + 500 && one > all.JobPrice(c, car, "h3", 0), "the town is dearer than a new garage: " + one);
            long bank = wallet.GetBank(Wallets.PlayerAccount(Cor));
            long callOut = rig.life.config.cars.garage_callout_cents;
            string paid = rig.Choose(Cor, key, "Repair everything");
            Check(wallet.GetBank(Wallets.PlayerAccount(Cor)) == bank - 2 * one - callOut && car.saved.damage[3] == 40, "paid with one call-out, and it takes a while: " + paid);
            rig.Pass(50f);
            Check(car.saved.damage[3] == 100 && car.saved.damage[4] == 40, "after the first " + rig.life.config.garage.town_job_seconds + " seconds one thing is done");
            rig.Pass(50f);
            Check(car.saved.damage[4] == 100 && wallet.GetBank(CompanyWorld.Escrow) == 0 && all.MoneyInJobs() == 0, "then the other, and the money has left");
            rig.life.BeginDuty(rig.life.Player(Bob), c.Duty, 0);
            car.saved.damage[3] = 40;
            Check(rig.Read(Cor, key).Contains("only helps when nobody else does") && all.OrderJob(rig.life.Player(Cor), null, car, "h3", 0, one + callOut).Contains(c.name), "with a mechanic at work the town does nothing");
            rig.life.TownRules.Set("Tester", CompanyWorld.TownGarageRule, "1");
            Check(all.TownGarageWorks && all.OrderJob(rig.life.Player(Cor), null, car, "h3", 0, one + callOut).StartsWith("Paid"), "unless the council decides otherwise");
        }

        /// <summary>New tyres for money: at a garage of a player, where a mechanic uses two from the storage, and at the garage of the town.</summary>
        private static void GarageTyres()
        {
            LifeRig rig = OpenGarage(out TestWalletService wallet, out Company c, out VehicleEntry car);
            CompanyWorld all = rig.life.Companies;
            string cor = Wallets.PlayerAccount(Cor);
            rig.life.BeginDuty(rig.life.Player(Bob), c.Duty, 0);
            string key = "carjobs:" + c.id + "." + car.saved.id;
            Check(rig.Read(Cor, key).Contains("front 100 % (good)") && all.OrderJob(rig.life.Player(Cor), c, car, "w0", 0, 1).Contains("still good"), "new tyres are shown and not sold again");
            car.saved.tyreFront = 80f;
            car.saved.tyreRear = 20f;
            string page = rig.Read(Cor, key);
            Check(page.Contains("Nothing is broken") && page.Contains("rear 20 % (worn)") && page.Contains("Fit new front tyres") && page.Contains("Fit new rear tyres"), "worn tyres are a choice and no damage: " + page.Replace("\n", " / "));
            long rear = all.JobPrice(c, car, "w1", 0);
            long sum = MoneyOfAll(wallet, c);
            long bank = wallet.GetBank(cor);
            rig.Choose(Cor, key, "Fit new rear tyres");
            Check(rear > 1000 && wallet.GetBank(cor) == bank - rear && all.MoneyInJobs() == rear && car.saved.tyreRear == 20f, "paid " + rear + ", and the money waits for the mechanic");
            Check(!rig.Read(Cor, key).Contains("Fit new rear tyres"), "nobody pays twice for the same pair");
            LifeDatabase.Same("garage tyres", rig);
            string work = "carwork:" + c.id + "." + car.saved.id;
            StandBy(rig, Bob, car, "w1");
            Check(rig.Choose(Bob, work, "Fit: new rear tyres").Contains("tyre"), "without tyres in the storage nothing happens");
            Parts(c, rig, "tyre", 3);
            rig.Choose(Bob, work, "Fit: new rear tyres");
            string good = Press(rig, Bob, work, true);
            Check(good.Contains("Done") && car.saved.tyreRear == 100f && car.saved.tyreFront == 80f && all.InCrates(c, "tyre") == 1 && all.MoneyInJobs() == 0 && MoneyOfAll(wallet, c) == sum, "the mechanic used two tyres, and no cent appeared or went: " + good);

            LifeRig next = OpenGarage(out TestWalletService purse, out _, out VehicleEntry old);
            IslandBuilding b = CityPlaces.Named(CityPlaces.Garage);
            Vector3 front = b.World(new Vector3(b.door, 0f, 6f));
            old.saved.x = front.x;
            old.saved.y = front.y;
            old.saved.z = front.z;
            old.saved.tyreFront = 3f;
            next.desk = DeskKind.Garage;
            bank = purse.GetBank(cor);
            long price = next.life.Companies.JobPrice(null, old, "w0", 0) + next.life.config.cars.garage_callout_cents;
            next.Choose(Cor, "carjobs:0." + old.saved.id, "Fit new front tyres");
            next.Pass(50f);
            Check(old.saved.tyreFront == 100f && purse.GetBank(cor) == bank - price && price > rear, "the garage of the town does it too, dearer: " + price);
        }

        private static void Towing()
        {
            LifeRig rig = OpenGarage(out TestWalletService wallet, out Company c, out VehicleEntry car);
            CompanyWorld all = rig.life.Companies;
            LifePlayer cor = rig.life.Player(Cor);
            string bank = Wallets.PlayerAccount(Cor);
            long start = wallet.GetBank(bank);
            car.saved.x = 100f;
            car.saved.z = -60f;
            car.saved.engineBroken = true;
            GarageRules g = rig.life.config.garage;
            Check(rig.Read(Cor, "towcar:" + car.saved.id).Contains("Garage of the town"), "without a mechanic it goes to the garage of the town");
            string asked = rig.Choose(Cor, "towcar:" + car.saved.id, "Garage of the town");
            Check(wallet.GetBank(bank) == start - g.town_tow_cents && all.MoneyInJobs() == g.town_tow_cents, "the tow service is paid first: " + asked);
            Check(all.OrderTow(cor, car, 0, 0, g.town_tow_cents).Contains("already"), "once");
            rig.Pass(g.town_tow_seconds + 2f);
            Check(wallet.GetBank(CompanyWorld.Escrow) == 0 && ShopFloor.Away(CityPlaces.Named(CityPlaces.Garage), new Vector3(car.saved.x, car.saved.y, car.saved.z)) <= g.reach_metres, "then it stands at the garage of the town: " + car.saved.x + ", " + car.saved.z);

            car.saved.x = 100f;
            car.saved.z = -60f;
            rig.life.BeginDuty(rig.life.Player(Bob), c.Duty, 0);
            Check(!all.CanFetch(c) && rig.Read(Cor, "towcar:" + car.saved.id).Contains("The tow service of the town brings it"), "a garage without a van has the town fetch it");
            WorkVehiclePrice van = System.Array.Find(rig.life.config.company.vehicles, v => v.model == "lindro_vrachter");
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "10000" });
            all.TakeVehicle(rig.life.Player(Ann), c, van.model, false, van.buy_cents, out VehicleEntry truck);
            Check(truck != null && all.CanFetch(c), "with a van it fetches cars itself");
            start = wallet.GetBank(bank);
            rig.Choose(Cor, "towcar:" + car.saved.id, "Garage Ann");
            Check(wallet.GetBank(bank) == start - g.tow_cents, "for its own price");
            string job = rig.Choose(Bob, "cogarage:" + c.id, "Fetch ");
            TaskView view = new TaskView();
            all.TowTask(rig.life.Player(Bob), view);
            Check(view.marker && view.spot == CompanyWorld.TowSpot && view.prompt.Contains("Hang"), "the mechanic sees where the car is: " + job + " / " + view.text);
            Check(all.UseTow(rig.life.Player(Bob)).Contains("Walk up"), "from far away nothing happens");
            CarTow t = new List<CarTow>(all.AllTows)[0];
            Check(all.Delivered(rig.life.Player(Bob), t, car, c).Contains("Bring it") && wallet.GetBank(CompanyWorld.Escrow) == g.tow_cents, "no money before it is at the garage");
            IslandBuilding b = ShopFloor.Of(Shop);
            Vector3 front = b.World(new Vector3(b.door, 0f, 8f));
            car.saved.x = front.x;
            car.saved.z = front.z;
            long account = wallet.GetBank(c.Account);
            string done = all.Delivered(rig.life.Player(Bob), t, car, c);
            Check(wallet.GetBank(c.Account) == account + g.tow_cents - CompanyRules.Part(g.tow_cents, rig.life.config.company.tax_percent) && all.MoneyInJobs() == 0, "at the garage it is paid: " + done);

            car.saved.x = 100f;
            car.saved.z = -60f;
            rig.Choose(Cor, "towcar:" + car.saved.id, "Garage Ann");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.MoneyInJobs() == g.tow_cents, "a tow that was paid is still there after a restart");
            rig.now = rig.now.AddMinutes(g.tow_wait_minutes + 1f);
            rig.Pass(2f);
            rig.Pass(g.town_tow_seconds + 2f);
            Check(all.MoneyInJobs() == 0 && ShopFloor.Away(b, new Vector3(car.saved.x, car.saved.y, car.saved.z)) <= g.reach_metres, "when nobody comes the town brings it for the same money");
            car.saved.x = 100f;
            car.saved.z = -60f;
            start = wallet.GetBank(bank);
            rig.Choose(Cor, "towcar:" + car.saved.id, "Garage Ann");
            rig.Choose(Cor, "towcar:" + car.saved.id, "Cancel");
            Check(wallet.GetBank(bank) == start, "cancelled: the money is back");
            rig.Choose(Cor, "towcar:" + car.saved.id, "Garage Ann");
            all.CarGone(car.saved.id);
            Check(wallet.GetBank(bank) == start && all.MoneyInJobs() == 0, "and also when the car is gone");
            LifeDatabase.Same("towing", rig);
        }

        private static void TuningFines()
        {
            LifeRig rig = OpenGarage(out _, out _, out VehicleEntry car);
            LifeWorld life = rig.life;
            Check(life.IsIllegal(TuningPart.Exhaust, CarTuning.ExhaustLoud) && !life.IsIllegal(TuningPart.Exhaust, CarTuning.ExhaustSport) && life.IsIllegal(TuningPart.Windows, CarTuning.WindowsDark) && !life.IsIllegal(TuningPart.Windows, CarTuning.WindowsLight),
                "loud exhausts and dark windows are not allowed at the start");
            Check(life.config.Offence("loud_exhaust")?.cents == 9000 && life.config.Offence("dark_windows")?.cents == 7500, "there is a fine for both");
            life.Cars.Cars().SetTuning(car, TuningPart.Exhaust, CarTuning.ExhaustLoud);
            LifePlayer ann = life.Player(Ann);
            rig.places[Ann] = new Vector3(car.saved.x + 500f, 0f, car.saved.z);
            Check(life.FineTuning(ann, car, "part 4 loud_exhaust").Contains("Go to the car"), "not from the other side of the city");
            rig.places[Ann] = new Vector3(car.saved.x + 5f, 0f, car.saved.z);
            string fined = life.FineTuning(ann, car, "part 4 loud_exhaust");
            Check(life.OpenFines(3).Count == 1 && life.OpenFines(3)[0].cents == 9000, "the officer writes the fine: " + fined);
            Check(life.FineTuning(ann, car, "part 4 loud_exhaust").Contains("less than an hour") && life.FineTuning(ann, car, "part 5 dark_windows").Contains("allowed") && life.OpenFines(3).Count == 1, "once an hour, and only for what is on the car");
            life.TownRules.Set("Council", LifeWorld.LoudExhaustRule, "1");
            Check(!life.IsIllegal(TuningPart.Exhaust, CarTuning.ExhaustLoud) && life.FineTuning(ann, car, "part 4 loud_exhaust").Contains("allowed"), "the council can allow it");
        }

        /// <summary>The sums of the tow bar: the car follows, never closer than the bar, and turns with a corner.</summary>
        private static void Bar()
        {
            Vector3 truck = Vector3.zero;
            float yaw = 0f;
            Vector3 car = TowBar.Hitch(truck, 0f, 5.4f) - Vector3.forward * 2.2f;
            float carYaw = 0f;
            float nearest = float.MaxValue;
            float jump = 0f;
            for (int i = 0; i < 600; i++)
            {
                yaw += i > 200 && i < 380 ? 0.5f : 0f;
                truck += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.15f;
                Vector3 before = car;
                TowBar.Follow(TowBar.Hitch(truck, yaw, 5.4f), car, carYaw, 4.4f, out car, out carYaw);
                nearest = Mathf.Min(nearest, (car - truck).magnitude);
                jump = Mathf.Max(jump, (car - before).magnitude);
            }
            Check(Mathf.Abs(Mathf.DeltaAngle(carYaw, yaw)) < 2f && nearest > 4.5f && jump < 0.25f, "a car on the bar comes round the corner without jumps: " + nearest.ToString("0.0") + " m, " + jump.ToString("0.00") + " m a step");
        }
    }
}
