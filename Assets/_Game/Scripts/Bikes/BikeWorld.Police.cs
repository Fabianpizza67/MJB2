using System;
using System.Collections.Generic;
using System.Text;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>Stolen bikes: the report of the owner and the look-up by frame number; and the commands of admins.</summary>
    public sealed partial class BikeWorld
    {
        // ---------------------------------------------------------------- the Police app

        /// <summary>For everybody: report an own bike.</summary>
        public void ReportRows(LifePlayer player, MenuPage page)
        {
            foreach (BikeEntry b in OwnedBy(player.owner))
            {
                if (b.place == BikePlace.Out)
                {
                    page.Button(FrameText(b.id) + ", " + Describe(b) + (b.stolen.HasValue ? ": I have it back" : ": report stolen"), "ownbike " + b.id + " 0", !b.stolen.HasValue);
                }
            }
        }

        /// <summary>Null when the act is about something else.</summary>
        public string ReportAct(LifePlayer player, string act, Action<string> alert)
        {
            if (!Numbers(act, "ownbike", out long id, out _))
            {
                return null;
            }
            BikeEntry b = Mine(player, id);
            if (b == null || b.place != BikePlace.Out)
            {
                return "That is not your bike.";
            }
            b.stolen = b.stolen.HasValue ? (DateTime?)null : life.Now();
            Store(b);
            if (b.stolen.HasValue)
            {
                alert("Bike reported stolen: " + FrameText(b.id) + ", " + Describe(b) + ".");
                return "Reported. The police can find it by its frame number " + FrameText(b.id) + ".";
            }
            return "Good. The report is closed.";
        }

        /// <summary>For officers: bikes that are reported now.</summary>
        public void StolenRows(MenuPage page)
        {
            int shown = 0;
            foreach (BikeEntry b in bikes.Values)
            {
                if (b.stolen.HasValue && shown++ < 8)
                {
                    page.Button("STOLEN bike " + FrameText(b.id) + ", " + Describe(b), "frame " + b.id);
                }
            }
        }

        public MenuPage FramePage(LifePlayer officer, string arg)
        {
            BikeEntry b = long.TryParse(arg, out long id) ? Find(id) : null;
            MenuPage page = new MenuPage { title = "Bike " + (b != null ? FrameText(b.id) : arg) };
            if (b == null || b.Rental)
            {
                return page.Line("There is no bike with this frame number.");
            }
            LifePerson owner = life.Person(b.owner);
            page.Line(char.ToUpperInvariant(Describe(b)[0]) + Describe(b).Substring(1) + (b.stolen.HasValue ? "\nReported STOLEN on " + DutchTime.FromUtc(b.stolen.Value).ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture) + "."
                : "\nNot reported stolen."));
            page.Line("Owner: " + life.NameOf(b.owner) + ", citizen " + owner.citizen + "\nIt is " + WhereIs(b) + ".");
            if (b.Ridden && life.Player(b.rider) is LifePlayer rider && rider.owner != b.owner)
            {
                page.Line("Somebody who is not the owner is riding it.");
            }
            page.Button("Look at the file of the owner", "file");
            if (b.stolen.HasValue)
            {
                page.Button("The bike is found: lock it for the owner", "found");
            }
            return page;
        }

        public string FrameAct(LifePlayer officer, string arg, string act)
        {
            BikeEntry b = long.TryParse(arg, out long id) ? Find(id) : null;
            if (b == null || b.Rental)
            {
                return null;
            }
            if (act == "file")
            {
                life.GoTo("file:" + b.owner);
                return null;
            }
            if (act != "found" || !b.stolen.HasValue)
            {
                return null;
            }
            Vector3? at = life.Where(officer.client);
            if (b.place != BikePlace.Out || b.Ridden || !at.HasValue || Flat(at.Value, b.at) > 8f)
            {
                return b.Ridden ? "Stop the rider first." : "Stand next to the bike.";
            }
            b.stolen = null;
            SetLock(b, true);
            Store(b);
            life.TellOwner(b.owner, "The police found your " + Describe(b) + ". It stands locked near " + LifeWorld.PlaceName(b.at) + ".");
            return "Locked. The owner knows where it is.";
        }

        // ---------------------------------------------------------------- admins

        public const string Help =
              "  bikes                                every bike of a player: frame number, owner, kind, place\n"
            + "  givebike <username> <kind>           a new bike in the rack nearest to the bike shop, for free (granny, city, sport, electric)\n"
            + "  returnbike <frame>                   brings a bike back to a rack at the bike shop, also a sunk one, for free\n"
            + "  removebike <frame>                   takes a bike away for good\n"
            + "  returnrentals                        puts every rental bike that nobody rides back in its rack\n";

        public static readonly string[] Commands = { "bikes", "givebike", "returnbike", "removebike", "returnrentals" };

        /// <summary>Null when it is not one of these commands. The caller has checked that it is an admin.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            switch (name)
            {
                case "bikes": return ListAll();
                case "returnrentals": return ReturnRentals(by);
            }
            if (args.Count < (name == "givebike" ? 2 : 1))
            {
                return "Use:\n" + Help;
            }
            if (name == "givebike")
            {
                LifePerson who = life.FindPerson(args[0]);
                BikeSpec spec = BikeSpec.Of(args[1]);
                if (who == null || spec == null || spec.id == BikeSpec.Rental)
                {
                    return who == null ? "There is no player \"" + args[0] + "\"." : "Kinds: granny, city, sport, electric.";
                }
                // Worth nothing in the shop: a gift is no way to make money.
                BikeEntry gift = Add(who.id, spec.id, 0, 0, BikePlaces.ShopDesk);
                Store(gift);
                life.LogAdmin(by, "givebike " + who.username + " " + spec.id);
                life.TellOwner(who.id, "You got a " + spec.name.ToLowerInvariant() + ". It stands in the rack at the bike shop.");
                return who.username + " has bike " + FrameText(gift.id) + " now.";
            }
            BikeEntry b = FindFrame(args[0]);
            if (b == null)
            {
                return "There is no bike with frame number \"" + args[0] + "\".";
            }
            if (name == "removebike")
            {
                LifeChange change = new LifeChange();
                Forget(b, change);
                life.Store(change);
                life.LogAdmin(by, "removebike " + FrameText(b.id) + " of " + life.Person(b.owner).username);
                life.TellOwner(b.owner, "Your " + Describe(b) + " was taken away by an admin.");
                return "Bike " + FrameText(b.id) + " is gone.";
            }
            Empty(b, "This bike goes back to its owner.");
            b.stolen = null;
            SetLock(b, true);
            if (!PutInRack(b, BikePlaces.ShopDesk))
            {
                return "All bike racks are full.";
            }
            Appear(b);
            Store(b);
            life.LogAdmin(by, "returnbike " + FrameText(b.id));
            return "Bike " + FrameText(b.id) + " stands near " + LifeWorld.PlaceName(b.at) + ".";
        }

        private string ReturnRentals(string by)
        {
            int n = 0;
            foreach (BikeEntry b in bikes.Values)
            {
                if (b.Rental && !b.Ridden)
                {
                    EndRent(b);
                    PutInRack(b, BikePlaces.Racks[b.rack].at);
                    n++;
                }
            }
            life.LogAdmin(by, "returnrentals");
            return n + " rental bikes stand in their racks.";
        }

        private string ListAll()
        {
            StringBuilder text = new StringBuilder("Bikes:");
            int rentals = 0;
            int rented = 0;
            foreach (BikeEntry b in bikes.Values)
            {
                if (b.Rental)
                {
                    rentals++;
                    rented += b.renter != 0 ? 1 : 0;
                    continue;
                }
                text.Append('\n').Append(FrameText(b.id)).Append('\t').Append(life.Person(b.owner).username).Append('\t').Append(b.model).Append('\t').Append(WhereIs(b)).Append(b.stolen.HasValue ? ", REPORTED STOLEN" : string.Empty);
            }
            return text.Append("\nRental bikes: ").Append(rentals).Append(", rented now: ").Append(rented).ToString();
        }
    }
}
