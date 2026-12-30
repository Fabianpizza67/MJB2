using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>The account of a company, its books, the money of the town, and writing rows.</summary>
    public sealed partial class CompanyWorld
    {
        // ---------------------------------------------------------------- money and books

        /// <summary>The sales tax of now, in percent.</summary>
        public float SalesTax => life.TownRules.Number(TownRuleBook.SalesTax);

        /// <summary>A round number for texts, like "5" or "7.5".</summary>
        private string TaxText => SalesTax.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        public static long Funds(Company c)
        {
            Ready(c.Account);
            return Wallets.Service.GetBank(c.Account);
        }

        internal static void Ready(string account)
        {
            Wallets.Service.Open(account, 0, 0);
        }

        /// <summary>Money as part of a change. True for nothing at all.</summary>
        internal static bool Move(string from, MoneyKind fromKind, string to, MoneyKind toKind, long cents, string reason, LifeChange change)
        {
            // The register of a company looks at the notes: stolen ones only get in by cleaning them.
            return cents <= 0 || !(fromKind == MoneyKind.Cash && toKind == MoneyKind.Bank && DirtyCash.In(from, cents)) && Wallets.Service.TryTransferBundled(from, fromKind, to, toKind, cents, reason, change.money.Add);
        }

        /// <summary>A player pays in the way they like best, or else in the other. Null when paid.</summary>
        internal string PlayerPays(LifePlayer player, long cents, bool cashFirst, string to, string reason, LifeChange change, out bool card)
        {
            string account = life.WalletOf(player.client);
            card = !cashFirst;
            if (cents <= 0)
            {
                return null;
            }
            if (to != WalletAccounts.External)
            {
                Ready(to);
            }
            if (Move(account, cashFirst ? MoneyKind.Cash : MoneyKind.Bank, to, MoneyKind.Bank, cents, reason, change))
            {
                return null;
            }
            card = cashFirst;
            return Move(account, cashFirst ? MoneyKind.Bank : MoneyKind.Cash, to, MoneyKind.Bank, cents, reason, change) ? null : Fees.NotEnough(cents);
        }

        private static string NotEnough(Company c, long cents)
        {
            return c.name + " does not have " + Money.Format(cents) + " in its account.";
        }

        internal void Book(LifeChange change, Company c, string kind, long amount, long tax, long account, string detail)
        {
            BookLine line = new BookLine { id = nextLine++, at = life.Now(), kind = kind, amount = amount, tax = tax, account = account, detail = Short(detail) };
            c.books.Add(line);
            Trim(c);
            change.Write(LifeTables.CompanyLedger, line.id, c.id, line.at, kind, amount, tax, account, line.detail);
        }

        internal void BookTown(LifeChange change, string kind, long amount, long company, string detail)
        {
            if (amount > 0)
            {
                change.Write(LifeTables.TownLedger, nextTownLine++, life.Now(), kind, amount, company, Short(detail));
            }
        }

        private static void Trim(Company c)
        {
            if (c.books.Count > BooksShown)
            {
                c.books.RemoveRange(0, c.books.Count - BooksShown);
            }
        }

        private static string Short(string text)
        {
            return text.Length > 160 ? text.Substring(0, 160) : text;
        }

        private static string DayKey(long company, string day) => company + "|" + day;

        public CompanyDay DayOf(long company, string day)
        {
            string key = DayKey(company, day);
            if (!days.TryGetValue(key, out CompanyDay found))
            {
                found = new CompanyDay { company = company, day = day };
                days.Add(key, found);
            }
            return found;
        }

        private string Today => DutchTime.Day(life.Now());

        private static void WriteDay(LifeChange change, CompanyDay d)
        {
            change.Write(LifeTables.CompanyDays, d.company, d.day, d.npc, d.player, d.sales, d.tax, d.wages, d.wholesale, d.rent);
        }

        private static void WriteCompany(LifeChange change, Company c)
        {
            change.Write(LifeTables.Companies, c.id, c.owner, c.name, c.icon, c.colour, c.colourB, c.founded, c.frozen, c.listed, c.boxPaid, c.type.id, c.newcomer, c.closed, c.owedFrom);
        }

        private static void WriteRole(LifeChange change, Company c, CompanyRole r)
        {
            change.Write(LifeTables.CompanyRoles, c.id, r.id, r.name, r.rights, r.pay);
        }

        private static void WritePremises(LifeChange change, Company c)
        {
            Premises p = c.premises;
            change.Write(LifeTables.Premises, p.building, c.id, p.since, p.rentDay, p.unpaidDays, p.open, p.from, p.until);
        }

        private static void WriteFitting(LifeChange change, Company c, Fitting f)
        {
            change.Write(LifeTables.Fittings, f.id, c.id, (int)f.kind, Math.Round(f.x, 3), Math.Round(f.z, 3), f.turn, f.placed);
        }

        private static void WritePlace(LifeChange change, Fitting f, int place)
        {
            StockPlace s = f.places[place];
            if (s == null)
            {
                change.Delete(LifeTables.Stock, f.id, place);
            }
            else
            {
                change.Write(LifeTables.Stock, f.id, place, s.item, s.amount, s.price, s.mark);
            }
        }

        internal static void AddToBox(LifeChange change, Company c, int box, string item, int amount, int mark)
        {
            if (amount <= 0)
            {
                return;
            }
            c.boxes[box].TryGetValue(item, out Pile before);
            Pile now = new Pile { amount = before.amount + amount, mark = Marks.Join(before.amount, before.mark, amount, mark) };
            c.boxes[box][item] = now;
            change.Write(LifeTables.Boxes, c.id, box, item, now.amount, now.mark);
        }

        /// <summary>Takes goods out of a box and gives back when they go off.</summary>
        internal static int TakeFromBox(LifeChange change, Company c, int box, string item, int amount)
        {
            Pile pile = c.boxes[box][item];
            int left = pile.amount - amount;
            if (left > 0)
            {
                c.boxes[box][item] = new Pile { amount = left, mark = pile.mark };
                change.Write(LifeTables.Boxes, c.id, box, item, left, pile.mark);
            }
            else
            {
                c.boxes[box].Remove(item);
                change.Delete(LifeTables.Boxes, c.id, box, item);
            }
            return pile.mark;
        }
    }
}
