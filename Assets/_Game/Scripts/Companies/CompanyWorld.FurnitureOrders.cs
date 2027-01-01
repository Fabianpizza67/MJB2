using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Companies
{
    /// <summary>Furniture that a customer paid for and that the company still has to make, or that waits to be fetched.</summary>
    public sealed class FurnitureOrder
    {
        public long id;
        public long company;
        public long customer;

        /// <summary>What was ordered; when it is ready, exactly what waits.</summary>
        public string item;
        public long price;
        public long fee;

        /// <summary>The home it is brought to, 0 = fetched at the showroom.</summary>
        public int number;
        public bool ready;
        public DateTime until;
    }

    /// <summary>
    /// Orders in the showroom. The money waits apart from the first moment: it goes to the company when the box leaves its storage, or back to the customer.
    /// Every step is one stored change of the order, the money and the goods.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private readonly Dictionary<long, FurnitureOrder> furnitureOrders = new Dictionary<long, FurnitureOrder>();
        private readonly List<FurnitureOrder> overdue = new List<FurnitureOrder>();
        private long nextFurnitureOrder = 1;
        private float furnitureIn;

        private void AddWorkshop(LifeData data)
        {
            foreach (LifeRow r in data.Rows(FurnitureTables.Orders))
            {
                nextFurnitureOrder = Math.Max(nextFurnitureOrder, r.Long(0) + 1);
                furnitureOrders[r.Long(0)] = new FurnitureOrder
                {
                    id = r.Long(0), company = r.Long(1), customer = r.Long(2), item = r.Text(3), price = r.Long(4), fee = r.Long(5), number = r.Int(6), ready = r.Int(7) == 1, until = r.Time(8) ?? DateTime.UtcNow
                };
            }
            life.AddMenu("cofurniture", (p, a) => FromArg(a) != null && Runs(p, FromArg(a)) ? null : "Only for people who work here.", OrdersPage, OrdersAct);
            life.AddMenu("myfurniture", null, (p, a) => MyOrdersPage(p), (p, a, act, t) => MyOrdersAct(p, act));
        }

        private static void Write(LifeChange change, FurnitureOrder o)
        {
            change.Write(FurnitureTables.Orders, o.id, o.company, o.customer, o.item, o.price, o.fee, o.number, o.ready ? 1 : 0, o.until);
        }

        private void Drop(LifeChange change, FurnitureOrder o)
        {
            furnitureOrders.Remove(o.id);
            change.Delete(FurnitureTables.Orders, o.id);
        }

        public List<FurnitureOrder> OrdersOf(long customer)
        {
            List<FurnitureOrder> list = new List<FurnitureOrder>();
            foreach (FurnitureOrder o in furnitureOrders.Values)
            {
                if (o.customer == customer)
                {
                    list.Add(o);
                }
            }
            return list;
        }

        /// <summary>What a company still has to make.</summary>
        public List<FurnitureOrder> OrdersAt(Company c)
        {
            List<FurnitureOrder> list = new List<FurnitureOrder>();
            foreach (FurnitureOrder o in furnitureOrders.Values)
            {
                if (o.company == c.id && !o.ready)
                {
                    list.Add(o);
                }
            }
            return list;
        }

        private int AskedFor(Company c, string design)
        {
            int n = 0;
            foreach (FurnitureOrder o in furnitureOrders.Values)
            {
                n += o.company == c.id && !o.ready && WithoutStars(o.item) == design ? 1 : 0;
            }
            return n;
        }

        // ---------------------------------------------------------------- the customer

        public string OrderShown(LifePlayer player, Company c, Fitting f, int home, long seen)
        {
            StockPlace s = f.places[0];
            string no = WhyNotSold(player, c, s, seen) ?? (home != 0 ? life.Housing.WhyNotBring(player.owner, home) : null);
            if (no != null || OrdersAt(c).Count >= Furnish.most_orders_company || OrdersOf(player.owner).Count >= Furnish.most_orders_customer)
            {
                return no ?? (OrdersOf(player.owner).Count >= Furnish.most_orders_customer ? "You have enough orders open already." : "They have too much to do now. Try again later.");
            }
            FurnitureOrder o = new FurnitureOrder
            {
                id = nextFurnitureOrder++, company = c.id, customer = player.owner, item = s.item, price = s.price, fee = home != 0 ? Furnish.delivery_cents : 0, number = home, until = life.Now().AddHours(Furnish.order_hours)
            };
            LifeChange change = new LifeChange();
            no = PlayerPays(player, o.price + o.fee, player.payCash, Escrow, "Ordered at " + c.name, change, out _);
            if (no != null)
            {
                return no;
            }
            furnitureOrders.Add(o.id, o);
            Write(change, o);
            life.Store(change);
            life.TellOwner(c.owner, life.NameOf(player.owner) + " ordered a " + FurnitureBook.NameOf(o.item).ToLowerInvariant() + " at " + c.name + ".");
            return "Ordered and paid. You hear from them when it is ready; the Homes app shows your orders.";
        }

        private void ReadyRows(LifePlayer player, Company c, MenuPage page)
        {
            foreach (FurnitureOrder o in furnitureOrders.Values)
            {
                if (o.company == c.id && o.customer == player.owner && o.ready)
                {
                    page.Item("Your order is ready: take the " + FurnitureBook.NameOf(o.item).ToLowerInvariant(), "fetch " + o.id, Items.Find(o.item));
                }
            }
        }

        private string FetchOrder(LifePlayer player, Company c, long id)
        {
            if (!furnitureOrders.TryGetValue(id, out FurnitureOrder o) || !o.ready || o.customer != player.owner || o.company != c.id)
            {
                return "That is not waiting here.";
            }
            string no = life.Freight.WhyNoBox(player);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            Drop(change, o);
            life.Freight.GiveBox(player, o.item, 1, 0, change);
            life.Store(change);
            return "You carry the box: take it to your car or home.";
        }

        private MenuPage MyOrdersPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Furniture that you ordered" };
            foreach (FurnitureOrder o in OrdersOf(player.owner))
            {
                Company c = Find(o.company);
                string what = FurnitureBook.NameOf(o.item) + " at " + (c != null ? c.name : "a company that is gone");
                if (o.ready)
                {
                    page.Line(what + ": ready. Fetch it at " + (c?.premises != null ? ShopFloor.Address(c.premises.building) : "the showroom") + ".");
                }
                else
                {
                    page.Line(what + ": they are making it, at the latest " + DutchTime.FromUtc(o.until).ToString("d-M H:mm") + ".");
                    page.Button("Cancel that order and get " + Money.Format(o.price + o.fee) + " back", "cancel " + o.id, true);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("You ordered nothing.");
            }
            return page.Button("Back", "back");
        }

        private string MyOrdersAct(LifePlayer player, string act)
        {
            if (act.StartsWith("cancel ", StringComparison.Ordinal) && long.TryParse(act.Substring(7), out long id) && furnitureOrders.TryGetValue(id, out FurnitureOrder o) && o.customer == player.owner)
            {
                return o.ready ? "It is ready already." : PayBack(o, null);
            }
            life.GoTo("homes");
            return null;
        }

        /// <summary>The order ends and the customer has all of the money again.</summary>
        private string PayBack(FurnitureOrder o, string why)
        {
            LifeChange change = new LifeChange();
            Ready(Escrow);
            if (!Move(Escrow, MoneyKind.Bank, life.OpenAccount(o.customer), MoneyKind.Bank, o.price + o.fee, "Order cancelled", change))
            {
                LifeWorld.Log("WARNING: the money of furniture order " + o.id + " (" + (o.price + o.fee) + " cents) could not go back. The order stays.");
                return "That is not possible now.";
            }
            Drop(change, o);
            life.Store(change);
            if (why != null)
            {
                life.TellOwner(o.customer, "Your order of a " + FurnitureBook.NameOf(o.item).ToLowerInvariant() + " ended: " + why + ". You have " + Money.Format(o.price + o.fee) + " back.");
            }
            return "The order is cancelled. The money is back in the bank account.";
        }

        // ---------------------------------------------------------------- the company

        private MenuPage OrdersPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Orders at " + c.name, text = "The money comes when you send the box. A better one than was ordered is fine too." };
            foreach (FurnitureOrder o in OrdersAt(c))
            {
                string what = FurnitureBook.NameOf(o.item) + " for " + life.NameOf(o.customer) + ", " + Money.Format(o.price) + (o.number != 0 ? ", to be brought" : ", fetched here");
                page.Line(what + ". Before " + DutchTime.FromUtc(o.until).ToString("d-M H:mm") + ".");
                if (Fulfils(c, o, out _) != null)
                {
                    page.Item("Send it: " + FurnitureBook.NameOf(Fulfils(c, o, out _)).ToLowerInvariant(), "send " + o.id, Items.Find(o.item));
                }
                page.Button("Refuse, and give the money back", "refuse " + o.id, true);
            }
            if (page.rows.Count == 0)
            {
                page.Line("There are no orders now.");
            }
            return page;
        }

        /// <summary>What the company has for an order: the same design with at least as many stars, the plainest first. From the storage, or else ready in the showroom.</summary>
        private string Fulfils(Company c, FurnitureOrder o, out Fitting shown)
        {
            shown = null;
            for (int star = StarsOf(o.item); star <= Items.MostStars; star++)
            {
                string item = Items.WithStars(o.item, star).id;
                if (InCrates(c, item) > 0)
                {
                    return item;
                }
                shown = c.fittings.Find(f => f.kind == FittingKind.Showroom && f.placed && f.places[0] != null && f.places[0].item == item && f.places[0].Free > 0);
                if (shown != null)
                {
                    return item;
                }
            }
            return null;
        }

        private string OrdersAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            string[] parts = act.Split(' ');
            if (parts.Length != 2 || !long.TryParse(parts[1], out long id) || !furnitureOrders.TryGetValue(id, out FurnitureOrder o) || o.company != c.id || o.ready)
            {
                return "That order is gone.";
            }
            return parts[0] == "refuse" ? c.May(player.owner, Rights.Prices | Rights.Order) ? PayBack(o, c.name + " cannot make it") : "You may not refuse orders." : parts[0] == "send" ? SendOrder(player, c, o) : null;
        }

        public string SendOrder(LifePlayer player, Company c, FurnitureOrder o)
        {
            if (!InShop(player.client, c))
            {
                return "Do this inside the shop.";
            }
            if (c.frozen || c.closed)
            {
                return c.closed ? ClosedText(c) : "The town froze this company.";
            }
            string item = Fulfils(c, o, out Fitting shown);
            if (item == null)
            {
                return "You have none yet. Make one at the workbench.";
            }
            LifeChange change = new LifeChange();
            Ready(Escrow);
            Ready(c.Account);
            if (!Move(Escrow, MoneyKind.Bank, c.Account, MoneyKind.Bank, o.price, "Order: " + FurnitureBook.NameOf(item).ToLowerInvariant(), change))
            {
                return "The money of this order could not be moved. Ask an admin.";
            }
            if (shown != null)
            {
                shown.places[0].amount--;
                WritePlace(change, shown, 0);
            }
            else
            {
                TakeFromCrates(change, c, item, 1, out _);
            }
            bool brought = o.number != 0 && life.Housing.WhyNotBring(o.customer, o.number) == null;
            if (o.fee > 0)
            {
                // Nobody pays for a delivery to a home that they do not have any more.
                Move(Escrow, MoneyKind.Bank, brought ? WalletAccounts.External : life.OpenAccount(o.customer), MoneyKind.Bank, o.fee, brought ? "Delivery of furniture" : "No delivery: money back", change);
            }
            Earned(change, c, o.price, 0, false, o.customer, FurnitureBook.NameOf(item) + " ordered by " + life.NameOf(o.customer));
            if (brought)
            {
                Drop(change, o);
                life.Housing.Bring(o.customer, o.number, item, change);
            }
            else
            {
                o.item = item;
                o.ready = true;
                o.number = 0;
                o.until = life.Now().AddHours(Furnish.pickup_hours);
                Write(change, o);
            }
            life.Store(change);
            life.TellOwner(o.customer, "Your " + FurnitureBook.NameOf(item).ToLowerInvariant() + " from " + c.name + " is ready. " + (brought ? "It is on its way to " + HomeBook.Address(o.number) + "." : "Fetch it at " + ShopFloor.Address(c.premises.building) + "."));
            return "Sent. " + Money.Format(o.price) + " came in.";
        }

        /// <summary>Orders that took too long go back; finished ones that nobody fetched, or of a company without a showroom, go in a crate to the front door of the customer.</summary>
        private void FurnitureSecond()
        {
            furnitureIn -= 1f;
            if (furnitureIn > 0f || furnitureOrders.Count == 0)
            {
                return;
            }
            furnitureIn = 5f;
            overdue.Clear();
            foreach (FurnitureOrder o in furnitureOrders.Values)
            {
                Company c = Find(o.company);
                if (c == null || c.closed || c.premises == null || life.Now() >= o.until)
                {
                    overdue.Add(o);
                }
            }
            for (int i = 0; i < overdue.Count; i++)
            {
                FurnitureOrder o = overdue[i];
                if (!o.ready)
                {
                    PayBack(o, "it was not made in time");
                    continue;
                }
                LifeChange change = new LifeChange();
                Drop(change, o);
                CityGame.Freight.CrateDoor door = life.Freight.DoorOf(o.customer);
                life.Freight.Deliver(change, door, 0, o.customer, o.item, 1, 0, true);
                life.Store(change);
                life.TellOwner(o.customer, "Your " + FurnitureBook.NameOf(o.item).ToLowerInvariant() + " stands in a crate outside " + door.name + " now.");
            }
        }
    }
}
