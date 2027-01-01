using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>The Company app on the phone, and the company accounts in the bank app and at cash machines.</summary>
    public sealed partial class CompanyWorld
    {
        private const int BooksOnPhone = 25;

        private void AddPhoneMenus()
        {
            life.AddMenu("company", null, (p, a) => HomePage(p), (p, a, act, t) => HomeAct(p, act));
            life.AddMenu("co", For(Rights.Office), OverviewPage, OverviewAct);
            life.AddMenu("costock", For(Rights.Prices | Rights.Order), StockPage, StockAct);
            life.AddMenu("coprice", For(Rights.Prices), PricePage, PriceAct);
            life.AddMenu("cobooks", For(Accounts), BooksPage, (p, a, act, t) => BackTo(a));
            life.AddMenu("cobank", null, (p, a) => BankPage(p), BankAct);
            life.AddMenu("comoney", For(Accounts), MoneyPage, MoneyAct);
        }

        /// <summary>Who sees the account and the books. Taking money out is only for the owner and people with the box "Money".</summary>
        private const int Accounts = Rights.Money | Rights.Manage;

        private string BackTo(string arg)
        {
            life.GoTo("co:" + arg.Split('.')[0]);
            return null;
        }

        private MenuPage HomePage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Company" };
            foreach (Company c in With(player.owner, Rights.Office))
            {
                page.Button(c.name + "   " + (c.owner == player.owner ? c.type.name : RoleName(c, c.StaffOf(player.owner))), "open " + c.id);
            }
            InviteRows(player, page);
            foreach (Company c in companies.Values)
            {
                if (c.Works(player.owner))
                {
                    page.Line("You work for " + c.name + " as " + RoleName(c, c.StaffOf(player.owner)).ToLowerInvariant() + ", " + Money.Format(c.StaffOf(player.owner).pay) + " a day. You may: "
                        + Rights.Text(c.StaffOf(player.owner).rights) + ". Today: "
                        + life.MinutesToday(player.owner, c.Duty) + " minutes" + (player.duty == c.Duty ? ", at work now." : "."));
                    if (player.duty == c.Duty)
                    {
                        page.Button("Stop working for now", "stop " + c.id);
                    }
                    page.Button("Quit at " + c.name, "quit " + c.id, true);
                }
                if (c.Can(Ability.Repairs) && c.May(player.owner, Rights.Repair) && c.owner != player.owner)
                {
                    page.Button("Cars to repair at " + c.name, "garage " + c.id);
                }
                if (HasKey(player.owner, c))
                {
                    page.Button("Give a key of " + c.name + " (you have " + c.keys[player.owner] + ") to the person in front of you", "key " + c.id);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("You have no company yet. Start one at the company desk in the town hall, or look for work at the job board there.");
            }
            page.Button("Order food by phone", "food");
            return page.Button("Auction of closed companies", "auction");
        }

        private string HomeAct(LifePlayer player, string act)
        {
            if (act == "auction" || act == "food")
            {
                life.GoTo(act);
                return null;
            }
            Company c = Chosen(act, "open ");
            if (c != null)
            {
                life.GoTo("co:" + c.id);
                return null;
            }
            c = Chosen(act, "key ");
            if (c != null)
            {
                return GiveKey(player, c);
            }
            c = Chosen(act, "garage ");
            if (c != null)
            {
                life.GoTo("cogarage:" + c.id);
                return null;
            }
            c = Chosen(act, "stop ");
            if (c != null)
            {
                return player.duty == c.Duty ? life.ClockOut(player) : null;
            }
            c = Chosen(act, "quit ");
            if (c == null)
            {
                return InviteAct(player, act);
            }
            Staff s = c.StaffOf(player.owner);
            if (s == null || s.state != StaffState.Works)
            {
                return "You do not work there.";
            }
            PartWays(c, s);
            life.TellOwner(c.owner, life.NameOf(player.owner) + " does not work for " + c.name + " any more.");
            return "You quit at " + c.name + ".";
        }

        // ---------------------------------------------------------------- one company

        private MenuPage OverviewPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            CompanyDay day = DayOf(c.id, Today);
            Premises p = c.premises;
            bool money = c.May(player.owner, Accounts);
            MenuPage page = new MenuPage { title = c.name };
            page.text = c.type.name + (money ? ". Account: " + Money.Format(Funds(c)) : string.Empty) + "\nToday: " + Money.Format(day.npc + day.player) + " from " + day.sales + " sales (town people "
                + Money.Format(day.npc) + ", players " + Money.Format(day.player) + "), tax " + Money.Format(day.tax) + "\n" + (p == null ? c.Can(Ability.Farms) ? "The Fields app says what to do next. A farm needs no building." : "No building. The town hall rents them out."
                : ShopFloor.Address(p.building) + ": " + (IsOpen(c) ? "open now" : p.open && !c.frozen ? "closed until " + p.from + " o'clock" : "closed") + ", hours "
                + (p.from == p.until ? "all day" : p.from + "-" + p.until) + "\nRent: " + Money.Format(Rules.rent_per_day_cents) + " at midnight" + (p.unpaidDays > 0 ? ". NOT PAID for " + p.unpaidDays + " day(s), at "
                + Rules.rent_unpaid_days + " the building is gone" : string.Empty));
            if (c.frozen)
            {
                page.Line("The town froze this company. It cannot sell, buy or pay until an admin ends that.");
            }
            if (c.closed)
            {
                page.Line(ClosedText(c));
            }
            if (c.owed.Count > 0)
            {
                long sum = 0;
                for (int i = 0; i < c.owed.Count; i++)
                {
                    sum += c.owed[i].cents;
                }
                page.Line("Pay that is still owed: " + Money.Format(sum) + ". It is paid as soon as there is money." + (c.closed ? string.Empty : " After " + Rules.wage_unpaid_days + " days the company closes and its goods are auctioned."));
            }
            StallRows(page, c);
            if (p != null && c.May(player.owner, Rights.Register))
            {
                page.Button(p.open ? "Close the shop" : "Open the shop", "sign");
            }
            if (c.May(player.owner, Rights.Prices | Rights.Order))
            {
                page.Button("Stock and prices", "stock");
            }
            if (c.May(player.owner, Rights.Hire))
            {
                page.Button("Staff and roles", "staff");
            }
            if (c.Can(Ability.Repairs))
            {
                page.Button("Garage: cars, towing and what you ask", "garage");
            }
            if (c.Can(Ability.SellsCars) && c.May(player.owner, Rights.SellCars))
            {
                page.Button("Cars: order, show and sell", "dealer");
            }
            page.Button("Vehicles", "vehicles");
            if (money)
            {
                page.Button("Money: put in, take out", "money");
                page.Button("Books", "books");
            }
            if (c.May(player.owner, Rights.Manage))
            {
                page.Button("Town workers: " + (c.workers.hired ? "hired" : "none"), "workers");
            }
            if (p != null && c.May(player.owner, Rights.Manage))
            {
                if (InShop(player.client, c))
                {
                    page.Button("Fittings: put down, move, pick up", "fit");
                    page.Button("Decorate: furniture, lamps and pictures", "decorate");
                }
                page.input = "Opening hours, like 9-18";
                page.Button("Set these opening hours", "typed hours");
                if (c.owner == player.owner)
                {
                    page.Button("End the rent of " + ShopFloor.Address(p.building), "end", true);
                }
            }
            return page;
        }

        private string OverviewAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            switch (act)
            {
                case "sign": return c.premises == null ? null : SetOpen(player, c, !c.premises.open);
                case "typed hours": return SetHours(player, c, typed);
                case "end": return EndRent(player, c);
                case "stock": life.GoTo("costock:" + c.id); return null;
                case "staff": life.GoTo("costaff:" + c.id); return null;
                case "vehicles": life.GoTo("covehicles:" + c.id); return null;
                case "garage": life.GoTo("cogarage:" + c.id); return null;
                case "dealer": life.GoTo("codealer:" + c.id); return null;
                case "money": life.GoTo("comoney:" + c.id); return null;
                case "books": life.GoTo("cobooks:" + c.id); return null;
                case "workers": life.GoTo("coworkers:" + c.id); return null;
                case "decorate" when c.premises != null: life.GoTo(Housing.HousingWorld.FurnishKey(c.premises.building)); return null;
                case "fit": life.GoTo("fit:" + c.id); return null;
                default: return null;
            }
        }

        private MenuPage StockPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Stock of " + c.name, text = "Choose something to change its price." };
            Dictionary<string, int> shelves = new Dictionary<string, int>();
            Dictionary<string, long> prices = new Dictionary<string, long>();
            Dictionary<string, int> crates = new Dictionary<string, int>();
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    if (s == null)
                    {
                        continue;
                    }
                    Dictionary<string, int> into = Sells(f.kind) ? shelves : crates;
                    into[s.item] = (into.TryGetValue(s.item, out int n) ? n : 0) + s.amount;
                    if (Sells(f.kind))
                    {
                        prices[s.item] = s.price;
                    }
                }
            }
            foreach (KeyValuePair<string, int> pair in shelves)
            {
                ItemDef def = Items.Find(pair.Key);
                page.Item(Items.NameOf(pair.Key) + "   " + Money.Format(prices[pair.Key]) + "   " + pair.Value + (HasStall(c) ? " on the shelves and the stall" : " on the shelves") + (crates.TryGetValue(pair.Key, out int back) ? ", " + back + " in the back" : string.Empty),
                    "price " + pair.Key, pair.Key);
            }
            foreach (KeyValuePair<string, int> pair in crates)
            {
                if (!shelves.ContainsKey(pair.Key))
                {
                    page.Line(ItemService.Amount(pair.Key, pair.Value) + " in the back only");
                }
            }
            if (c.boxes[1].Count > 0)
            {
                page.Line("At the wholesale desk: " + BoxText(c, 1));
            }
            if (c.boxes[0].Count > 0)
            {
                page.Line("In the storage at the town hall: " + BoxText(c, 0));
            }
            for (int i = 0; i < c.orders.Count; i++)
            {
                page.Line("On its way: " + ItemService.Amount(c.orders[i].item, c.orders[i].amount));
            }
            if (page.rows.Count == 0)
            {
                page.Line("There is nothing yet. The wholesale desk is in the harbour office.");
            }
            return page.Button("Back", "back");
        }

        private string StockAct(LifePlayer player, string arg, string act, string typed)
        {
            if (!act.StartsWith("price ", StringComparison.Ordinal))
            {
                return BackTo(arg);
            }
            life.GoTo("coprice:" + arg + "." + act.Substring(6));
            return null;
        }

        private MenuPage PricePage(LifePlayer player, string arg)
        {
            // Goods with stars have a dot in their name.
            string[] parts = arg.Split(new[] { '.' }, 2);
            ItemDef def = Items.Find(parts.Length == 2 ? parts[1] : null);
            MenuPage page = new MenuPage { title = def != null ? Items.NameOf(parts[1]) : "Price" };
            if (def != null)
            {
                page.text = "The price is " + Money.Format(FirstPrice(FromArg(parts[0]), parts[1])) + ". " + Hint(parts[1]);
                page.input = "New price, like 1.25";
                page.Button("Set this price", "typed price");
            }
            return page.Button("Back", "back");
        }

        private string PriceAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = arg.Split(new[] { '.' }, 2);
            if (act == "typed price" && parts.Length == 2)
            {
                return SetPrice(player, FromArg(parts[0]), parts[1], typed);
            }
            life.GoTo("costock:" + parts[0]);
            return null;
        }

        private MenuPage BooksPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Books of " + c.name, text = "The newest first. Sales are shown after the sales tax, which is " + TaxText + "% now." };
            for (int i = c.books.Count - 1; i >= Math.Max(0, c.books.Count - BooksOnPhone); i--)
            {
                BookLine b = c.books[i];
                page.Line(DutchTime.FromUtc(b.at).ToString("d-M HH:mm") + "   " + (b.amount > 0 ? "+" : string.Empty) + (b.amount != 0 ? Money.Format(b.amount) + "   " : string.Empty) + b.detail);
            }
            return page.Button("Back", "back");
        }

        // ---------------------------------------------------------------- the bank

        private MenuPage BankPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Company accounts", text = "Your own account: " + Money.Format(Wallets.Service.GetBank(life.WalletOf(player.client))) };
            foreach (Company c in With(player.owner, Accounts))
            {
                page.Button(c.name + "   " + Money.Format(Funds(c)), "open " + c.id);
            }
            return page.rows.Count > 0 ? page : page.Line("You run no company.");
        }

        private string BankAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = Chosen(act, "open ");
            if (c != null)
            {
                life.GoTo("comoney:" + c.id);
            }
            return null;
        }

        private MenuPage MoneyPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            MenuPage page = new MenuPage { title = "Account of " + c.name };
            page.text = "In the account: " + Money.Format(Funds(c)) + "\nYour own bank account: " + Money.Format(Wallets.Service.GetBank(life.WalletOf(player.client)));
            page.input = "Amount, like 50";
            page.Button("Put this in the company", "typed in");
            if (c.May(player.owner, Rights.Money))
            {
                page.Button("Take this out to your own account", "typed out");
            }
            return page.Button("To the company", "back");
        }

        private string MoneyAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            if (act != "typed in" && act != "typed out")
            {
                return BackTo(arg);
            }
            return !Money.TryParseEuros(typed, out long cents) || cents <= 0 ? "Type an amount, like 50 or 12.50." : act == "typed in" ? PutIn(player, c, cents) : TakeOut(player, c, cents);
        }

        public string PutIn(LifePlayer player, Company c, long cents)
        {
            LifeChange change = new LifeChange();
            Ready(c.Account);
            if (!c.May(player.owner, Accounts) || !Move(life.WalletOf(player.client), MoneyKind.Bank, c.Account, MoneyKind.Bank, cents, "To " + c.name, change))
            {
                return "You do not have " + Money.Format(cents) + " in your bank account.";
            }
            Book(change, c, "put in", cents, 0, player.owner, "From " + life.NameOf(player.owner));
            PutOwn(c, cents, change);
            int paid = c.frozen ? 0 : PayOwed(c, change);
            if (c.premises != null && c.premises.unpaidDays > 0 && !c.frozen)
            {
                PayRent(c, change);
                WritePremises(change, c);
            }
            foreach (CompanyVehicle v in VehiclesOf(c))
            {
                if (v.unpaid > 0 && !c.frozen)
                {
                    PayVehicleRent(c, v, change);
                }
            }
            life.Store(change);
            if (!c.frozen)
            {
                life.Farms.PayOpenRent(c);
            }
            Refresh(c);
            Reopen(c);
            return Money.Format(cents) + " is in the account of " + c.name + "." + (paid > 0 ? " Pay that was owed is paid." : string.Empty);
        }

        public string TakeOut(LifePlayer player, Company c, long cents)
        {
            if (!c.May(player.owner, Rights.Money) || c.frozen)
            {
                return c.frozen ? "The town froze this company." : "You may not take money out.";
            }
            if (c.owed.Count > 0 || c.premises != null && c.premises.unpaidDays > 0 || VehiclesOf(c).Exists(v => v.unpaid > 0) || life.Farms.OwesRent(c))
            {
                return "First the rent and the pay that is still owed must be paid.";
            }
            string kept = KeptForPay(c, cents);
            if (kept != null)
            {
                return kept;
            }
            LifeChange change = new LifeChange();
            Ready(c.Account);
            if (!Move(c.Account, MoneyKind.Bank, life.WalletOf(player.client), MoneyKind.Bank, cents, "From " + c.name, change))
            {
                return NotEnough(c, cents);
            }
            Book(change, c, "taken out", -cents, 0, player.owner, "To " + life.NameOf(player.owner));
            TakeProfit(c, player.owner, cents, change);
            life.Store(change);
            Refresh(c);
            if (player.owner != c.owner)
            {
                life.TellOwner(c.owner, life.NameOf(player.owner) + " took " + Money.Format(cents) + " out of the account of " + c.name + ".");
            }
            return Money.Format(cents) + " is in your own bank account.";
        }

        // ---------------------------------------------------------------- the corner of the screen

        public void FillTask(LifePlayer player, TaskView view)
        {
            Company work = OfDuty(player.duty);
            Basket basket = BasketOf(player.client);
            if (work != null)
            {
                view.Todo("At work: " + work.name + ".");
            }
            if (basket != null)
            {
                view.Say("Basket: " + basket.Things + (basket.Things == 1 ? " thing, " : " things, ") + Money.Format(basket.Total) + ". Pay at the cash register.");
            }
        }
    }
}
