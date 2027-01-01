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
    /// as one change with its money, like the rest of the daily life. This file: loading, finding and the clock.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const int BooksShown = 60;

        private readonly LifeWorld life;

        internal LifeWorld Life => life;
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
            GoodsRules.Others = FurnitureGoods;
            life.TownRules.Add(TownRuleBook.SalesTax, "Sales tax in percent of what customers pay", 0d, CompanyRules.MostTax, () => Rules.tax_percent);
            AddTownRules();
            Load(data);
            AddFoundMenus();
            AddPremisesMenus();
            AddFittingMenus();
            AddStockMenus();
            AddSaleMenus();
            AddWholesaleMenus();
            AddStaffMenus();
            AddRoleMenus();
            AddAuctionMenus();
            AddVehicleMenus();
            AddPhoneMenus();
            AddWorkerMenus();
            AddKitchen(data);
            AddMarket(data);
            AddWorkshop(data);
            AddGarage(data);
            AddDealer(data);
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
                    frozen = r.Bool(7), listed = r.Bool(8), boxPaid = r.Bool(9), type = CompanyTypes.Find(r.Text(10)), newcomer = r.Long(11), closed = r.Bool(12), owedFrom = r.Text(13)
                };
                nextCompany = Math.Max(nextCompany, r.Long(0) + 1);
            }
            foreach (LifeRow r in data.Rows(LifeTables.CompanyRoles))
            {
                Find(r.Long(0))?.roles.Add(new CompanyRole { id = r.Long(1), name = r.Text(2), rights = r.Int(3), pay = r.Long(4) });
            }
            foreach (LifeRow r in data.Rows(LifeTables.CompanyStaff))
            {
                Find(r.Long(0))?.staff.Add(new Staff
                {
                    account = r.Long(1), state = (StaffState)r.Int(2), pay = r.Long(3), rights = r.Int(4), since = r.Time(5) ?? DateTime.UtcNow, role = r.Long(6), dayPay = r.Long(7)
                });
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
                if (c != null && ShopFloor.CanRent(r.Int(0)))
                {
                    c.premises = new Premises
                    {
                        building = r.Int(0), since = r.Time(2) ?? DateTime.UtcNow, rentDay = r.Text(3), unpaidDays = r.Int(4), open = r.Bool(5), from = r.Int(6), until = r.Int(7)
                    };
                    byBuilding[r.Int(0)] = c;
                }
                else if (c != null)
                {
                    taken.Add((c, r.Int(0)));
                }
            }
            LoadGoods(data);
            LoadBooks(data);
            LoadLots(data);
            LoadWorkers(data);
            LoadVehicles(data);
            LoadOwn(data);
            foreach (Company c in companies.Values)
            {
                MakeRoles(c);
            }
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
                        id = r.Long(0), kind = kind, x = r.Float(3), z = r.Float(4), turn = r.Int(5), placed = r.Bool(6) && c.premises != null && kind != FittingKind.Stall, places = new StockPlace[ShopFloor.PlacesOf(kind)]
                    };
                    c.fittings.Add(f);
                    all[f.id] = f;
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.Stock))
            {
                if (all.TryGetValue(r.Long(0), out Fitting f) && r.Int(1) >= 0 && r.Int(1) < f.places.Length && Items.Find(r.Text(2)) != null)
                {
                    f.places[r.Int(1)] = new StockPlace { item = r.Text(2), amount = Math.Max(0, r.Int(3)), price = r.Long(4), mark = MarkOf(r.Text(2), r.Int(5)) };
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.Boxes))
            {
                Company c = Find(r.Long(0));
                if (c != null && r.Int(1) >= 0 && r.Int(1) < c.boxes.Length && r.Int(3) > 0 && Items.Find(r.Text(2)) != null)
                {
                    c.boxes[r.Int(1)][r.Text(2)] = new Pile { amount = r.Int(3), mark = MarkOf(r.Text(2), r.Int(4)) };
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

        /// <summary>The companies where somebody has one of these rights.</summary>
        public List<Company> With(long account, int rights)
        {
            List<Company> list = new List<Company>();
            foreach (Company c in companies.Values)
            {
                if (c.May(account, rights))
                {
                    list.Add(c);
                }
            }
            return list;
        }

        /// <summary>A check for pages about one company ("12" or "12.34"): only for people with one of these rights.</summary>
        private Func<LifePlayer, string, string> For(int rights)
        {
            return (player, arg) =>
            {
                Company c = FromArg(arg.Split('.')[0]);
                return c != null && c.May(player.owner, rights) ? null : "That is not your company.";
            };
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

        // ---------------------------------------------------------------- telling others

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
            for (int i = 0; i < stalls.Length; i++)
            {
                if (stalls[i] != null && stalls[i].company == c)
                {
                    StallChanged?.Invoke(i);
                }
            }
        }

        internal void ShowFloor(Company c)
        {
            Floored(c);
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


        // ---------------------------------------------------------------- time

        /// <summary>Once a second, after the jobs were paid.</summary>
        public void Second()
        {
            LostStalls(starting);
            if (!starting.Empty)
            {
                life.Store(starting);
                starting = new LifeChange();
            }
            KnowOwn();
            string today = Today;
            if (today != settledDay)
            {
                settledDay = today;
                NewDay(today);
            }
            BasketSecond();
            LotsSecond();
            OrdersSecond();
            DemandSecond();
            WorkersSecond();
            KitchenSecond();
            FurnitureSecond();
            GarageSecond();
            DealerSecond();
            SpoilSecond();
        }

        public void Leave(LifePlayer player)
        {
            EmptyBasket(player.client, null);
            trials.Remove(player.client);
            nextClean.Remove(player.client);
            handwork.Remove(player.client);
            TestDrive drive = TestDriveOf(player.owner);
            if (drive != null)
            {
                EndTestDrive(drive.car, "the driver left", true);
            }
        }

        /// <summary>The server stops: whoever is on the way to the till puts it back.</summary>
        public void Stop()
        {
            EndVisits(v => true);
        }
    }
}
