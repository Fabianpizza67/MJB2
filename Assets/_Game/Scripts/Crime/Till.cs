using CityGame.Companies;

namespace CityGame.Crime
{
    /// <summary>A register where stolen money can be cleaned and the police can look in the books: of a company, or of the supermarket with a player as cashier.</summary>
    public sealed class Till
    {
        /// <summary>In the tables, for the shop that is no company. Companies start at 1.</summary>
        public const long CashierShop = 0;

        /// <summary>Null for the supermarket.</summary>
        public Company company;
        public long id = CashierShop;
        public string name = string.Empty;
        public string account = string.Empty;
        public long owner;

        public static Till Of(Company c)
        {
            return new Till { company = c, id = c.id, name = c.name, account = c.Account, owner = c.owner };
        }

        public bool Frozen => company != null && company.frozen;

        /// <summary>Whether this person may use the register.</summary>
        public bool May(long who)
        {
            return company != null ? company.May(who, Rights.Register) : who != 0 && who == owner;
        }
    }
}
