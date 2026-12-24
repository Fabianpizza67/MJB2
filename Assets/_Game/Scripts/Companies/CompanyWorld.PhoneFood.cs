using System;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>
    /// Players who order a dish by phone: it is set apart on the shelf at once, and paid and taken at the register. Whoever does not come in time loses
    /// nothing: the dish is for sale again.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const int MostOwnOrders = 3;

        private void AddFoodMenus()
        {
            life.AddMenu("food", null, (p, a) => FoodPage(), (p, a, act, t) => FoodAct(act));
            life.AddMenu("dishes", null, DishesPage, DishesAct);
        }

        private bool TakesCalls(Company c)
        {
            return c != null && HasKitchen(c) && (KitchenOf(c).ways & CompanyKitchen.Phone) != 0 && !c.frozen && IsOpen(c);
        }

        private MenuPage FoodPage()
        {
            MenuPage page = new MenuPage { title = "Order food", text = "Ordered dishes are kept for you at the register for " + Math.Round(Kitchens.phone_waits_seconds / 60f) + " minutes. You pay there." };
            foreach (Company c in companies.Values)
            {
                if (TakesCalls(c))
                {
                    page.Button(c.name + "   " + ShopFloor.Address(c.premises.building), "see " + c.id);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("Nobody takes orders by phone now.");
            }
            return page.Button("Back", "back");
        }

        private string FoodAct(string act)
        {
            life.GoTo(act.StartsWith("see ", StringComparison.Ordinal) ? "dishes:" + act.Substring(4) : "company");
            return null;
        }

        private MenuPage DishesPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = c != null ? c.name : "Order food" };
            if (!TakesCalls(c))
            {
                return page.Line("They do not take orders now.").Button("Back", "back");
            }
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; f.kind == FittingKind.Shelf && f.placed && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    if (s != null && s.Free > 0 && s.price > 0 && Items.Find(s.item).use == "eat")
                    {
                        page.Item(Items.Find(s.item).name + "   " + Money.Format(s.price) + "   (" + s.Free + " left)", "order " + f.id + " " + p + " " + s.price, Items.Find(s.item));
                    }
                }
            }
            return (page.rows.Count == 0 ? page.Line("They have nothing ready now.") : page).Button("Back", "back");
        }

        private string DishesAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            Company c = FromArg(arg);
            if (parts[0] != "order" || parts.Length != 4 || !TakesCalls(c))
            {
                life.GoTo("food");
                return null;
            }
            Fitting f = IdOf(parts[1], out long id) ? c.FittingOf(id) : null;
            StockPlace s = f != null && f.kind == FittingKind.Shelf && f.placed && int.TryParse(parts[2], out int place) && place >= 0 && place < f.places.Length ? f.places[place] : null;
            if (s == null || s.Free <= 0 || s.price <= 0 || s.price.ToString() != parts[3])
            {
                return "That is gone, or it has another price now.";
            }
            if (guests.FindAll(g => g.customer == player.owner).Count >= MostOwnOrders)
            {
                return "Fetch what you ordered first.";
            }
            GuestOrder order = new GuestOrder
            {
                id = nextGuest++, company = c, customer = player.owner, dish = Items.Find(s.item).plain, since = life.Clock(), until = life.Clock() + Kitchens.phone_waits_seconds,
                basket = new Basket { company = c }
            };
            order.basket.lines.Add(new BasketLine { fitting = f, place = int.Parse(parts[2]), item = s.item, amount = 1, price = s.price });
            s.reserved++;
            guests.Add(order);
            Floored(c);
            TellStaff(c, life.NameOf(player.owner) + " ordered " + ItemService.Amount(s.item, 1) + " by phone and comes to fetch it.");
            return "Ordered. Fetch it at " + ShopFloor.Address(c.premises.building) + " and pay " + Money.Format(s.price) + " there.";
        }

        private void OwnOrderRows(MenuPage page, LifePlayer player, Company c)
        {
            for (int i = 0; i < guests.Count; i++)
            {
                GuestOrder g = guests[i];
                if (g.company == c && g.customer == player.owner)
                {
                    page.Item("Pay your phone order by card: " + ItemService.Amount(g.basket.lines[0].item, 1) + "   " + Money.Format(g.basket.Total), "fetch " + g.id, Items.Find(g.dish));
                }
            }
        }

        /// <summary>The money, the dish and the books are one stored change, like every other sale at the register.</summary>
        private string Fetch(LifePlayer player, Company c, int number)
        {
            GuestOrder g = guests.Find(o => o.id == number && o.company == c && o.customer == player.owner);
            if (g == null)
            {
                return "That order is over.";
            }
            if (c.frozen)
            {
                return "The town froze this company: nothing can be sold now.";
            }
            BasketLine line = g.basket.lines[0];
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.Room(Items.Find(line.item)) < 1)
            {
                return "Make room in your pockets first.";
            }
            long total = g.basket.Total;
            Ready(c.Account);
            LifeChange change = new LifeChange();
            if (!Move(life.WalletOf(player.client), MoneyKind.Bank, c.Account, MoneyKind.Bank, total, "Shop: " + c.name, change))
            {
                return "Your card is refused: there is not " + Money.Format(total) + " in your bank account.";
            }
            guests.Remove(g);
            pack.Put(Items.Find(line.item), 1, change, MarkOut(line.fitting, line.fitting.places[line.place].mark));
            Sold(change, c, g.basket, Money.CardFee(total), false, player.owner, life.NameOf(player.owner));
            Soil(change, c, Kitchens.dirt_per_guest);
            life.Items.Done(player.owner, change);
            return "Paid " + Money.Format(total) + ". Enjoy your meal!";
        }
    }
}
