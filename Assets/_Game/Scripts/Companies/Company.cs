using System;
using System.Collections.Generic;
using CityGame.Economy;

namespace CityGame.Companies
{
    /// <summary>What somebody may do in the company they work for. The owner may do everything.</summary>
    public static class Rights
    {
        public const int Restock = 1;
        public const int Prices = 2;

        /// <summary>Open and close the shop at the register.</summary>
        public const int Register = 4;

        /// <summary>All of the above, and the company app, wholesale, fittings and staff. Never taking money out.</summary>
        public const int Manage = 8;
    }

    public enum StaffState
    {
        Asked = 0,
        Invited = 1,
        Works = 2,

        /// <summary>Quit or fired, with pay for a day that is still to come.</summary>
        Left = 3
    }

    public sealed class Staff
    {
        public long account;
        public StaffState state;
        public long pay;
        public int rights;
        public DateTime since;
    }

    public enum FittingKind
    {
        Shelf = 0,
        Register = 1,
        Crate = 2,
        Sign = 3
    }

    /// <summary>A place on a shelf or in a crate. It keeps its item and price when it is empty.</summary>
    public sealed class StockPlace
    {
        public string item;
        public int amount;
        public long price;

        /// <summary>In somebody's basket: still counted in <see cref="amount"/>, but nobody else can take it. Never stored.</summary>
        public int reserved;

        public int Free => amount - reserved;
    }

    public sealed class Fitting
    {
        public long id;
        public FittingKind kind;

        /// <summary>The middle, in the space of the building.</summary>
        public float x;
        public float z;

        /// <summary>0, 90, 180 or 270: the way the front looks. 0 is towards the street.</summary>
        public int turn;
        public bool placed;
        public StockPlace[] places = new StockPlace[0];

        public bool Empty
        {
            get
            {
                for (int i = 0; i < places.Length; i++)
                {
                    if (places[i] != null && places[i].amount > 0)
                    {
                        return false;
                    }
                }
                return true;
            }
        }
    }

    public sealed class Premises
    {
        public int building;
        public DateTime since;
        public string rentDay;
        public int unpaidDays;
        public bool open;
        public int from = 8;
        public int until = 20;
    }

    public sealed class CompanyOrder
    {
        public long id;
        public string item;
        public int amount;
        public long paid;
        public DateTime at;
        public DateTime due;
    }

    public sealed class BookLine
    {
        public long id;
        public DateTime at;
        public string kind;
        public long amount;
        public long tax;
        public long account;
        public string detail;
    }

    public sealed class CompanyDay
    {
        public long company;
        public string day;
        public long npc;
        public long player;
        public int sales;
        public long tax;
        public long wages;
        public long wholesale;
        public long rent;
    }

    public sealed class OwedPay
    {
        public long account;
        public string day;
        public long cents;
    }

    public sealed class CratesBought
    {
        public string day;
        public int crates;
    }

    /// <summary>A company in the memory of the server.</summary>
    public sealed class Company
    {
        public const string AccountPrefix = "company-";
        public const string DutyPrefix = "co";

        public long id;
        public long owner;
        public string name;
        public int icon;
        public int colour;
        public int colourB;
        public DateTime founded;
        public bool frozen;

        /// <summary>On the job board as looking for people.</summary>
        public bool listed;
        public bool boxPaid;
        public Premises premises;
        public readonly List<Staff> staff = new List<Staff>();
        public readonly List<Fitting> fittings = new List<Fitting>();
        public readonly List<CompanyOrder> orders = new List<CompanyOrder>();
        public readonly List<OwedPay> owed = new List<OwedPay>();
        public readonly List<BookLine> books = new List<BookLine>();
        public readonly Dictionary<long, int> keys = new Dictionary<long, int>();
        public readonly Dictionary<string, CratesBought> bought = new Dictionary<string, CratesBought>();

        /// <summary>What waits at the town hall (0) and at the harbour office (1).</summary>
        public readonly Dictionary<string, int>[] boxes = { new Dictionary<string, int>(), new Dictionary<string, int>() };

        /// <summary>What the town people would still like to spend here, in cents. Only in memory.</summary>
        public double appetite;

        public string Account => WalletAccounts.ForShop(AccountPrefix + id);

        /// <summary>The name of work here in the lists of duty and pay.</summary>
        public string Duty => DutyPrefix + id;

        public Staff StaffOf(long account)
        {
            for (int i = 0; i < staff.Count; i++)
            {
                if (staff[i].account == account)
                {
                    return staff[i];
                }
            }
            return null;
        }

        public Fitting FittingOf(long fitting)
        {
            for (int i = 0; i < fittings.Count; i++)
            {
                if (fittings[i].id == fitting)
                {
                    return fittings[i];
                }
            }
            return null;
        }

        public bool Has(FittingKind kind, bool placed)
        {
            for (int i = 0; i < fittings.Count; i++)
            {
                if (fittings[i].kind == kind && (fittings[i].placed || !placed))
                {
                    return true;
                }
            }
            return false;
        }

        public bool Works(long account)
        {
            Staff s = StaffOf(account);
            return s != null && s.state == StaffState.Works;
        }

        public bool May(long account, int right)
        {
            if (account == owner)
            {
                return true;
            }
            Staff s = StaffOf(account);
            return s != null && s.state == StaffState.Works && (s.rights & (right | Rights.Manage)) != 0;
        }
    }
}
