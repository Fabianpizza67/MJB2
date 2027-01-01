using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>The pages of somebody's own home: roommates, locks, paint, selling and renting out, and the loan.</summary>
    public sealed partial class HousingWorld
    {
        private MenuPage MinePage(LifePlayer player, Home h)
        {
            MenuPage page = new MenuPage { title = h.Address };
            bool head = h.Head == player.owner;
            bool lives = h.Lives(player.owner);
            page.text = TypeName(h.Spot.type).Substring(0, 1).ToUpperInvariant() + TypeName(h.Spot.type).Substring(1) + ": " + RoleIn(h, player.owner) + ".";
            if (h.let != null)
            {
                page.text += " Deposit: " + Money.Format(h.let.deposit) + "." + (h.let.endDay.Length > 0 ? " The rent ends after " + h.let.endDay + "." : string.Empty);
            }
            if (lives)
            {
                page.text += "\nFurniture: " + h.pieces.Count + " of " + TypeOf(h).most_pieces + ". Lock level " + h.lockLevel + (h.alarm ? ", with alarm" : ", no alarm") + ". "
                    + (h.dirt < 1.0 ? "Clean." : Math.Round(h.dirt) + "% dirty.") + (h.let != null && DamageOf(h) > 0 ? " Clean it before you leave: it would cost " + Money.Format(DamageOf(h)) + " of the deposit now." : string.Empty);
                page.Button("Furniture: put it down, move it or pack it (inside)", "go furnish:" + h.number);
                if (h.dirt >= 1.0)
                {
                    page.Button("Clean up", "clean");
                }
            }
            if (MayPaint(h, player.owner))
            {
                page.Button("Paint, wallpaper and floors", "go homepaint:" + h.number);
            }
            if (head)
            {
                if (h.lockLevel < 3)
                {
                    page.Button("A better lock (level " + (h.lockLevel + 1) + "), " + Money.Format(h.lockLevel == 1 ? Rules.lock2_cents : Rules.lock3_cents), "lock");
                }
                if (!h.alarm)
                {
                    page.Button("An alarm, " + Money.Format(Rules.alarm_cents), "alarm");
                }
                if (h.mates.Count < Rules.most_mates)
                {
                    page.Button("Ask the person in front of you to live here" + (h.let != null ? " and pay " + Money.Format(ShareWithOneMore(h)) + " a day" : string.Empty), "invite");
                }
            }
            for (int i = 0; i < h.mates.Count; i++)
            {
                page.Line(life.NameOf(h.mates[i]) + " lives here too.");
                if (head)
                {
                    page.Button("Send " + life.NameOf(h.mates[i]) + " away", "out " + h.mates[i], true);
                }
            }
            if (h.mates.Contains(player.owner))
            {
                page.Button("Move out. What is yours goes outside, in crates", "leave", true);
            }
            if (h.let != null && head)
            {
                page.Button("Stop renting. Your furniture goes outside, in crates", "stoprent", true);
            }
            if (h.owner == player.owner)
            {
                if (h.let != null)
                {
                    page.Button("Visit your tenant", "visit");
                    if (h.let.endDay.Length == 0)
                    {
                        page.Button("End the rent in " + Rules.notice_days + " days", "endrent", true);
                    }
                }
                page.Button("Sell it, rent it out or choose an agent", "go homeoffer:" + h.number);
                page.Button("Sell it to the town now for " + Money.Format(TownPays(h)), "town", true);
            }
            return page.Button("Show me the way", "way").Button("Back", "go homes");
        }

        private string MineAct(LifePlayer player, Home h, string act)
        {
            bool head = h.Head == player.owner;
            long mate = NumberAfter(act, "out");
            if (mate > 0)
            {
                return head ? MoveOut(h, mate, "You do not live at " + h.Address + " any more.") : null;
            }
            switch (act)
            {
                case "clean": return Clean(player, h);
                case "lock": return BetterLock(player, h);
                case "alarm": return BuyAlarm(player, h);
                case "invite": return Invite(player, h);
                case "visit": return AskVisit(player, h);
                case "town":
                    life.GoTo("homes");
                    return SellToTown(player, h);
                case "leave":
                    life.GoTo("homes");
                    return MoveOut(h, player.owner, "You left " + h.Address + ".");
                case "stoprent":
                    if (h.let == null || !head)
                    {
                        return null;
                    }
                    LifeChange stop = new LifeChange();
                    if (h.let.owed > 0)
                    {
                        Score(PersonOf(player.owner), -Rules.score_late, stop);
                    }
                    life.GoTo("homes");
                    EndLet(h, "You stopped renting " + h.Address + ".", stop);
                    return null;
                case "endrent":
                    if (h.let == null || h.owner != player.owner || h.let.endDay.Length > 0)
                    {
                        return null;
                    }
                    h.let.endDay = DutchTime.Day(life.Now().AddDays(Rules.notice_days));
                    LifeChange change = new LifeChange();
                    WriteLet(change, h);
                    Say(change, h.let.tenant, h.number, "notice", 0, "Your landlord ends the rent of " + h.Address + ". The last day is " + h.let.endDay + ".");
                    life.Store(change);
                    return "The rent ends after " + h.let.endDay + ".";
                default: return HomeAct(player, h, act == "way" ? act : string.Empty) ?? Go(act);
            }
        }

        // ---------------------------------------------------------------- selling and renting out

        private MenuPage OfferPage(LifePlayer player, string arg)
        {
            Home h = Look(NumberIn(arg));
            MenuPage page = new MenuPage { title = "Offer " + h.Address, input = "Amount in euros" };
            page.text = "The town asks " + Money.Format(TypeOf(h).price_cents) + " for such a home, or " + Money.Format(TypeOf(h).rent_cents) + " rent a day. When you sell, "
                + Rules.sale_fee_percent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "% of the price goes to the town. Everybody signs a contract."
                + (h.let == null ? " Your furniture goes outside in crates when it is sold or rented." : string.Empty);
            page.Button(h.saleCents > 0 ? "For sale for " + Money.Format(h.saleCents) + ": change the price" : "Offer it for sale for this price", "typedsale");
            if (h.saleCents > 0)
            {
                page.Button("Not for sale any more", "nosale");
            }
            if (h.let == null)
            {
                page.Button(h.rentCents > 0 ? "For rent for " + Money.Format(h.rentCents) + " a day: change it" : "Offer it for rent for this amount a day", "typedrent");
                if (h.rentCents > 0)
                {
                    page.Button("Not for rent any more", "norent");
                }
                page.Button("The tenant may paint: " + (h.paintOk ? "yes" : "no"), "paintok");
                page.Button("You may visit the tenant: " + (h.access == LandlordAccess.Never ? "never" : h.access == LandlordAccess.Always ? "always" : "when announced"), "access");
                page.Button(h.agent == 0 ? "Make the person in front of you the agent, who can let people look inside" : "Agent: " + life.NameOf(h.agent) + ". Stop that", "agent");
            }
            return page.Button("Back", "back");
        }

        private string OfferAct(LifePlayer player, string arg, string act, string typed)
        {
            Home h = Look(NumberIn(arg));
            string answer = "Changed.";
            switch (act)
            {
                case "typedsale":
                case "typedrent":
                    bool sale = act == "typedsale";
                    HomeTypeRules type = TypeOf(h);
                    long most = (sale ? type.price_cents : (long)type.rent_cents) * Rules.most_price_percent / 100;
                    if (!TryEuros(typed, out long cents) || cents < 100 || cents > most)
                    {
                        return "Type an amount between " + Money.Format(100) + " and " + Money.Format(most) + ".";
                    }
                    if (sale)
                    {
                        h.saleCents = cents;
                    }
                    else if (h.let != null || RentedOut(player.owner) >= Rules.most_rented_out)
                    {
                        return h.let != null ? "It is rented already." : "You rent out " + Rules.most_rented_out + " homes already. More is not allowed.";
                    }
                    else
                    {
                        h.rentCents = cents;
                    }
                    answer = "It is in the Homes app now, and there is a sign at the door.";
                    break;
                case "nosale": h.saleCents = 0; break;
                case "norent": h.rentCents = 0; break;
                case "paintok": h.paintOk = !h.paintOk; break;
                case "access": h.access = (LandlordAccess)(((int)h.access + 1) % 3); break;
                case "agent":
                    LifePlayer other = life.Player(life.InFrontOf(player.client));
                    if (h.agent == 0 && (other == null || other == player))
                    {
                        return "Stand in front of the person who will be the agent.";
                    }
                    h.agent = h.agent == 0 ? other.owner : 0;
                    if (h.agent != 0)
                    {
                        life.Tell(other.client, "You are the agent of " + h.Address + " now. When somebody wants to look inside, you can let them in with the Homes app.");
                    }
                    break;
                default:
                    life.GoTo("homemine:" + h.number);
                    return null;
            }
            LifeChange change = new LifeChange();
            Write(change, h);
            life.Store(change);
            Refresh(h);
            return answer;
        }

        /// <summary>"12", "12.50" or "12,50". Never negative.</summary>
        private static bool TryEuros(string typed, out long cents)
        {
            cents = 0;
            if (!decimal.TryParse((typed ?? string.Empty).Replace("€", string.Empty).Replace(',', '.').Trim(), System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out decimal euros) || euros > 100000000m)
            {
                return false;
            }
            cents = (long)Math.Round(euros * 100m);
            return true;
        }

        // ---------------------------------------------------------------- paint

        private MenuPage PaintPage(LifePlayer player, string arg)
        {
            Home h = Look(NumberIn(arg));
            string[] parts = arg.Split('.');
            MenuPage page = new MenuPage { title = "How it looks", text = h.Address };
            if (parts.Length < 2)
            {
                page.Button("Floor, " + Money.Format(Rules.floor_cents), "go homepaint:" + h.number + ".floor");
                page.Button("Paint, " + Money.Format(Rules.paint_cents), "go homepaint:" + h.number + ".wall");
                page.Button("Wallpaper, " + Money.Format(Rules.paper_cents), "go homepaint:" + h.number + ".paper");
                return page.Button("Back", "go homemine:" + h.number);
            }
            string[] names = parts[1] == "floor" ? HomeStyle.FloorNames : parts[1] == "wall" ? HomeStyle.PaintNames : HomeStyle.PaperNames;
            int now = parts[1] == "floor" ? h.floor : parts[1] == "wall" ? h.wall : h.paper;
            for (int i = 0; i <= names.Length; i++)
            {
                string name = i == 0 ? "As the house was" : names[i - 1];
                if (i == now)
                {
                    page.Line(name + " (now)");
                }
                else
                {
                    page.Button(name, "do " + i);
                }
            }
            return page.Button("Back", "go homepaint:" + h.number);
        }

        private string PaintAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = arg.Split('.');
            long choice = NumberAfter(act, "do");
            return choice >= 0 && parts.Length > 1 ? Paint(player, Look(NumberIn(arg)), parts[1], (int)Math.Min(1000, choice)) : Go(act);
        }

        // ---------------------------------------------------------------- the bank

        private MenuPage BankPage(LifePlayer player)
        {
            HomePerson p = PersonOf(player.owner);
            MenuPage page = new MenuPage { title = "Home loans", input = "Amount in euros" };
            page.text = "Your score is " + p.score + " (300 to 850). It goes up when you pay on time and down when you do not. You earned " + Money.Format(IncomeOf(player.owner)) + " a day in the last week.\nYou can borrow "
                + Money.Format(LimitOf(player.owner)) + " more, for at most " + Math.Round(100f - Rules.loan_down_percent) + "% of a home. Choose the loan when you buy.";
            if (p.paused)
            {
                page.Line("The town paused your rent and loans for now.");
            }
            bool any = false;
            foreach (HomeLoan l in loans.Values)
            {
                if (l.account == player.owner)
                {
                    any = true;
                    page.Line(HomeBook.Address(l.number) + ": " + Money.Format(l.left) + " left, " + Money.Format(l.day) + " every night." + (l.owed > 0 ? " NOT PAID: " + Money.Format(l.owed) + "." : string.Empty));
                    page.Button("Pay this amount back now", "typedpay" + l.id);
                    page.Button("Pay everything back, " + Money.Format(l.left), "payall " + l.id, true);
                }
            }
            if (!any)
            {
                page.input = string.Empty;
                page.Line("You have no loan.");
            }
            return page.Button("Back", "go homes");
        }

        private string BankAct(LifePlayer player, string arg, string act, string typed)
        {
            long id = NumberAfter(act, "payall");
            bool all = id > 0;
            if (all || act.StartsWith("typedpay", StringComparison.Ordinal) && long.TryParse(act.Substring(8), out id))
            {
                loans.TryGetValue(id, out HomeLoan l);
                long cents = all && l != null ? l.left : 0;
                return !all && !TryEuros(typed, out cents) ? "Type an amount, like 25." : PayLoan(player, l, cents);
            }
            return Go(act);
        }
    }
}
