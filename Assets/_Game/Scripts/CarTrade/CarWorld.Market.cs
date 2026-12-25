using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;

namespace CityGame.CarTrade
{
    /// <summary>Used cars, on the phone: somebody puts their car up for sale, somebody else pays, and the car, its plate and its key change hands.</summary>
    public sealed partial class CarWorld
    {
        private const int ShownAdverts = 40;

        private void AddMarketMenus()
        {
            life.AddMenu("carmarket", OnPhone, MarketPage, MarketAct);
            life.AddMenu("carad", OnPhone, AdvertPage, AdvertAct);
            life.AddMenu("carsell", OnPhone, SellPage, SellAct);
        }

        private string OnPhone(LifePlayer player, string arg)
        {
            return life.Blocked(player.client) ?? (life.IsDetained(player.owner) ? "Not from a cell." : null);
        }

        private static string About(VehicleEntry car)
        {
            return ModelOf(car).FullName + ", " + VehiclePaints.Name(car.saved.paint).ToLowerInvariant() + ", " + car.saved.plate;
        }

        /// <summary>The advert and its car, when the seller may still sell it. An advert that cannot be true any more goes.</summary>
        private bool Good(CarAdvert ad, out VehicleEntry car)
        {
            car = Cars()?.FindId(ad.car);
            return car != null && car.saved.ownerAccountId == ad.seller && IsBought(car) && !life.IsStolen(ad.car);
        }

        private MenuPage MarketPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Used cars", text = "Cars that people in the city sell. The new owner gets the plate and the key at once." };
            List<CarAdvert> all = new List<CarAdvert>(adverts.Values);
            all.Sort((a, b) => b.since.CompareTo(a.since));
            int shown = 0;
            for (int i = 0; i < all.Count && shown < ShownAdverts; i++)
            {
                if (all[i].seller != player.owner && Good(all[i], out VehicleEntry car))
                {
                    page.Button(Money.Format(all[i].cents) + "   " + About(car), "ad " + car.saved.id);
                    shown++;
                }
            }
            if (shown == 0)
            {
                page.Line("Nobody sells a car now.");
            }
            page.Line("Your cars:");
            List<VehicleEntry> mine = BoughtBy(player.owner);
            for (int i = 0; i < mine.Count; i++)
            {
                bool up = adverts.TryGetValue(mine[i].saved.id, out CarAdvert ad);
                page.Button(About(mine[i]) + (up ? ": for sale, " + Money.Format(ad.cents) : ": sell it"), "sell " + mine[i].saved.id);
            }
            return mine.Count > 0 ? page : page.Line("You have no car of your own. A car of the test lot cannot be sold.");
        }

