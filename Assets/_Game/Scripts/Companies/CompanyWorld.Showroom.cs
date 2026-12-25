using System;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>The platforms of a showroom: what stands on them, and buying it. Furniture never goes in pockets: it is a box in the arms, or a delivery.</summary>
    public sealed partial class CompanyWorld
    {
        private MenuPage ShowroomPage(LifePlayer player, Company c, Fitting f, bool customer)
        {
            StockPlace s = f.places[0];
            MenuPage page = new MenuPage { title = c.name };
            bool runs = Runs(player, c) && !customer;
            if (s == null)
            {
                page.text = "Nothing stands here yet.";
            }
            else
            {
                FurnitureDesign d = FurnitureBook.Of(s.item);
                page.title = FurnitureBook.NameOf(s.item);
                page.text = Money.Format(s.price) + ". " + Housing.HousingWorld.About(d, FurnitureBook.StarOf(s.item)) + (s.Free > 0 ? " " + s.Free + " ready to take along." : " This is a model: you can order one.");
            }
            if (runs)
            {
                page.Button("Change what stands here", "place 0");
                page.Button("Orders of customers (" + OrdersAt(c).Count + ")", "orders");
                return s != null ? page.Button("See it as a customer", "customer") : page;
            }
            ReadyRows(player, c, page);
            if (s != null && s.price > 0)
            {
                if (s.Free > 0)
                {
                    life.Housing.BuyRows(player, page, "buy", s.price, true);
                }
                else
                {
                    page.Line("Ordering: you pay now, and get your money back when it is not made within " + Math.Round(Furnish.order_hours / 24f, 1) + " days.");
                    life.Housing.BuyRows(player, page, "order", s.price, false);
                }
            }
            if (Runs(player, c))
            {
                page.Button("Back to the work", "staff");
            }
            return page;
        }

        private string ShowroomAct(LifePlayer player, Company c, Fitting f, bool customer, string act)
        {
            string here = "shelf:" + c.id + "." + f.id;
            string[] parts = act.Split(' ');
            switch (parts[0])
            {
                case "customer":
                    life.GoTo(here + ".b");
                    return null;
                case "staff":
                    life.GoTo(here);
                    return null;
                case "with":
                    player.payCash = !player.payCash;
                    return null;
                case "place":
                    if (Runs(player, c))
                    {
                        life.GoTo("place:" + c.id + "." + f.id + ".0");
                    }
                    return null;
                case "orders":
                    life.GoTo("cofurniture:" + c.id);
                    return null;
                case "fetch": return parts.Length == 2 && long.TryParse(parts[1], out long id) ? FetchOrder(player, c, id) : null;
            }
            if (parts.Length != 3 || !int.TryParse(parts[1], out int home) || !long.TryParse(parts[2], out long price))
            {
                return null;
            }
            return parts[0] == "buy" ? BuyShown(player, c, f, home, price) : parts[0] == "order" ? OrderShown(player, c, f, home, price) : null;
        }

        /// <summary>What both ways of buying ask first.</summary>
        private string WhyNotSold(LifePlayer player, Company c, StockPlace s, long seen)
        {
            return c.frozen || c.closed ? "Nothing can be sold here now." : !IsOpen(c) && !Runs(player, c) ? "The shop is closed." : s == null || s.price <= 0 || !IsPiece(s.item) ? "That is not for sale."
                : s.price != seen ? "The price has changed. Have another look." : null;
        }

        /// <summary>The money, the tax, the box and the stock are one stored change.</summary>
        public string BuyShown(LifePlayer player, Company c, Fitting f, int home, long seen)
        {
            StockPlace s = f.places[0];
            string no = WhyNotSold(player, c, s, seen) ?? (s.Free <= 0 ? "Somebody was faster: there is none left." : home == 0 ? life.Freight.WhyNoBox(player) : life.Housing.WhyNotBring(player.owner, home));
            if (no != null)
            {
                return no;
            }
            string item = s.item;
            long price = s.price;
            long fee = home != 0 ? Furnish.delivery_cents : 0;
            LifeChange change = new LifeChange();
            no = PlayerPays(player, price + fee, player.payCash, c.Account, "Furniture: " + c.name, change, out bool card);
            if (no != null)
            {
                return no;
            }
            Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, fee, "Delivery of furniture", change);
            Basket basket = new Basket { company = c };
            basket.lines.Add(new BasketLine { fitting = f, place = 0, item = item, amount = 1, price = price });
            s.reserved++;
            Sold(change, c, basket, card ? Money.CardFee(price) : 0, false, player.owner, life.NameOf(player.owner));
            Hand(player, item, home, change);
            life.Store(change);
            return "Paid " + Money.Format(price + fee) + ". " + (home == 0 ? "You carry the box: take it to your car or home." : life.Housing.BroughtText(home));
        }

        private void Hand(LifePlayer player, string item, int home, LifeChange change)
        {
            if (home == 0)
            {
                life.Freight.GiveBox(player, item, 1, 0, change);
            }
            else
            {
                life.Housing.Bring(player.owner, home, item, change);
            }
        }

        // ---------------------------------------------------------------- for the people who work there

        /// <summary>Designs to put on an empty place without having one: customers can order it.</summary>
        private static MenuPage ModelRows(MenuPage page)
        {
            page.text += " Fill it from the storage, or show a model that people can order.";
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                if (FurnitureBook.Made(d))
                {
                    page.Item("Only a model: " + d.name, "model " + d.id, Items.Find(d.id));
                }
            }
            return page;
        }

        private string ShowModel(Company c, Fitting f, int place, string item)
        {
            if (f.kind != FittingKind.Showroom || f.places[place] != null || !IsPiece(item))
            {
                return null;
            }
            f.places[place] = new StockPlace { item = item, price = FirstPrice(c, item) };
            LifeChange change = new LifeChange();
            WritePlace(change, f, place);
            life.Store(change);
            Floored(c);
            return "People can order it now.";
        }

        /// <summary>What stands ready goes back in the storage crates; the model stays.</summary>
        private string BackInCrates(Company c, Fitting f, int place)
        {
            StockPlace s = f.places[place];
            int part = f.kind == FittingKind.Showroom && s != null ? Math.Min(s.Free, CrateRoom(c, s.item)) : 0;
            if (part <= 0)
            {
                return "There is no room in the storage crates.";
            }
            LifeChange change = new LifeChange();
            s.amount -= part;
            WritePlace(change, f, place);
            PutInCrates(change, c, s.item, part, s.mark);
            life.Store(change);
            Floored(c);
            return ItemService.Amount(s.item, part) + " in the storage.";
        }
    }
}
