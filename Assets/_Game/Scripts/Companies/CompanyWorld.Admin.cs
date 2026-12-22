using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>Admin commands about companies, the same for the console and the F10 panel. The caller has checked that it is an admin.</summary>
    public sealed partial class CompanyWorld
    {
        public const string Help =
              "  companies                            every company: owner, shop, money and today's sales\n"
            + "  company <number or name>             everything about one company\n"
            + "  freezecompany <number or name>       it cannot sell, buy or pay (unfreezecompany ends that)\n"
            + "  deletecompany <number or name>       takes it away; its money goes to the owner\n"
            + "  givecompany <number or name> <euros> puts money in the account of a company\n"
            + "  takecompany <number or name> <euros> takes money out of it\n"
            + "  townmoney [YYYY-MM-DD]               money in from town people, out for wages, wholesale, rent and tax on a day\n";

        public static readonly string[] Commands = { "companies", "company", "freezecompany", "unfreezecompany", "deletecompany", "givecompany", "takecompany", "townmoney" };

        /// <summary>Null when it is not one of these commands.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            if (name == "companies")
            {
                return AllCompanies();
            }
            if (name == "townmoney")
            {
                return TownMoney(args.Count > 0 ? args[0] : Today);
            }
            bool money = name == "givecompany" || name == "takecompany";
            if (args.Count < (money ? 2 : 1))
            {
                return "Use:\n" + Help;
            }
            // Names can have spaces, also without quotes.
            string who = string.Join(" ", args.GetRange(0, money ? args.Count - 1 : args.Count));
            Company c = Search(who);
            if (c == null)
            {
                return "There is no company \"" + who + "\".";
            }
            switch (name)
            {
                case "company": return Describe(c);
                case "freezecompany": return Freeze(by, c, true);
                case "unfreezecompany": return Freeze(by, c, false);
                case "deletecompany":
                    long sent = Remove(c, by);
                    life.LogAdmin(by, "deletecompany " + c.id + " " + c.name + " (" + sent + " cents to the owner)");
                    return c.name + " is gone. " + Money.Format(sent) + " went to " + life.Person(c.owner).username + ".";
                default: return Give(by, c, args[args.Count - 1], name == "givecompany");
            }
        }

        private string AllCompanies()
        {
            List<string> rows = new List<string>();
            foreach (Company c in companies.Values)
            {
                CompanyDay day = DayOf(c.id, Today);
                rows.Add(c.id + "\t" + c.name + "\t" + life.Person(c.owner).username + "\t" + (c.premises != null ? ShopFloor.Address(c.premises.building) : "no building") + "\t"
                    + (c.frozen ? "frozen" : IsOpen(c) ? "open" : "closed") + "\t" + Money.Format(Funds(c)) + "\ttoday " + Money.Format(day.npc + day.player));
            }
            return rows.Count > 0 ? string.Join("\n", rows) : "There are no companies yet.";
        }

        private string Describe(Company c)
        {
            CompanyDay day = DayOf(c.id, Today);
            List<string> rows = new List<string>
            {
                c.id + "  " + c.name + (c.frozen ? " (FROZEN)" : string.Empty) + ", owner " + life.Person(c.owner).username + ", since " + c.founded.ToString("yyyy-MM-dd"),
                "Account: " + Money.Format(Funds(c)) + ". Building: " + (c.premises != null ? ShopFloor.Address(c.premises.building) + ", unpaid days: " + c.premises.unpaidDays : "none"),
                "Today: town people " + Money.Format(day.npc) + ", players " + Money.Format(day.player) + ", tax " + Money.Format(day.tax) + ", wages " + Money.Format(day.wages) + ", wholesale "
                    + Money.Format(day.wholesale) + ", rent " + Money.Format(day.rent)
            };
            for (int i = 0; i < c.staff.Count; i++)
            {
                rows.Add("Staff: " + life.Person(c.staff[i].account).username + ", " + c.staff[i].state.ToString().ToLowerInvariant() + ", " + Money.Format(c.staff[i].pay) + " (" + RightsText(c.staff[i].rights) + ")");
            }
            for (int i = 0; i < c.owed.Count; i++)
            {
                rows.Add("Owed: " + Money.Format(c.owed[i].cents) + " to " + life.Person(c.owed[i].account).username + " for " + c.owed[i].day);
            }
            for (int i = Math.Max(0, c.books.Count - 12); i < c.books.Count; i++)
            {
                rows.Add(c.books[i].at.ToString("MM-dd HH:mm") + "  " + c.books[i].kind + "  " + Money.Format(c.books[i].amount) + "  " + c.books[i].detail);
            }
            return string.Join("\n", rows);
        }

        private string Freeze(string by, Company c, bool frozen)
        {
            if (c.frozen == frozen)
            {
                return c.name + (frozen ? " is already frozen." : " is not frozen.");
            }
            c.frozen = frozen;
            if (frozen)
            {
                EndVisits(c);
                EmptyBaskets(c, "The town closed this shop.");
            }
            LifeChange change = new LifeChange();
            WriteCompany(change, c);
            Book(change, c, frozen ? "frozen" : "unfrozen", 0, 0, 0, frozen ? "The town froze this company" : "The town ended the freeze");
            life.Store(change);
            if (c.premises != null)
            {
                Fronted(c.premises.building);
            }
            Refresh(c);
            life.TellOwner(c.owner, frozen ? "The town froze " + c.name + "." : c.name + " is not frozen any more.");
            life.LogAdmin(by, (frozen ? "freezecompany " : "unfreezecompany ") + c.id + " " + c.name);
            return c.name + (frozen ? " is frozen." : " is not frozen any more.");
        }

        private string Give(string by, Company c, string amount, bool give)
        {
            if (!Money.TryParseEuros(amount, out long cents) || cents <= 0)
            {
                return "Give an amount in euros above 0.";
            }
            LifeChange change = new LifeChange();
            Ready(c.Account);
            string reason = (give ? "Given by " : "Taken by ") + by;
            if (!Move(give ? WalletAccounts.External : c.Account, MoneyKind.Bank, give ? c.Account : WalletAccounts.External, MoneyKind.Bank, cents, reason, change))
            {
                return NotEnough(c, cents);
            }
            Book(change, c, "admin", give ? cents : -cents, 0, 0, reason);
            life.Store(change);
            Refresh(c);
            life.LogAdmin(by, (give ? "givecompany " : "takecompany ") + c.id + " " + c.name + " " + cents + " cents");
            return c.name + " has " + Money.Format(Funds(c)) + " now.";
        }

        private string TownMoney(string day)
        {
            long npc = 0, player = 0, wages = 0, wholesale = 0, rent = 0, tax = 0;
            List<string> rows = new List<string>();
            foreach (CompanyDay d in days.Values)
            {
                if (d.day != day)
                {
                    continue;
                }
                npc += d.npc;
                player += d.player;
                wages += d.wages;
                wholesale += d.wholesale;
                rent += d.rent;
                tax += d.tax;
                if (d.npc + d.player + d.wages + d.wholesale + d.rent > 0)
                {
                    Company c = Find(d.company);
                    rows.Add((c != null ? c.name : "company " + d.company) + "\ttown people " + Money.Format(d.npc) + "\tplayers " + Money.Format(d.player) + "\twages " + Money.Format(d.wages)
                        + "\twholesale " + Money.Format(d.wholesale) + "\trent " + Money.Format(d.rent));
                }
            }
            rows.Insert(0, "Companies on " + day + ": in from town people " + Money.Format(npc) + " of at most " + Money.Format(Rules.npc_city_cents_per_day) + ", from players " + Money.Format(player));
            rows.Insert(1, "Out: wages " + Money.Format(wages) + ", wholesale " + Money.Format(wholesale) + ", rent " + Money.Format(rent) + ", sales tax " + Money.Format(tax));
            Ready(WalletAccounts.Government);
            rows.Insert(2, "Account of the town: " + Money.Format(Wallets.Service.GetBank(WalletAccounts.Government)));
            return string.Join("\n", rows);
        }
    }
}
