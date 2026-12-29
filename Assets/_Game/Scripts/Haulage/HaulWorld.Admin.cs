using System;
using System.Collections.Generic;
using System.Text;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;

namespace CityGame.Haulage
{
    /// <summary>Admin commands about freight, the same on the console and in F10.</summary>
    public sealed partial class HaulWorld
    {
        public const string Help = "  haul                                 freight jobs that are going on, hired trucks and trailers\n"
            + "  endhaul <player>                     ends the freight job of somebody, with the deposit back\n"
            + "  trucklicence <player> <give|take>    gives or takes a truck licence\n"
            + "  haulday <player> [euros]             what somebody earned with freight today, or sets it\n";

        public static readonly string[] Commands = { "haul", "endhaul", "trucklicence", "haulday" };

        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            if (name == "haul")
            {
                return Everything();
            }
            LifePerson who = args.Count > 0 ? life.FindPerson(args[0]) : null;
            if (who == null)
            {
                return args.Count == 0 ? "Use:\n" + Help : "There is nobody called \"" + args[0] + "\".";
            }
            switch (name)
            {
                case "endhaul":
                    HaulJob j = JobOf(who.id);
                    if (j == null)
                    {
                        return who.username + " has no freight job.";
                    }
                    Close(j, "ended by the town", true, 0);
                    life.LogAdmin(by, "endhaul " + who.username);
                    return "The freight job of " + who.username + " is over and the deposit is back.";
                case "trucklicence":
                    if (args.Count < 2 || args[1] != "give" && args[1] != "take")
                    {
                        return "Use:\n" + Help;
                    }
                    LifeChange change = new LifeChange();
                    if (args[1] == "give")
                    {
                        GiveLicence(who.id, change);
                    }
                    else
                    {
                        TruckLicence l = LicenceOf(who.id);
                        l.course = null;
                        l.issued = null;
                        l.revoked = life.Now();
                        Write(change, who.id, l);
                    }
                    life.Store(change);
                    life.LogAdmin(by, "trucklicence " + who.username + " " + args[1]);
                    life.TellOwner(who.id, args[1] == "give" ? "You have a truck licence now." : "Your truck licence was taken away.");
                    return who.username + (args[1] == "give" ? " has a truck licence now." : " has no truck licence any more.");
                default:
                    if (args.Count > 1)
                    {
                        if (!Money.TryParseEuros(args[1], out long cents) || cents < 0)
                        {
                            return "Use:\n" + Help;
                        }
                        HaulDay d = new HaulDay { day = Today, earned = cents, jobs = days.TryGetValue(who.id, out HaulDay old) && old.day == Today ? old.jobs : 0 };
                        LifeChange set = new LifeChange();
                        if (old != null && old.day != d.day)
                        {
                            set.Delete(HaulTables.Days, who.id, old.day);
                        }
                        days[who.id] = d;
                        set.Write(HaulTables.Days, who.id, d.day, d.earned, d.jobs);
                        life.Store(set);
                        life.LogAdmin(by, "haulday " + who.username + " " + Money.Format(cents));
                    }
                    return who.username + " earned " + Money.Format(EarnedToday(who.id)) + " with freight today, and can earn " + Money.Format(RoomToday(who.id)) + " more.";
            }
        }

        private string Everything()
        {
            StringBuilder text = new StringBuilder();
            text.Append(offers.Count).Append(" jobs on the board, ").Append(jobs.Count).Append(" going on");
            foreach (HaulJob j in jobs)
            {
                VehicleEntry trailer = Vehicle(j.trailer);
                text.Append("\n  ").Append(life.Person(j.owner).username).Append(": ").Append(j.What).Append(" to ").Append(j.place.name).Append(", trailer ").Append(trailer != null ? trailer.saved.plate : "gone")
                    .Append(", ").Append(j.loaded).Append(" loaded and ").Append(j.delivered).Append(" delivered of ").Append(j.units).Append(", ").Append((int)j.quality).Append("% good, ")
                    .Append((int)(j.secondsLeft / 60f)).Append(" min left, pay ").Append(Money.Format(j.pay));
                text.Append(j.Stolen ? ", STOLEN by " + life.Person(j.thief).username : string.Empty);
            }
            foreach (HaulRent r in rents.Values)
            {
                VehicleEntry car = Vehicle(r.vehicle);
                text.Append("\n  ").Append(car != null ? car.saved.plate + " " + ModelOf(car).FullName : "a vehicle that is gone").Append(r.owner != 0 ? ", hired by " + life.Person(r.owner).username : ", of the yard")
                    .Append(r.owner != 0 && r.job == 0 ? ", will be fetched" : string.Empty);
            }
            return text.ToString();
        }
    }
}
