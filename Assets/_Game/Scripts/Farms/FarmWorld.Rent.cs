using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Farms
{
    /// <summary>Renting a field from the town, the rent at midnight, and giving it back.</summary>
    public sealed partial class FarmWorld
    {
        public string Rent(LifePlayer player, Company c, int index)
        {
            FarmField f = Field(index);
            if (f == null || c == null || !c.May(player.owner, Rights.Manage))
            {
                return "That is not your company.";
            }
            if (!c.Can(Ability.Farms))
            {
                return "Only a farm can rent a field.";
            }
            if (f.company != 0)
            {
                return "Somebody was faster: this field is rented.";
            }
            if (c.frozen || c.closed)
            {
                return c.name + " cannot rent anything now.";
            }
            if (Of(c).Count >= Rules.most_fields)
            {
                return "One farm can rent at most " + Rules.most_fields + " fields.";
            }
            LifeChange change = new LifeChange();
            f.company = c.id;
            f.rentDay = DutchTime.Day(life.Now());
            f.unpaid = 1;
            Clean(f);
            if (!PayRent(c, f, change) || f.unpaid > 0)
            {
                f.company = 0;
                f.unpaid = 0;
                return c.name + " does not have " + Money.Format(Rules.rent_per_day_cents) + " in its account for the first day.";
            }
            Done(f, change);
            return PolderPlan.Name(index) + " is yours for " + Money.Format(Rules.rent_per_day_cents) + " a day.";
        }

        /// <summary>Pays as many open days as there is money for.</summary>
        private bool PayRent(Company c, FarmField f, LifeChange change)
        {
            long each = Rules.rent_per_day_cents;
            int days = each <= 0 ? f.unpaid : (int)Math.Min(f.unpaid, CompanyWorld.Funds(c) / each);
            if (days <= 0)
            {
                return false;
            }
            CompanyWorld.Ready(WalletAccounts.Government);
            string place = PolderPlan.Name(f.index);
            if (!CompanyWorld.Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, each * days, "Rent " + place, change))
            {
                return false;
            }
            f.unpaid -= days;
            life.Companies.Book(change, c, "rent", -each * days, 0, 0, place + (days > 1 ? ", " + days + " days" : string.Empty));
            life.Companies.BookTown(change, "rent", each * days, c.id, place);
            return true;
        }

        /// <summary>The field goes back to the town. The harvest at the gate goes to the storage in the town hall.</summary>
        public void GiveUp(FarmField f, string why)
        {
            Company c = CompanyOf(f);
            LifeChange change = new LifeChange();
            foreach (KeyValuePair<string, FarmPile> pile in new List<KeyValuePair<string, FarmPile>>(f.store))
            {
                int amount = pile.Value.amount;
                if (TakeAway(change, f, pile.Key, amount, out int mark) && c != null)
                {
                    CompanyWorld.ToStorage(change, c, pile.Key, amount, mark);
                }
            }
            f.company = 0;
            f.unpaid = 0;
            Clean(f);
            if (c != null)
            {
                life.Companies.Book(change, c, "left", 0, 0, 0, why);
            }
            Done(f, change);
            LifeWorld.Log("Farm: " + PolderPlan.Name(f.index) + ": " + why + ".");
        }

        /// <summary>Money was put in: the open rent of all fields of a company, as far as it goes.</summary>
        public void PayOpenRent(Company c)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                LifeChange change = new LifeChange();
                if (fields[i].company == c.id && fields[i].unpaid > 0 && PayRent(c, fields[i], change))
                {
                    Done(fields[i], change);
                }
            }
        }

        public bool OwesRent(Company c)
        {
            return Array.Exists(fields, f => f.company == c.id && f.unpaid > 0);
        }

        /// <summary>Somebody gives a field back. Rent that is still open is paid first, so giving back and renting again never saves anything.</summary>
        private string Leave(LifePlayer player, FarmField f)
        {
            Company c = CompanyOf(f);
            if (!c.May(player.owner, Rights.Manage))
            {
                return "You may not do that.";
            }
            PayOpenRent(c);
            if (f.unpaid > 0)
            {
                return "First pay the rent that is still open: put " + Money.Format((long)Rules.rent_per_day_cents * f.unpaid) + " in the account of " + c.name + ".";
            }
            GiveUp(f, "Gave " + PolderPlan.Name(f.index) + " back");
            return "The field belongs to the town again. What lay at the gate is in the storage at the town hall.";
        }

        /// <summary>A company closes or stops: all its fields go back, and the harvest at the gates is with its other goods before those are auctioned.</summary>
        public void LeaveAll(Company c, string why)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].company == c.id)
                {
                    GiveUp(fields[i], why);
                }
            }
        }

        private void NewDay(string today)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                FarmField f = fields[i];
                Company c = CompanyOf(f);
                if (f.company == 0)
                {
                    continue;
                }
                if (c == null || c.closed)
                {
                    GiveUp(f, "The company is closed");
                    continue;
                }
                int due = CompanyWorld.DaysBetween(f.rentDay, today);
                if (due <= 0)
                {
                    continue;
                }
                LifeChange change = new LifeChange();
                f.rentDay = today;
                f.unpaid += Math.Min(due, 31);
                PayRent(c, f, change);
                Done(f, change);
                if (f.unpaid >= Rules.rent_unpaid_days)
                {
                    GiveUp(f, "Lost: " + f.unpaid + " days of rent were not paid");
                    life.TellOwner(c.owner, c.name + " lost " + PolderPlan.Name(i) + ": the rent was not paid. The harvest is in the storage at the town hall.");
                }
                else if (f.unpaid > 0)
                {
                    life.TellOwner(c.owner, c.name + " could not pay the rent of " + PolderPlan.Name(i) + " (" + f.unpaid + " of " + Rules.rent_unpaid_days + " days).");
                }
            }
        }
    }
}
