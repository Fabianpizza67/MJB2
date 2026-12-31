using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>
    /// Paying in a clothing or grocery shop. Somebody has to be at the counter: the owner, a player who is at work, or town workers. Or the shop has a
    /// self-checkout, where customers scan their things one by one. Without any of these nobody can buy, also not the people of the town.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private sealed class Scan
        {
            public Fitting fitting;
            public Basket basket;
            public int things;
            public double since;
        }

        private readonly Dictionary<ulong, Scan> scans = new Dictionary<ulong, Scan>();

        private static bool HasTill(Company c)
        {
            return c.Has(FittingKind.Register, true) || c.Can(Ability.Counter) && c.Has(FittingKind.SelfCheckout, true);
        }

        /// <summary>A player helps customers: at work, or the owner, and in the shop.</summary>
        private bool PlayerHelps(Company c)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                if ((p.duty == c.Duty || p.owner == c.owner) && InShop(p.client, c))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Why nobody can pay at the register now, or null.</summary>
        private string WhyNoCashier(Company c)
        {
            if (!c.Can(Ability.Counter) || c.Has(FittingKind.Register, true) && (PlayerHelps(c) || c.workers.hired && WorkHours(c)))
            {
                return null;
            }
            return "Nobody is at the counter now. " + (c.Has(FittingKind.SelfCheckout, true) ? "Pay at the self-checkout." : "Wait until somebody of the shop is here.");
        }

        /// <summary>Somewhere in this shop customers can pay now.</summary>
        private bool CanPay(Company c)
        {
            return WhyNoCashier(c) == null || c.Has(FittingKind.SelfCheckout, true);
        }

        /// <summary>Where a customer from the town pays: at the register when somebody is there.</summary>
        private Fitting TillFor(Company c)
        {
            FittingKind kind = WhyNoCashier(c) == null ? FittingKind.Register : FittingKind.SelfCheckout;
            return c.fittings.Find(f => f.kind == kind && f.placed);
        }

        private static string TillText(Company c)
        {
            return c.Can(Ability.Counter) && c.Has(FittingKind.SelfCheckout, true) ? "cash register or the self-checkout" : "cash register";
        }

        /// <summary>Town workers are paid for the minutes in which they help somebody.</summary>
        private void HelpedByWorker(LifeChange change, Company c)
        {
            TownWorkers w = c.workers;
            if (!c.Can(Ability.Counter) || !w.hired || !WorkHours(c) || PlayerHelps(c) || !c.Has(FittingKind.Register, true) || w.day != Today && w.cents > 0d)
            {
                return;
            }
            w.day = Today;
            double seconds = Workers.minutes_per_customer * 60d;
            w.seconds += seconds;
            w.cents += WorkerDayCents(c) * seconds / (Workers.day_hours * 3600d);
            WriteWorkers(change, c);
        }

        // ---------------------------------------------------------------- the self-checkout

        private MenuPage ScanPage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out Fitting f, out _);
            MenuPage page = new MenuPage { title = "Self-checkout of " + c.name };
            Basket basket = BasketOf(player.client);
            if (basket == null || basket.company != c || basket.stall != null)
            {
                scans.Remove(player.client);
                page.text = "Take something first. Here you scan it yourself and pay with your bank card.";
                return c.May(player.owner, Rights.Manage) ? page.Button("Fittings: put down, move, pick up", "fit") : page;
            }
            Scan scan = ScanOf(player.client, f, basket);
            if (scan == null)
            {
                page.text = basket.Things + " things in your basket, " + Money.Format(basket.Total) + ". Scanning takes about " + Math.Max(1, (int)Math.Ceiling(basket.Things * (double)Rules.scan_seconds)) + " seconds.";
                return (InUse(f, player.client) ? page.Line("Somebody else is using this one.") : page.Button("Scan your things", "scan")).Button("Put everything back", "back");
            }
            int done = Scanned(scan);
            page.text = done < scan.things ? "Beep... " + done + " of " + scan.things + " scanned." : "All " + scan.things + " things are scanned. Total: " + Money.Format(basket.Total);
            if (done < scan.things)
            {
                page.refresh = 1f;
            }
            else
            {
                page.Button("Pay with your bank card", "card");
            }
            return page.Button("Put everything back", "back");
        }

        /// <summary>The scanning of a customer here, as long as the basket did not change.</summary>
        private Scan ScanOf(ulong client, Fitting f, Basket basket)
        {
            return scans.TryGetValue(client, out Scan s) && s.fitting == f && s.basket == basket && s.things == basket.Things ? s : null;
        }

        private int Scanned(Scan s)
        {
            return Rules.scan_seconds <= 0f ? s.things : (int)Math.Min(s.things, Math.Floor((life.Clock() - s.since) / Rules.scan_seconds + 0.001d));
        }

        private bool InUse(Fitting f, ulong except)
        {
            foreach (KeyValuePair<ulong, Scan> pair in scans)
            {
                if (pair.Key != except && pair.Value.fitting == f && BasketOf(pair.Key) == pair.Value.basket)
                {
                    return true;
                }
            }
            return false;
        }

        private string ScanAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out _);
            Basket basket = BasketOf(player.client);
            if (f.kind != FittingKind.SelfCheckout)
            {
                return null;
            }
            if (act == "fit")
            {
                life.GoTo("fit:" + c.id);
                return null;
            }
            if (basket == null || basket.company != c || basket.stall != null)
            {
                return "Your basket is empty.";
            }
            switch (act)
            {
                case "scan":
                    if (InUse(f, player.client))
                    {
                        return "Somebody else is using this one.";
                    }
                    if (ScanOf(player.client, f, basket) == null)
                    {
                        scans[player.client] = new Scan { fitting = f, basket = basket, things = basket.Things, since = life.Clock() };
                    }
                    return null;
                case "card":
                    Scan scan = ScanOf(player.client, f, basket);
                    if (scan == null || Scanned(scan) < scan.things)
                    {
                        return "Scan everything first.";
                    }
                    string answer = Checkout(player, c, false);
                    if (BasketOf(player.client) == null)
                    {
                        scans.Remove(player.client);
                    }
                    return answer;
                case "back":
                    scans.Remove(player.client);
                    EmptyBasket(player.client, null);
                    return "You put everything back.";
                default:
                    return null;
            }
        }
    }
}
