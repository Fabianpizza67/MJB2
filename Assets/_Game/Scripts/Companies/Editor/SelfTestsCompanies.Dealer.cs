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
    /// <summary>Car dealers of players: ordering, showing, selling, buying, test drives, stopping, and that no cent or car appears or goes.</summary>
    public static partial class SelfTestsCompanies
    {
        /// <summary>The suite of its own.</summary>
        public static void RunDealer()
        {
            DealerOrders();
            DealerPlaces();
            DealerSales();
            DealerBuys();
            DealerTestDrives();
            DealerStops();
            NoMoneyFromDealing();
        }

        private static LifeRig OpenDealer(out TestWalletService wallet, out Company c, long money = 3000000)
        {
            wallet = LifeRig.Money(money, money);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            CompanyWorld all = rig.life.Companies;
            all.Hour = () => 12f;
            all.Watched = b => false;
            string no = all.Found(rig.life.Player(Ann), "Autos Ann", out c, CompanyTypes.Dealer) ?? all.Rent(rig.life.Player(Ann), c, Shop);
            Check(no == null && c.Can(Ability.SellsCars), "a dealer is there: " + no);
            Enter(rig, c, FittingKind.Shelf, Ann, Bob, Cor);
            all.SetOpen(rig.life.Player(Ann), c, true);
            Hire(rig, c, Bob, "Bob");
            VehicleService cars = new VehicleService(null, new SavedVehicles());
            rig.life.Cars.Cars = () => cars;
            rig.life.Cars.InUse = v => false;
            rig.life.Cars.CarAt = v => new Vector3(v.saved.x, v.saved.y, v.saved.z);
            all.SitsIn = (who, car) => true;
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "50000" });
            return rig;
        }

        /// <summary>A new car for the company, already brought. Shown for a price.</summary>
        private static VehicleEntry Stocked(LifeRig rig, Company c, string model, long price, out DealerCar d)
        {
            CompanyWorld all = rig.life.Companies;
            string answer = all.OrderCar(rig.life.Player(Ann), c, model, 1, all.OrderPrice(model));
            List<DealerCar> before = all.StockOf(c);
            rig.now = rig.now.AddMinutes(rig.life.config.dealers.order_minutes + 0.1f);
            rig.Pass(3f);
            d = all.StockOf(c).Find(x => !before.Contains(x));
            Check(d != null, "the car came: " + answer);
            d.price = price;
            d.shown = true;
            d.testDrive = true;
            return rig.life.Cars.Cars().FindId(d.car);
        }

        private static void Beside(LifeRig rig, ulong who, VehicleEntry car)
        {
            rig.places[who] = new Vector3(car.saved.x + 1.5f, car.saved.y, car.saved.z);
        }

        private static void DealerOrders()
        {
            LifeRig rig = OpenDealer(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            long town = rig.life.config.cars.PriceOf("lindro_sedan");
            long price = all.OrderPrice("lindro_sedan");
            Check(price == CompanyRules.Part(town, 85f) && price < town, "the harbour is cheaper than the town: " + price);
            long account = wallet.GetBank(c.Account);
            Check(all.OrderCar(rig.life.Player(Cor), c, "lindro_sedan", 0, price).Contains("cannot") && all.OrderCar(rig.life.Player(Ann), c, "lindro_sedan", 0, price - 1).Contains("changed")
                && all.OrderCar(rig.life.Player(Ann), c, "no_car", 0, 0).Contains("does not have") && wallet.GetBank(c.Account) == account, "not by everybody, not for another price, not something else");
            string yes = rig.Choose(Bob, "codealermodel:" + c.id + ".lindro_sedan", "Order it in");
            Check(wallet.GetBank(c.Account) == account - price && all.OrdersOf(c).Count == 1 && all.StockOf(c).Count == 0, "a salesperson orders with the money of the company: " + yes);
            LifeDatabase.Same("dealer order", rig);
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.OrdersOf(next.life.Companies.Find(c.id)).Count == 1, "the order is still there after a restart");
            rig.now = rig.now.AddMinutes(rig.life.config.dealers.order_minutes + 0.1f);
            rig.Pass(5f);
            Check(all.OrdersOf(c).Count == 0 && all.StockOf(c).Count == 1, "then it stands at the building, once");
            DealerCar d = all.StockOf(c)[0];
            VehicleEntry car = rig.life.Cars.Cars().FindId(d.car);
            Check(car.saved.ownerAccountId == 0 && rig.life.Cars.IsBought(car) && d.cost == price && !d.shown && ShopFloor.Away(ShopFloor.Of(Shop), d.at) <= rig.life.config.dealers.reach_metres, "it belongs to the company, with papers, not for sale yet");
            Check(all.VehicleKey(1, car) == true && all.VehicleKey(2, car) == true && all.VehicleKey(3, car) == false, "the people who sell have the key, others do not");
            Check(all.SetShown(c, d, true).Contains("price first") && all.SetCarPrice(d, "abc").Contains("Type") && all.SetCarPrice(d, "12345.67").Contains("12") && d.price == 1234567, "any price, but there has to be one");
            rig.life.config.dealers.most_cars = 1;
            Check(all.OrderCar(rig.life.Player(Ann), c, "lindro_sedan", 0, price).Contains("can have 1"), "not more cars than allowed");
            LifeDatabase.Same("dealer car", rig);
        }

        private static void DealerPlaces()
        {
            LifeRig rig = OpenDealer(out _, out Company c);
            CompanyWorld all = rig.life.Companies;
            VehicleEntry one = Stocked(rig, c, "zeppa_uno", 100000, out DealerCar a);
            VehicleEntry two = Stocked(rig, c, "lindro_sedan", 500000, out DealerCar b);
            Check(!CompanyWorld.Touch(a.at, a.yaw, b.at, b.yaw), "cars from the harbour do not stand in each other");
            Check(CompanyWorld.Touch(Vector3.zero, 0f, new Vector3(1.5f, 0f, 0f), 0f) && !CompanyWorld.Touch(Vector3.zero, 0f, new Vector3(2.2f, 0f, 0f), 0f) && CompanyWorld.Touch(Vector3.zero, 0f, new Vector3(2.2f, 0f, 0f), 90f)
                && !CompanyWorld.Touch(Vector3.zero, 0f, new Vector3(0f, 0f, 4.6f), 0f), "side by side is fine, through each other is not");
            Check(all.PlaceCar(c, b, a.at, a.yaw).Contains("another car") && all.PlaceCar(c, b, a.at + new Vector3(400f, 0f, 0f), 0f).Contains("too far"), "not in another car and not far away");
            float before = b.yaw;
            rig.Choose(Ann, "codealercar:" + c.id + "." + b.car, "Turn it right");
            Check(Mathf.Abs(Mathf.DeltaAngle(before + 15f, b.yaw)) < 0.1f && Mathf.Abs(Mathf.DeltaAngle(two.saved.yaw, b.yaw)) < 0.1f, "it turns as they like: " + before + " to " + b.yaw);
            Vector3 place = a.at;
            one.saved.x += 3f;
            rig.Pass(3f);
            Check(Mathf.Abs(one.saved.x - place.x) < 0.1f, "a car that was pushed goes back to its place");
            rig.life.Cars.InUse = v => v == one;
            rig.Pass(3f);
            rig.life.Cars.InUse = v => false;
            one.saved.x += 1f;
            rig.Pass(3f);
            Check(Mathf.Abs(a.at.x - place.x - 1f) < 0.1f, "one that the dealer drove stays where they left it");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(Mathf.Abs(next.life.Companies.DealerCarOf(b.car).yaw - b.yaw) < 0.1f && Mathf.Abs(next.life.Companies.DealerCarOf(a.car).at.x - a.at.x) < 0.1f, "the places are still there after a restart");
        }

        private static void DealerSales()
        {
            LifeRig rig = OpenDealer(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            string cor = Wallets.PlayerAccount(Cor);
            VehicleEntry car = Stocked(rig, c, "lindro_sedan", 700000, out DealerCar d);
            LifePlayer buyer = rig.life.Player(Cor);
            Beside(rig, Cor, car);
            string key = "dealercar:" + d.car;
            Check(all.InsteadOfSeat(Cor, car) == string.Empty && all.InsteadOfSeat(Bob, car) == string.Empty, "F at the car opens its page");
            string page = rig.Read(Cor, key);
            Check(page.Contains("Sold by Autos Ann") && page.Contains("Buy it for"), "with the price and the seller: " + page.Replace("\n", " / "));
            long fee = rig.life.config.cars.registration_cents;
            all.SetOpen(rig.life.Player(Ann), c, false);
            Check(all.BuyFromDealer(buyer, c, d, car, 700000, fee).Contains("closed") && car.saved.ownerAccountId == 0, "not when the company is closed");
            all.SetOpen(rig.life.Player(Ann), c, true);
            Check(all.BuyFromDealer(buyer, c, d, car, 600000, fee).Contains("changed") && car.saved.ownerAccountId == 0, "not for another price");
            long sum = MoneyOfAll(wallet, c) + wallet.GetCash(cor);
            long bank = wallet.GetBank(cor);
            long account = wallet.GetBank(c.Account);
            string yes = rig.Choose(Cor, key, "Buy it for");
            long cardFee = Money.CardFee(700000);
            Check(car.saved.ownerAccountId == 3 && wallet.GetBank(cor) == bank - 700000 - fee && rig.life.Cars.Cars().HasKey(3, d.car) && !rig.life.Cars.Cars().HasKey(2, d.car), "bought: the money, the owner and the key: " + yes);
            Check(wallet.GetBank(c.Account) == account + 700000 - cardFee - CompanyRules.Part(700000, rig.life.config.company.tax_percent) && MoneyOfAll(wallet, c) + wallet.GetCash(cor) + cardFee == sum, "the company has the price less tax and card fee, and nothing appeared or went: " + (wallet.GetBank(c.Account) - account) + ", " + (MoneyOfAll(wallet, c) + wallet.GetCash(cor) + cardFee - sum) + ", fee " + cardFee);
            Check(all.DealerCarOf(d.car) == null && all.BuyFromDealer(rig.life.Player(Ann), c, d, car, 700000, fee).Contains("sold"), "sold once");
            Check(rig.life.Cars.ValueOf(car) == rig.life.config.cars.PriceOf("lindro_sedan"), "it is worth what the town asks, not what was paid");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.DealerCarOf(d.car) == null && next.life.Cars.IsBought(car), "also after a restart it is of one owner");
            LifeDatabase.Same("dealer sale", rig);

            VehicleEntry dear = Stocked(rig, c, "zeppa_uno", 99000000, out DealerCar e);
            Beside(rig, Cor, dear);
            Check(!all.BuyFromDealer(buyer, c, e, dear, 99000000, fee).Contains("yours") && dear.saved.ownerAccountId == 0 && all.DealerCarOf(e.car) == e, "without the money there is no car");
        }

        private static void DealerBuys()
        {
            LifeRig rig = OpenDealer(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            CarWorld cars = rig.life.Cars;
            LifePlayer cor = rig.life.Player(Cor);
            cars.Buy(cor, "lindro_sedan", false, 1, rig.life.config.cars.PriceOf("lindro_sedan"), out VehicleEntry car);
            Check(all.OfferCar(cor, c, car.saved.id, "3000").Contains("not near"), "the car has to be there");
            Vector3 front = ShopFloor.Of(Shop).World(new Vector3(ShopFloor.Of(Shop).door, 0f, 8f));
            car.saved.x = front.x;
            car.saved.y = front.y;
            car.saved.z = front.z;
            Check(all.OfferCar(rig.life.Player(Ann), c, car.saved.id, "3000").Contains("not your car"), "and it has to be theirs");
            string asked = rig.Choose(Cor, "dealersell:" + c.id + "." + car.saved.id, "Ask this price", "3000");
            long account = wallet.GetBank(c.Account);
            long bank = wallet.GetBank(Wallets.PlayerAccount(Cor));
            Check(rig.Read(Bob, "codealer:" + c.id).Contains("Cor") && car.saved.ownerAccountId == 3 && wallet.GetBank(c.Account) == account, "asking changes nothing yet: " + asked);
            all.OfferCar(cor, c, car.saved.id, "3500");
            Check(all.TakeOffer(rig.life.Player(Bob), c, car.saved.id, 300000).Contains("changed"), "the price that was seen has to be the price");
            long fee = rig.life.config.cars.transfer_cents;
            string done = rig.Choose(Bob, "codealer:" + c.id, "Buy ");
            Check(car.saved.ownerAccountId == 0 && wallet.GetBank(c.Account) == account - 350000 - fee && wallet.GetBank(Wallets.PlayerAccount(Cor)) == bank + 350000 && !cars.Cars().HasKey(3, car.saved.id), "bought: money and key changed hands: " + done);
            DealerCar d = all.DealerCarOf(car.saved.id);
            Check(d != null && d.used && d.cost == 350000 && cars.IsBought(car) && all.TakeOffer(rig.life.Player(Bob), c, car.saved.id, 350000).Contains("gone"), "once, and it keeps its papers");
            rig.now = rig.now.AddDays(10d);
            long worth = cars.ValueOf(car);
            d.price = 380000;
            d.shown = true;
            Beside(rig, Bob, car);
            string sold = all.BuyFromDealer(rig.life.Player(Bob), c, d, car, 380000, fee);
            Check(car.saved.ownerAccountId == 2 && cars.ValueOf(car) == worth, "a used car keeps its age: " + sold);
            all.OfferCar(rig.life.Player(Bob), c, car.saved.id, "100");
            rig.now = rig.now.AddMinutes(20d);
            rig.Pass(3f);
            Check(all.TakeOffer(rig.life.Player(Ann), c, car.saved.id, 10000).Contains("gone"), "an offer ends by itself");
            LifeDatabase.Same("dealer buys", rig);
        }

        private static void DealerTestDrives()
        {
            LifeRig rig = OpenDealer(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            string cor = Wallets.PlayerAccount(Cor);
            LifePlayer driver = rig.life.Player(Cor);
            VehicleEntry car = Stocked(rig, c, "lindro_sedan", 700000, out DealerCar d);
            Beside(rig, Cor, car);
            long start = wallet.GetBank(cor);
            long deposit = rig.life.config.dealers.test_deposit_cents;
            Check(all.StartTestDrive(driver, c, d, car).Contains("licence") && wallet.GetBank(cor) == start, "a driving licence is needed");
            rig.life.Admin("Tester", "givelicence", new List<string> { "Cor" });
            d.testDrive = false;
            Check(!rig.Read(Cor, "dealercar:" + d.car).Contains("Test drive") && all.StartTestDrive(driver, c, d, car).Contains("does not allow"), "only when the dealer allows it");
            d.testDrive = true;
            string go = rig.Choose(Cor, "dealercar:" + d.car, "Test drive");
            Check(wallet.GetBank(cor) == start - deposit && all.VehicleKey(3, car) == true && all.VehicleKey(1, car) == false && all.InsteadOfSeat(Cor, car) == null, "the driver has the key and paid a deposit: " + go);
            Check(all.BuyFromDealer(rig.life.Player(Bob), c, d, car, 700000, rig.life.config.cars.registration_cents).Contains("test drive"), "nobody buys it meanwhile");
            TaskView view = new TaskView();
            all.TestDriveTask(driver, view);
            Check(view.marker && view.text.Contains("Test drive"), "the driver sees the time and the way back");
            Vector3 place = d.at;
            car.saved.x += 300f;
            car.saved.damage[1] = 50;
            rig.Pass(rig.life.config.dealers.test_minutes * 60f + 2f);
            long broke = rig.life.Cars.Cars().RepairCost(car);
            Check(Mathf.Abs(car.saved.x - place.x) < 0.1f && all.TestDriveOf(3) == null && broke > 0 && wallet.GetBank(cor) == start - System.Math.Min(deposit, broke) && all.VehicleKey(3, car) == false, "after the time the car is back, and what broke is paid from the deposit");
            Check(all.DealerCarOf(d.car) == d && car.saved.ownerAccountId == 0, "the company still has it");

            start = wallet.GetBank(cor);
            all.StartTestDrive(driver, c, d, car);
            car.saved.x += 200f;
            all.SitsIn = (who, x) => false;
            rig.Pass(rig.life.config.dealers.test_out_seconds + 2f);
            Check(Mathf.Abs(car.saved.x - place.x) < 0.1f && wallet.GetBank(cor) == start, "somebody who walks away loses the car, not the deposit");
            all.SitsIn = (who, x) => true;
            all.StartTestDrive(driver, c, d, car);
            car.saved.x += rig.life.config.dealers.test_metres + 50f;
            rig.Pass(2f);
            Check(Mathf.Abs(car.saved.x - place.x) < 0.1f && all.TestDriveOf(3) == null, "too far: the car is back");
            all.StartTestDrive(driver, c, d, car);
            LifeDatabase.Same("test drive", rig);
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            next.life.Cars.Cars = rig.life.Cars.Cars;
            next.life.Cars.CarAt = rig.life.Cars.CarAt;
            TestWalletService w = wallet;
            next.life.OpenWallet = (account, cash, bank) => w.Open(account, cash, bank);
            next.life.Cars.InUse = v => false;
            car.saved.x += 100f;
            Check(wallet.GetBank(cor) == start - deposit, "the deposit is still away");
            next.Pass(2f);
            string later = next.life.OpenAccount(3);
            Check(wallet.GetBank(later) == (later == cor ? start : deposit) && next.life.Companies.TestDriveOf(3) == null && Mathf.Abs(car.saved.x - place.x) < 0.1f, "after a crash of the server the deposit and the car are back: " + wallet.GetBank(later) + " on " + later + ", " + (next.life.Companies.TestDriveOf(3) != null) + ", " + (car.saved.x - place.x));
            wallet.TryTransfer(later, MoneyKind.Bank, CompanyWorld.Escrow, MoneyKind.Bank, deposit, "the first world has its own deposit");
            rig.life.Leave(Cor);
            Check(all.TestDriveOf(3) == null && wallet.GetBank(cor) == start && wallet.GetBank(CompanyWorld.Escrow) == 0, "somebody who leaves the game has the deposit back, once");
        }

        private static void DealerStops()
        {
            LifeRig rig = OpenDealer(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            VehicleEntry car = Stocked(rig, c, "lindro_sedan", 700000, out DealerCar d);
            rig.life.Admin("Tester", "givelicence", new List<string> { "Cor" });
            Beside(rig, Cor, car);
            long cor = wallet.GetBank(Wallets.PlayerAccount(Cor));
            all.StartTestDrive(rig.life.Player(Cor), c, d, car);
            long paid = all.OrderPrice("zeppa_uno");
            all.OrderCar(rig.life.Player(Ann), c, "zeppa_uno", 0, paid);
            long account = wallet.GetBank(c.Account);
            long ann = wallet.GetBank(Wallets.PlayerAccount(Ann));
            long back = all.StopPrice(d);
            Check(back > 0 && back < d.cost, "the harbour gives less than was paid: " + back + " of " + d.cost);
            all.Remove(c, "Tester");
            Check(wallet.GetBank(Wallets.PlayerAccount(Cor)) == cor && rig.life.Cars.Cars().FindId(d.car) == null && all.DealerCarOf(d.car) == null, "the test drive is over, the car is gone");
            Check(wallet.GetBank(Wallets.PlayerAccount(Ann)) == ann + account + paid + back && wallet.GetBank(c.Account) == 0, "the owner has the order and the low price for the car");
            LifeDatabase.Same("dealer stops", rig);
        }

        /// <summary>Whatever somebody does with a dealer company and the dealers of the town, there is never more money at the end.</summary>
        private static void NoMoneyFromDealing()
        {
            LifeConfig real = new LifeConfig();
            real.Limit();
            DealerRules rules = real.dealers;
            Check(rules.order_percent > real.cars.trade_in_percent && rules.stop_percent < rules.order_percent, "the harbour asks more than anybody of the town gives");
            real.cars.trade_in_percent = 90f;
            real.dealers.order_percent = 50f;
            real.dealers.stop_percent = 80f;
            real.Limit();
            Check(real.dealers.order_percent >= real.cars.trade_in_percent && real.dealers.stop_percent < real.dealers.order_percent, "also when somebody changes the file: " + real.dealers.order_percent + ", " + real.dealers.stop_percent);
            LifeRig rig = OpenDealer(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "100000" });
            foreach (CarPrice p in rig.life.config.cars.models)
            {
                VehicleEntry car = Stocked(rig, c, p.model, 100, out DealerCar d);
                Beside(rig, Cor, car);
                all.BuyFromDealer(rig.life.Player(Cor), c, d, car, 100, rig.life.config.cars.registration_cents);
                Check(car.saved.ownerAccountId == 3 && rig.life.Cars.TradeIn(car) < d.cost, p.model + " brings less at the dealer of the town than it cost: " + rig.life.Cars.TradeIn(car) + " of " + d.cost);
                rig.life.Cars.Cars().Remove(car);
            }
        }
    }
}
