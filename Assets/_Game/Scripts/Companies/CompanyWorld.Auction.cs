using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Companies
{
    /// <summary>A pile of goods of a closed company that people can bid on.</summary>
    public sealed class AuctionLot
    {
        public long id;
        public long company;
        public string item;
        public int amount;

        /// <summary>How good and how old the goods are (see Freshness).</summary>
        public int mark;
        public long start;
        public long bid;
        public long bidder;
        public DateTime ends;

        /// <summary>Won, and waiting at the town hall for the bidder.</summary>
        public bool ended;
    }

    /// <summary>
    /// A company that does not pay its people for some days closes: the building, the staff and the goods go, and the goods are auctioned to pay what is owed.
    /// The highest bid is set aside in an account of its own at once, so a lot can never be won by somebody who cannot pay. What is still owed after that
    /// stays written down; the owner can start again when everything is paid.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        /// <summary>Money that is set aside: bids here, and guarantees of deliveries. It belongs to nobody until it is given on.</summary>
        internal static readonly string Escrow = WalletAccounts.ForShop("escrow");

        private readonly List<AuctionLot> lots = new List<AuctionLot>();
        private long nextLot = 1;

        public IReadOnlyList<AuctionLot> Lots => lots;

        private void AddAuctionMenus()
        {
            life.AddMenu("auction", null, (p, a) => AuctionPage(p), (p, a, act, t) => AuctionAct(p, act));
            life.AddMenu("lot", null, LotPage, LotAct);
        }

        private void LoadLots(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.AuctionLots))
            {
                nextLot = Math.Max(nextLot, r.Long(0) + 1);
                if (Items.Find(r.Text(2)) != null)
                {
                    lots.Add(new AuctionLot
                    {
                        id = r.Long(0), company = r.Long(1), item = r.Text(2), amount = r.Int(3), mark = r.Int(4), start = r.Long(5), bid = r.Long(6), bidder = r.Long(7),
                        ends = r.Time(8) ?? DateTime.UtcNow, ended = r.Bool(9)
                    });
                }
            }
        }

        private static void WriteLot(LifeChange change, AuctionLot l)
        {
            change.Write(LifeTables.AuctionLots, l.id, l.company, l.item, l.amount, l.mark, l.start, l.bid, l.bidder, l.ends, l.ended);
        }

        private bool HasLots(Company c)
        {
            return lots.Exists(l => l.company == c.id && !l.ended);
        }

        private string ClosedText(Company c)
        {
            return c.name + " is closed: it owes its people money. " + (HasLots(c) ? "Its goods are at the auction. " : string.Empty) + "Put money in its account; when everybody is paid it can start again.";
        }

        // ---------------------------------------------------------------- closing

        /// <summary>Every midnight: pay that is owed for too long closes the company, but not while the town itself froze it.</summary>
        private void CheckOwed(Company c, string today)
        {
            if (c.oldDebt)
            {
                // Until this version nothing happened when pay stayed owed. This boss gets the same days as somebody who could not pay last night.
                c.oldDebt = false;
                c.owedFrom = DutchTime.Day(life.Now().AddDays(-1));
                LifeChange change = new LifeChange();
                WriteCompany(change, c);
                life.Store(change);
            }
            if (c.closed)
            {
                AuctionGoods(c);
                return;
            }
            if (c.owed.Count == 0 || c.frozen)
            {
                return;
            }
            // Owed from the midnight after the day that was worked.
            bool old = string.CompareOrdinal(c.owedFrom, c.owed[0].day) > 0;
            int days = DaysBetween(old ? c.owedFrom : c.owed[0].day, today) - 1;
            if (days >= Rules.wage_unpaid_days)
            {
                CloseDown(c, "pay was not paid for " + days + " days");
            }
            else if (days > 0 || old)
            {
                life.TellOwner(c.owner, c.name + " still owes pay to its people (" + days + " of " + Rules.wage_unpaid_days + " days, then the company closes). Put money in its account.");
            }
        }

        public void CloseDown(Company c, string why)
        {
            if (c.premises != null)
            {
                GiveUp(c, "Closed: " + why);
            }
            LeaveMarket(c, "The company is closed");
            LifeChange garage = new LifeChange();
            EndGarage(c, garage);
            life.Store(garage);
            EndDealer(c);
            TakeVehicles(c, "The company closed");
            life.Farms.LeaveAll(c, "The company is closed");
            for (int i = c.staff.Count - 1; i >= 0; i--)
            {
                life.TellOwner(c.staff[i].account, c.name + " is closed. What it still owes you is paid from the auction of its goods.");
                PartWays(c, c.staff[i]);
            }
            c.closed = true;
            c.listed = false;
            LifeChange change = new LifeChange();
            WriteCompany(change, c);
            Book(change, c, "closed", 0, 0, 0, "Closed: " + why);
            life.Store(change);
            AuctionGoods(c);
            Refresh(c);
            life.TellOwner(c.owner, c.name + " is closed: " + why + ". Its goods go to the auction in the town hall.");
            LifeWorld.Log("Company " + c.id + " \"" + c.name + "\" is closed: " + why + ".");
        }

        /// <summary>Every crate that a closed company has standing somewhere becomes lots. The goods and the lots are one stored change.</summary>
        private void AuctionGoods(Company c)
        {
            LifeChange change = new LifeChange();
            SortedDictionary<string, Pile> piles = new SortedDictionary<string, Pile>(StringComparer.Ordinal);
            life.Freight.ToPerson(change, c.id, c.owner, true);
            List<CityGame.Freight.Crate> crates = life.Freight.Collected(change, c.id);
            for (int i = 0; i < crates.Count; i++)
            {
                piles.TryGetValue(crates[i].item, out Pile p);
                piles[crates[i].item] = new Pile { amount = p.amount + crates[i].amount, mark = Marks.Join(p.amount, p.mark, crates[i].amount, crates[i].mark) };
            }
            foreach (KeyValuePair<string, Pile> pile in piles)
            {
                for (int left = pile.Value.amount; left > 0;)
                {
                    int part = Math.Min(left, Rules.auction_lot_items);
                    left -= part;
                    AuctionLot l = new AuctionLot
                    {
                        id = nextLot++, company = c.id, item = pile.Key, amount = part, mark = KeptCool(pile.Key, pile.Value.mark), ends = life.Now().AddHours(Rules.auction_hours),
                        start = CompanyRules.Part(WorthOf(pile.Key) * part, Rules.auction_start_percent)
                    };
                    lots.Add(l);
                    WriteLot(change, l);
                }
            }
            if (!change.Empty)
            {
                life.Store(change);
            }
        }

        /// <summary>The auction house keeps food cool: it does not go off before the buyer had a day to fetch it.</summary>
        private int KeptCool(string item, int mark)
        {
            return Items.Find(item).keeps > 0f ? Math.Max(mark, Marks.Minute(life.Now().AddHours(Rules.auction_hours + 24d))) : mark;
        }

        /// <summary>Everything is paid: the owner can start again with the same company.</summary>
        private void Reopen(Company c)
        {
            if (!c.closed || c.owed.Count > 0 || HasLots(c))
            {
                return;
            }
            c.closed = false;
            LifeChange change = new LifeChange();
            WriteCompany(change, c);
            Book(change, c, "reopened", 0, 0, 0, "Everybody is paid");
            life.Store(change);
            Refresh(c);
            life.TellOwner(c.owner, "Everybody is paid. " + c.name + " can start again: rent a building at the town hall.");
        }

        // ---------------------------------------------------------------- bidding

        private AuctionLot LotOf(string arg)
        {
            return IdOf(arg, out long id) ? lots.Find(l => l.id == id) : null;
        }

        private long LeastBid(AuctionLot l)
        {
            return l.bidder == 0 ? Math.Max(1, l.start) : l.bid + Math.Max(1, CompanyRules.Part(l.bid, Rules.auction_step_percent));
        }

        private MenuPage AuctionPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Auction", text = "Goods of companies that did not pay their people. The money goes to those people first. A bid is set aside at once, and comes back when somebody bids more." };
            for (int i = 0; i < lots.Count; i++)
            {
                AuctionLot l = lots[i];
                ItemDef def = Items.Find(l.item);
                if (l.ended)
                {
                    if (l.bidder == player.owner)
                    {
                        page.Item("Yours: " + ItemService.Amount(l.item, l.amount) + ". Take what fits at the town hall", "take " + l.id, def);
                    }
                    continue;
                }
                page.Item(ItemService.Amount(l.item, l.amount) + "   " + (l.bidder == 0 ? "from " + Money.Format(LeastBid(l)) : Money.Format(l.bid) + (l.bidder == player.owner ? " by you" : string.Empty)) + "   " + TimeLeft(l.ends),
                    "see " + l.id, def);
            }
            return page.rows.Count > 0 ? page : page.Line("There is nothing at the auction now.");
        }

        private string TimeLeft(DateTime until)
        {
            double minutes = Math.Max(0d, (until - life.Now()).TotalMinutes);
            return minutes >= 120d ? Math.Round(minutes / 60d) + " hours left" : Math.Ceiling(minutes) + " minutes left";
        }

        private string AuctionAct(LifePlayer player, string act)
        {
            AuctionLot take = act.StartsWith("take ", StringComparison.Ordinal) ? LotOf(act.Substring(5)) : null;
            if (take != null)
            {
                return TakeLot(player, take);
            }
            if (act.StartsWith("see ", StringComparison.Ordinal))
            {
                life.GoTo("lot:" + act.Substring(4));
            }
            return null;
        }

        private MenuPage LotPage(LifePlayer player, string arg)
        {
            AuctionLot l = LotOf(arg);
            MenuPage page = new MenuPage { title = "Auction" };
            if (l == null || l.ended)
            {
                return page.Line("This is over.").Button("Back", "back");
            }
            Company c = Find(l.company);
            page.title = ItemService.Amount(l.item, l.amount);
            page.text = "From " + (c != null ? c.name : "a company") + ", " + TimeLeft(l.ends) + ". " + (l.bidder == 0 ? "Nobody has bid yet." : "Highest bid: " + Money.Format(l.bid) + (l.bidder == player.owner ? " by you." : "."));
            page.Button("Bid " + Money.Format(LeastBid(l)), "bid", true);
            page.input = "Your bid, like 25";
            page.Button("Bid this", "typed bid", true);
            return page.Button("Back", "back");
        }

        private string LotAct(LifePlayer player, string arg, string act, string typed)
        {
            AuctionLot l = LotOf(arg);
            if (l == null || act != "bid" && act != "typed bid")
            {
                life.GoTo("auction");
                return null;
            }
            long cents = LeastBid(l);
            if (act == "typed bid" && !Money.TryParseEuros(typed, out cents))
            {
                return "Type an amount, like 25 or 12.50.";
            }
            return Bid(player, l, cents);
        }

        /// <summary>The new bid is set aside and the one before goes back, in one stored change.</summary>
        public string Bid(LifePlayer player, AuctionLot l, long cents)
        {
            if (l.ended || life.Now() >= l.ends)
            {
                return "This is over.";
            }
            if (cents < LeastBid(l) || cents > Rules.max_price_cents * 100L)
            {
                return "Bid at least " + Money.Format(LeastBid(l)) + ".";
            }
            LifeChange change = new LifeChange();
            Ready(Escrow);
            // Somebody who raises their own bid only needs the difference.
            long before = l.bidder != 0 ? l.bid : 0;
            bool own = l.bidder == player.owner;
            string reason = "Auction: " + ItemService.Amount(l.item, l.amount);
            if (!Move(life.WalletOf(player.client), MoneyKind.Bank, Escrow, MoneyKind.Bank, own ? cents - before : cents, reason, change))
            {
                return "You do not have " + Money.Format(own ? cents - before : cents) + " in your bank account.";
            }
            if (!own && before > 0)
            {
                Move(Escrow, MoneyKind.Bank, life.OpenAccount(l.bidder), MoneyKind.Bank, before, reason + ", somebody bid more", change);
                life.TellOwner(l.bidder, "Somebody bid more for " + ItemService.Amount(l.item, l.amount) + ". Your " + Money.Format(before) + " is back in your bank account.");
            }
            l.bid = cents;
            l.bidder = player.owner;
            // A bid in the last minutes gives the others time to answer.
            DateTime least = life.Now().AddMinutes(2d);
            l.ends = l.ends < least ? least : l.ends;
            WriteLot(change, l);
            life.Store(change);
            return "Your bid of " + Money.Format(cents) + " is the highest now.";
        }

        // ---------------------------------------------------------------- the end of a lot

        private void LotsSecond()
        {
            for (int i = lots.Count - 1; i >= 0; i--)
            {
                if (!lots[i].ended && life.Now() >= lots[i].ends)
                {
                    EndLot(lots[i]);
                }
            }
        }

        /// <summary>The highest bid, or the little that the traders of the town pay without one, goes to the company, and from there to the people it owes.</summary>
        private void EndLot(AuctionLot l)
        {
            Company c = Find(l.company);
            LifeChange change = new LifeChange();
            string what = ItemService.Amount(l.item, l.amount);
            Ready(Escrow);
            string to = c != null ? c.Account : WalletAccounts.Government;
            Ready(to);
            long cents = l.bidder != 0 ? l.bid : TradersPay(c, l.start);
            bool paid = Move(l.bidder != 0 ? Escrow : WalletAccounts.External, MoneyKind.Bank, to, MoneyKind.Bank, cents, "Auction: " + what, change);
            if (!paid)
            {
                LifeWorld.Log("WARNING: the money for auction lot " + l.id + " (" + cents + " cents) could not be moved.");
            }
            if (l.bidder != 0)
            {
                l.ended = true;
                WriteLot(change, l);
                life.TellOwner(l.bidder, "You won " + what + " at the auction for " + Money.Format(l.bid) + ". They wait at the town hall.");
            }
            else
            {
                lots.Remove(l);
                change.Delete(LifeTables.AuctionLots, l.id);
            }
            if (c != null && paid)
            {
                Book(change, c, "auction", cents, 0, l.bidder, what + (l.bidder != 0 ? " to " + life.NameOf(l.bidder) : " to the traders of the town"));
                if (l.bidder == 0)
                {
                    TownSpends(c, cents);
                    CompanyDay day = DayOf(c.id, Today);
                    day.npc += cents;
                    WriteDay(change, day);
                }
                PayOwed(c, change);
            }
            life.Store(change);
            if (c != null)
            {
                Refresh(c);
                Reopen(c);
            }
        }

        /// <summary>The traders of the town are town people too: what they pay counts with the limits of the day, or closing would be a way around those.</summary>
        private long TradersPay(Company c, long start)
        {
            long left = CityBudget - TownSpent(Today);
            return Math.Max(0, Math.Min(start, c != null ? Math.Min(left, OwnerLeft(c)) : left));
        }

        public string TakeLot(LifePlayer player, AuctionLot l)
        {
            if (!l.ended || l.bidder != player.owner)
            {
                return null;
            }
            if (!life.CanReach(player.client, DeskKind.CompanyDesk))
            {
                return "They wait for you at the company desk in the town hall.";
            }
            ItemDef def = Items.Find(l.item);
            Pack pack = life.Items.PackOf(player.owner);
            string no = def.big ? life.Freight.WhyNoBox(player) : null;
            int part = Math.Min(l.amount, def.big ? life.Freight.CrateMost(l.item) : pack.Room(def));
            if (no != null || part <= 0)
            {
                return no ?? "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            if (def.big)
            {
                life.Freight.GiveBox(player, l.item, part, l.mark, change);
            }
            else
            {
                pack.Put(def, part, change, DesignItem.Mark(l.item, l.mark));
            }
            l.amount -= part;
            if (l.amount > 0)
            {
                WriteLot(change, l);
            }
            else
            {
                lots.Remove(l);
                change.Delete(LifeTables.AuctionLots, l.id);
            }
            life.Items.Done(player.owner, change);
            return ItemService.Amount(l.item, part) + (def.big ? " in a crate in your arms." : " in your pockets.") + (l.amount > 0 ? " The rest waits here." : string.Empty);
        }

        /// <summary>A company is taken away by an admin: bids go back, the goods are gone.</summary>
        private void DropLots(Company c, LifeChange change)
        {
            for (int i = lots.Count - 1; i >= 0; i--)
            {
                AuctionLot l = lots[i];
                if (l.company != c.id || l.ended)
                {
                    continue;
                }
                if (l.bidder != 0)
                {
                    Move(Escrow, MoneyKind.Bank, life.OpenAccount(l.bidder), MoneyKind.Bank, l.bid, "Auction ended", change);
                }
                lots.RemoveAt(i);
                change.Delete(LifeTables.AuctionLots, l.id);
            }
        }
    }
}
