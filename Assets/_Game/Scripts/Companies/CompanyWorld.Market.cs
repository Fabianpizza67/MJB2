using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>A stall on the market square that a company rents by the day.</summary>
    public sealed class MarketStall
    {
        public int index;
        public Company company;

        /// <summary>Holds what lies on it, like a shelf. It belongs to the company, but stands in no building.</summary>
        public Fitting table;

        /// <summary>The last day that was paid.</summary>
        public string rentDay;

        /// <summary>What town people would still like to spend here, in cents. Only in memory.</summary>
        public double appetite;
    }

    /// <summary>
    /// The market: renting a stall, its hours, who sells there, and the end of it. The goods, the prices, the baskets, the tax and the limits of a day are the
    /// same as in a shop. Town people only buy while somebody of the company stands at the stall, or while it has town workers.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private readonly MarketStall[] stalls = new MarketStall[MarketPlan.Count];

        /// <summary>A stall was rented or given back, or something on it changed.</summary>
        public event Action<int> StallChanged;

        private MarketRules Market => life.config.market;

        private void AddMarket(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.MarketStalls))
            {
                int i = r.Int(0);
                Company c = Find(r.Long(1));
                Fitting f = c?.FittingOf(r.Long(2));
                if (i >= 0 && i < stalls.Length && f != null && f.kind == FittingKind.Stall)
                {
                    stalls[i] = new MarketStall { index = i, company = c, table = f, rentDay = r.Text(3) };
                }
                else
                {
                    starting.Delete(LifeTables.MarketStalls, i);
                }
            }
            life.AddMenu("stall", AtStall, StallPage, StallAct);
            StoreFinders.Add(StallNear);
        }

        private bool cleared;

        /// <summary>Once after a start: goods of a stall that is not there any more go to the door of the company.</summary>
        private void LostStalls(LifeChange change)
        {
            if (cleared)
            {
                return;
            }
            cleared = true;
            foreach (Company c in companies.Values)
            {
                for (int i = c.fittings.Count - 1; i >= 0; i--)
                {
                    if (c.fittings[i].kind == FittingKind.Stall && StallOf(c.fittings[i]) == null)
                    {
                        ClearTable(change, c, c.fittings[i]);
                    }
                }
            }
        }

        private static void WriteStall(LifeChange change, MarketStall s)
        {
            change.Write(LifeTables.MarketStalls, s.index, s.company.id, s.table.id, s.rentDay);
        }

        // ---------------------------------------------------------------- finding

        public MarketStall Stall(int index)
        {
            return index >= 0 && index < stalls.Length ? stalls[index] : null;
        }

        private MarketStall StallOf(Fitting table)
        {
            return Array.Find(stalls, s => s != null && s.table == table);
        }

        public bool HasStall(Company c)
        {
            return Array.Exists(stalls, s => s != null && s.company == c);
        }

        /// <summary>Goods on it have a price and can be bought by customers.</summary>
        internal static bool Sells(FittingKind kind)
        {
            return kind == FittingKind.Shelf || kind == FittingKind.Stall || kind == FittingKind.Showroom || kind == FittingKind.ClothesRack;
        }

        private bool AtStall(ulong client, int stall, float metres)
        {
            Vector3? at = life.Where(client);
            return at.HasValue && MarketPlan.Metres(stall, at.Value) <= metres && Mathf.Abs(at.Value.y - MarketPlan.At(stall).y) < 3f;
        }

        public bool MarketHours => Between(Market.from_hour, Market.until_hour);

        /// <summary>Players can buy there now; they pay themselves, like in a shop.</summary>
        private bool StallOpen(MarketStall s)
        {
            return MarketHours && !s.company.frozen && !s.company.closed;
        }

        /// <summary>The player who sells there now, or null: somebody at work for the company or with the box "Till", close to the stall.</summary>
        private LifePlayer SellerAt(MarketStall s)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                if ((p.duty == s.company.Duty || s.company.May(p.owner, Rights.Register)) && AtStall(p.client, s.index, Market.seller_metres) && life.Blocked(p.client) == null)
                {
                    return p;
                }
            }
            return null;
        }

        /// <summary>Town workers stand behind the stall: they sell what is there, but do not bring anything. With nothing left to sell they go home.</summary>
        private bool Helped(MarketStall s)
        {
            return s.company.workers.hired && StallOpen(s) && Array.Exists(s.table.places, p => p != null && p.amount > 0 && p.price > 0);
        }

        /// <summary>The same for the picture: town workers are seen behind this stall now.</summary>
        public bool Helped(int stall)
        {
            return stalls[stall] != null && Helped(stalls[stall]);
        }

        /// <summary>The town workers of a company have a stall to stand at now.</summary>
        private bool Helps(Company c)
        {
            for (int i = 0; i < stalls.Length; i++)
            {
                if (stalls[i] != null && stalls[i].company == c && Helped(stalls[i]))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Town people only buy where somebody sells.</summary>
        private bool Tended(MarketStall s)
        {
            return StallOpen(s) && (Helped(s) || SellerAt(s) != null);
        }

        // ---------------------------------------------------------------- renting

        /// <summary>Null when it was rented, else why not.</summary>
        public string RentStall(LifePlayer player, Company c, int stall)
        {
            if (!c.May(player.owner, Rights.Manage))
            {
                return "You may not rent a stall for " + c.name + ".";
            }
            if (stalls[stall] != null)
            {
                return "Somebody was faster: this stall is taken.";
            }
            if (c.frozen || c.closed)
            {
                return c.closed ? ClosedText(c) : "The town froze this company.";
            }
            int own = 0;
            int owner = 0;
            for (int i = 0; i < stalls.Length; i++)
            {
                own += stalls[i] != null && stalls[i].company == c ? 1 : 0;
                owner += stalls[i] != null && stalls[i].company.owner == c.owner ? 1 : 0;
            }
            if (Market.most_per_company > 0 && own >= Market.most_per_company)
            {
                return "Others want a stall too: a company can rent at most " + Market.most_per_company + ".";
            }
            if (Market.most_per_owner > 0 && owner >= Market.most_per_owner)
            {
                return "Others want a stall too: all companies of one owner together can rent at most " + Market.most_per_owner + ".";
            }
            LifeChange change = new LifeChange();
            if (!PayStall(c, stall, change))
            {
                return NotEnough(c, Market.rent_per_day_cents);
            }
            Fitting table = new Fitting { id = nextFitting++, kind = FittingKind.Stall, places = new StockPlace[ShopFloor.PlacesOf(FittingKind.Stall)] };
            c.fittings.Add(table);
            WriteFitting(change, c, table);
            stalls[stall] = new MarketStall { index = stall, company = c, table = table, rentDay = Today };
            WriteStall(change, stalls[stall]);
            life.Store(change);
            StallChanged?.Invoke(stall);
            Refresh(c);
            LifeWorld.Log("Company " + c.id + " rents stall " + (stall + 1) + " on the market.");
            return null;
        }

        /// <summary>One day of rent, as part of a change. False, and nothing done, without enough money.</summary>
        private bool PayStall(Company c, int stall, LifeChange change)
        {
            long cents = Market.rent_per_day_cents;
            Ready(c.Account);
            Ready(WalletAccounts.Government);
            if (!Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, cents, "Rent " + MarketPlan.NameOf(stall), change))
            {
                return false;
            }
            if (cents > 0)
            {
                Book(change, c, "rent", -cents, 0, 0, MarketPlan.NameOf(stall));
                BookTown(change, "rent", cents, c.id, MarketPlan.NameOf(stall));
                CompanyDay day = DayOf(c.id, Today);
                day.rent += cents;
                WriteDay(change, day);
            }
            return true;
        }

        /// <summary>Midnight. Days on which the server was off are not asked: there was no market.</summary>
        private void StallRent(Company c, string today)
        {
            for (int i = 0; i < stalls.Length; i++)
            {
                MarketStall s = stalls[i];
                if (s == null || s.company != c || DaysBetween(s.rentDay, today) <= 0)
                {
                    continue;
                }
                LifeChange change = new LifeChange();
                if (PayStall(c, i, change))
                {
                    s.rentDay = today;
                    WriteStall(change, s);
                    life.Store(change);
                    continue;
                }
                EndStall(s, "Lost " + MarketPlan.NameOf(i) + ": the rent was not paid");
                life.TellOwner(c.owner, c.name + " lost its stall on the market: the rent of " + Money.Format(Market.rent_per_day_cents) + " was not there. The goods stand in crates at the front door.");
            }
        }

        public string LeaveStall(LifePlayer player, MarketStall s)
        {
            if (!s.company.May(player.owner, Rights.Manage))
            {
                return "You may not do that.";
            }
            bool goods = !s.table.Empty;
            EndStall(s, "Gave " + MarketPlan.NameOf(s.index) + " back");
            return "The stall is free again." + (goods ? " What lay on it stands in crates at the front door." : string.Empty);
        }

        /// <summary>The stall is free again. What lies on it goes in crates to the front door of the company, in the same stored change.</summary>
        private void EndStall(MarketStall s, string why)
        {
            Company c = s.company;
            EndVisits(v => v.stall == s);
            EmptyBaskets(b => b.stall == s, "This stall is closed now, so your things were put back.");
            LifeChange change = new LifeChange();
            ClearTable(change, c, s.table);
            change.Delete(LifeTables.MarketStalls, s.index);
            stalls[s.index] = null;
            Book(change, c, "left", 0, 0, 0, why);
            life.Store(change);
            StallChanged?.Invoke(s.index);
            Refresh(c);
            LifeWorld.Log("Company " + c.id + ": " + why + ".");
        }

        private void ClearTable(LifeChange change, Company c, Fitting table)
        {
            for (int p = 0; p < table.places.Length; p++)
            {
                StockPlace s = table.places[p];
                if (s == null)
                {
                    continue;
                }
                if (s.amount > 0)
                {
                    life.Freight.Deliver(change, life.Freight.DoorOf(c), c.id, 0, s.item, s.amount, s.mark, true);
                }
                table.places[p] = null;
                WritePlace(change, table, p);
            }
            c.fittings.Remove(table);
            change.Delete(LifeTables.Fittings, table.id);
        }

        /// <summary>A company closes or stops: its stalls go back before its goods are auctioned.</summary>
        private void LeaveMarket(Company c, string why)
        {
            for (int i = 0; i < stalls.Length; i++)
            {
                if (stalls[i] != null && stalls[i].company == c)
                {
                    EndStall(stalls[i], why);
                }
            }
        }

        // ---------------------------------------------------------------- crates at the stall

        private IGoodsStore StallNear(Vector3 at, float metres)
        {
            MarketStall best = null;
            float nearest = Mathf.Min(metres, MarketPlan.Reach + 1f);
            for (int i = 0; i < stalls.Length; i++)
            {
                float far = stalls[i] != null ? MarketPlan.Metres(i, at) : float.MaxValue;
                if (far <= nearest)
                {
                    nearest = far;
                    best = stalls[i];
                }
            }
            return best != null ? new StallStore(this, best) : null;
        }

        /// <summary>What lies on a stall, for crates that are emptied there or filled from it.</summary>
        private sealed class StallStore : IGoodsStore
        {
            private readonly CompanyWorld all;
            private readonly MarketStall stall;

            public StallStore(CompanyWorld all, MarketStall stall)
            {
                this.all = all;
                this.stall = stall;
            }

            public Company Company => stall.company;
            public string Name => "the stall of " + stall.company.name;
            public Vector3 Place => MarketPlan.At(stall.index);
            public CityGame.Freight.CrateDoor Door => default;
            public bool Main => false;

            public List<KeyValuePair<string, int>> Goods
            {
                get
                {
                    List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>();
                    foreach (StockPlace s in stall.table.places)
                    {
                        if (s != null && s.Free > 0 && !list.Exists(g => g.Key == s.item))
                        {
                            list.Add(new KeyValuePair<string, int>(s.item, Free(s.item)));
                        }
                    }
                    return list;
                }
            }

            private int Free(string item)
            {
                int n = 0;
                foreach (StockPlace s in stall.table.places)
                {
                    n += s != null && s.item == item ? s.Free : 0;
                }
                return n;
            }

            public int Room(string item)
            {
                if (Items.Find(item)?.big != false)
                {
                    return 0;
                }
                int room = 0;
                foreach (StockPlace s in stall.table.places)
                {
                    room += s == null ? all.Market.place_amount : s.item == item ? Math.Max(0, all.Market.place_amount - s.amount) : 0;
                }
                return room;
            }

            public bool Take(LifeChange change, string item, int amount, out int mark)
            {
                mark = 0;
                if (amount <= 0 || Free(item) < amount)
                {
                    return false;
                }
                int taken = 0;
                for (int p = 0; taken < amount && p < stall.table.places.Length; p++)
                {
                    StockPlace s = stall.table.places[p];
                    int part = s != null && s.item == item ? Math.Min(amount - taken, s.Free) : 0;
                    if (part > 0)
                    {
                        mark = Marks.Join(taken, mark, part, s.mark);
                        taken += part;
                        s.amount -= part;
                        WritePlace(change, stall.table, p);
                    }
                }
                return true;
            }

            public bool Put(LifeChange change, string item, int amount, int mark)
            {
                if (amount <= 0 || Room(item) < amount)
                {
                    return false;
                }
                // First where there is some of it already.
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int p = 0; amount > 0 && p < stall.table.places.Length; p++)
                    {
                        StockPlace s = stall.table.places[p];
                        int part = pass == 0 ? s != null && s.item == item ? Math.Min(amount, all.Market.place_amount - s.amount) : 0 : s == null ? Math.Min(amount, all.Market.place_amount) : 0;
                        if (part > 0)
                        {
                            all.AddTo(stall.company, stall.table, p, item, part, mark);
                            WritePlace(change, stall.table, p);
                            amount -= part;
                        }
                    }
                }
                return true;
            }

            public void Changed()
            {
                all.ShowFloor(stall.company);
            }
        }
    }
}
