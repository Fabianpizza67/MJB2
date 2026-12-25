using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Net;

namespace CityGame.Companies
{
    /// <summary>
    /// The food inspector: comes to kitchens at a random moment of the day, looks at dirt and spoiled food, and gives a fine for each of them. The fine goes
    /// from the account of the company to the town. What is not in it becomes a fine for the owner, so an empty account does not make dirt free.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const float InspectorFrom = 8f;
        private const float InspectorUntil = 21f;
        private const double LeastHoursBetween = 4d;

        private readonly List<Company> toInspect = new List<Company>();

        private void InspectorSecond()
        {
            float hour = Hour();
            double perDay = life.TownRules.Number("food_inspections");
            if (hour < InspectorFrom || hour >= InspectorUntil || perDay <= 0d)
            {
                return;
            }
            double chance = perDay / ((InspectorUntil - InspectorFrom) * 3600d);
            toInspect.Clear();
            foreach (Company c in companies.Values)
            {
                if (HasKitchen(c) && c.premises != null && !c.closed && !c.frozen && life.random.NextDouble() < chance
                    && (!(KitchenOf(c).inspected is DateTime last) || (life.Now() - last).TotalHours >= LeastHoursBetween))
                {
                    toInspect.Add(c);
                }
            }
            for (int i = 0; i < toInspect.Count; i++)
            {
                Inspect(toInspect[i]);
            }
        }

        /// <summary>One visit. The visit and its fine are one stored change, so it is never paid twice.</summary>
        public string Inspect(Company c)
        {
            CompanyKitchen k = KitchenOf(c);
            int spoiled = Spoiled(c);
            bool dirty = k.dirt >= Kitchens.dirty_from;
            long fine = (dirty ? Kitchens.fine_dirty_cents : 0) + (spoiled > 0 ? Kitchens.fine_spoiled_cents : 0);
            long paid = Math.Min(fine, Math.Max(0, Funds(c)));
            string why = (dirty ? "a dirty kitchen (" + k.dirt + "%)" : string.Empty) + (dirty && spoiled > 0 ? " and " : string.Empty) + (spoiled > 0 ? spoiled + " x spoiled food" : string.Empty);
            LifeChange change = new LifeChange();
            k.inspected = life.Now();
            WriteKitchen(change, c);
            if (paid > 0)
            {
                Ready(WalletAccounts.Government);
                if (Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, paid, "Food inspection: " + c.name, change))
                {
                    Book(change, c, "food fine", -paid, 0, 0, "Food inspector: " + why);
                    BookTown(change, "food fine", paid, c.id, c.name);
                }
            }
            life.Store(change);
            if (fine > paid)
            {
                life.GiveFine(c.owner, "food_hygiene", fine - paid, c.name, "Food inspector");
            }
            Refresh(c);
            string text = fine == 0 ? "The food inspector visited " + c.name + ": all is well." : "The food inspector visited " + c.name + " and found " + why + ". Fine: " + Money.Format(fine) + (paid < fine ? ", of which " + Money.Format(fine - paid) + " is for the owner" : string.Empty) + ". Clean up!";
            life.TellOwner(c.owner, text);
            TellStaff(c, text);
            return text;
        }
    }
}
