using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// Buying a car from a dealer company, and selling one to it. The money, the papers, the row of the company and the owner of the car are one stored change,
    /// so after a crash either all of it happened or nothing.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const double OfferMinutes = 15d;

        /// <summary>Somebody who wants to sell their car to a dealer. Only in memory: nothing has changed hands yet.</summary>
        private sealed class CarOffer
        {
            public long car;
            public long company;
            public long seller;
            public long cents;
            public DateTime until;
        }

        private readonly Dictionary<long, CarOffer> offers = new Dictionary<long, CarOffer>();
        private readonly List<long> oldOffers = new List<long>();

        // ---------------------------------------------------------------- F at a car

        /// <summary>F at a car: work for a mechanic, or the page of a car that is for sale. Null: they get in as always.</summary>
        public string InsteadOfSeat(ulong client, VehicleEntry car)
        {
            string work = WorkInstead(client, car);
            DealerCar d = work == null ? DealerCarOf(car.saved.id) : null;
            LifePlayer player = d != null ? life.Player(client) : null;
            Company c = player != null ? Find(d.company) : null;
            if (c == null || testDrives.ContainsKey(d.car))
            {
                return work;
            }
            if (c.May(player.owner, Rights.SellCars))
            {
                life.ShowPage(client, "codealercar:" + c.id + "." + d.car);
                return string.Empty;
            }
            if (!d.shown)
            {
                return "This car of " + c.name + " is not for sale.";
            }
            life.ShowPage(client, "dealercar:" + d.car);
            return string.Empty;
        }

        private DealerCar ForSale(string arg, out Company c, out VehicleEntry car)
        {
            DealerCar d = IdOf(arg, out long id) ? DealerCarOf(id) : null;
            c = d != null ? Find(d.company) : null;
            car = c != null ? CarService?.FindId(d.car) : null;
            return car != null ? d : null;
        }

        private string AtDealerCar(LifePlayer player, string arg)
        {
            DealerCar d = ForSale(arg, out Company c, out VehicleEntry car);
            return d == null || !d.shown ? "This car is not for sale any more." : !Beside(player, car) ? "Walk up to the car first." : life.Blocked(player.client);
        }

        /// <summary>Why a car of a dealer cannot be bought or tried now, or null.</summary>
        private string WhyNoSale(LifePlayer player, Company c, DealerCar d, VehicleEntry car)
        {
            return !d.shown || d.price <= 0 ? "This car is not for sale." : c.closed || c.frozen || c.premises == null || !IsOpen(c) ? c.name + " is closed now." : testDrives.ContainsKey(d.car) ? "Somebody makes a test drive with it."
                : life.Cars.InUse(car) ? "Somebody sits in it." : life.Cars.Theft.IsAway(d.car) || life.Cars.Theft.IsTaken(d.car) || life.IsStolen(d.car) ? "This car is not here." : null;
        }

        private long PapersFee(DealerCar d)
        {
            return d.used ? life.config.cars.transfer_cents : life.config.cars.registration_cents;
        }

        private MenuPage ForSalePage(LifePlayer player, string arg)
        {
            DealerCar d = ForSale(arg, out Company c, out VehicleEntry car);
            if (d == null)
            {
                return new MenuPage { title = "Car" }.Line("This car is not for sale any more.");
            }
            long total = d.price + PapersFee(d);
            MenuPage page = new MenuPage { title = About(car) + "   " + Money.Format(d.price) };
            page.text = "Sold by " + c.name + ". " + (d.used ? "Used. " : "New. ") + Condition(car) + " With papers and number plates in your name you pay " + Money.Format(total) + ".";
            string tuned = VehicleService.Describe(VehicleService.TuningOf(car));
            if (tuned.Length > 0)
            {
                page.Line("Extra: " + tuned + ".");
            }
            string illegal = IllegalOn(car);
            if (illegal.Length > 0)
            {
                page.Line("Not allowed on the road: " + illegal + ". The police can write a fine.");
            }
            string no = WhyNoSale(player, c, d, car);
            if (no != null)
            {
                return page.Line(no);
            }
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
            page.Button("Buy it for " + Money.Format(total), "buy " + d.price + " " + PapersFee(d), true);
            if (d.testDrive)
            {
                page.Button("Test drive of " + Dealing.test_minutes.ToString("0.#") + " minutes" + (Dealing.test_deposit_cents > 0 ? ", " + Money.Format(Dealing.test_deposit_cents) + " deposit" : string.Empty), "try", true);
            }
            return page;
        }

        private string IllegalOn(VehicleEntry car)
        {
            CarTuning tuning = VehicleService.TuningOf(car);
            string text = string.Empty;
            for (int i = 0; i < CarTuning.Parts; i++)
            {
                TuningPart part = (TuningPart)i;
                text += life.IsIllegal(part, tuning[part]) ? (text.Length > 0 ? ", " : string.Empty) + CarTuningRules.NameOf(part, tuning[part]).ToLowerInvariant() : string.Empty;
            }
            return text;
        }

        private string ForSaleAct(LifePlayer player, string arg, string act, string typed)
        {
            DealerCar d = ForSale(arg, out Company c, out VehicleEntry car);
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            if (d == null)
            {
                return "This car is not for sale any more.";
            }
            if (act == "try")
            {
                return StartTestDrive(player, c, d, car);
            }
            string[] parts = act.Split(' ');
            return parts.Length == 3 && parts[0] == "buy" && IdOf(parts[1], out long price) && IdOf(parts[2], out long fee) ? BuyFromDealer(player, c, d, car, price, fee) : null;
        }

        /// <summary>The sale. <paramref name="seen"/> and <paramref name="seenFee"/>: the amounts the customer saw.</summary>
        public string BuyFromDealer(LifePlayer player, Company c, DealerCar d, VehicleEntry car, long seen, long seenFee)
        {
            string no = DealerCarOf(d.car) != d ? "This car is sold." : WhyNoSale(player, c, d, car);
            long fee = PapersFee(d);
            if (no != null || d.price != seen || fee != seenFee)
            {
                return no ?? "The price has changed. Have another look.";
            }
            if (life.Cars.BoughtBy(player.owner).Count >= life.config.cars.max_bought)
            {
                return "You have " + life.config.cars.max_bought + " cars. Sell one first.";
            }
            LifeChange change = new LifeChange();
            Ready(c.Account);
            Ready(WalletAccounts.Government);
            no = PlayerPays(player, d.price + fee, player.payCash, c.Account, "Car " + car.saved.plate + " from " + c.name, change, out bool card);
            if (no != null)
            {
                return no;
            }
            // The dealer passes the fee for the papers on to the town.
            if (fee > 0 && Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, fee, "Papers for car " + car.saved.plate, change))
            {
                BookTown(change, "car papers", fee, c.id, "New owner of " + car.saved.plate);
            }
            dealerCars.Remove(d.car);
            change.Delete(RoadTables.DealerCars, d.car);
            life.Cars.SoldByDealer(car, d.used, player.owner, d.price, fee, change);
            CarService.Transfer(car, player.owner, life.Person(player.owner).citizen);
            Earned(change, c, d.price, card ? Money.CardFee(d.price) : 0, false, player.owner, "Sold " + About(car));
            life.Store(change);
            life.TellOwner(c.owner, life.NameOf(player.owner) + " bought " + About(car) + " for " + Money.Format(d.price) + ".");
            LifeWorld.Log(life.Person(player.owner).username + " bought " + car.saved.plate + " from company " + c.id + " for " + d.price + " cents.");
            life.GoTo(string.Empty);
            return "It is yours! The papers of " + car.saved.plate + " are in your name and the key is in your pocket.";
        }

        // ---------------------------------------------------------------- somebody sells their car to the dealer

        private string AtDealerDoor(LifePlayer player, string arg)
        {
            Company c = FromArg(arg.Split('.')[0]);
            Vector3? at = life.Where(player.client);
            return c == null || !c.Can(Ability.SellsCars) || c.premises == null ? "This company does not buy cars." : !at.HasValue || ShopFloor.Away(ShopFloor.Of(c.premises.building), at.Value) > Dealing.reach_metres ? "Go to " + c.name + " first."
                : life.Blocked(player.client);
        }

        private bool IsHere(Company c, VehicleEntry car)
        {
            return c.premises != null && ShopFloor.Away(ShopFloor.Of(c.premises.building), life.Cars.CarAt(car)) <= Dealing.reach_metres;
        }

        private MenuPage SellMinePage(LifePlayer player, string arg)
        {
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            VehicleEntry car = parts.Length > 1 && IdOf(parts[1], out long id) ? CarService?.FindId(id) : null;
            if (car != null && car.saved.ownerAccountId == player.owner)
            {
                MenuPage one = new MenuPage { title = About(car), input = "Price in euros" };
                one.text = "It is worth about " + Money.Format(life.Cars.ValueOf(car)) + ". The dealer of the town gives " + Money.Format(life.Cars.TradeIn(car)) + ". Ask what you agreed on; " + c.name + " says yes or no.";
                if (offers.TryGetValue(car.saved.id, out CarOffer mine) && mine.seller == player.owner)
                {
                    one.Line("You asked " + Money.Format(mine.cents) + ".").Button("Take the offer back", "drop");
                }
                return one.Button("Ask this price", "typed").Button("Back", "back");
            }
            MenuPage page = new MenuPage { title = "Sell a car to " + c.name, text = "Park it near the building first." };
            foreach (VehicleEntry mine in life.Cars.BoughtBy(player.owner))
            {
                if (IsHere(c, mine))
                {
                    page.Button(About(mine), "car " + mine.saved.id);
                }
            }
            return page.rows.Count == 0 ? page.Line("There is no car of yours near here.") : page;
        }

        private string SellMineAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            if (act.StartsWith("car ", StringComparison.Ordinal))
            {
                life.GoTo("dealersell:" + c.id + "." + act.Substring(4));
                return null;
            }
            if (act == "back" || parts.Length < 2 || !IdOf(parts[1], out long id))
            {
                life.GoTo("dealersell:" + c.id);
                return null;
            }
            if (act == "drop")
            {
                return offers.TryGetValue(id, out CarOffer mine) && mine.seller == player.owner && offers.Remove(id) ? "You do not sell it." : null;
            }
            return act == "typed" ? OfferCar(player, c, id, typed) : null;
        }

        public string OfferCar(LifePlayer player, Company c, long id, string typed)
        {
            VehicleEntry car = CarService?.FindId(id);
            string no = car == null ? "the car is gone" : life.Cars.WhyNotSell(player.owner, car) ?? (IsHere(c, car) ? null : "it is not near here");
            if (no != null)
            {
                return "You cannot sell it now: " + no + ".";
            }
            if (!Money.TryParseEuros(typed, out long cents) || cents <= 0 || cents > Dealing.most_price_cents)
            {
                return "Type a price in euros.";
            }
            offers[id] = new CarOffer { car = id, company = c.id, seller = player.owner, cents = cents, until = life.Now().AddMinutes(OfferMinutes) };
            foreach (LifePlayer other in life.Players)
            {
                if (c.May(other.owner, Rights.SellCars))
                {
                    life.TellOwner(other.owner, life.NameOf(player.owner) + " offers " + About(car) + " to " + c.name + " for " + Money.Format(cents) + ". Answer in the company app: Cars.");
                }
            }
            return "You asked " + Money.Format(cents) + ". Somebody of " + c.name + " has to say yes within " + OfferMinutes.ToString("0") + " minutes.";
        }

        private void OfferRows(MenuPage page, Company c)
        {
            foreach (CarOffer o in offers.Values)
            {
                VehicleEntry car = o.company == c.id ? CarService?.FindId(o.car) : null;
                if (car != null)
                {
                    page.Button("Buy " + About(car) + " from " + life.NameOf(o.seller) + " for " + Money.Format(o.cents) + " (worth about " + Money.Format(life.Cars.ValueOf(car)) + "; " + Condition(car).ToLowerInvariant().TrimEnd('.') + ")",
                        "take " + o.car + " " + o.cents, true);
                    page.Button("Say no to that", "refuse " + o.car);
                }
            }
        }

        private string OfferAct(LifePlayer player, Company c, string act)
        {
            string[] parts = act.Split(' ');
            if (parts.Length < 2 || !IdOf(parts[1], out long id) || !offers.TryGetValue(id, out CarOffer o) || o.company != c.id)
            {
                return parts[0] == "take" ? "That offer is gone." : null;
            }
            if (parts[0] == "refuse")
            {
                offers.Remove(id);
                life.TellOwner(o.seller, c.name + " does not want to buy your car for " + Money.Format(o.cents) + ".");
                return "You said no.";
            }
            return parts.Length == 3 && IdOf(parts[2], out long seen) ? TakeOffer(player, c, id, seen) : null;
        }

        /// <summary>The company buys the car: the money goes to the seller, the car to the company.</summary>
        public string TakeOffer(LifePlayer player, Company c, long id, long seen)
        {
            VehicleEntry car = CarService?.FindId(id);
            if (car == null || !offers.TryGetValue(id, out CarOffer o) || o.company != c.id)
            {
                return "That offer is gone.";
            }
            string no = !c.May(player.owner, Rights.SellCars) ? "You cannot buy cars here." : c.closed ? ClosedText(c) : c.frozen ? "The town froze this company." : o.cents != seen ? "The price has changed. Have another look."
                : CarsAndOrders(c) >= Dealing.most_cars ? "A company can have " + Dealing.most_cars + " cars, with the ones that are on their way." : null;
            string not = no == null ? life.Cars.WhyNotSell(o.seller, car) ?? (IsHere(c, car) ? null : "it is not near here") : null;
            if (no != null || not != null)
            {
                return no ?? "You cannot buy it now: " + not + ".";
            }
            long fee = life.config.cars.transfer_cents;
            if (Funds(c) < o.cents + fee)
            {
                return NotEnough(c, o.cents + fee);
            }
            LifeChange change = new LifeChange();
            Ready(WalletAccounts.Government);
            if (!Move(c.Account, MoneyKind.Bank, life.OpenAccount(o.seller), MoneyKind.Bank, o.cents, "Car " + car.saved.plate, change))
            {
                return NotEnough(c, o.cents);
            }
            if (Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, fee, "Papers for car " + car.saved.plate, change))
            {
                BookTown(change, "car papers", fee, c.id, "New owner of " + car.saved.plate);
            }
            Vector3 at = life.Cars.CarAt(car);
            DealerCar d = new DealerCar { car = id, company = c.id, cost = o.cents, used = true, at = at, yaw = YawOf(car), since = life.Now() };
            offers.Remove(id);
            dealerCars[id] = d;
            Write(change, d);
            life.Cars.BoughtByDealer(car, o.seller, o.cents, fee, change);
            CarService.Transfer(car, 0, string.Empty);
            CarService.SetLocked(car, true);
            Book(change, c, "cars", -o.cents - fee, 0, player.owner, "Bought " + About(car) + " from " + life.NameOf(o.seller));
            life.Store(change);
            life.TellOwner(o.seller, c.name + " bought your " + About(car) + " for " + Money.Format(o.cents) + ". The money is on your bank account.");
            life.Notify(o.seller, LifeView.Phone);
            LifeWorld.Log("Company " + c.id + " bought " + car.saved.plate + " from " + life.Person(o.seller).username + " for " + o.cents + " cents.");
            return "Bought. Give it a price and put it up for sale.";
        }

        private void TidyOffers(DateTime now)
        {
            oldOffers.Clear();
            foreach (CarOffer o in offers.Values)
            {
                if (o.until <= now)
                {
                    oldOffers.Add(o.car);
                }
            }
            for (int i = 0; i < oldOffers.Count; i++)
            {
                offers.Remove(oldOffers[i]);
            }
        }

        private void TidyOffersOf(Company c)
        {
            oldOffers.Clear();
            foreach (CarOffer o in offers.Values)
            {
                if (o.company == c.id)
                {
                    oldOffers.Add(o.car);
                }
            }
            for (int i = 0; i < oldOffers.Count; i++)
            {
                offers.Remove(oldOffers[i]);
            }
        }
    }
}
