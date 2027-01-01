using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Freight
{
    /// <summary>
    /// The crate buyer, at the wholesale desk in the harbour: takes nearly everything by the crate, from everybody, for a good deal less than it is worth and for
    /// a limited amount a day. They ask no questions, but selling what was stolen is theft again, and brings stolen money.
    /// </summary>
    public sealed partial class FreightWorld
    {
        /// <summary>In the table of what the harbour bought, the day total of one person has a name that no goods can have.</summary>
        private const string BuyerKey = "@";

        private void AddBuyerMenu()
        {
            life.AddMenu("cratebuyer", (p, a) => life.CanReach(p.client, DeskKind.Wholesale) ? life.Blocked(p.client) : "Walk up to the wholesale desk in the harbour first.", (p, a) => BuyerPage(p),
                (p, a, act, t) => act == "sell" ? SellCrates(p) : Go("wholesale"));
        }

        /// <summary>What the buyer pays for one: below its worth, and always below what it costs by the crate, so nobody lives from carrying crates to and fro.</summary>
        public long BuyerPrice(string item)
        {
            ItemDef def = Items.Find(item);
            long worth = def == null || item == Items.Spoiled ? 0 : Companies.WorthOf(item);
            if (worth <= 0)
            {
                return 0;
            }
            long price = CompanyRules.Part(worth, Rules.buyer_percent);
            long buys = Companies.WholesalePrice(def.plain);
            return buys > 0 ? Math.Min(price, CompanyRules.Part(buys, 90f * life.config.goods.StarPercent(def.star) / 100f)) : price;
        }

        /// <summary>How much the buyer still pays this person today.</summary>
        public long BuyerLeft(long person)
        {
            return Math.Max(0, Rules.buyer_day_cents - BoughtToday(person));
        }

        private int BoughtToday(long person)
        {
            return harbour.TryGetValue(BuyerKey + person, out (string day, int amount) b) && b.day == DutchTime.Day(life.Now()) ? b.amount : 0;
        }

        /// <summary>Why this crate cannot be sold by this person, or null. Theft is possible.</summary>
        private string WhyNoSale(LifePlayer player, Crate c)
        {
            Company company = OwnerOf(c) == 0 ? Companies.Find(c.company) : null;
            CrateClaim claim = ClaimOf(player, c);
            if (BuyerPrice(c.item) <= 0)
            {
                return "nobody wants that";
            }
            if (c.piece > 0 && life.Housing.HoldsThings(c.piece))
            {
                return "there are things in it, take those out first";
            }
            if (claim != CrateClaim.Theft && Order(c.freight) != null)
            {
                return "it is part of an order";
            }
            if (claim == CrateClaim.Own && company != null && !company.May(player.owner, Rights.Order | Rights.Prices))
            {
                return "you may not sell for " + company.name;
            }
            return claim == CrateClaim.Wait ? "it waits for " + Whose(c) : company != null && company.frozen && claim == CrateClaim.Own ? "the town froze " + company.name : null;
        }

        private MenuPage BuyerPage(LifePlayer player)
        {
            MenuPage page = new MenuPage
            {
                title = "The crate buyer",
                text = "We buy nearly everything by the crate, for " + Rules.buyer_percent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "% of what it is worth. Today you can still sell for " + Money.Format(BuyerLeft(player.owner)) + "."
            };
            long sum = 0;
            bool theft = false;
            foreach (Crate c in AllCarriedBy(player.owner))
            {
                string no = WhyNoSale(player, c);
                long price = BuyerPrice(c.item) * c.amount;
                bool stolen = no == null && ClaimOf(player, c) == CrateClaim.Theft;
                page.Line(What(c) + " of " + Whose(c) + ": " + (no ?? Money.Format(price) + (stolen ? ", STOLEN" : string.Empty)));
                sum += no == null ? price : 0;
                theft |= stolen;
            }
            if (sum > 0 && BuyerLeft(player.owner) > 0)
            {
                page.Button((theft ? "Sell it. That is theft, and the money is stolen money" : "Sell it") + ": " + Money.Format(Math.Min(sum, BuyerLeft(player.owner))), "sell", true);
            }
            else if (sum == 0 && page.rows.Count == 0)
            {
                page.Line("Carry a crate to this desk, or push a hand truck or a pallet cart with crates.");
            }
            return page.Button("Back", "back");
        }

        /// <summary>Everything that somebody carries or pushes, as far as the money of today goes. Each crate is one stored change.</summary>
        public string SellCrates(LifePlayer player)
        {
            string no = life.Blocked(player.client);
            if (no != null || !life.CanReach(player.client, DeskKind.Wholesale))
            {
                return no ?? "Walk up to the wholesale desk in the harbour first.";
            }
            long sum = 0;
            string why = null;
            foreach (Crate c in new List<Crate>(AllCarriedBy(player.owner)))
            {
                string not = WhyNoSale(player, c);
                long got = not == null ? SellCrate(player, c) : 0;
                sum += got;
                why = why ?? not ?? (got == 0 ? "that is all we pay you today" : null);
            }
            Show(player);
            return sum > 0 ? "Sold for " + Money.Format(sum) + "." + (why != null ? " Not everything: " + why + "." : string.Empty) : why != null ? "Not sold: " + why + "." : "You carry no crate.";
        }

        /// <summary>What it brought, 0 when nothing was sold.</summary>
        private long SellCrate(LifePlayer player, Crate c)
        {
            long price = BuyerPrice(c.item);
            int number = (int)Math.Min(c.amount, BuyerLeft(player.owner) / price);
            if (number <= 0)
            {
                return 0;
            }
            bool stolen = ClaimOf(player, c) == CrateClaim.Theft;
            Company company = OwnerOf(c) == 0 ? Companies.Find(c.company) : null;
            long owner = OwnerOf(c) != 0 ? OwnerOf(c) : company?.owner ?? 0;
            string what = ItemService.Amount(c.item, number);
            string whose = Whose(c);
            long cents = price * number;
            LifeChange change = new LifeChange();
            bool paid = stolen ? life.Crime.StolenCash(WalletAccounts.External, MoneyKind.Bank, player, cents, "Crate buyer: " + what, change)
                : company != null ? CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, company.Account, MoneyKind.Bank, cents, "Crate buyer: " + what, change)
                : CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, life.WalletOf(player.client), MoneyKind.Cash, cents, "Crate buyer: " + what, change);
            if (!paid)
            {
                return 0;
            }
            if (!stolen && company != null)
            {
                Companies.BookFreight(change, company.id, "crate buyer", cents, player.owner, what + " to the crate buyer");
                Companies.SettleOwed(change, company.id);
            }
            string today = DutchTime.Day(life.Now());
            int had = BoughtToday(player.owner) + (int)cents;
            harbour[BuyerKey + player.owner] = (today, had);
            change.Write(FreightTables.Harbour, BuyerKey + player.owner, today, had);
            FreightOrder f = Order(c.freight);
            Lost(change, c, number);
            Lessen(change, c, number);
            life.Store(change);
            EndIfDone(f);
            if (company != null)
            {
                Companies.ShowGoods(company.id);
            }
            if (stolen)
            {
                life.CrateStolen(player, owner, what + " of " + whose + ", sold in the harbour");
                life.TellOwner(owner, "A stolen crate of " + (company != null ? company.name : "yours") + " with " + what + " was sold in the harbour.");
            }
            return cents;
        }
    }
}
