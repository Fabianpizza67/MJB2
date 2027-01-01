using System;
using System.Collections.Generic;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>What the landlord may do without a key, as it is written in the rent agreement.</summary>
    public enum LandlordAccess
    {
        Never = 0,

        /// <summary>One visit, told some time before.</summary>
        Announced = 1,
        Always = 2
    }

    /// <summary>A home that somebody owns, rents or changed. A home that is not in the list belongs to the town, is empty and as it was built.</summary>
    public sealed class Home
    {
        public int number;

        /// <summary>The account that owns it, 0 for the town.</summary>
        public long owner;

        /// <summary>What the owner asks, 0 = not offered. For a home of the town the prices are in the rules.</summary>
        public long saleCents;
        public long rentCents;
        public bool paintOk;
        public LandlordAccess access = LandlordAccess.Announced;

        /// <summary>May let people in for a viewing, besides the owner.</summary>
        public long agent;
        public int floor;
        public int wall;
        public int paper;
        public int lockLevel = 1;
        public bool alarm;

        /// <summary>0 clean to 100 filthy.</summary>
        public double dirt;
        public DateTime since;
        public Let let;
        public readonly List<long> mates = new List<long>();
        public readonly List<HomePiece> pieces = new List<HomePiece>();

        public HomeSpot Spot => HomeBook.Of(number);
        public string Address => HomeBook.Address(number);

        /// <summary>Nobody has it: the model home, with the furniture of the town.</summary>
        public bool Empty => owner == 0 && let == null;

        /// <summary>The one who lives there with all rights: the tenant, or an owner without a tenant. 0 = nobody.</summary>
        public long Head => let != null ? let.tenant : owner;

        /// <summary>The company that rents it now, for a room with a number from HomeBook.Work.</summary>
        public Companies.Company company;

        /// <summary>For the room of a company: whoever may run that company does with the furniture what somebody does at home.</summary>
        public bool Lives(long account)
        {
            if (HomeBook.IsWork(number))
            {
                return account != 0 && company != null && company.May(account, Companies.Rights.Manage);
            }
            return account != 0 && (Head == account || mates.Contains(account));
        }

        public HomeLook Look => new HomeLook(!Empty, floor, wall, paper);
    }

    /// <summary>Somebody rents a home.</summary>
    public sealed class Let
    {
        public long tenant;
        public long rent;
        public long deposit;
        public bool paintOk;
        public LandlordAccess access;
        public long contract;
        public DateTime since;

        /// <summary>The last day that was asked for.</summary>
        public string paidDay;
        public long owed;

        /// <summary>Midnights with something not paid.</summary>
        public int late;

        /// <summary>The last day, after the landlord ended it. Empty = no end.</summary>
        public string endDay = string.Empty;
    }

    /// <summary>A loan of the town with a home behind it.</summary>
    public sealed class HomeLoan
    {
        public long id;
        public long account;
        public int number;
        public long borrowed;

        /// <summary>Still to pay, with the interest and what is owed.</summary>
        public long left;
        public long day;
        public string paidDay;
        public long owed;
        public int late;
        public DateTime since;
    }

    /// <summary>What the town knows about somebody as a renter and borrower.</summary>
    public sealed class HomePerson
    {
        public long account;
        public int score;
        public DateTime? starterUntil;
        public bool paused;

        /// <summary>Day and cents, at most the last eight days.</summary>
        public readonly SortedDictionary<string, long> income = new SortedDictionary<string, long>(StringComparer.Ordinal);
    }

    public enum PieceState
    {
        /// <summary>Not put down. Only the box in a starter apartment is like that now; before real crates it was furniture that was still packed.</summary>
        Boxed = 0,
        Placed = 1,

        /// <summary>A delivery that is on its way.</summary>
        Coming = 2,

        /// <summary>Packed in a crate that has its number.</summary>
        Crated = 3
    }

    /// <summary>One piece of furniture with what is in it. In a home, or packed in a crate (number 0).</summary>
    public sealed class HomePiece
    {
        public long id;
        public int number;
        public long owner;
        public string item;

        /// <summary>Its middle on the floor, in the space of the building.</summary>
        public float x;
        public float z;

        /// <summary>How high its foot is above the floor: 0 for what stands on it.</summary>
        public float y;
        public int turn;
        public PieceState state;

        /// <summary>What the owner chose: a colour and a material out of the lists of FurnitureLooks. 0 = as it was made.</summary>
        public int colour;
        public int cloth;

        /// <summary>A picture of a player on it, 0 for none.</summary>
        public long picture;

        /// <summary>For a screen: the piece whose picture it shows, 0 for none.</summary>
        public long link;

        /// <summary>For a screen: the channel of a player that it shows, 0 for none.</summary>
        public long channel;

        /// <summary>Switched on, or open.</summary>
        public bool on = true;

        /// <summary>Only this person opens it. 0 = everybody who lives there.</summary>
        public long only;
        public DateTime? due;

        /// <summary>What a music player plays, 0 is nothing. Not stored: after a restart it is quiet.</summary>
        public int tune;
        /// <summary>For a camera: a screen shows what it sees now, so its red light is on. Not stored.</summary>
        public bool live;
        public Companies.StockPlace[] things = new Companies.StockPlace[0];

        public bool HasThings => Array.Exists(things, t => t != null);
    }

    public enum DealKind
    {
        Rent = 1,
        Sale = 2
    }

    /// <summary>What a contract does when the last one signs.</summary>
    public sealed class HomeDeal
    {
        public long contract;
        public DealKind kind;
        public int number;
        public long asker;

        /// <summary>Who owned the home when this was written. When that changed, the paper is worth nothing.</summary>
        public long owner;

        /// <summary>The rent of a day, or the price.</summary>
        public long price;
        public long loan;
        public bool paintOk;
        public LandlordAccess access;
    }
}
