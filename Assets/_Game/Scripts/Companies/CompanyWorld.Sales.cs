using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>A number of things from one place on a shelf, for the price they had when they were taken.</summary>
    public sealed class BasketLine
    {
        public Fitting fitting;
        public int place;
        public string item;
        public int amount;
        public long price;
    }

    public sealed class Basket
    {
        public Company company;

        /// <summary>The stall on the market that all of it is from, or null for the shop.</summary>
        public MarketStall stall;
        public readonly List<BasketLine> lines = new List<BasketLine>();
        public double since;

        public long Total
        {
            get
            {
                long sum = 0;
                for (int i = 0; i < lines.Count; i++)
                {
                    sum += lines[i].price * lines[i].amount;
                }
                return sum;
            }
        }

        public int Things
        {
            get
            {
                int n = 0;
                for (int i = 0; i < lines.Count; i++)
                {
                    n += lines[i].amount;
                }
                return n;
            }
        }

        /// <summary>What is in it, like "2 x apple, 1 loaf of bread": the same things are added up, also from different places.</summary>
        public string Text()
        {
            string text = string.Empty;
            for (int i = 0; i < lines.Count; i++)
            {
                int n = 0;
                bool first = true;
                for (int k = 0; k < lines.Count; k++)
                {
                    if (lines[k].item == lines[i].item)
                    {
                        first &= k >= i;
                        n += lines[k].amount;
                    }
                }
                text += first ? (text.Length > 0 ? ", " : string.Empty) + ItemService.Amount(lines[i].item, n) : string.Empty;
            }
            return text;
        }

        /// <summary>Something in it is from this place.</summary>
        public bool Has(Fitting fitting, int place)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].fitting == fitting && lines[i].place == place)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// Buying in a player shop. What somebody takes is only set apart for them: it stays on the shelf in the books until it is paid. Paying moves the
    /// goods, the money, the card fee and the tax in one stored change, so a crash or a broken connection can never lose or double anything.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const double BasketSeconds = 900d;

        private readonly Dictionary<ulong, Basket> baskets = new Dictionary<ulong, Basket>();

        private void AddSaleMenus()
        {
            life.AddMenu("till", AtFitting, TillPage, TillAct);
            life.AddMenu("scan", AtFitting, ScanPage, ScanAct);
            life.AddMenu("fitroom", AtFitting, FitRoomPage, FitRoomAct);
            life.AddMenu("ownmade", AtFitting, OwnMadePage, OwnMadeAct);
        }

        public Basket BasketOf(ulong client)
        {
            return baskets.TryGetValue(client, out Basket b) ? b : null;
        }

        private MenuPage GoodsPage(LifePlayer player, Company c, Fitting f)
        {
            MenuPage page = new MenuPage { title = c.name };
            Basket basket = BasketOf(player.client);
            page.text = basket != null && basket.company == c ? "In your basket: " + basket.Things + " things, " + Money.Format(basket.Total) + ". Pay at the " + TillText(c) + (c.Can(Ability.Dresses) && c.Has(FittingKind.FittingRoom, true) ? ", or try it on in a fitting room first." : ".") : "Take what you want and pay at the " + TillText(c) + (c.Can(Ability.Dresses) && c.Has(FittingKind.FittingRoom, true) ? ". You can try it on in a fitting room first." : ".");
            GoodsRows(page, player, f);
            DesignRows(page, f);
            if (Runs(player, c))
            {
                page.Button("Back to filling the " + ShopFloor.NameOf(f.kind).ToLowerInvariant(), "back");
            }
            return page;
        }

        /// <summary>What can be bought from a shelf or a stall.</summary>
        private static void GoodsRows(MenuPage page, LifePlayer player, Fitting f)
        {
            int count = 0;
            for (int i = 0; i < f.places.Length; i++)
            {
                StockPlace s = f.places[i];
                if (s != null && s.Free > 0 && s.price > 0)
                {
                    count++;
                    page.Item(Items.NameOf(s.item) + "   " + Money.Format(s.price) + "   (" + s.Free + " left)", "take " + i, s.item);
                }
            }
            if (count == 0)
            {
                page.Line(f.kind == FittingKind.Stall ? "There is nothing on the stall now." : "This " + ShopFloor.NameOf(f.kind).ToLowerInvariant() + " is empty.");
            }
            page.Button("How many at a time: " + player.buyCount, "number");
        }

        private static void NextCount(LifePlayer player)
        {
            player.buyCount = player.buyCount == 1 ? 2 : player.buyCount == 2 ? 5 : 1;
        }

        public string TakeGoods(LifePlayer player, Company c, Fitting f, int place, int number)
        {
            StockPlace s = place >= 0 && place < f.places.Length ? f.places[place] : null;
            MarketStall stall = StallOf(f);
            if (stall == null && f.kind != FittingKind.Shelf && f.kind != FittingKind.ClothesRack || !(stall != null ? StallOpen(stall) : IsOpen(c)) && !Runs(player, c))
            {
                return stall != null ? "The market is closed." : "The shop is closed.";
            }
            Basket basket = BasketOf(player.client);
            if (basket != null && (basket.company != c || basket.stall != stall))
            {
                return "Pay for what is in your basket first.";
            }
            if (s == null || s.Free <= 0 || s.price <= 0)
            {
                return "Somebody was faster: there is none left.";
            }
            ItemDef def = Items.Find(s.item);
            number = Math.Max(1, Math.Min(Math.Min(number, s.Free), def.stack == 1 ? 1 : 10));
            basket = basket ?? new Basket { company = c, stall = stall };
            BasketLine line = basket.lines.Find(l => l.fitting == f && l.place == place && l.price == s.price);
            BasketLine trial = new BasketLine { fitting = f, place = place, item = s.item, amount = number, price = s.price };
            basket.lines.Add(trial);
            bool fits = Fits(player, basket);
            basket.lines.Remove(trial);
            if (!fits)
            {
                return "You cannot carry that: your pockets are full.";
            }
            if (line != null)
            {
                line.amount += number;
            }
            else
            {
                basket.lines.Add(trial);
            }
            basket.since = life.Clock();
            baskets[player.client] = basket;
            s.reserved += number;
            Floored(c);
            life.Notify(player.owner, LifeView.Task);
            return ItemService.Amount(s.item, number) + " in your basket.";
        }

        /// <summary>All that is in the basket goes in the pockets together. A first backpack is worn and needs no room.</summary>
        private bool Fits(LifePlayer player, Basket basket)
        {
            Pack pack = life.Items.PackOf(player.owner);
            Dictionary<string, int> wanted = new Dictionary<string, int>();
            for (int i = 0; i < basket.lines.Count; i++)
            {
                wanted[basket.lines[i].item] = (wanted.TryGetValue(basket.lines[i].item, out int n) ? n : 0) + basket.lines[i].amount;
            }
            int empty = 0;
            for (int i = 0; i < pack.Size; i++)
            {
                empty += pack.ItemAt(i) == null ? 1 : 0;
            }
            foreach (KeyValuePair<string, int> pair in wanted)
            {
                ItemDef def = Items.Find(pair.Key);
                int left = pair.Value;
                for (int i = 0; i < pack.Size; i++)
                {
                    left -= pack.ItemAt(i) == def.id ? def.stack - pack.CountAt(i) : 0;
                }
                empty -= left > 0 ? (left + def.stack - 1) / def.stack : 0;
            }
            return empty >= 0;
        }

        // ---------------------------------------------------------------- the till

        private MenuPage TillPage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out Fitting f, out _);
            MenuPage page = new MenuPage { title = c.name };
            Basket basket = BasketOf(player.client);
            if (basket != null && basket.company == c)
            {
                for (int i = 0; i < basket.lines.Count; i++)
                {
                    BasketLine l = basket.lines[i];
                    page.Line(ItemService.Amount(l.item, l.amount) + "   " + Money.Format(l.price * l.amount));
                }
                page.text = "Total: " + Money.Format(basket.Total);
                string nobody = WhyNoCashier(c);
                if (nobody == null)
                {
                    page.Button("Pay with your bank card", "card");
                    page.Button("Pay with cash", "cash");
                }
                else
                {
                    page.Line(nobody);
                }
                page.Button("Put everything back", "back");
            }
            else
            {
                page.text = Cashier(c) ?? (c.Can(Ability.Counter) ? WhyNoCashier(c) ?? "The town workers help you today." : "Take something from a shelf first. You can pay here yourself.");
            }
            GuestRows(page, player, c);
            OwnMadeRow(page, player, c);
            RobRow(player, c, page);
            life.Crime.TillRows(player, c, page);
            if (c.Can(Ability.Repairs))
            {
                page.Button("Have a car repaired or tuned", "cars");
            }
            if (c.Can(Ability.SellsCars))
            {
                page.Button("Sell my car to " + c.name, "sellcar");
            }
            if (c.Works(player.owner))
            {
                if (player.duty == c.Duty)
                {
                    page.Line("You are at work: " + life.MinutesToday(player.owner, c.Duty) + " minutes today.");
                }
                page.Button(player.duty == c.Duty ? "Stop working" : "Start working", player.duty == c.Duty ? "stop" : "start");
            }
            if (c.May(player.owner, Rights.Register))
            {
                page.Button(c.premises.open ? "Turn the sign to closed" : "Turn the sign to open", "sign");
            }
            if (c.May(player.owner, Rights.Manage))
            {
                page.Button("Fittings: put down, move, pick up", "fit");
            }
            if (c.May(player.owner, Rights.Office))
            {
                page.Button("Company overview", "company");
            }
            return page;
        }

        /// <summary>Who helps customers now, or null when nobody is at work.</summary>
        private string Cashier(Company c)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].duty == c.Duty)
                {
                    return life.NameOf(life.Players[i].owner) + " helps you today.";
                }
            }
            return null;
        }

        private string TillAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out _);
            if (f.kind != FittingKind.Register)
            {
                return null;
            }
            switch (act)
            {
                case "card": return WhyNoCashier(c) ?? Checkout(player, c, false);
                case "cash": return WhyNoCashier(c) ?? Checkout(player, c, true);
                case "back":
                    EmptyBasket(player.client, null);
                    return "You put everything back.";
                case "ownmade":
                    life.GoTo("ownmade:" + c.id + "." + f.id);
                    return null;
                case "cars":
                    life.GoTo("cargarage:" + c.id);
                    return null;
                case "sellcar":
                    life.GoTo("dealersell:" + c.id);
                    return null;
                case "rob": return StartRobbery(player, c);
                case "wash": return life.Crime.Wash(player, c);
                case "audit": return life.Crime.Audit(player, c);
                case "start": return StartWork(player, c);
                case "stop": return player.duty == c.Duty ? life.ClockOut(player) : null;
                case "sign": return SetOpen(player, c, !c.premises.open);
                case "fit":
                    life.GoTo("fit:" + c.id);
                    return null;
                case "company":
                    life.GoTo("co:" + c.id);
                    return null;
                default: return GuestAct(player, c, act);
            }
        }

        /// <summary>Pays the basket. Only the chosen way of paying is used: the customer sees what happens.</summary>
        public string Checkout(LifePlayer player, Company c, bool cash)
        {
            Basket basket = BasketOf(player.client);
            if (basket == null || basket.company != c || basket.lines.Count == 0)
            {
                return "Your basket is empty.";
            }
            if (c.frozen)
            {
                return "The town froze this company: nothing can be sold now.";
            }
            if (!Fits(player, basket))
            {
                return "You cannot carry all of that. Make room, or put it back.";
            }
            long total = basket.Total;
            Ready(c.Account);
            LifeChange change = new LifeChange();
            if (!Move(life.WalletOf(player.client), cash ? MoneyKind.Cash : MoneyKind.Bank, c.Account, MoneyKind.Bank, total, "Shop: " + c.name, change))
            {
                return cash && DirtyCash.In(life.WalletOf(player.client), total) ? "The register does not take these notes: they are stolen." : cash ? "You do not have " + Money.Format(total) + " in cash." : "Your card is refused: there is not " + Money.Format(total) + " in your bank account.";
            }
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < basket.lines.Count; i++)
            {
                BasketLine l = basket.lines[i];
                pack.Put(Items.Find(l.item), l.amount, change, DesignItem.Mark(l.item, MarkOut(l.fitting, l.fitting.places[l.place].mark)));
            }
            baskets.Remove(player.client);
            life.Clothing.StopTrying(player.client);
            HelpedByWorker(change, c);
            Sold(change, c, basket, cash ? 0 : Money.CardFee(total), false, player.owner, life.NameOf(player.owner));
            life.Items.Done(player.owner, change);
            life.Notify(player.owner, LifeView.Task);
            return "Paid " + Money.Format(total) + (cash ? " in cash" : " by card") + ". Thank you!";
        }

        /// <summary>
        /// The part that every sale shares, to players and to town people: the goods leave the shelf, the card fee and the tax are paid from what came in, and
        /// the books are kept. The money of the customer is already in the account of the company.
        /// </summary>
        private void Sold(LifeChange change, Company c, Basket basket, long fee, bool npc, long account, string who)
        {
            string text = basket.Text() + " to " + who;
            for (int i = 0; i < basket.lines.Count; i++)
            {
                BasketLine l = basket.lines[i];
                StockPlace s = l.fitting.places[l.place];
                s.amount -= l.amount;
                s.reserved -= l.amount;
                WritePlace(change, l.fitting, l.place);
            }
            Earned(change, c, basket.Total, fee, npc, account, text);
        }

        /// <summary>The books of a sale: the card fee and the tax go off, and pay that is still owed goes first. The money is already in the account.</summary>
        private void Earned(LifeChange change, Company c, long total, long fee, bool npc, long account, string text)
        {
            long tax = CompanyRules.Part(total, SalesTax);
            Ready(WalletAccounts.Government);
            Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, fee, "Card fee", change);
            Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, tax, "Sales tax " + c.name, change);
            Book(change, c, npc ? "sale-town" : "sale", total - fee - tax, tax, account, text + (fee > 0 ? ", card fee " + Money.Format(fee) : string.Empty));
            BookTown(change, "sales tax", tax, c.id, c.name);
            CompanyDay day = DayOf(c.id, Today);
            day.npc += npc ? total : 0;
            day.player += npc ? 0 : total;
            day.sales++;
            day.tax += tax;
            WriteDay(change, day);
            SettleOwed(change, c.id);
            Floored(c);
            life.Notify(c.owner, LifeView.Phone);
        }

        // ---------------------------------------------------------------- putting back

        private static void Release(Basket basket)
        {
            for (int i = 0; i < basket.lines.Count; i++)
            {
                StockPlace s = basket.lines[i].fitting.places[basket.lines[i].place];
                if (s != null)
                {
                    s.reserved = Math.Max(0, s.reserved - basket.lines[i].amount);
                }
            }
            basket.lines.Clear();
        }

        /// <summary>Everything somebody took goes back on the shelf.</summary>
        public void EmptyBasket(ulong client, string why)
        {
            Basket basket = BasketOf(client);
            if (basket == null)
            {
                return;
            }
            Release(basket);
            baskets.Remove(client);
            life.Clothing.StopTrying(client);
            Floored(basket.company);
            life.Notify(life.OwnerOf(client), LifeView.Task);
            if (why != null)
            {
                life.Tell(client, why);
            }
        }

        private void EmptyBaskets(Predicate<Basket> which, string why)
        {
            List<ulong> all = new List<ulong>();
            foreach (KeyValuePair<ulong, Basket> pair in baskets)
            {
                if (which(pair.Value))
                {
                    all.Add(pair.Key);
                }
            }
            for (int i = 0; i < all.Count; i++)
            {
                EmptyBasket(all[i], why);
            }
        }

        private readonly List<ulong> leaving = new List<ulong>();

        private void BasketSecond()
        {
            leaving.Clear();
            foreach (KeyValuePair<ulong, Basket> pair in baskets)
            {
                bool near = pair.Value.stall != null ? AtStall(pair.Key, pair.Value.stall.index, MarketPlan.Reach + 2f) : InShop(pair.Key, pair.Value.company, 1f);
                if (!near || life.Blocked(pair.Key) != null || life.Clock() - pair.Value.since > BasketSeconds)
                {
                    leaving.Add(pair.Key);
                }
            }
            for (int i = 0; i < leaving.Count; i++)
            {
                EmptyBasket(leaving[i], "You did not pay, so your things were put back.");
            }
        }
    }
}
