using System;
using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>
    /// What is seen of the guests: who sits at which table, what they would like, the plate in the hands of the waiter, and the guest who eats for a while
    /// after paying. Only for the eye and only in memory; the orders and the money are in CompanyWorld.Guests.cs.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private sealed class Eater
        {
            public Company company;
            public Fitting table;
            public double until;
        }

        private const int Faces = 30000;

        private readonly List<Eater> eaters = new List<Eater>();

        /// <summary>A guest walks in to a table (true) or gets up from it.</summary>
        public event Action<Company, Fitting, bool> GuestMoved;

        /// <summary>The dish that a player carries to a table now, or null.</summary>
        public string PlateOf(ulong client)
        {
            for (int i = 0; i < guests.Count; i++)
            {
                if (guests[i].carrier == client && guests[i].basket != null)
                {
                    return guests[i].basket.lines[0].item;
                }
            }
            return null;
        }

        /// <summary>Everybody sees whether somebody has a plate in the hands.</summary>
        private void ShowHands(ulong client)
        {
            LifePlayer player = client != ulong.MaxValue ? life.Player(client) : null;
            if (player != null)
            {
                life.ShowStatus(player);
            }
        }

        private void SitDown(GuestOrder g)
        {
            eaters.RemoveAll(e => e.table == g.table);
            g.table.guest = g.id % Faces + 1;
            g.table.dish = g.dish;
            g.table.served = false;
            GuestMoved?.Invoke(g.company, g.table, true);
        }

        private void GetUp(Company c, Fitting table)
        {
            if (table.guest != 0)
            {
                table.guest = 0;
                table.dish = null;
                table.served = false;
                GuestMoved?.Invoke(c, table, false);
                Floored(c);
            }
        }

        /// <summary>The guest paid. The plate stays on the table until it is empty, and so long nobody else sits there.</summary>
        private void Eats(Company c, Fitting table, string item)
        {
            table.dish = item;
            table.served = true;
            eaters.Add(new Eater { company = c, table = table, until = life.Clock() + Kitchens.guest_eats_seconds });
            Floored(c);
        }

        private bool Taken(Fitting table)
        {
            return At(table) != null || eaters.Exists(e => e.table == table);
        }

        /// <summary>Who has eaten gets up, also when the table is taken away.</summary>
        private void EatersSecond()
        {
            for (int i = eaters.Count - 1; i >= 0; i--)
            {
                Eater e = eaters[i];
                if (life.Clock() >= e.until || !e.table.placed || e.company.premises == null)
                {
                    eaters.RemoveAt(i);
                    GetUp(e.company, e.table);
                }
            }
        }

        private void EndEaters(Company c)
        {
            for (int i = eaters.Count - 1; i >= 0; i--)
            {
                if (eaters[i].company == c)
                {
                    Eater e = eaters[i];
                    eaters.RemoveAt(i);
                    GetUp(c, e.table);
                }
            }
        }

        /// <summary>The order of which this player has the plate, when it suits this guest: their own, or the same dish for another table.</summary>
        private GuestOrder PlateFor(ulong client, GuestOrder g)
        {
            GuestOrder mine = guests.Find(o => o.carrier == client && o.basket != null);
            return mine != null && (mine == g || g.carrier == ulong.MaxValue && g.table != null && mine.company == g.company && mine.dish == g.dish) ? mine : null;
        }

        /// <summary>Whoever wants the same dish may have the plate; the other guest goes on waiting for one.</summary>
        private static void GiveTo(GuestOrder mine, GuestOrder g)
        {
            if (mine != g)
            {
                g.basket = mine.basket;
                g.carrier = mine.carrier;
                mine.basket = null;
                mine.carrier = ulong.MaxValue;
            }
        }
    }
}
