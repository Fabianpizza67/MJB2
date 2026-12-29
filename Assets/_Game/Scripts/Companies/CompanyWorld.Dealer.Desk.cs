using System;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>The pages of the people who sell cars: the stock, ordering, and one car with its price, its place and its test drives.</summary>
    public sealed partial class CompanyWorld
    {
        private void AddDealerMenus()
        {
            life.AddMenu("codealer", ForSellers, DealerStockPage, DealerStockAct);
            life.AddMenu("codealerorder", ForSellers, OrderListPage, OrderListAct);
            life.AddMenu("codealermodel", ForSellers, OrderModelPage, OrderModelAct);
            life.AddMenu("codealercar", ForSellers, DealerCarPage, DealerCarAct);
            life.AddMenu("dealercar", AtDealerCar, ForSalePage, ForSaleAct);
            life.AddMenu("dealersell", AtDealerDoor, SellMinePage, SellMineAct);
        }

        private string ForSellers(LifePlayer player, string arg)
        {
            Company c = FromArg(arg.Split('.')[0]);
            return c == null || !c.Can(Ability.SellsCars) || !c.May(player.owner, Rights.SellCars) ? "That is not your company." : null;
        }

        private static string Condition(VehicleEntry car)
        {
            int missing = 0;
            for (int i = 0; car.saved.damage != null && i < car.saved.damage.Length; i++)
            {
                missing += 100 - car.saved.damage[i];
            }
            return car.saved.engineBroken ? "The engine is broken." : missing == 0 ? "Nothing is broken." : missing < 60 ? "A few scratches." : "It needs repairs.";
        }

        // ---------------------------------------------------------------- the stock

        private MenuPage DealerStockPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Cars of " + c.name, text = "In the account: " + Money.Format(Funds(c)) + ". Cars: " + CarsAndOrders(c) + " of " + Dealing.most_cars + "." };
            foreach (DealerCar d in StockOf(c))
            {
                VehicleEntry car = CarService?.FindId(d.car);
                if (car != null)
                {
                    page.Button(About(car) + ": " + (testDrives.ContainsKey(d.car) ? "test drive now" : d.shown ? "for sale, " + Money.Format(d.price) : "not for sale yet"), "car " + d.car);
                }
            }
            foreach (DealerOrder o in OrdersOf(c))
            {
                page.Line("On its way: " + VehicleConfigStore.Current.Model(VehicleConfigStore.Current.ModelIndex(o.model))?.FullName + ", " + VehiclePaints.Name(o.paint).ToLowerInvariant() + ", about "
                    + Math.Max(1, (int)Math.Ceiling((o.due - life.Now()).TotalMinutes)) + " minutes");
            }
            OfferRows(page, c);
            page.Button("Order a new car from the harbour", "order");
            return page.Button("Back", "back");
        }

        private string DealerStockAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            switch (act)
            {
                case "back": life.GoTo("company:" + c.id); return null;
                case "order": life.GoTo("codealerorder:" + c.id); return null;
            }
            if (act.StartsWith("car ", StringComparison.Ordinal))
            {
                life.GoTo("codealercar:" + c.id + "." + act.Substring(4));
                return null;
            }
            return OfferAct(player, c, act);
        }

        private MenuPage OrderListPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "New cars from the harbour" };
            page.text = "You pay " + Dealing.order_percent.ToString("0") + "% of what the dealer of the town asks. It comes in about " + Mathf.CeilToInt(Dealing.order_minutes) + " minutes. In the account: " + Money.Format(Funds(c)) + ".";
            CarPrice[] list = life.config.cars.models;
            for (int i = 0; i < list.Length; i++)
            {
                int index = VehicleConfigStore.Current.ModelIndex(list[i].model);
                if (index >= 0 && OrderPrice(list[i].model) > 0)
                {
                    page.Button(VehicleConfigStore.Current.Model(index).FullName + "   " + Money.Format(OrderPrice(list[i].model)) + "   (in the town " + Money.Format(list[i].cents) + ")", "model " + list[i].model);
                }
            }
            return page.Button("Back", "back");
        }

        private string OrderListAct(LifePlayer player, string arg, string act, string typed)
        {
            life.GoTo(act.StartsWith("model ", StringComparison.Ordinal) ? "codealermodel:" + arg + "." + act.Substring(6) : "codealer:" + arg);
            return null;
        }

        private MenuPage OrderModelPage(LifePlayer player, string arg)
        {
            int dot = arg.IndexOf('.');
            string model = dot > 0 ? arg.Substring(dot + 1) : string.Empty;
            int index = VehicleConfigStore.Current.ModelIndex(model);
            long price = index >= 0 ? OrderPrice(model) : 0;
            if (price <= 0)
            {
                return new MenuPage { title = "New car" }.Line("The harbour does not have that car.").Button("Back", "back");
            }
            MenuPage page = new MenuPage { title = VehicleConfigStore.Current.Model(index).FullName, text = Money.Format(price) + " from the account of the company. Choose a colour." };
            for (int i = 0; i < VehiclePaints.Count; i++)
            {
                page.Button("Order it in " + VehiclePaints.Name(i).ToLowerInvariant(), "order " + i + " " + price, true);
            }
            return page.Button("Back", "back");
        }

        private string OrderModelAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            int dot = arg.IndexOf('.');
            Company c = FromArg(arg.Split('.')[0]);
            if (parts.Length != 3 || parts[0] != "order" || dot < 0 || !IdOf(parts[1], out long paint) || !IdOf(parts[2], out long seen))
            {
                life.GoTo("codealerorder:" + c.id);
                return null;
            }
            string answer = OrderCar(player, c, arg.Substring(dot + 1), (int)Math.Min(paint, 1000), seen);
            life.GoTo("codealer:" + c.id);
            return answer;
        }

        // ---------------------------------------------------------------- one car

        private bool ReadDealerCar(string arg, out Company c, out DealerCar d, out VehicleEntry car)
        {
            string[] parts = arg.Split('.');
            c = FromArg(parts[0]);
            d = parts.Length > 1 && IdOf(parts[1], out long id) ? DealerCarOf(id) : null;
            car = d != null ? CarService?.FindId(d.car) : null;
            return c != null && car != null && d.company == c.id;
        }

        private MenuPage DealerCarPage(LifePlayer player, string arg)
        {
            if (!ReadDealerCar(arg, out Company c, out DealerCar d, out VehicleEntry car))
            {
                return new MenuPage { title = "Car" }.Line("The company does not have this car any more.").Button("Back", "back");
            }
            MenuPage page = new MenuPage { title = About(car), input = "Price in euros" };
            page.text = (d.used ? "Used. " : "New. ") + Condition(car) + " Paid: " + Money.Format(d.cost) + ". The town asks " + Money.Format(Math.Max(0, life.config.cars.PriceOf(car.saved.model))) + " for a new one, and this one is worth about "
                + Money.Format(life.Cars.ValueOf(car)) + ".";
            page.Button(d.price > 0 ? "Price: " + Money.Format(d.price) + ". Change it" : "Set the price", "typed price");
            page.Button(d.shown ? "For sale: yes" : "For sale: no", "show");
            page.Button(d.testDrive ? "Test drives: allowed" : "Test drives: not allowed", "test");
            page.Button("Put it in front of me", "here");
            page.Button("Turn it left", "turn -15").Button("Turn it right", "turn 15");
            page.Button("A bit forward", "move 0 1").Button("A bit back", "move 0 -1").Button("A bit to the left", "move -1 0").Button("A bit to the right", "move 1 0");
            if (testDrives.ContainsKey(d.car))
            {
                page.Button("End the test drive", "end", true);
            }
            if (Beside(player, car))
            {
                page.Button("Get in", "in");
            }
            return page.Button("Back", "back");
        }

        private bool Beside(LifePlayer player, VehicleEntry car)
        {
            Vector3? at = life.Where(player.client);
            Vector3 there = life.Cars.CarAt(car);
            return at.HasValue && new Vector2(at.Value.x - there.x, at.Value.z - there.z).magnitude <= BesideCar;
        }

        private string DealerCarAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "back" || !ReadDealerCar(arg, out Company c, out DealerCar d, out VehicleEntry car))
            {
                life.GoTo("codealer:" + arg.Split('.')[0]);
                return null;
            }
            string[] parts = act.Split(' ');
            switch (parts[0])
            {
                case "typed": return SetCarPrice(d, typed);
                case "show": return SetShown(c, d, !d.shown);
                case "test":
                    d.testDrive = !d.testDrive;
                    Keep(d);
                    return d.testDrive ? "Customers with a driving licence can try it now." : "Nobody can try it now.";
                case "end": return EndTestDrive(d.car, "the dealer ended the test drive", true) ? "The car is back." : null;
                case "in":
                    life.GoTo(string.Empty);
                    return Beside(player, car) ? CarService.TryEnter(car.net, player.client, 0, true) : "Walk up to the car first.";
                case "here": return PutBeforeMe(player, c, d);
                case "turn" when parts.Length == 2: return PlaceCar(c, d, d.at, d.yaw + (parts[1] == "15" ? 15f : -15f));
                case "move" when parts.Length == 3:
                    Vector3 step = new Vector3(parts[1] == "1" ? 0.5f : parts[1] == "-1" ? -0.5f : 0f, 0f, parts[2] == "1" ? 0.5f : parts[2] == "-1" ? -0.5f : 0f);
                    return PlaceCar(c, d, d.at + Quaternion.Euler(0f, d.yaw, 0f) * step, d.yaw);
                default: return null;
            }
        }

        private string PutBeforeMe(LifePlayer player, Company c, DealerCar d)
        {
            Vector3? at = life.Where(player.client);
            if (!at.HasValue)
            {
                return "Not now.";
            }
            float yaw = LooksTo(player.client);
            // Its side is towards whoever puts it down, with room to walk.
            return PlaceCar(c, d, at.Value + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 2.6f, yaw + 90f) ?? "There it stands. Turn or move it as you like.";
        }

        public string SetCarPrice(DealerCar d, string typed)
        {
            if (!Money.TryParseEuros(typed, out long cents) || cents <= 0 || cents > Dealing.most_price_cents)
            {
                return "Type a price in euros, at most " + Money.Format(Dealing.most_price_cents) + ".";
            }
            d.price = cents;
            Keep(d);
            return "The price is " + Money.Format(cents) + " now." + (d.shown ? string.Empty : " It is not for sale yet.");
        }

        public string SetShown(Company c, DealerCar d, bool shown)
        {
            if (shown && d.price <= 0)
            {
                return "Set a price first.";
            }
            d.shown = shown;
            Keep(d);
            return shown ? "It is for sale. Customers press F at the car while the company is open." : "It is not for sale now.";
        }
    }
}
