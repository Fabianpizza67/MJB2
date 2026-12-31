using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>What a kind of company can do next to selling from shelves. New kinds choose from these; new abilities go at the end.</summary>
    [System.Flags]
    public enum Ability
    {
        None = 0,

        /// <summary>Rents fields, ploughs, sows, harvests and keeps animals.</summary>
        Farms = 1,

        /// <summary>Has a kitchen: worktop, oven, stove, fridge.</summary>
        Cooks = 2,

        /// <summary>Has tables where waiters bring plates.</summary>
        Serves = 4,

        /// <summary>Brings goods for other companies, for its own price.</summary>
        Delivers = 8,

        /// <summary>Makes furniture at a workbench and shows it on platforms.</summary>
        Builds = 16,

        /// <summary>Repairs and tunes cars, and fetches cars that cannot drive.</summary>
        Repairs = 32,

        /// <summary>Buys cars at the harbour and from people, shows them and sells them.</summary>
        SellsCars = 64,

        /// <summary>Sells clothes from racks, with mannequins and fitting rooms. The only kind that the harbour brings clothes for.</summary>
        Dresses = 128,

        /// <summary>Sells food and what is needed for cooking. The only kind that the harbour brings special ingredients for.</summary>
        Grocer = 256,

        /// <summary>Customers pay a cashier or at a self-checkout, not at a register where nobody stands.</summary>
        Counter = Dresses | Grocer
    }

    /// <summary>A role that a new company starts with.</summary>
    public readonly struct FirstRole
    {
        public readonly string name;
        public readonly int rights;

        /// <summary>In percent of the usual pay in life.config.json.</summary>
        public readonly int pay;

        public FirstRole(string name, int rights, int pay)
        {
            this.name = name;
            this.rights = rights;
            this.pay = pay;
        }
    }

    public sealed class CompanyType
    {
        /// <summary>Stored: never change it.</summary>
        public string id;
        public string name;
        public string about;
        public Ability can;

        /// <summary>The first one is for newcomers.</summary>
        public FirstRole[] roles;
    }

    /// <summary>
    /// The kinds of companies. To add one: one entry here with what it can do. Everything else asks <see cref="Company.Can"/>, so a new kind that mixes these
    /// abilities (a farm shop with a kitchen) needs no other code.
    /// </summary>
    public static class CompanyTypes
    {
        public const string Shop = "shop";
        public const string Farm = "farm";
        public const string Bakery = "bakery";
        public const string Restaurant = "restaurant";
        public const string Delivery = "delivery";
        public const string Furniture = "furniture";
        public const string Garage = "garage";
        public const string Dealer = "dealer";
        public const string Clothing = "clothing";
        public const string Grocery = "grocery";

        public static readonly CompanyType[] All =
        {
            new CompanyType
            {
                id = Shop, name = "Shop", about = "Sells goods from shelves. Buy them from other companies or at the harbour.",
                roles = new[] { new FirstRole("Shop assistant", Rights.Restock | Rights.Register, 100), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Farm, name = "Farm", about = "Rents fields in the polder from the town: wheat, vegetables, fruit trees, cows and chickens. A shop, an office or a warehouse can be its store.", can = Ability.Farms,
                roles = new[] { new FirstRole("Farm hand", Rights.Farm | Rights.Restock | Rights.Drive, 100), new FirstRole("Shop assistant", Rights.Restock | Rights.Register, 100), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Bakery, name = "Bakery", about = "Bakes bread and cakes on a worktop and in an oven, and sells them at the counter, on the market or by phone.", can = Ability.Cooks,
                roles = new[] { new FirstRole("Baker", Rights.Cook | Rights.Restock, 100), new FirstRole("Shop assistant", Rights.Restock | Rights.Register, 100), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Restaurant, name = "Restaurant", about = "Cooks meals and has waiters who bring the plates to the tables. It can also sell at the counter, on the market or by phone.",
                can = Ability.Cooks | Ability.Serves,
                roles = new[] { new FirstRole("Waiter", Rights.Register | Rights.Restock, 100), new FirstRole("Cook", Rights.Cook | Rights.Restock, 110), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Delivery, name = "Delivery company", about = "Brings crates from one company to another with vans and trucks, for a price it sets itself.", can = Ability.Delivers,
                roles = new[] { new FirstRole("Driver", Rights.Drive | Rights.Restock, 100), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Furniture, name = "Furniture company", about = "Makes furniture from wood and metal at a workbench, and sells it from a showroom and on order. People take it home as a flat-pack box, or have it brought.",
                can = Ability.Builds,
                roles = new[] { new FirstRole("Furniture maker", Rights.Build | Rights.Restock, 110), new FirstRole("Shop assistant", Rights.Restock | Rights.Register, 100), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Garage, name = "Garage", about = "Repairs cars by hand, gives them another colour and tunes them: spoilers, engines, exhausts, windows and interiors. The parts come from the harbour. Fetches cars that cannot drive.",
                can = Ability.Repairs,
                roles = new[] { new FirstRole("Mechanic", Rights.Repair | Rights.Restock | Rights.Drive, 110), new FirstRole("Shop assistant", Rights.Restock | Rights.Register, 100), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Dealer, name = "Car dealer", about = "Buys new cars at the harbour and used ones from people, shows them outside the building and sells them for its own price.", can = Ability.SellsCars,
                roles = new[] { new FirstRole("Salesperson", Rights.SellCars | Rights.Register, 110), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Clothing, name = "Clothing shop", about = "Sells clothes: nobody else does. They come from the harbour in the colours you choose. Hang them on racks, dress mannequins and put a fitting room in the shop. Needs a cashier or a self-checkout.",
                can = Ability.Dresses,
                roles = new[] { new FirstRole("Shop assistant", Rights.Restock | Rights.Register, 100), new FirstRole("Buyer", Rights.Order | Rights.Restock | Rights.Prices, 120), new FirstRole("Manager", Rights.Manage, 150) }
            },
            new CompanyType
            {
                id = Grocery, name = "Grocery shop", about = "Sells food and everything for the kitchen. Only this kind of shop gets rice, pasta, spices, chocolate, truffles and more from the harbour. Order fresh produce from farms: it makes better dishes. Needs a cashier or a self-checkout.",
                can = Ability.Grocer,
                roles = new[] { new FirstRole("Shop assistant", Rights.Restock | Rights.Register, 100), new FirstRole("Buyer", Rights.Order | Rights.Restock | Rights.Prices, 120), new FirstRole("Manager", Rights.Manage, 150) }
            }
        };

        /// <summary>A kind that this server does not know (from a newer one) is treated as a shop.</summary>
        public static CompanyType Find(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].id == id)
                {
                    return All[i];
                }
            }
            return All[0];
        }

        public static bool Exists(string id)
        {
            return Find(id).id == id;
        }
    }

    /// <summary>What somebody may do in the company they work for. The owner may do everything. The numbers are stored.</summary>
    public static class Rights
    {
        public const int Restock = 1;
        public const int Prices = 2;

        /// <summary>Open and close the shop at the register.</summary>
        public const int Register = 4;

        /// <summary>Everything but the money: all other boxes, fittings and the building.</summary>
        public const int Manage = 8;
        public const int Order = 16;
        public const int Cook = 32;
        public const int Farm = 64;
        public const int Drive = 128;
        public const int Hire = 256;

        /// <summary>Sees the account and can take money out of it. Not part of <see cref="Manage"/>.</summary>
        public const int Money = 512;
        public const int Build = 1024;
        public const int Repair = 2048;
        public const int SellCars = 4096;

        /// <summary>Boxes that only the owner ticks: with them somebody could give themselves more.</summary>
        public const int OwnerOnly = Manage | Hire | Money;

        /// <summary>Whoever has one of these has something to do in the Company app.</summary>
        public const int Office = Manage | Hire | Money | Order | Prices;

        /// <summary>Who may buy, rent and sell vehicles for the company.</summary>
        public const int Spend = Manage | Money;

        public readonly struct Box
        {
            public readonly int right;
            public readonly string name;
            public readonly string about;

            public Box(int right, string name, string about)
            {
                this.right = right;
                this.name = name;
                this.about = about;
            }
        }

        /// <summary>The tick boxes of a role, in the order of the page.</summary>
        public static readonly Box[] Boxes =
        {
            new Box(Register, "Till", "help customers, open and close"), new Box(Order, "Ordering", "buy goods for the company"), new Box(Restock, "Stock", "fill shelves, crates and the fridge"),
            new Box(Prices, "Prices", "change what things cost"), new Box(Cook, "Cooking", "bake, cook and clean"), new Box(Build, "Workshop", "make furniture at the workbench"), new Box(Repair, "Garage", "repair and tune cars"),
            new Box(SellCars, "Car sales", "show, sell and buy cars"), new Box(Farm, "Farming", "fields and animals"),
            new Box(Drive, "Driving", "drive the cars of the company, carry deliveries"), new Box(Hire, "Hiring", "hire, fire and give roles"),
            new Box(Money, "Money", "see the account and take money out"), new Box(Manage, "Manager", "everything except the money")
        };

        public static bool IsBox(int right)
        {
            for (int i = 0; i < Boxes.Length; i++)
            {
                if (Boxes[i].right == right)
                {
                    return true;
                }
            }
            return false;
        }

        public static string Text(int rights)
        {
            string text = string.Empty;
            for (int i = 0; i < Boxes.Length; i++)
            {
                if ((rights & Boxes[i].right) != 0)
                {
                    text += (text.Length > 0 ? ", " : string.Empty) + Boxes[i].name.ToLowerInvariant();
                }
            }
            return text.Length > 0 ? text : "nothing special";
        }
    }
}
