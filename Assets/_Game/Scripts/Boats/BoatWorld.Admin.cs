using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CityGame.Life;

namespace CityGame.Boats
{
    /// <summary>Admin commands about boats, the same for the console and the F10 panel. The caller has checked that it is an admin.</summary>
    public sealed partial class BoatWorld
    {
        public const string Help =
              "  boats                                every boat: number, owner, kind, place\n"
            + "  giveboat <username> <kind>           a new boat in the marina, for free (rowboat, motorboat, yacht)\n"
            + "  returnboat <number>                  brings a boat back to the marina, also a sunk one, for free\n"
            + "  removeboat <number>                  takes a boat away for good\n"
            + "  endrental <username>                 ends a boat rental and pays the unused time back\n";

        public static readonly string[] Commands = { "boats", "giveboat", "returnboat", "removeboat", "endrental" };

        /// <summary>Null when it is not one of these commands.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            if (name == "boats")
            {
                return ListAll();
            }
            if (args.Count < (name == "giveboat" ? 2 : 1))
            {
                return "Use:\n" + Help;
            }
            if (name == "returnboat" || name == "removeboat")
            {
                BoatEntry b = long.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? Find(id) : null;
                return b == null || b.Rented ? "There is no boat with number \"" + args[0] + "\"." : name == "removeboat" ? Remove(by, b) : BringBack(by, b);
            }
            LifePerson who = life.FindPerson(args[0]);
            if (who == null)
            {
                return "There is no player \"" + args[0] + "\".";
            }
            if (name == "endrental")
            {
                BoatRental r = RentalOf(who.id);
                if (r == null)
                {
                    return who.username + " rents no boat.";
                }
                life.LogAdmin(by, "endrental " + who.username);
                long back = EndRental(r, true, false);
                life.TellOwner(who.id, "Your boat rental was ended by an admin.");
                return "Ended. Paid back: " + Economy.Money.Format(back) + ".";
            }
            BoatSpec spec = BoatSpec.Of(args[1]);
            if (spec == null || !FreeBerth(spec, null, out BoatPose berth))
            {
                return spec == null ? "Kinds: rowboat, motorboat, yacht." : "The marina is full.";
            }
            // Worth nothing at the dealer: a gift is no way to make money.
            BoatEntry gift = new BoatEntry { id = nextBoat++, model = spec.id, owner = who.id, fuel = spec.fuelLitres, pose = berth, locked = true, cents = 0, bought = life.Now() };
            boats.Add(gift.id, gift);
            Store(gift);
            life.LogAdmin(by, "giveboat " + who.username + " " + spec.id);
            life.TellOwner(who.id, "You got a " + spec.name.ToLowerInvariant() + ". It lies in the marina.");
            return who.username + " has boat " + gift.id + " now.";
        }

        private string BringBack(string by, BoatEntry b)
        {
            if (!FreeBerth(b.Spec, b, out BoatPose berth))
            {
                return "The marina is full.";
            }
            EmptyBoat(b, true);
            PutBack(b, berth);
            Store(b);
            life.LogAdmin(by, "returnboat " + b.id);
            return "Boat " + b.id + " lies in the marina.";
        }

        private string Remove(string by, BoatEntry b)
        {
            LifeChange change = new LifeChange();
            Forget(b, change);
            life.Store(change);
            life.LogAdmin(by, "removeboat " + b.id + " of " + life.Person(b.owner).username);
            life.TellOwner(b.owner, "Your " + b.Spec.name.ToLowerInvariant() + " was taken away by an admin.");
            return "Boat " + b.id + " is gone.";
        }

        private string ListAll()
        {
            StringBuilder text = new StringBuilder("Boats:");
            foreach (BoatEntry b in boats.Values)
            {
                text.Append('\n').Append(b.Rented ? "rented" : b.id.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(life.Person(b.owner).username).Append('\t').Append(b.model).Append('\t')
                    .Append(b.sunk ? "sunk" : AtMarina(b) ? "marina" : Moored(b) ? "dock" : "out").Append(" (").Append(b.pose.x.ToString("0", CultureInfo.InvariantCulture)).Append(", ")
                    .Append(b.pose.z.ToString("0", CultureInfo.InvariantCulture)).Append(')');
            }
            return text.ToString();
        }
    }
}
