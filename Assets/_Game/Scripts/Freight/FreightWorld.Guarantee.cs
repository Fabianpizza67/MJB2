using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Freight
{
    /// <summary>The guarantee of a driver, and what happens to orders when one of the companies stops.</summary>
    public sealed partial class FreightWorld
    {
        /// <summary>
        /// The guarantee for one piece is what it is worth, never the price that two companies agreed on: with that, the owner of both could empty the
        /// account of a delivery company, or let a driver keep dear goods for a cent.
        /// </summary>
        public long Each(FreightOrder f)
        {
            long worth = Companies.WorthOf(f.item);
            return worth > 0 ? worth : Math.Min(f.unit, Rules.unknown_worth_cents);
        }

        /// <summary>The company that is being taken away now.</summary>
        private long stopping;

        /// <summary>
        /// Goods that will not arrive are paid from the guarantee. A buyer who stops, or has nowhere to put them any more, gets nothing: that is not the
        /// fault of the driver.
        /// </summary>
        private void PayLoss(LifeChange change, FreightOrder f, int pieces)
        {
            Company buyer = Companies.Find(f.buyer);
            long cents = buyer != null && buyer.id != stopping && Receives(buyer) ? Math.Min(f.guarantee, Each(f) * pieces) : 0;
            if (cents <= 0)
            {
                return;
            }
            string what = ItemService.Amount(f.item, pieces);
            CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, AccountOf(f.buyer), MoneyKind.Bank, cents, "Lost on the way", change);
            f.guarantee -= cents;
            Companies.BookFreight(change, f.buyer, "lost", cents, 0, what + " did not arrive: paid from the deposit of the driver");
            Companies.BookFreight(change, f.carrier, "lost", -cents, f.driver, what + " did not arrive");
            Companies.SettleOwed(change, f.buyer);
            Company carrier = f.way == FreightWay.Carrier ? Companies.Find(f.carrier) : null;
            if (carrier != null && carrier.owner != f.driver)
            {
                life.TellOwner(carrier.owner, what + " for " + NameOf(f.buyer) + " did not arrive. " + life.NameOf(f.driver) + " was driving, and " + carrier.name + " paid " + Money.Format(cents) + ".");
            }
        }

        private readonly List<FreightOrder> ending = new List<FreightOrder>();

        /// <summary>Money of this company still waits for an order: it ordered something, or a driver of it is on the way.</summary>
        public bool Busy(long company)
        {
            foreach (FreightOrder f in orders.Values)
            {
                if (f.buyer == company || f.carrier == company && f.driver != 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Before a company is taken away: what waits for its orders goes back first, or it would end in an account that nobody can open.</summary>
        public void EndAll(long company, string why)
        {
            ending.Clear();
            foreach (FreightOrder f in orders.Values)
            {
                if (f.buyer == company || f.carrier == company && f.driver != 0)
                {
                    ending.Add(f);
                }
            }
            stopping = company;
            for (int i = 0; i < ending.Count; i++)
            {
                Close(ending[i], why);
            }
            stopping = 0;
        }

        /// <summary>What a driver did not bring in time because the server was off is not late: after a start everybody has the full time again.</summary>
        private void MoreTime()
        {
            DateTime least = life.Now().AddMinutes(Rules.ride_minutes);
            foreach (FreightOrder f in orders.Values)
            {
                if (f.state == FreightState.Riding && f.way != FreightWay.Courier && f.due < least)
                {
                    f.due = least;
                }
            }
        }

        private int CratesOf(long company)
        {
            int n = 0;
            foreach (Crate c in crates.Values)
            {
                n += c.company == company ? 1 : 0;
            }
            return n;
        }
    }
}
