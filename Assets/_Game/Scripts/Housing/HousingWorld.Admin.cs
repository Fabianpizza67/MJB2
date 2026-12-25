using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>Admin commands about homes, rent and loans, for the console, the F10 panel and the admin app.</summary>
    public sealed partial class HousingWorld
    {
        public const string Help =
              "  homes [name]                         homes that are owned or rented, of everybody or of one player\n"
            + "  homeinfo <number>                    everything about one home\n"
            + "  homemoney <name>                     score, loans, debts and what is in the storage\n"
            + "  pausecosts <name>                    stops the rent and loans of a player until resumecosts\n"
            + "  resumecosts <name>                   rent and loans go on from today; the days in between are free\n"
            + "  setscore <name> <300-850>            the credit score\n"
            + "  takehome <number>                    ends the rent, or gives an owned home back to the town; things go to the storage\n";

        public static readonly string[] Commands = { "homes", "homeinfo", "homemoney", "pausecosts", "resumecosts", "setscore", "takehome" };

        /// <summary>Null when it is not one of these commands.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            switch (name)
            {
                case "homes": return AdminList(args);
                case "homeinfo":
                case "takehome":
                    Home h = args.Count == 1 ? Look(NumberIn(args[0])) : null;
                    return h?.Spot == null ? "Give the number of a home, like 1034. homes shows them." : name == "homeinfo" ? Info(h) : AdminTake(by, h);
                case "homemoney":
                case "pausecosts":
                case "resumecosts":
                case "setscore":
                    int score = 0;
                    bool scored = name != "setscore" || args.Count > 1 && int.TryParse(args[args.Count - 1], NumberStyles.None, CultureInfo.InvariantCulture, out score) && score >= WorstScore && score <= BestScore;
                    int words = name == "setscore" ? args.Count - 1 : args.Count;
                    LifePerson who = scored && words > 0 ? life.FindPerson(string.Join(" ", args.GetRange(0, words))) : null;
                    if (who == null)
                    {
                        return scored ? "Nobody is called that." : "Use: setscore <name> <300-850>";
                    }
                    return name == "homemoney" ? MoneyInfo(who) : name == "setscore" ? SetScore(by, who, score) : Pause(by, who, name == "pausecosts");
                default: return null;
            }
        }

        private string Username(long account)
        {
            return account == 0 ? "the town" : life.Person(account).username;
        }

        private string AdminList(List<string> args)
        {
            LifePerson who = args.Count > 0 ? life.FindPerson(string.Join(" ", args)) : null;
            if (args.Count > 0 && who == null)
            {
                return "Nobody is called that.";
            }
            List<Home> all = new List<Home>();
            foreach (Home h in homes.Values)
            {
                if (!h.Empty && (who == null || h.owner == who.id || h.Lives(who.id)))
                {
                    all.Add(h);
                }
            }
            all.Sort((a, b) => a.number.CompareTo(b.number));
            List<string> rows = new List<string>();
            for (int i = 0; i < all.Count && i < 200; i++)
            {
                Home h = all[i];
                HomeLoan loan = LoanOn(h.number);
                rows.Add(h.number + "\t" + h.Address + "\tof " + Username(h.owner) + "\t" + (h.let != null ? "rented by " + Username(h.let.tenant) : "not rented") + "\t"
                    + (h.let != null && h.let.owed > 0 ? "rent owed " + Money.Format(h.let.owed) + " " : string.Empty) + (loan != null ? "loan " + Money.Format(loan.left) : string.Empty));
            }
            return rows.Count > 0 ? string.Join("\n", rows) : "Nobody rents or owns a home yet.";
        }

        private string Info(Home h)
        {
            HomeLoan loan = LoanOn(h.number);
            List<string> rows = new List<string>
            {
                "Home " + h.number + ": " + h.Address + ", " + TypeName(h.Spot.type), "Owner: " + Username(h.owner),
                "Asked: " + (PriceOf(h) > 0 ? Money.Format(PriceOf(h)) : "not for sale") + ", " + (RentOf(h) > 0 ? Money.Format(RentOf(h)) + " a day" : "not for rent"),
                "Lock level " + h.lockLevel + (h.alarm ? ", alarm" : ", no alarm") + ", " + Math.Round(h.dirt) + "% dirty, " + h.pieces.Count + " pieces of furniture"
            };
            if (h.let != null)
            {
                rows.Add("Tenant: " + Username(h.let.tenant) + ", " + Money.Format(h.let.rent) + " a day, deposit " + Money.Format(h.let.deposit) + ", paid until " + h.let.paidDay + ", owes " + Money.Format(h.let.owed)
                    + (h.let.late > 0 ? " for " + h.let.late + " day(s)" : string.Empty) + ", contract " + h.let.contract);
            }
            for (int i = 0; i < h.mates.Count; i++)
            {
                rows.Add("Roommate: " + Username(h.mates[i]));
            }
            if (loan != null)
            {
                rows.Add("Loan of " + Username(loan.account) + ": " + Money.Format(loan.left) + " left of " + Money.Format(loan.borrowed) + ", " + Money.Format(loan.day) + " a day, owes " + Money.Format(loan.owed));
            }
            return string.Join("\n", rows);
        }

        private string MoneyInfo(LifePerson who)
        {
            HomePerson p = PersonOf(who.id);
            List<string> rows = new List<string>
            {
                who.username + ": score " + p.score + ", earned " + Money.Format(IncomeOf(who.id)) + " a day, can borrow " + Money.Format(LimitOf(who.id)) + (p.paused ? ", rent and loans PAUSED" : string.Empty),
                "Owes now: " + Money.Format(DebtOf(who.id)) + ". In the storage: " + StoredBy(who.id).Count + " piece(s)."
            };
            foreach (HomeLoan l in loans.Values)
            {
                if (l.account == who.id)
                {
                    rows.Add("Loan for " + HomeBook.Address(l.number) + ": " + Money.Format(l.left) + " left, " + Money.Format(l.day) + " a day");
                }
            }
            return string.Join("\n", rows);
        }

        private string Pause(string by, LifePerson who, bool pause)
        {
            HomePerson p = PersonOf(who.id);
            if (p.paused == pause)
            {
                return "The rent and loans of " + who.username + (pause ? " are paused already." : " are not paused.");
            }
            LifeChange change = new LifeChange();
            p.paused = pause;
            Write(change, p);
            // The days of the pause are free: the counting starts again today.
            string today = Today;
            foreach (Home h in homes.Values)
            {
                if (h.let != null && h.let.tenant == who.id)
                {
                    h.let.paidDay = string.CompareOrdinal(h.let.paidDay, today) > 0 ? h.let.paidDay : today;
                    h.let.late = 0;
                    WriteLet(change, h);
                }
            }
            foreach (HomeLoan l in loans.Values)
            {
                if (l.account == who.id)
                {
                    l.paidDay = string.CompareOrdinal(l.paidDay, today) > 0 ? l.paidDay : today;
                    l.late = 0;
                    Write(change, l);
                }
            }
            Say(change, who.id, 0, "pause", 0, pause ? "The town paused your rent and loans." : "Your rent and loans go on again from today.");
            life.Store(change);
            life.LogAdmin(by, (pause ? "pausecosts " : "resumecosts ") + who.username);
            return pause ? "The rent and loans of " + who.username + " are paused." : "The rent and loans of " + who.username + " go on from today.";
        }

        private string SetScore(string by, LifePerson who, int score)
        {
            HomePerson p = PersonOf(who.id);
            p.score = score;
            LifeChange change = new LifeChange();
            Write(change, p);
            life.Store(change);
            life.LogAdmin(by, "setscore " + who.username + " " + score);
            return who.username + " has a score of " + score + " now.";
        }

        private string AdminTake(string by, Home h)
        {
            if (h.Empty)
            {
                return "Nobody has that home.";
            }
            life.LogAdmin(by, "takehome " + h.number);
            if (h.let != null)
            {
                string tenant = Username(h.let.tenant);
                EndLet(h, "The town ended the rent of " + h.Address + ".", new LifeChange());
                return tenant + " does not rent " + h.Address + " any more. The things are in the storage.";
            }
            string owner = Username(h.owner);
            ToTown(h, new LifeChange(), "The town took " + h.Address + " back.");
            return h.Address + " of " + owner + " belongs to the town again. They got what the town pays for it, without the loan.";
        }
    }
}
