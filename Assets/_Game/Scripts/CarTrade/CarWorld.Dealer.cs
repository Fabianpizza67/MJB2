using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>The dealer: new cars, and old ones back for a part of what they are worth.</summary>
    public sealed partial class CarWorld
    {
        /// <summary>How near the dealer a car has to stand to be traded in: the car park across the street is near enough.</summary>
        public const float TradeReach = 75f;
        private const float YardReach = 130f;

        /// <summary>Before the model of an old used car, in pages and buttons.</summary>
        private const string OldFront = "old-";

        private static bool IsOld(ref string id)
        {
            bool old = id.StartsWith(OldFront, StringComparison.Ordinal);
            id = old ? id.Substring(OldFront.Length) : id;
            return old;
        }

        private void AddDealerMenus()
        {
            life.AddMenu("dealer", AtDealer, DealerPage, DealerAct);
            life.AddMenu("carmodel", AtDealer, ModelPage, ModelAct);
            life.AddMenu("bigcars", AtDealer, BigPage, BigAct);
        }

        private string AtDealer(LifePlayer player, string arg)
        {
            return life.CanReach(player.client, DeskKind.CarDealer) ? life.Blocked(player.client) : "Walk up to the desk of the car dealer first.";
        }

        private MenuPage DealerPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage
            {
                title = "Car dealer", text = "New and used cars. With every car come number plates in your name (" + Money.Format(Rules.registration_cents) + ") and the key. We bring it to the car park across the street."
            };
            VehicleModelConfig[] models = VehicleConfigStore.Current.models;
            CarPrice[] prices = Rules.models ?? new CarPrice[0];
            bool big = false;
            for (int i = 0; i < prices.Length; i++)
            {
                VehicleModelConfig model = Array.Find(models, m => m.id == prices[i].model);
                big |= model != null && model.IsBig;
                if (model != null && !model.IsBig)
                {
                    page.Button(model.FullName + "   " + Money.Format(prices[i].cents), "model " + model.id);
                }
            }
            CarPrice[] old = Rules.used ?? new CarPrice[0];
            for (int i = 0; i < old.Length; i++)
            {
                VehicleModelConfig model = Array.Find(models, m => m.id == old[i].model);
                if (model != null)
                {
                    page.Button("Used, old: " + model.FullName + "   " + Money.Format(old[i].cents), "model " + OldFront + model.id);
                }
            }
            if (big)
            {
                page.Button("Trucks and trailers", "big");
            }
            page.Button("Vans, trucks and tractors for companies", "work");
            bool head = false;
            foreach (VehicleEntry car in BoughtBy(player.owner))
            {
                if (!head)
                {
                    page.Line("Your own cars. We take them back when they stand near here.");
                    head = true;
                }
                string no = WhyNotSell(player.owner, car) ?? (Near(car) ? null : "it is not near here");
                string name = car.saved.plate + ", " + ModelOf(car).FullName + ", worth " + Money.Format(ValueOf(car));
                if (no != null)
                {
                    page.Line(name + ": " + no + ".");
                }
                else
                {
                    page.Button("Sell " + name + ", for " + Money.Format(TradeIn(car)), "trade " + car.saved.id + " " + TradeIn(car), true);
                }
            }
            return page;
        }

        private string DealerAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act.StartsWith("model ", StringComparison.Ordinal))
            {
                life.GoTo("carmodel:" + act.Substring(6));
                return null;
            }
            if (act == "work" || act == "big")
            {
                life.GoTo(act == "work" ? "workcars" : "bigcars");
                return null;
            }
            string[] parts = act.Split(' ');
            return parts.Length == 3 && parts[0] == "trade" && NumberOf(parts[1], out long car) && NumberOf(parts[2], out long cents) ? SellBack(player, car, cents) : null;
        }

        /// <summary>What does not fit in the car park: trucks with a bed in the cab, and what goes behind them.</summary>
        private MenuPage BigPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage
            {
                title = "Trucks and trailers",
                text = "They stand on the truck yard north of the cargo quay. You couple a trailer by backing up straight against it. For freight jobs you need a truck licence; the harbour also hires trucks and trailers out for one job."
            };
            foreach (CarPrice price in Rules.models ?? new CarPrice[0])
            {
                VehicleModelConfig model = Array.Find(VehicleConfigStore.Current.models, m => m.id == price.model && m.IsBig);
                if (model != null)
                {
                    page.Button(model.FullName + ", " + KindOf(model) + "   " + Money.Format(price.cents), "model " + model.id);
                }
            }
            return page.Button("Back", "back");
        }

        private string BigAct(LifePlayer player, string arg, string act, string typed)
        {
            life.GoTo(act.StartsWith("model ", StringComparison.Ordinal) ? "carmodel:" + act.Substring(6) : "dealer");
            return null;
        }

        /// <summary>"a truck", "a closed trailer, room for 48 crates".</summary>
        internal static string KindOf(VehicleModelConfig m)
        {
            string load = ", " + (m.load_kg / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " t";
            return m.IsSemi ? "a truck with a bed in the cab" : !m.IsTrailer ? "a " + m.kind : m.body == "fridge" ? "a trailer that cools" + load : m.body == "flat" ? "a flat trailer for containers and machines" + load
                : m.body == "tank" ? "a tank trailer" + load : "a closed trailer" + load;
        }

        private MenuPage ModelPage(LifePlayer player, string id)
        {
            MenuPage page = new MenuPage { title = "Car dealer" };
            bool old = IsOld(ref id);
            int index = VehicleConfigStore.Current.ModelIndex(id);
            long price = old ? Rules.UsedPriceOf(id) : Rules.PriceOf(id);
            if (index < 0 || price <= 0)
            {
                return page.Line("That car is not for sale.").Button("Back", "back");
            }
            VehicleModelConfig m = VehicleConfigStore.Current.Model(index);
            page.title = m.FullName + (old ? ", old and used" : string.Empty);
            page.text = Money.Format(price) + " and " + Money.Format(Rules.registration_cents) + " for the papers: " + Money.Format(price + Rules.registration_cents) + ".";
            page.Line(m.IsBig ? "This is " + KindOf(m) + ". We bring it to the truck yard at the harbour." : (m.UsesFuel && m.UsesBattery ? "Hybrid" : m.UsesBattery ? "Electric" : "Petrol") + ", " + Mathf.RoundToInt(m.power_kw * 1.36f) + " hp, " + m.top_speed_kmh.ToString("0") + " km/h, "
                + m.seats + " seats.");
            if (old)
            {
                page.Line("It has some wear, but it drives. The garage can make it like new.");
            }
            page.Button(PayWith(player), "with");
            for (int i = 0; i < VehiclePaints.Count; i++)
            {
                page.Button("Buy it in " + VehiclePaints.Name(i).ToLowerInvariant(), "buy " + i + " " + price, true);
            }
            return page.Button("Back", "back");
        }

        private string ModelAct(LifePlayer player, string id, string act, string typed)
        {
            if (act == "back")
            {
                life.GoTo("dealer");
                return null;
            }
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 3 || parts[0] != "buy" || !NumberOf(parts[1], out long paint) || !NumberOf(parts[2], out long seen))
            {
                return null;
            }
            bool old = IsOld(ref id);
            string answer = Buy(player, id, old, (int)Math.Min(paint, 1000), seen, out VehicleEntry car);
            if (car != null)
            {
                life.GoTo("dealer");
            }
            return answer;
        }

        public string BuyNew(LifePlayer player, string model, int paint, long seen, out VehicleEntry car)
        {
            return Buy(player, model, false, paint, seen, out car);
        }

        /// <summary>One car, new or old and used: the money, the papers and the car are stored together. <paramref name="seen"/>: the price the player saw.</summary>
        public string Buy(LifePlayer player, string model, bool old, int paint, long seen, out VehicleEntry car)
        {
            car = null;
            VehicleService cars = Cars();
            int index = VehicleConfigStore.Current.ModelIndex(model);
            long price = old ? Rules.UsedPriceOf(model) : Rules.PriceOf(model);
            if (cars == null || index < 0 || price <= 0 || paint < 0 || paint >= VehiclePaints.Count)
            {
                return "That car is not for sale.";
            }
            if (price != seen)
            {
                return "The price has changed. Have another look.";
            }
            if (BoughtBy(player.owner).Count >= Rules.max_bought)
            {
                return "You have " + Rules.max_bought + " cars. Sell one first.";
            }
            VehicleModelConfig sold = VehicleConfigStore.Current.Model(index);
            if (!(sold.IsBig ? FreeTruckPlace(sold.IsTrailer, out Vector4 bay) : FreeBay(false, out bay)))
            {
                return sold.IsBig ? "The truck yard at the harbour is full. We cannot bring it now." : "The car park across the street is full. We cannot bring your car now.";
            }
            LifeChange change = new LifeChange();
            long total = price + Rules.registration_cents;
            string name = (old ? "old " : string.Empty) + VehicleConfigStore.Current.Model(index).FullName;
            // One payment, so it is all or nothing; the dealer passes the fee on to the town.
            string no = life.Companies.PlayerPays(player, total, player.payCash, WalletAccounts.External, "Car: " + name, change, out _);
            if (no != null)
            {
                return no;
            }
            FeeFromDealer(change, Rules.registration_cents, "Papers for a new car");
            car = cars.Create(player.owner, life.Person(player.owner).citizen, index, paint, new Vector3(bay.x, bay.y, bay.z), bay.w, true);
            if (old)
            {
                cars.MakeOld(car, Rules.used_condition);
            }
            DateTime now = life.Now();
            papers[car.saved.id] = new CarPapers { newCents = price, bought = now };
            change.Write(LifeTables.CarPapers, car.saved.id, price, now);
            Book(change, old ? "used" : "new", car, 0, player.owner, price, Rules.registration_cents);
            life.Store(change);
            LifeWorld.Log(life.Person(player.owner).username + " bought " + car.saved.plate + " (" + model + ") for " + total + " cents.");
            return "Congratulations! Your " + name + " has number plate " + car.saved.plate + ". It is " + (sold.IsBig ? "on the truck yard at the harbour" : "in the car park across the street") + " and you have the key.";
        }

        private void FeeFromDealer(LifeChange change, long cents, string reason)
        {
            CompanyReady(WalletAccounts.Government);
            if (cents > 0 && Move(WalletAccounts.External, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, cents, reason, change))
            {
                life.Companies.BookTown(change, "car papers", cents, 0, reason);
            }
        }

        private static void CompanyReady(string account)
        {
            Companies.CompanyWorld.Ready(account);
        }

        public long TradeIn(VehicleEntry car)
        {
            // Never more than a part of what a new one costs now, also when it was dearer once.
            long now = Rules.PriceOf(car.saved.model);
            return (long)Math.Floor((now > 0 ? Math.Min(ValueOf(car), now) : ValueOf(car)) * (double)Rules.trade_in_percent / 100d);
        }

        private bool Near(VehicleEntry car)
        {
            // Nobody has to drive a truck to the desk: the yard at the harbour is near enough.
            return Flat(CarAt(car), Front(CityPlaces.Dealer)) <= TradeReach || ModelOf(car).IsBig && Flat(CarAt(car), TruckYard.Middle) <= YardReach;
        }

        /// <summary>Why somebody cannot sell a car now, or null. The same for the dealer and for other players.</summary>
        internal string WhyNotSell(long owner, VehicleEntry car)
        {
            return car.saved.ownerAccountId != owner || owner == 0 ? "it is not your car" : !IsBought(car) ? "it is lent by the test lot" : life.IsStolen(car.saved.id) || Theft.IsAway(car.saved.id) || Theft.IsTaken(car.saved.id) ? "it is reported stolen"
                : InUse(car) ? "somebody sits in it" : IsTestCar(car) ? "it is used for a test" : LoadOf(car.saved.id);
        }

        public string SellBack(LifePlayer player, long id, long seen)
        {
            VehicleService cars = Cars();
            VehicleEntry car = cars?.FindId(id);
            if (car == null)
            {
                return "That car is not here.";
            }
            string no = WhyNotSell(player.owner, car) ?? (Near(car) ? null : "it is not near here");
            if (no != null)
            {
                return "We cannot take it: " + no + ".";
            }
            long cents = TradeIn(car);
            if (cents != seen)
            {
                return "It is worth something else now: " + Money.Format(cents) + ". Have another look.";
            }
            LifeChange change = new LifeChange();
            if (!Move(WalletAccounts.External, MoneyKind.Bank, life.WalletOf(player.client), MoneyKind.Bank, cents, "Sold car " + car.saved.plate, change))
            {
                return "Not now.";
            }
            Book(change, "tradein", car, player.owner, 0, cents, 0);
            papers.Remove(id);
            change.Delete(LifeTables.CarPapers, id);
            if (adverts.Remove(id))
            {
                change.Delete(LifeTables.CarAdverts, id);
            }
            life.Store(change);
            cars.Remove(car);
            LifeWorld.Log(life.Person(player.owner).username + " sold " + car.saved.plate + " to the dealer for " + cents + " cents.");
            return "Sold. " + Money.Format(cents) + " is on your bank account.";
        }

        /// <summary>A place on the truck yard at the harbour, for what does not fit in a parking bay.</summary>
        internal bool FreeTruckPlace(bool trailer, out Vector4 place)
        {
            bool found = Cars().FreeInYard(trailer, null, out Vector3 spot, out float yaw);
            place = new Vector4(spot.x, spot.y + 0.05f, spot.z, yaw);
            return found;
        }

        /// <summary>A place in the car park with no car near it. The school takes them from the other end.</summary>
        internal bool FreeBay(bool school, out Vector4 bay)
        {
            IReadOnlyList<Vector4> bays = CarLot.Bays;
            for (int i = 0; i < bays.Count; i++)
            {
                bay = bays[school ? bays.Count - 1 - i : i];
                bool taken = false;
                foreach (VehicleEntry car in Cars().Entries)
                {
                    Vector3 at = CarAt(car);
                    if (new Vector2(at.x - bay.x, at.z - bay.z).sqrMagnitude < 2.6f * 2.6f)
                    {
                        taken = true;
                        break;
                    }
                }
                if (!taken)
                {
                    return true;
                }
            }
            bay = Vector4.zero;
            return false;
        }
    }
}