        private string MarketAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act.StartsWith("ad ", StringComparison.Ordinal))
            {
                life.GoTo("carad:" + act.Substring(3));
            }
            else if (act.StartsWith("sell ", StringComparison.Ordinal))
            {
                life.GoTo("carsell:" + act.Substring(5));
            }
            return null;
        }

        private MenuPage AdvertPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Used car" };
            if (!NumberOf(arg, out long id) || !adverts.TryGetValue(id, out CarAdvert ad) || !Good(ad, out VehicleEntry car))
            {
                return page.Line("This car is not for sale any more.").Button("Back", "back");
            }
            page.title = ModelOf(car).FullName;
            page.text = About(car) + ". Sold by " + life.NameOf(ad.seller) + ".";
            page.Line("Price: " + Money.Format(ad.cents) + ", and " + Money.Format(Rules.transfer_cents) + " for the new papers.");
            long repair = Cars().RepairCost(car);
            page.Line("Worth about " + Money.Format(ValueOf(car)) + ". " + (repair > 0 ? "Damaged: a repair costs about " + Money.Format(repair) + "." : "No damage."));
            page.Line("It stands in " + LifeWorld.PlaceName(CarAt(car)) + ".");
            if (ad.seller != player.owner)
            {
                page.Button("Buy it for " + Money.Format(ad.cents + Rules.transfer_cents), "buy " + ad.cents, true);
            }
            return page.Button("Back", "back");
        }

        private string AdvertAct(LifePlayer player, string arg, string act, string typed)
        {
            if (!act.StartsWith("buy ", StringComparison.Ordinal))
            {
                life.GoTo("carmarket");
                return null;
            }
            return NumberOf(arg, out long id) && NumberOf(act.Substring(4), out long seen) ? BuyUsed(player, id, seen) : null;
        }

        /// <summary>The price goes from bank to bank and the fee to the town; everything is checked before anything moves.</summary>
        public string BuyUsed(LifePlayer player, long id, long seen)
        {
            if (!adverts.TryGetValue(id, out CarAdvert ad) || !Good(ad, out VehicleEntry car))
            {
                return "Too late: this car is not for sale any more.";
            }
            if (ad.seller == player.owner)
            {
                return "That is your own car.";
            }
            if (ad.cents != seen)
            {
                return "The price has changed. Have another look.";
            }
            if (InUse(car))
            {
                return "Somebody is driving it now. Try again when it is parked.";
            }
            if (BoughtBy(player.owner).Count >= Rules.max_bought)
            {
                return "You have " + Rules.max_bought + " cars. Sell one first.";
            }
            string from = life.WalletOf(player.client);
            long total = ad.cents + Rules.transfer_cents;
            if (Wallets.Service.GetBank(from) < total)
            {
                return "You need " + Money.Format(total) + " on your bank account.";
            }
            LifeChange change = new LifeChange();
            CompanyReady(WalletAccounts.Government);
            if (!Move(from, MoneyKind.Bank, life.OpenAccount(ad.seller), MoneyKind.Bank, ad.cents, "Car " + car.saved.plate, change))
            {
                return "Not now.";
            }
            if (Move(from, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, Rules.transfer_cents, "Papers for car " + car.saved.plate, change))
            {
                life.Companies.BookTown(change, "car papers", Rules.transfer_cents, 0, "New owner of " + car.saved.plate);
            }
            adverts.Remove(id);
            change.Delete(LifeTables.CarAdverts, id);
            Book(change, "used", car, ad.seller, player.owner, ad.cents, Rules.transfer_cents);
            Cars().Transfer(car, player.owner, life.Person(player.owner).citizen);
            life.Store(change);
            life.TellOwner(ad.seller, life.NameOf(player.owner) + " bought your " + ModelOf(car).FullName + " (" + car.saved.plate + ") for " + Money.Format(ad.cents) + ".");
            life.Notify(ad.seller, LifeView.Phone);
            LifeWorld.Log(life.Person(player.owner).username + " bought " + car.saved.plate + " from " + life.Person(ad.seller).username + " for " + ad.cents + " cents.");
            life.GoTo("carmarket");
            return "It is yours! " + car.saved.plate + " stands in " + LifeWorld.PlaceName(CarAt(car)) + ". The key is in your pocket.";
        }

        private MenuPage SellPage(LifePlayer player, string arg)
        {
            VehicleEntry car = NumberOf(arg, out long id) ? Cars()?.FindId(id) : null;
            MenuPage page = new MenuPage { title = "Sell a car" };
            if (car == null || car.saved.ownerAccountId != player.owner || !IsBought(car))
            {
                return page.Line("That is not your car.").Button("Back", "back");
            }
            page.title = About(car);
            page.text = "It is worth about " + Money.Format(ValueOf(car)) + ". The dealer gives " + Money.Format(TradeIn(car)) + ".";
            if (adverts.TryGetValue(id, out CarAdvert ad))
            {
                page.Line("For sale for " + Money.Format(ad.cents) + ".");
                page.Button("Stop selling it", "stop");
            }
            if (life.IsStolen(id))
            {
                return page.Line("A car that is reported stolen cannot be sold.").Button("Back", "back");
            }
            page.input = "Price in euros";
            return page.Button(ad != null ? "Change the price" : "Put it up for sale", "typed").Button("Back", "back");
        }

        private string SellAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "back" || !NumberOf(arg, out long id))
            {
                life.GoTo("carmarket");
                return null;
            }
            return act == "stop" ? StopSelling(player, id) : act == "typed" ? Advertise(player, id, typed) : null;
        }

        public string Advertise(LifePlayer player, long id, string euros)
        {
            VehicleEntry car = Cars()?.FindId(id);
            // Somebody may sit in it: selling is only stopped when it is really sold.
            string no = car == null ? "it is gone" : car.saved.ownerAccountId != player.owner ? "it is not your car" : !IsBought(car) ? "it is lent by the test lot" : life.IsStolen(id) || Theft.IsAway(id) || Theft.IsTaken(id) ? "it is reported stolen" : null;
            if (no != null)
            {
                return "You cannot sell it: " + no + ".";
            }
            if (!Money.TryParseEuros(euros, out long cents))
            {
                return "Type a price in euros, like 1250.";
            }
            if (cents < 100 || cents > Rules.max_advert_cents)
            {
                return "The price has to be between " + Money.Format(100) + " and " + Money.Format(Rules.max_advert_cents) + ".";
            }
            CarAdvert ad = new CarAdvert { car = id, seller = player.owner, cents = cents, since = life.Now() };
            adverts[id] = ad;
            life.Store(new LifeChange().Write(LifeTables.CarAdverts, id, ad.seller, cents, ad.since));
            life.GoTo("carmarket");
            return car.saved.plate + " is for sale for " + Money.Format(cents) + ".";
        }

        public string StopSelling(LifePlayer player, long id)
        {
            if (!adverts.TryGetValue(id, out CarAdvert ad) || ad.seller != player.owner)
            {
                return "It is not for sale.";
            }
            EndAdvert(id);
            life.GoTo("carmarket");
            return "The advert is gone.";
        }

        private void EndAdvert(long id)
        {
            if (adverts.Remove(id))
            {
                life.Store(new LifeChange().Delete(LifeTables.CarAdverts, id));
            }
        }
    }
}
