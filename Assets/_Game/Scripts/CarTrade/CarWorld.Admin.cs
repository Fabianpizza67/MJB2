using System;
using System.Collections.Generic;
using System.Text;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;

namespace CityGame.CarTrade
{
    /// <summary>Admin commands about cars and licences, the same for the console and the F10 panel. The caller has checked that it is an admin.</summary>
    public sealed partial class CarWorld
    {
        public const string Help =
              "  licences                             everybody with a driving licence, or on the way to one\n"
            + "  givelicence <username>               gives a driving licence\n"
            + "  takelicence <username>               takes it away; the course has to be done again\n"
            + "  boughtcars                           every bought car: plate, owner, value\n"
            + "  carvalue <plate> <euros>             makes a car a bought car with this new price (0 = lent by the test lot again)\n"
            + "  caradverts                           used cars for sale\n"
            + "  endadvert <plate>                    takes a car off the market\n"
            + "  carsales                             the last cars that were bought and sold\n"
            + "  stations                             what every petrol station and charger sold\n";

        public static readonly string[] Commands = { "licences", "givelicence", "takelicence", "boughtcars", "carvalue", "caradverts", "endadvert", "carsales", "stations" };

        /// <summary>Null when it is not one of these commands.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            switch (name)
            {
                case "licences": return AllLicences();
                case "boughtcars": return AllBought();
                case "caradverts": return AllAdverts();
                case "carsales": return LastSales();
                case "stations": return AllStations();
            }
            if (args.Count < (name == "carvalue" ? 2 : 1))
            {
                return "Use:\n" + Help;
            }
            if (name == "carvalue" || name == "endadvert")
            {
                VehicleEntry car = Cars()?.FindPlate(args[0]);
                return car == null ? "There is no car with plate \"" + args[0] + "\"." : name == "carvalue" ? SetValue(by, car, args[1]) : EndAdvert(by, car);
            }
            LifePerson who = life.FindPerson(args[0]);
            if (who == null)
            {
                return "There is no player \"" + args[0] + "\".";
            }
            life.LogAdmin(by, name + " " + who.username);
            if (name == "takelicence")
            {
                TakeLicence(who.id);
                life.TellOwner(who.id, "Your driving licence was taken away.");
                return who.username + " has no driving licence now.";
            }
            LifeChange change = new LifeChange();
            GiveLicence(who.id, change);
            life.Store(change);
            life.TellOwner(who.id, "You have a driving licence now. It is on your ID card.");
            return who.username + " has a driving licence now.";
        }

        private string SetValue(string by, VehicleEntry car, string euros)
        {
            if (car.saved.ownerAccountId == 0)
            {
                return "This car belongs to nobody.";
            }
            if (euros == "0")
            {
                CarGone(car.saved.id);
                life.LogAdmin(by, "carvalue " + car.saved.plate + " 0");
                return car.saved.plate + " is lent by the test lot now.";
            }
            if (!Money.TryParseEuros(euros, out long cents) || cents <= 0)
            {
                return "Type a price in euros, like 1500.";
            }
            CarPapers p = new CarPapers { newCents = cents, bought = life.Now() };
            papers[car.saved.id] = p;
            life.Store(new LifeChange().Write(LifeTables.CarPapers, car.saved.id, p.newCents, p.bought));
            life.LogAdmin(by, "carvalue " + car.saved.plate + " " + cents + " cents");
            return car.saved.plate + " is a bought car now, worth " + Money.Format(ValueOf(car)) + ".";
        }

        private string EndAdvert(string by, VehicleEntry car)
        {
            if (!adverts.TryGetValue(car.saved.id, out CarAdvert ad))
            {
                return car.saved.plate + " is not for sale.";
            }
            EndAdvert(car.saved.id);
            life.LogAdmin(by, "endadvert " + car.saved.plate);
            life.TellOwner(ad.seller, "Your car " + car.saved.plate + " is not for sale any more.");
            return "The advert for " + car.saved.plate + " is gone.";
        }

        private static string Day(DateTime? at)
        {
            return at.HasValue ? DutchTime.FromUtc(at.Value).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) : "-";
        }

        private string AllLicences()
        {
            StringBuilder text = new StringBuilder("Driving licences:");
            foreach (KeyValuePair<long, Licence> pair in licences)
            {
                Licence l = pair.Value;
                text.Append('\n').Append(life.Person(pair.Key).username).Append('\t').Append(l.Valid ? "licence" : l.revoked.HasValue && !l.course.HasValue ? "taken away" : l.theory.HasValue ? "theory" : l.course.HasValue ? "course" : "-")
                    .Append('\t').Append(Day(l.Valid ? l.issued : l.revoked ?? l.theory ?? l.course));
            }
            return text.ToString();
        }

        private string AllBought()
        {
            StringBuilder text = new StringBuilder("Bought cars:");
            if (Cars() != null)
            {
                foreach (VehicleEntry car in Cars().Entries)
                {
                    if (IsBought(car))
                    {
                        text.Append('\n').Append(car.saved.plate).Append('\t').Append(life.Person(car.saved.ownerAccountId).username).Append('\t').Append(Money.Format(ValueOf(car))).Append('\t').Append(ModelOf(car).FullName);
                    }
                }
            }
            return text.ToString();
        }

        private string AllAdverts()
        {
            StringBuilder text = new StringBuilder("Used cars for sale:");
            foreach (CarAdvert ad in adverts.Values)
            {
                VehicleEntry car = Cars()?.FindId(ad.car);
                if (car != null)
                {
                    text.Append('\n').Append(car.saved.plate).Append('\t').Append(life.Person(ad.seller).username).Append('\t').Append(Money.Format(ad.cents)).Append('\t').Append(Day(ad.since));
                }
            }
            return text.ToString();
        }

        private string LastSales()
        {
            StringBuilder text = new StringBuilder("Cars bought and sold:");
            for (int i = sales.Count - 1; i >= 0 && i >= sales.Count - 40; i--)
            {
                CarSale s = sales[i];
                text.Append('\n').Append(s.plate).Append('\t').Append(Day(s.at)).Append('\t').Append(s.kind).Append('\t').Append(s.model).Append(", ").Append(Money.Format(s.cents)).Append(", from ")
                    .Append(s.seller == 0 ? "the dealer" : life.Person(s.seller).username).Append(" to ").Append(s.buyer == 0 ? "the dealer" : life.Person(s.buyer).username);
            }
            return text.ToString();
        }

        private string AllStations()
        {
            StringBuilder text = new StringBuilder("Petrol stations and chargers:");
            foreach (FillingStation s in IslandData.Current.stations)
            {
                StationBooks b = stations.TryGetValue(s.id, out StationBooks known) ? known : new StationBooks();
                text.Append('\n').Append(s.name).Append(": ").Append(Amount((float)b.litres, false)).Append(", ").Append(Amount((float)b.kwh, true)).Append(", ").Append(Money.Format(b.earned));
            }
            return text.ToString();
        }
    }
}
