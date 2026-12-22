using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// Server only: the companies of players, their shops, stock, customers, staff and books. Everything happens in memory on the game thread and is stored
    /// as one change with its money, like the rest of the daily life. This file: loading, finding, money and books.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const int BooksShown = 60;

        private readonly LifeWorld life;
        private readonly Dictionary<long, Company> companies = new Dictionary<long, Company>();
        private readonly Dictionary<int, Company> byBuilding = new Dictionary<int, Company>();
        private readonly Dictionary<string, CompanyDay> days = new Dictionary<string, CompanyDay>();
        private long nextCompany = 1;
        private long nextFitting = 1;
        private long nextOrder = 1;
        private long nextLine = 1;
        private long nextTownLine = 1;
        private string settledDay = string.Empty;

        /// <summary>What the street sees of a shop changed: its name, its sign, open or closed, rented or free.</summary>
        public event Action<int> FrontChanged;

        /// <summary>What stands in a shop changed, or what is on the shelves.</summary>
        public event Action<int> FloorChanged;

        /// <summary>The hour of the day in the game (0 to 24). Replaceable for the self-tests.</summary>
        public Func<float> Hour = GameHour;

        public CompanyWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            Load(data);
            AddFoundMenus();
            AddPremisesMenus();
            AddFittingMenus();
            AddStockMenus();
            AddSaleMenus();
            AddWholesaleMenus();
            AddStaffMenus();
            AddPhoneMenus();
        }

        private CompanyRules Rules => life.config.company;

        public IEnumerable<Company> All => companies.Values;
        public int Count => companies.Count;

        private static float GameHour()
        {
            return DayNightCycle.Instance != null ? DayNightCycle.Instance.ClockHours : (float)DutchTime.FromUtc(DateTime.UtcNow).TimeOfDay.TotalHours;
        }

        // ---------------------------------------------------------------- loading

        private void Load(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.Companies))
            {
                companies[r.Long(0)] = new Company
                {
                    id = r.Long(0), owner = r.Long(1), name = r.Text(2), icon = r.Int(3), colour = r.Int(4), colourB = r.Int(5), founded = r.Time(6) ?? DateTime.UtcNow,
                    frozen = r.Bool(7), listed = r.Bool(8), boxPaid = r.Bool(9)
                };
                nextCompany = Math.Max(nextCompany, r.Long(0) + 1);
            }
            foreach (LifeRow r in data.Rows(LifeTables.CompanyStaff))
            {
                Find(r.Long(0))?.staff.Add(new Staff { account = r.Long(1), state = (StaffState)r.Int(2), pay = r.Long(3), rights = r.Int(4), since = r.Time(5) ?? DateTime.UtcNow });
            }
            foreach (LifeRow r in data.Rows(LifeTables.CompanyKeys))
            {
                Company c = Find(r.Long(0));
                if (c != null)
                {
                    c.keys[r.Long(1)] = r.Int(2);
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.Premises))
            {
                Company c = Find(r.Long(1));
                if (c != null && ShopFloor.Of(r.Int(0)) != null)
                {
                    c.premises = new Premises
                    {
                        building = r.Int(0), since = r.Time(2) ?? DateTime.UtcNow, rentDay = r.Text(3), unpaidDays = r.Int(4), open = r.Bool(5), from = r.Int(6), until = r.Int(7)
                    };
                    byBuilding[r.Int(0)] = c;
                }
            }
            LoadGoods(data);
            LoadBooks(data);
        }

        private void LoadGoods(LifeData data)
        {
            Dictionary<long, Fitting> all = new Dictionary<long, Fitting>();
            foreach (LifeRow r in data.Rows(LifeTables.Fittings))
            {
                nextFitting = Math.Max(nextFitting, r.Long(0) + 1);
                Company c = Find(r.Long(1));
                if (c != null)
                {
                    FittingKind kind = (FittingKind)r.Int(2);
                    Fitting f = new Fitting
                    {
                        id = r.Long(0), kind = kind, x = r.Float(3), z = r.Float(4), turn = r.Int(5), placed = r.Bool(6) && c.premises != null, places = new StockPlace[ShopFloor.PlacesOf(kind)]
                    };
                    c.fittings.Add(f);
                    all[f.id] = f;
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.Stock))
            {
                if (all.TryGetValue(r.Long(0), out Fitting f) && r.Int(1) >= 0 && r.Int(1) < f.places.Length && Items.Find(r.Text(2)) != null)
                {
                    f.places[r.Int(1)] = new StockPlace { item = r.Text(2), amount = Math.Max(0, r.Int(3)), price = r.Long(4) };
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.Boxes))
            {
                Company c = Find(r.Long(0));
                if (c != null && r.Int(1) >= 0 && r.Int(1) < c.boxes.Length && r.Int(3) > 0 && Items.Find(r.Text(2)) != null)
                {
                    c.boxes[r.Int(1)][r.Text(2)] = r.Int(3);
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.Orders))
            {
                nextOrder = Math.Max(nextOrder, r.Long(0) + 1);
                Find(r.Long(1))?.orders.Add(new CompanyOrder
                {
                    id = r.Long(0), item = r.Text(2), amount = r.Int(3), paid = r.Long(4), at = r.Time(5) ?? DateTime.UtcNow, due = r.Time(6) ?? DateTime.UtcNow
                });
            }
            foreach (LifeRow r in data.Rows(LifeTables.Bought))
            {
                Company c = Find(r.Long(0));
                if (c != null)
                {
                    c.bought[r.Text(1)] = new CratesBought { day = r.Text(2), crates = r.Int(3) };
                }
            }
        }

        private void LoadBooks(LifeData data)
        {
            string old = DutchTime.Day(DateTime.UtcNow.AddDays(-60));
            foreach (LifeRow r in data.Rows(LifeTables.CompanyDays))
            {
                // A number is never used twice, also not after a company is gone: its books stay.
                nextCompany = Math.Max(nextCompany, r.Long(0) + 1);
                if (string.CompareOrdinal(r.Text(1), old) > 0)
                {
                    days[DayKey(r.Long(0), r.Text(1))] = new CompanyDay
                    {
                        company = r.Long(0), day = r.Text(1), npc = r.Long(2), player = r.Long(3), sales = r.Int(4), tax = r.Long(5), wages = r.Long(6), wholesale = r.Long(7), rent = r.Long(8)
                    };
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.Owed))
            {
                Find(r.Long(0))?.owed.Add(new OwedPay { account = r.Long(1), day = r.Text(2), cents = r.Long(3) });
            }
            foreach (LifeRow r in data.Rows(LifeTables.CompanyLedger))
            {
                nextLine = Math.Max(nextLine, r.Long(0) + 1);
                nextCompany = Math.Max(nextCompany, r.Long(1) + 1);
                Find(r.Long(1))?.books.Add(new BookLine
                {
                    id = r.Long(0), at = r.Time(2) ?? DateTime.UtcNow, kind = r.Text(3), amount = r.Long(4), tax = r.Long(5), account = r.Long(6), detail = r.Text(7)
                });
            }
            foreach (Company c in companies.Values)
            {
                c.books.Sort((a, b) => a.id.CompareTo(b.id));
                Trim(c);
            }
            foreach (LifeRow r in data.Rows(LifeTables.TownLedger))
            {
                nextTownLine = Math.Max(nextTownLine, r.Long(0) + 1);
            }
        }

        // ---------------------------------------------------------------- finding

        public Company Find(long id)
        {
            return companies.TryGetValue(id, out Company c) ? c : null;
        }

        /// <summary>The company that rents a building, or null.</summary>
        public Company At(int building)
        {
            return byBuilding.TryGetValue(building, out Company c) ? c : null;
        }

        public Company At(IslandBuilding building)
        {
            return At(CityPlaces.NumberOf(building));
        }

        /// <summary>By number or name.</summary>
        public Company Search(string text)
        {
            text = (text ?? string.Empty).Trim();
            if (long.TryParse(text, out long id) && companies.TryGetValue(id, out Company byId))
            {
                return byId;
            }
            foreach (Company c in companies.Values)
            {
                if (string.Equals(c.name, text, StringComparison.OrdinalIgnoreCase))
                {
                    return c;
                }
            }
            return null;
        }

        private static bool IdOf(string arg, out long id)
        {
            return long.TryParse(arg, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out id);
        }

        private Company FromArg(string arg)
        {
            return IdOf(arg, out long id) ? Find(id) : null;
        }

        /// <summary>The company whose work somebody does now (from the duty "co12"), or null.</summary>
        public Company OfDuty(string duty)
        {
            return IsDuty(duty) ? FromArg(duty.Substring(Company.DutyPrefix.Length)) : null;
        }

        public static bool IsDuty(string duty)
        {
            return duty != null && duty.Length > Company.DutyPrefix.Length && duty.StartsWith(Company.DutyPrefix, StringComparison.Ordinal) && char.IsDigit(duty[Company.DutyPrefix.Length]);
        }

        public List<Company> OwnedBy(long account)
        {
            List<Company> list = new List<Company>();
            foreach (Company c in companies.Values)
            {
                if (c.owner == account)
                {
                    list.Add(c);
                }
            }
            return list;
        }

        /// <summary>The companies somebody runs: owns, or is manager of.</summary>
        private List<Company> RunBy(long account)
        {
            List<Company> list = new List<Company>();
            foreach (Company c in companies.Values)
            {
                if (c.May(account, Rights.Manage))
                {
                    list.Add(c);
                }
            }
            return list;
        }

        /// <summary>Money in the companies of somebody, for the food bank.</summary>
        public long MoneyOf(long account)
        {
            long sum = 0;
            foreach (Company c in companies.Values)
            {
                sum += c.owner == account ? Funds(c) : 0;
            }
            return sum;
        }

        public bool InShop(ulong client, Company c, float extra = 0.5f)
        {
            Vector3? at = c.premises != null ? life.Where(client) : null;
            return at.HasValue && ShopFloor.Inside(ShopFloor.Of(c.premises.building), at.Value, extra);
        }

        // ---------------------------------------------------------------- money and books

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
            return cents <= 0 || Wallets.Service.TryTransferBundled(from, fromKind, to, toKind, cents, reason, change.money.Add);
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

        private void Book(LifeChange change, Company c, string kind, long amount, long tax, long account, string detail)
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
            change.Write(LifeTables.Companies, c.id, c.owner, c.name, c.icon, c.colour, c.colourB, c.founded, c.frozen, c.listed, c.boxPaid);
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
                change.Write(LifeTables.Stock, f.id, place, s.item, s.amount, s.price);
            }
        }

        private static void AddToBox(LifeChange change, Company c, int box, string item, int amount)
        {
            if (amount <= 0)
            {
                return;
            }
            int now = (c.boxes[box].TryGetValue(item, out int before) ? before : 0) + amount;
            c.boxes[box][item] = now;
            change.Write(LifeTables.Boxes, c.id, box, item, now);
        }

        private static void TakeFromBox(LifeChange change, Company c, int box, string item, int amount)
        {
            int left = c.boxes[box][item] - amount;
            if (left > 0)
            {
                c.boxes[box][item] = left;
                change.Write(LifeTables.Boxes, c.id, box, item, left);
            }
            else
            {
                c.boxes[box].Remove(item);
                change.Delete(LifeTables.Boxes, c.id, box, item);
            }
        }

        private void Fronted(int building)
        {
            FrontChanged?.Invoke(building);
        }

        private void Floored(Company c)
        {
            if (c.premises != null)
            {
                FloorChanged?.Invoke(c.premises.building);
            }
        }

        /// <summary>The phones of the people who run a company show it anew.</summary>
        private void Refresh(Company c)
        {
            life.Notify(c.owner, LifeView.Phone);
            for (int i = 0; i < c.staff.Count; i++)
            {
                life.Notify(c.staff[i].account, LifeView.Phone);
            }
        }

        private static PriceEntry PriceIn(PriceEntry[] list, string item)
        {
            for (int i = 0; list != null && i < list.Length; i++)
            {
                if (list[i].item == item)
                {
                    return list[i];
                }
            }
            return null;
        }

        /// <summary>What the supermarket asks for something, or 0 when it does not sell it.</summary>
        public long MarketPrice(string item)
        {
            PriceEntry entry = PriceIn(life.config.shops.supermarket, item);
            return entry != null ? entry.cents : 0;
        }

        public long WholesalePrice(string item)
        {
            long market = MarketPrice(item);
            return market > 0 ? Math.Max(1, CompanyRules.Part(market, Rules.wholesale_percent)) : 0;
        }

        // ---------------------------------------------------------------- time

        /// <summary>Once a second, after the jobs were paid.</summary>
        public void Second()
        {
            string today = Today;
            if (today != settledDay)
            {
                settledDay = today;
                NewDay(today);
            }
            BasketSecond();
            OrdersSecond();
            DemandSecond();
        }

        public void Leave(LifePlayer player)
        {
            EmptyBasket(player.client, null);
        }

        /// <summary>The server stops: whoever is on the way to the till puts it back.</summary>
        public void Stop()
        {
            EndVisits(null);
        }
    }
}
