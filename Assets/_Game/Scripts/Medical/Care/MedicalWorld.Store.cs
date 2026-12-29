using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>
    /// The store and the money of the hospital. Every treatment takes something from the shelf. The chief orders new things with the money of the hospital;
    /// without a chief the town does it. The money is only a number in the books of the hospital: nobody can take it out.
    /// </summary>
    public sealed partial class MedicalWorld
    {
        private const string CentsName = "cents";
        private const string BudgetDayName = "budget_day";
        private const int KeepMoneyDays = 30;

        private sealed class Order
        {
            public long id;
            public string item;
            public int amount;
            public long cents;
            public bool fast;
            public long by;
            public DateTime at;
            public DateTime due;
        }

        private readonly Dictionary<string, int> stock = new Dictionary<string, int>();
        private readonly List<Order> orders = new List<Order>();
        private readonly Dictionary<string, long> state = new Dictionary<string, long>();

        /// <summary>What came in and went out: "2026-12-29|bills" and cents.</summary>
        private readonly Dictionary<string, long> money = new Dictionary<string, long>();
        private long nextOrder = 1;
        private float storeIn = 5f;
        private double restockAt;
        private bool storeOpened;

        private void LoadStore(LifeData data)
        {
            foreach (LifeRow r in data.Rows(CareTables.Stock))
            {
                stock[r.Text(0)] = Mathf.Max(0, r.Int(1));
            }
            foreach (LifeRow r in data.Rows(CareTables.Orders))
            {
                orders.Add(new Order { id = r.Long(0), item = r.Text(1), amount = r.Int(2), cents = r.Long(3), fast = r.Bool(4), by = r.Long(5), at = r.Time(6) ?? life.Now(), due = r.Time(7) ?? life.Now() });
                nextOrder = Math.Max(nextOrder, r.Long(0) + 1);
            }
            foreach (LifeRow r in data.Rows(CareTables.State))
            {
                state[r.Text(0)] = r.Long(1);
            }
            foreach (LifeRow r in data.Rows(CareTables.Money))
            {
                money[r.Text(0) + "|" + r.Text(1)] = r.Long(2);
            }
        }

        // ---------------------------------------------------------------- the money

        public long HospitalCents => state.TryGetValue(CentsName, out long cents) ? cents : 0;

        private void SetState(LifeChange change, string name, long value)
        {
            state[name] = value;
            change.Write(CareTables.State, name, value);
        }

        /// <summary>Money comes in (or goes out, below 0), and the book of the day knows why.</summary>
        private void Earn(LifeChange change, string kind, long cents)
        {
            if (cents == 0)
            {
                return;
            }
            SetState(change, CentsName, HospitalCents + cents);
            string day = DutchTime.Day(life.Now());
            string key = day + "|" + kind;
            money[key] = (money.TryGetValue(key, out long before) ? before : 0) + cents;
            change.Write(CareTables.Money, day, kind, money[key]);
        }

        /// <summary>0 with a normal budget, 1 without any.</summary>
        public float Lack => 1f - Mathf.Clamp01(Care.budget_day_cents / (float)Mathf.Max(1, Care.budget_normal_cents));

        /// <summary>A price of the hospital: a poor hospital asks more.</summary>
        public int Priced(int cents)
        {
            return Mathf.RoundToInt(cents * (1f + Care.poor_price_percent * 0.01f * Lack));
        }

        // ---------------------------------------------------------------- the shelf

        public int StockOf(string item)
        {
            return stock.TryGetValue(item, out int n) ? n : 0;
        }

        /// <summary>Takes one of each, or nothing and says what is missing.</summary>
        private string TakeStock(params string[] items)
        {
            OpenStore();
            for (int i = 0; i < items.Length; i++)
            {
                if (StockOf(items[i]) < 1)
                {
                    return "There is no " + SupplyBook.Find(items[i]).name.ToLowerInvariant() + " left. " + (Chief() != 0 ? "The chief has to order it." : "The town brings new things soon.");
                }
            }
            if (items.Length == 0)
            {
                return null;
            }
            LifeChange change = new LifeChange();
            for (int i = 0; i < items.Length; i++)
            {
                SetStock(change, items[i], StockOf(items[i]) - 1);
            }
            life.Store(change);
            return null;
        }

        private void SetStock(LifeChange change, string item, int amount)
        {
            int before = StockOf(item);
            stock[item] = Mathf.Max(0, amount);
            change.Write(CareTables.Stock, item, stock[item]);
            Supply s = SupplyBook.Find(item);
            if (IsLow(s) && before > s.full * Care.low_percent * 0.01f && Chief() != 0)
            {
                life.TellOwner(Chief(), "The hospital runs out of " + s.name.ToLowerInvariant() + ": " + stock[item] + " left.");
            }
        }

        private bool IsLow(Supply s) => StockOf(s.id) <= s.full * Care.low_percent * 0.01f;

        private int OnItsWay(string item)
        {
            int n = 0;
            for (int i = 0; i < orders.Count; i++)
            {
                n += orders[i].item == item ? orders[i].amount : 0;
            }
            return n;
        }

        /// <summary>The very first time: a full store and some money. Also for things that an update adds.</summary>
        private void OpenStore()
        {
            if (storeOpened)
            {
                return;
            }
            storeOpened = true;
            LifeChange change = new LifeChange();
            for (int i = 0; i < SupplyBook.All.Count; i++)
            {
                Supply s = SupplyBook.All[i];
                if (!stock.ContainsKey(s.id))
                {
                    stock[s.id] = s.full;
                    change.Write(CareTables.Stock, s.id, s.full);
                }
            }
            if (!state.ContainsKey(CentsName))
            {
                Earn(change, "start", Care.start_cents);
                SetState(change, CentsName, HospitalCents);
            }
            life.Store(change);
        }

        // ---------------------------------------------------------------- every few seconds

        private void StoreSecond()
        {
            if ((storeIn -= 1f) > 0f)
            {
                return;
            }
            storeIn = 5f;
            OpenStore();
            Deliver();
            PayBudget();
            Restock();
        }

        /// <summary>Goes by the real time, so an order that was made in the evening is there in the morning, also after a restart.</summary>
        private void Deliver()
        {
            DateTime now = life.Now();
            for (int i = orders.Count - 1; i >= 0; i--)
            {
                Order o = orders[i];
                if (now < o.due)
                {
                    continue;
                }
                orders.RemoveAt(i);
                LifeChange change = new LifeChange().Delete(CareTables.Orders, o.id);
                Supply s = SupplyBook.Find(o.item);
                if (s != null)
                {
                    SetStock(change, o.item, StockOf(o.item) + o.amount);
                    life.TellOwner(o.by, "Delivered at the hospital: " + o.amount + " x " + s.name.ToLowerInvariant() + ".");
                }
                life.Store(change);
            }
        }

        /// <summary>Once a day the town pays. Days on which the server stood still count too, up to a week.</summary>
        private void PayBudget()
        {
            long today = DutchTime.FromUtc(life.Now()).Date.Ticks / TimeSpan.TicksPerDay;
            state.TryGetValue(BudgetDayName, out long last);
            if (last >= today)
            {
                return;
            }
            LifeChange change = new LifeChange();
            Earn(change, "budget", Care.budget_day_cents * (last == 0 ? 1 : Math.Min(7, today - last)));
            SetState(change, BudgetDayName, today);
            string oldest = DutchTime.Day(life.Now().AddDays(-KeepMoneyDays));
            foreach (string key in new List<string>(money.Keys))
            {
                string[] parts = key.Split('|');
                if (string.CompareOrdinal(parts[0], oldest) < 0)
                {
                    money.Remove(key);
                    change.Delete(CareTables.Money, parts[0], parts[1]);
                }
            }
            life.Store(change);
        }

        /// <summary>Nobody may get stuck: without a chief, or with one who stays away, the town fills what is low.</summary>
        private void Restock()
        {
            if (life.Clock() < restockAt)
            {
                return;
            }
            restockAt = life.Clock() + Care.town_restock_minutes * 60f;
            long chief = Chief();
            if (chief != 0 && string.CompareOrdinal(PaperOf(chief).lastDay, DutchTime.Day(life.Now().AddDays(-Care.town_help_days))) >= 0)
            {
                return;
            }
            LifeChange change = new LifeChange();
            long cents = 0;
            int full = 0;
            for (int i = 0; i < SupplyBook.All.Count; i++)
            {
                Supply s = SupplyBook.All[i];
                int target = Mathf.Max(1, Mathf.RoundToInt(s.full * (1f - Care.poor_supply_percent * 0.01f * Lack)));
                if (IsLow(s) && StockOf(s.id) < target && (OnItsWay(s.id) == 0 || StockOf(s.id) == 0))
                {
                    cents += CentsFor(s, target - StockOf(s.id), false);
                    stock[s.id] = target;
                    change.Write(CareTables.Stock, s.id, target);
                    full++;
                }
            }
            if (full > 0)
            {
                // As far as the hospital can pay it; the town pays the rest.
                Earn(change, "supplies", -Math.Min(cents, Math.Max(0, HospitalCents)));
                life.Store(change);
                LifeWorld.Log("The town filled " + full + " things in the store of the hospital.");
            }
        }

        private long CentsFor(Supply s, int amount, bool fast)
        {
            return Mathf.RoundToInt(s.cents * Care.supply_price * (fast ? Care.fast_delivery_price : 1f)) * (long)amount;
        }

        // ---------------------------------------------------------------- ordering

        private MenuPage StorePage(LifePlayer player, string arg)
        {
            OpenStore();
            MenuPage page = new MenuPage { title = "Store of the hospital" };
            bool may = May(player, StaffRight.Order);
            Supply s = SupplyBook.Find(arg);
            if (s != null)
            {
                int coming = OnItsWay(s.id);
                page.title = s.name;
                page.text = StockOf(s.id) + " on the shelf (a full store has " + s.full + ")" + (coming > 0 ? ", " + coming + " on the way" : string.Empty) + ". The hospital has " + Money.Format(HospitalCents) + ".";
                if (Lack > 0.01f)
                {
                    page.Line("The budget is low: suppliers leave out " + Mathf.RoundToInt(Care.poor_supply_percent * Lack) + " percent of every order.");
                }
                int fill = Mathf.Max(0, s.full - StockOf(s.id) - coming);
                foreach (int n in new[] { 5, 20, fill })
                {
                    if (may && n > 0)
                    {
                        string many = n == fill ? "Fill it up: " + n : n.ToString();
                        page.Button(many + " for " + Money.Format(CentsFor(s, n, false)) + ", here in " + Mathf.RoundToInt(Care.delivery_minutes) + " minutes", "order " + n + " 0");
                        page.Button(many + " by emergency delivery for " + Money.Format(CentsFor(s, n, true)) + ", here in " + Mathf.RoundToInt(Care.fast_delivery_minutes) + " minutes", "order " + n + " 1", true);
                    }
                }
                return page.Button("Back", "to ");
            }
            page.text = "The hospital has " + Money.Format(HospitalCents) + "." + (may ? " Choose something to order it." : " The chief orders new things.");
            long all = FillCents(false, out int low);
            if (may && low > 0)
            {
                page.Button("Fill up everything that is low (" + low + " things, " + Money.Format(all) + ")", "fill 0", true);
                page.Button("The same by emergency delivery (" + Money.Format(FillCents(true, out _)) + ")", "fill 1", true);
            }
            for (int i = 0; i < SupplyBook.All.Count; i++)
            {
                Supply one = SupplyBook.All[i];
                int coming = OnItsWay(one.id);
                string line = one.name + ": " + StockOf(one.id) + " of " + one.full + (StockOf(one.id) == 0 ? ", EMPTY" : IsLow(one) ? ", low" : string.Empty) + (coming > 0 ? ", " + coming + " on the way" : string.Empty);
                page.Button(line, "to " + one.id);
            }
            return page;
        }

        private long FillCents(bool fast, out int things)
        {
            long cents = 0;
            things = 0;
            for (int i = 0; i < SupplyBook.All.Count; i++)
            {
                Supply s = SupplyBook.All[i];
                if (IsLow(s) && OnItsWay(s.id) == 0)
                {
                    cents += CentsFor(s, s.full - StockOf(s.id), fast);
                    things++;
                }
            }
            return cents;
        }

        private string StoreAct(LifePlayer player, string arg, string act)
        {
            string[] parts = act.Split(' ');
            if (parts[0] == "to")
            {
                life.GoTo(parts.Length > 1 && parts[1].Length > 0 ? "hospitalstore:" + parts[1] : "hospitalstore");
                return null;
            }
            if (!May(player, StaffRight.Order))
            {
                return null;
            }
            if (parts[0] == "fill" && parts.Length == 2)
            {
                bool quick = parts[1] == "1";
                if (FillCents(quick, out _) > HospitalCents)
                {
                    return "The hospital does not have enough money for all of it. Order the most important things.";
                }
                for (int i = 0; i < SupplyBook.All.Count; i++)
                {
                    Supply s = SupplyBook.All[i];
                    if (IsLow(s) && OnItsWay(s.id) == 0)
                    {
                        PutOrder(player, s, s.full - StockOf(s.id), quick);
                    }
                }
                return "Ordered.";
            }
            Supply item = SupplyBook.Find(arg);
            if (parts[0] != "order" || parts.Length != 3 || item == null || !int.TryParse(parts[1], out int n) || n < 1 || n > item.full)
            {
                return null;
            }
            if (StockOf(item.id) + OnItsWay(item.id) + n > item.full * 2)
            {
                return "There is no room for more than two full stores.";
            }
            bool fast = parts[2] == "1";
            if (CentsFor(item, n, fast) > HospitalCents)
            {
                return "The hospital does not have enough money. Ask the town for more in your office.";
            }
            PutOrder(player, item, n, fast);
            return "Ordered: " + n + " x " + item.name.ToLowerInvariant() + ".";
        }

        private void PutOrder(LifePlayer player, Supply s, int amount, bool fast)
        {
            long cents = CentsFor(s, amount, fast);
            int comes = Mathf.Max(1, Mathf.RoundToInt(amount * (1f - Care.poor_supply_percent * 0.01f * Lack)));
            DateTime now = life.Now();
            Order o = new Order
            {
                id = nextOrder++, item = s.id, amount = comes, cents = cents, fast = fast, by = player.owner, at = now, due = now.AddMinutes(fast ? Care.fast_delivery_minutes : Care.delivery_minutes)
            };
            orders.Add(o);
            LifeChange change = new LifeChange();
            change.Write(CareTables.Orders, o.id, o.item, o.amount, o.cents, o.fast, o.by, o.at, o.due);
            Earn(change, "supplies", -cents);
            Note(change, "order", 0, player.owner, cents, comes + " " + s.id + (fast ? " fast" : string.Empty));
            life.Store(change);
        }
    }
}
