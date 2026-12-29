using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>The Homes app on the phone. The page of one home is also what somebody sees at its front door.</summary>
    public sealed partial class HousingWorld
    {
        private const int OnPage = 12;

        private void AddMenus()
        {
            life.AddMenu("homes", null, (p, a) => HomesPage(p), (p, a, act, t) => HomesAct(p, act));
            life.AddMenu("homefind", null, (p, a) => FindPage(), (p, a, act, t) => Go(act));
            life.AddMenu("homelist", null, ListPage, (p, a, act, t) => Go(act));
            life.AddMenu("home", (p, a) => Look(NumberIn(a))?.Spot != null ? null : "There is no such home.", (p, a) => HomePage(p, Look(NumberIn(a))), (p, a, act, t) => HomeAct(p, Look(NumberIn(a)), act));
            life.AddMenu("homemine", Mine, (p, a) => MinePage(p, Look(NumberIn(a))), (p, a, act, t) => MineAct(p, Look(NumberIn(a)), act));
            life.AddMenu("homeoffer", (p, a) => Look(NumberIn(a))?.owner == p.owner ? null : "That is not your home.", OfferPage, OfferAct);
            life.AddMenu("homepaint", (p, a) => Look(NumberIn(a)) != null && MayPaint(Look(NumberIn(a)), p.owner) ? null : "You need permission of the landlord for that.", PaintPage, PaintAct);
            life.AddMenu("homebank", null, (p, a) => BankPage(p), BankAct);
            life.AddMenu("piece", (p, a) => WhyClosed(p, PieceIn(p, a)), ThingsPage, (p, a, act, t) => ThingsAct(p, a, act));
            life.AddMenu("own", (p, a) => MayMove(p, PieceIn(p, a)), (p, a) => OwnPage(p, PieceIn(p, a)), (p, a, act, t) => OwnAct(p, PieceIn(p, a), act));
            AddLivingMenus();
        }

        private string Mine(LifePlayer player, string arg)
        {
            Home h = Look(NumberIn(arg));
            return h != null && (h.Lives(player.owner) || h.owner == player.owner) ? null : "That is not your home.";
        }

        /// <summary>A button that only opens another page: "go homefind".</summary>
        private string Go(string act)
        {
            if (act.StartsWith("go ", StringComparison.Ordinal))
            {
                life.GoTo(act.Substring(3));
            }
            return null;
        }

        private static long NumberAfter(string act, string word)
        {
            return act.StartsWith(word + " ", StringComparison.Ordinal) && long.TryParse(act.Substring(word.Length + 1), out long n) ? n : -1;
        }

        // ---------------------------------------------------------------- the first page

        private string RoleIn(Home h, long account)
        {
            return h.let != null && h.let.tenant == account ? "you rent it for " + Money.Format(h.let.rent) + " a day" + (h.let.owed > 0 ? ", " + Money.Format(h.let.owed) + " NOT PAID" : string.Empty)
                : h.mates.Contains(account) ? "you live with " + life.NameOf(h.Head) + (h.let != null ? ", your part is " + Money.Format(ShareOf(h)) + " a day" : string.Empty)
                : h.let != null ? life.NameOf(h.let.tenant) + " rents it for " + Money.Format(h.let.rent) + " a day" : "yours" + (h.saleCents > 0 ? ", for sale" : string.Empty) + (h.rentCents > 0 ? ", for rent" : string.Empty);
        }

        private MenuPage HomesPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Homes" };
            for (int i = 0; i < invites.Count; i++)
            {
                if (invites[i].account == player.owner && Look(invites[i].number) is Home to && !to.Empty)
                {
                    page.Line(life.NameOf(to.Head) + " asks you to come and live at " + to.Address + "." + (to.let != null ? " Your part of the rent is " + Money.Format(ShareWithOneMore(to)) + " a day." : " It costs you nothing."));
                    page.Button("Yes, live there", "join " + to.number).Button("No", "nojoin");
                }
            }
            for (int i = 0; i < viewers.Count; i++)
            {
                if (Look(viewers[i].number) is Home h && Hosts(h).Contains(player.owner))
                {
                    page.Button("Let " + life.NameOf(viewers[i].account) + " look inside " + h.Address, "admit " + viewers[i].account);
                }
            }
            List<Home> mine = HomesOf(player.owner);
            foreach (Home h in OwnedBy(player.owner))
            {
                if (!mine.Contains(h))
                {
                    mine.Add(h);
                }
            }
            for (int i = 0; i < mine.Count; i++)
            {
                page.Button(mine[i].Address + ": " + RoleIn(mine[i], player.owner), "go homemine:" + mine[i].number);
            }
            HomePerson person = PersonOf(player.owner);
            if (mine.Count == 0)
            {
                page.text = "You live in a starter apartment of the town. Rent or buy a home of your own.";
            }
            else if (person.starterUntil.HasValue)
            {
                page.text = "The town takes your starter apartment back at " + DutchTime.FromUtc(person.starterUntil.Value).ToString("d-M H:mm") + ".";
            }
            page.Button("Find a home", "go homefind");
            if (life.Companies.OrdersOf(player.owner).Count > 0)
            {
                page.Button("Furniture that you ordered", "go myfurniture");
            }
            page.Button("Loans and your score (" + person.score + ")", "go homebank");
            List<HomePiece> stored = StoredBy(player.owner);
            if (stored.Count > 0)
            {
                string fee = person.storeOwed ? ", " + Money.Format(Rules.storage_fee_cents) : string.Empty;
                page.Line(stored.Count + " of your things wait in the storage of the town.");
                for (int i = 0; i < mine.Count; i++)
                {
                    if (mine[i].Lives(player.owner))
                    {
                        page.Button("Bring them to " + mine[i].Address + fee, "fetch " + mine[i].number);
                    }
                }
                if (mine.Count == 0 && stored.Exists(p => p.HasThings))
                {
                    page.Button("Bring what is in the boxes to your apartment" + fee, "fetch 0");
                }
            }
            if (notes.TryGetValue(player.owner, out List<Note> list))
            {
                for (int i = list.Count - 1; i >= 0 && i >= list.Count - 6; i--)
                {
                    page.Line(DutchTime.FromUtc(list[i].at).ToString("d-M H:mm") + "  " + list[i].text);
                }
            }
            return page;
        }

        private string HomesAct(LifePlayer player, string act)
        {
            long n = NumberAfter(act, "join");
            if (n > 0)
            {
                Home h = Look((int)n);
                return h != null ? MoveIn(player, h) : null;
            }
            if (act == "nojoin")
            {
                invites.RemoveAll(i => i.account == player.owner);
                return "You said no.";
            }
            n = NumberAfter(act, "admit");
            if (n > 0)
            {
                Request r = viewers.Find(v => v.account == n && Look(v.number) is Home home && Hosts(home).Contains(player.owner));
                return r != null ? Admit(player, Look(r.number), n) : "They are not waiting any more.";
            }
            n = NumberAfter(act, "fetch");
            return n >= 0 ? Fetch(player, (int)n) : Go(act);
        }

        // ---------------------------------------------------------------- finding a home

        private MenuPage FindPage()
        {
            MenuPage page = new MenuPage { title = "Find a home", text = "Homes of the town and of other players. Look at one first: go to the front door and ask to look inside." };
            foreach (HomeType type in HomeBook.Types)
            {
                int rent = 0;
                int sale = 0;
                foreach (HomeSpot spot in HomeBook.All)
                {
                    if (spot.type == type)
                    {
                        rent += Offered(spot.number, true) > 0 ? 1 : 0;
                        sale += Offered(spot.number, false) > 0 ? 1 : 0;
                    }
                }
                string name = TypeName(type) + "s";
                page.Button("Rent: " + name + " (" + rent + ")", "go homelist:" + (int)type + ".r.0");
                page.Button("Buy: " + name + " (" + sale + ")", "go homelist:" + (int)type + ".s.0");
            }
            return page;
        }

        /// <summary>The rent of a day or the price, 0 when it is not offered. Without making a home for every number.</summary>
        public long Offered(int number, bool rent)
        {
            if (homes.TryGetValue(number, out Home h))
            {
                return rent ? RentOf(h) : PriceOf(h);
            }
            HomeSpot spot = HomeBook.Of(number);
            return spot == null ? 0 : rent ? Rules.Of((int)spot.type).rent_cents : Rules.Of((int)spot.type).price_cents;
        }

        private MenuPage ListPage(LifePlayer player, string arg)
        {
            string[] parts = arg.Split('.');
            int type = NumberIn(arg);
            bool rent = parts.Length < 2 || parts[1] == "r";
            int first = parts.Length > 2 && int.TryParse(parts[2], out int at) ? Math.Max(0, at) : 0;
            List<HomeSpot> found = new List<HomeSpot>();
            foreach (HomeSpot spot in HomeBook.All)
            {
                if ((int)spot.type == type && Offered(spot.number, rent) > 0)
                {
                    found.Add(spot);
                }
            }
            // Homes of players come first, then the cheapest.
            found.Sort((a, b) => Order(a, rent).CompareTo(Order(b, rent)));
            MenuPage page = new MenuPage { title = (rent ? "Rent: " : "Buy: ") + TypeName((HomeType)Math.Min((int)HomeType.Small, type)) + "s" };
            for (int i = first; i < found.Count && i < first + OnPage; i++)
            {
                homes.TryGetValue(found[i].number, out Home h);
                page.Button(found[i].address + "   " + Money.Format(Offered(found[i].number, rent)) + (rent ? " a day" : string.Empty) + (h != null && h.owner != 0 ? ", from " + life.NameOf(h.owner) : string.Empty),
                    "go home:" + found[i].number);
            }
            if (found.Count == 0)
            {
                page.Line("There is nothing now.");
            }
            if (first + OnPage < found.Count)
            {
                page.Button("More (" + (found.Count - first - OnPage) + ")", "go homelist:" + type + "." + (rent ? "r" : "s") + "." + (first + OnPage));
            }
            return page.Button("Back", "go homefind");
        }

        private long Order(HomeSpot spot, bool rent)
        {
            return Offered(spot.number, rent) * 1000 + spot.number % 1000 - (homes.TryGetValue(spot.number, out Home h) && h.owner != 0 ? 1L << 50 : 0);
        }

        // ---------------------------------------------------------------- one home

        private MenuPage HomePage(LifePlayer player, Home h)
        {
            MenuPage page = new MenuPage { title = h.Address };
            long rent = RentOf(h);
            long price = PriceOf(h);
            page.text = (h.Spot.type == HomeType.Flat ? "An " : "A ") + TypeName(h.Spot.type) + (h.owner == 0 ? " of the town" : " of " + life.NameOf(h.owner)) + ", room for " + TypeOf(h).most_pieces + " pieces of furniture."
                + (h.Empty || h.let == null && (rent > 0 || price > 0) ? string.Empty : h.let != null ? " It is rented." : " It is not for rent or for sale.");
            if (h.Lives(player.owner) || h.owner == player.owner)
            {
                page.Button("Manage this home", "mine");
            }
            else
            {
                if (rent > 0)
                {
                    page.Line("Rent: " + Money.Format(rent) + " a day, and a deposit of " + Money.Format(DepositFor(rent)) + " that you get back. " + (h.owner == 0 || h.paintOk ? "You may paint and change floors." : "Painting is not allowed."));
                    page.Button("Rent this home", "rent");
                }
                if (price > 0)
                {
                    long loan = LoanFor(player.owner, h, price);
                    page.Line("Price: " + Money.Format(price) + ".");
                    page.Button("Buy it for " + Money.Format(price), "buy");
                    if (loan > 0)
                    {
                        page.Button("Buy it with a loan: " + Money.Format(price - loan) + " now, then " + Money.Format(DayOf(loan)) + " a day for " + Rules.loan_days + " days", "loan");
                    }
                }
                if (AskedBy(player.owner, h.number) != null)
                {
                    page.Line("You have a paper about this home. See the Contracts app.");
                }
                if (rent > 0 || price > 0)
                {
                    page.Button("Look inside (at the door)", "view");
                }
                if (h.owner != 0 && h.agent == player.owner)
                {
                    page.Line("You are the agent of this home: you can let people look inside.");
                }
            }
            if (AtDoor(player, h.number) && WhyNoBreak(player, h) == null)
            {
                page.Button("Pick the lock", "break", true);
            }
            return page.Button("Show me the way", "way");
        }

        private string HomeAct(LifePlayer player, Home h, string act)
        {
            switch (act)
            {
                case "mine":
                    life.GoTo("homemine:" + h.number);
                    return null;
                case "rent":
                case "buy":
                case "loan":
                    string no = Ask(player, h, act == "rent" ? DealKind.Rent : DealKind.Sale, act == "loan" ? LoanFor(player.owner, h, PriceOf(h)) : 0);
                    if (no == null)
                    {
                        life.GoTo(string.Empty);
                    }
                    return no;
                case "view": return AskViewing(player, h);
                case "break":
                    life.GoTo("break:" + h.number);
                    return null;
                case "way":
                    ways[player.owner] = h.number;
                    life.Notify(player.owner, LifeView.Task);
                    return "Follow the marker.";
                default: return null;
            }
        }
    }
}
