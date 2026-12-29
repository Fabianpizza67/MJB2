using System;
using System.Globalization;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Freight
{
    /// <summary>Deliveries that somebody can take, with everything that a driver should know before saying yes: the crates, the way, the pay and the deposit.</summary>
    public sealed partial class FreightWorld
    {
        private void AddRideMenus()
        {
            life.AddMenu("deliveries", null, (p, a) => RidesPage(p), (p, a, act, t) => RidesAct(p, act));
            life.AddMenu("ride", null, (p, a) => RidePage(p, Order(Number(a, 0))), (p, a, act, t) => RideAct(p, Order(Number(a, 0)), act));
        }

        private bool MayTake(LifePlayer player, FreightOrder f)
        {
            return f != null && f.state == FreightState.Accepted && (f.way == FreightWay.Board || f.way == FreightWay.Carrier && Companies.Find(f.carrier) != null && Companies.Find(f.carrier).May(player.owner, Rights.Drive));
        }

        private MenuPage RidesPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Deliveries", text = "Fetch the crates at the supplier and bring them to the buyer. You need a driving licence and a vehicle with room. Choose one to see all of it before you take it." };
            foreach (FreightOrder f in orders.Values)
            {
                if (f.way != FreightWay.Fetch && Drives(player.owner, f))
                {
                    page.Line("Yours: " + Goods(f.item, f.amount) + ", " + NameOf(f.seller) + " to " + NameOf(f.buyer) + ", pays " + Money.Format(f.fee) + ". " + f.arrived + " there, " + f.Travelling + " on the way, " + f.Open + " to fetch. "
                        + Minutes(f) + " minutes left.");
                    if (f.packed == 0)
                    {
                        page.Button("Give this delivery back: your deposit of " + Money.Format(f.guarantee) + " comes back", "back " + f.id, true);
                    }
                    else if (f.Travelling == 0)
                    {
                        page.Button("Bring no more: be paid for what arrived, and the deposit comes back", "stop " + f.id, true);
                    }
                }
                else if (MayTake(player, f))
                {
                    page.Button(Goods(f.item, f.amount) + ", " + NameOf(f.seller) + " to " + NameOf(f.buyer) + ", " + Kilometres(Companies.Find(f.seller), Companies.Find(f.buyer)) + ", pays " + Money.Format(f.fee)
                        + (f.way == FreightWay.Carrier ? "   (for " + NameOf(f.carrier) + ")" : string.Empty), "ride " + f.id);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("There is nothing to bring now.");
            }
            return page.Button("Back", "home");
        }

        private string RidesAct(LifePlayer player, string act)
        {
            return act.StartsWith("ride ", StringComparison.Ordinal) ? Go("ride:" + act.Substring(5)) : act.StartsWith("back ", StringComparison.Ordinal) ? DropRide(player, Order(Number(act, 5)))
                : act.StartsWith("stop ", StringComparison.Ordinal) ? StopRide(player, Order(Number(act, 5))) : Go("freight");
        }

        private MenuPage RidePage(LifePlayer player, FreightOrder f)
        {
            MenuPage page = new MenuPage { title = "Take this delivery?" };
            if (!MayTake(player, f))
            {
                return page.Line("Somebody was faster.").Button("Back", "back");
            }
            string deposit = Money.Format(Each(f) * f.Open);
            string from = f.way == FreightWay.Carrier ? "the account of " + NameOf(f.carrier) : "your bank account";
            page.title = Goods(f.item, f.amount);
            page.text = "From " + PlaceText(f.seller) + "\nTo " + PlaceText(f.buyer) + "\n" + Kilometres(Companies.Find(f.seller), Companies.Find(f.buyer)) + ", within " + Math.Round(Rules.ride_minutes).ToString(CultureInfo.InvariantCulture) + " minutes";
            page.Line("Pay: " + Money.Format(f.fee) + " when everything is there.");
            page.Line("Deposit: " + deposit + " from " + from + " now. That is what the goods are worth. You get all of it back when they arrive.");
            page.Line("What does not arrive in time, breaks or gets lost is paid to " + NameOf(f.buyer) + " out of your deposit. As long as you fetched nothing you can give the delivery back, with your whole deposit.");
            return page.Button("Take it: pay the deposit of " + deposit, "take").Button("Back", "back");
        }

        private string PlaceText(long company)
        {
            IGoodsStore home = HomeOf(Companies.Find(company));
            return home != null ? home.Company.name + (home is PremisesStore ? ", " + ShopFloor.Address(home.Company.premises.building) : ", " + home.Name) : NameOf(company);
        }

        private string RideAct(LifePlayer player, FreightOrder f, string act)
        {
            life.GoTo("deliveries");
            return act == "take" ? TakeRide(player, f) : null;
        }
    }
}
