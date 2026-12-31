using System;
using System.Collections.Generic;
using CityGame.Economy;

namespace CityGame.Companies
{
    /// <summary>A job inside a company, made by the boss: a name, what it may do, and the pay for a day.</summary>
    public sealed class CompanyRole
    {
        public long id;
        public string name;
        public int rights;
        public long pay;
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
        public long role;

        /// <summary>Copies of the role, so whoever asks needs no search. Also stored with the person, for a server from before there were roles.</summary>
        public long pay;
        public int rights;
        public DateTime since;

        /// <summary>The best pay that counted on the day that is worked now. 0 when it was not lowered.</summary>
        public long dayPay;
    }

    public enum FittingKind
    {
        Shelf = 0,
        Register = 1,
        Crate = 2,
        Sign = 3,

        // For kitchens and restaurants.
        Worktop = 4,
        Oven = 5,
        Stove = 6,
        Fridge = 7,
        Table = 8,
        Mixer = 9,

        /// <summary>What lies on a stall of the market. It stands in no building, so it is never "placed".</summary>
        Stall = 10,

        // For furniture companies.
        Workbench = 11,

        /// <summary>A platform with one design on it, for sale and to order.</summary>
        Showroom = 12,

        // For clothing shops.
        ClothesRack = 13,

        /// <summary>Shows one piece of clothing for every part of the body. What it wears is not for sale.</summary>
        MannequinMan = 14,
        MannequinWoman = 15,
        FittingRoom = 16,

        /// <summary>For shops where somebody has to be at the counter: customers scan their things themselves.</summary>
        SelfCheckout = 17
    }

    /// <summary>A place on a shelf or in a crate. It keeps its item and price when it is empty.</summary>
    public sealed class StockPlace
    {
        public string item;
        public int amount;
        public long price;

        /// <summary>When it goes off, see <see cref="CityGame.Life.Marks"/>.</summary>
        public int mark;

        /// <summary>In somebody's basket: still counted in <see cref="amount"/>, but nobody else can take it. Never stored.</summary>
        public int reserved;

        public int Free => amount - reserved;
    }

    /// <summary>A number of one thing in storage, and when it goes off.</summary>
    public struct Pile
    {
        public int amount;
        public int mark;

        public static implicit operator int(Pile pile)
        {
            return pile.amount;
        }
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

        /// <summary>A table: who sits there (0 is nobody, else a number for how they look), what they would like, and whether it stands before them. Only in memory.</summary>
        public int guest;
        public string dish;
        public bool served;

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
        public int until = 22;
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
        public CompanyType type = CompanyTypes.All[0];
        public int icon;
        public int colour;
        public int colourB;
        public DateTime founded;
        public bool frozen;

        /// <summary>On the job board as looking for people.</summary>
        public bool listed;
        public bool boxPaid;

        /// <summary>Lost its building, people and goods because pay stayed owed. Ends when all of it is paid.</summary>
        public bool closed;

        /// <summary>Pay that is owed from before this day counts from this day on. Set once, for debts from before companies closed for them; empty for everybody else.</summary>
        public string owedFrom = string.Empty;

        /// <summary>Only between loading and the first look at what is owed: this company is from before companies closed for debts.</summary>
        public bool oldDebt;

        /// <summary>The role of somebody who is hired.</summary>
        public long newcomer;
        public Premises premises;
        public readonly List<CompanyRole> roles = new List<CompanyRole>();
        public readonly List<Staff> staff = new List<Staff>();
        public readonly List<Fitting> fittings = new List<Fitting>();
        public readonly List<CompanyOrder> orders = new List<CompanyOrder>();
        public readonly List<OwedPay> owed = new List<OwedPay>();
        public readonly List<BookLine> books = new List<BookLine>();
        public readonly Dictionary<long, int> keys = new Dictionary<long, int>();
        public readonly Dictionary<string, CratesBought> bought = new Dictionary<string, CratesBought>();

        /// <summary>What waits at the town hall (0) and at the harbour office (1).</summary>
        public readonly Dictionary<string, Pile>[] boxes = { new Dictionary<string, Pile>(), new Dictionary<string, Pile>() };

        public readonly TownWorkers workers = new TownWorkers();

        /// <summary>What the town people would still like to spend here, in cents. Only in memory.</summary>
        public double appetite;

        /// <summary>Money that people put in themselves and did not take out yet. Taking that out is no income. Null until it is known.</summary>
        public long? own;

        /// <summary>Days before <see cref="knownOn"/> on which town people bought here. Only in memory.</summary>
        public int knownDays;
        public string knownOn = string.Empty;

        public string Account => WalletAccounts.ForShop(AccountPrefix + id);

        /// <summary>The name of work here in the lists of duty and pay.</summary>
        public string Duty => DutyPrefix + id;

        public bool Can(Ability ability)
        {
            return (type.can & ability) != 0;
        }

        public CompanyRole RoleOf(long role)
        {
            for (int i = 0; i < roles.Count; i++)
            {
                if (roles[i].id == role)
                {
                    return roles[i];
                }
            }
            return null;
        }

        /// <summary>What a newcomer starts as: the chosen role, else the first one.</summary>
        public CompanyRole Newcomer => RoleOf(newcomer) ?? (roles.Count > 0 ? roles[0] : null);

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

        /// <summary>True for the owner, and for people whose role has one of these boxes. A manager may everything but the money.</summary>
        public bool May(long account, int rights)
        {
            if (account == owner)
            {
                return true;
            }
            Staff s = StaffOf(account);
            if (s == null || s.state != StaffState.Works)
            {
                return false;
            }
            return (s.rights & rights) != 0 || (s.rights & Rights.Manage) != 0 && (rights & ~Rights.Money) != 0;
        }
    }
}
