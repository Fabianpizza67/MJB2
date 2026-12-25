using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Homes;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>
    /// Server only: the homes that players rent and buy, from the town or from each other. This file has the list of homes, who lives where, and what
    /// happens every second and every day. The other files: Deals (contracts about homes), Bank (rent, loans, the score), Doors (viewings, roommates,
    /// locks), Pieces and Things (furniture and what is in it), Burglary, Pages and Admin.
    /// </summary>
    public sealed partial class HousingWorld : IHouses
    {
        private readonly LifeWorld life;
        private readonly Dictionary<int, Home> homes = new Dictionary<int, Home>();
        private readonly Dictionary<long, HomePerson> persons = new Dictionary<long, HomePerson>();
        private readonly Random random = new Random();
        private HomeService locks;
        private string settledDay;
        private long nextLog = 1;
        private int slow;

        /// <summary>A home looks different from outside or inside, or is offered or not any more.</summary>
        public event Action<int> HomeChanged;

        /// <summary>The furniture of a home is different.</summary>
        public event Action<int> PiecesChanged;

        /// <summary>The front door of this home is opened for somebody who has no key. It shuts by itself, as always.</summary>
        public event Action<int> DoorOpened;

        private HousingRules Rules => life.config.housing;
        private string Today => DutchTime.Day(life.Now());

        public HousingWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(HousingTables.Homes))
            {
                Home h = new Home
                {
                    number = r.Int(0), owner = r.Long(1), saleCents = r.Long(2), rentCents = r.Long(3), paintOk = r.Bool(4), access = (LandlordAccess)r.Int(5), agent = r.Long(6), floor = r.Int(7),
                    wall = r.Int(8), paper = r.Int(9), lockLevel = Math.Max(1, r.Int(10)), alarm = r.Bool(11), dirt = r.Double(12), since = r.Time(13) ?? DateTime.UtcNow
                };
                homes[h.number] = h;
            }
            foreach (LifeRow r in data.Rows(HousingTables.Lets))
            {
                HomeAt(r.Int(0)).let = new Let
                {
                    tenant = r.Long(1), rent = r.Long(2), deposit = r.Long(3), paintOk = r.Bool(4), access = (LandlordAccess)r.Int(5), contract = r.Long(6), since = r.Time(7) ?? DateTime.UtcNow,
                    paidDay = r.Text(8), owed = r.Long(9), late = r.Int(10), endDay = r.Text(11)
                };
            }
            foreach (LifeRow r in data.Rows(HousingTables.Mates))
            {
                HomeAt(r.Int(0)).mates.Add(r.Long(1));
            }
            foreach (LifeRow r in data.Rows(HousingTables.People))
            {
                persons[r.Long(0)] = new HomePerson { account = r.Long(0), score = r.Int(1), starterUntil = r.Time(2), paused = r.Bool(3), storeOwed = r.Bool(4) };
            }
            foreach (LifeRow r in data.Rows(HousingTables.Income))
            {
                PersonOf(r.Long(0)).income[r.Text(1)] = r.Long(2);
            }
            foreach (LifeRow r in data.Rows(HousingTables.Log))
            {
                nextLog = Math.Max(nextLog, r.Long(0) + 1);
                if (r.Text(3) == "burglary" && r.Time(1).HasValue && (!robbed.TryGetValue(r.Int(2), out DateTime before) || before < r.Time(1).Value))
                {
                    robbed[r.Int(2)] = r.Time(1).Value;
                }
                Remember(new Note { at = r.Time(1) ?? DateTime.UtcNow, number = r.Int(2), kind = r.Text(3), account = r.Long(4), cents = r.Long(5), text = r.Text(6) });
            }
            LoadLoans(data);
            LoadPieces(data);
            LoadDeals(data);
            // Rent and loans go on from the day that was settled last; that day is with every let and loan.
            settledDay = string.Empty;
            AddMenus();
            foreach (Home h in homes.Values)
            {
                HomeLooks.Set(h.number, h.Look);
            }
        }

        /// <summary>The locks and keys. Done when the server starts, and in the tests.</summary>
        public void Connect(HomeService service)
        {
            locks = service;
            locks.Houses = this;
            foreach (Home h in homes.Values)
            {
                // The server stopped between a contract and its new lock.
                SavedApartment door = locks.At(h.number);
                if (!h.Empty && (door == null || door.assignedAt < h.since.AddSeconds(-1)))
                {
                    NewLock(h);
                }
            }
        }

        // ---------------------------------------------------------------- looking up

        public IEnumerable<Home> All => homes.Values;

        /// <summary>The home of a number, made when it was not in the list yet. Null for a number without a home.</summary>
        public Home HomeAt(int number)
        {
            if (homes.TryGetValue(number, out Home home))
            {
                return home;
            }
            if (HomeBook.Of(number) == null)
            {
                // The map lost a house: what is stored for it stays in the database, nobody can use it.
                LifeWorld.Log("WARNING: there is no home " + number + " on the map any more.");
                return new Home { number = number, since = DateTime.UtcNow };
            }
            home = new Home { number = number, since = life.Now() };
            homes.Add(number, home);
            return home;
        }

        /// <summary>The home of a number, or null: also when the number is wrong. Does not add anything.</summary>
        public Home Look(int number)
        {
            return homes.TryGetValue(number, out Home home) ? home : HomeBook.Of(number) != null ? HomeAt(number) : null;
        }

        private static int NumberIn(string arg)
        {
            return int.TryParse(arg.Split('.')[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number) ? number : 0;
        }

        public HomeTypeRules TypeOf(Home h)
        {
            return Rules.Of((int)(h.Spot != null ? h.Spot.type : HomeType.Flat));
        }

        public static string TypeName(HomeType type)
        {
            return type == HomeType.Flat ? "small flat" : type == HomeType.Row ? "row house" : "detached house";
        }

        /// <summary>What a day of rent costs, 0 when it is not for rent.</summary>
        public long RentOf(Home h)
        {
            return h.let != null ? 0 : h.owner == 0 ? TypeOf(h).rent_cents : h.rentCents;
        }

        /// <summary>The price, 0 when it is not for sale. The town does not sell a home over the head of its tenant.</summary>
        public long PriceOf(Home h)
        {
            return h.owner != 0 ? h.saleCents : h.let == null ? TypeOf(h).price_cents : 0;
        }

        public HomePerson PersonOf(long account)
        {
            if (!persons.TryGetValue(account, out HomePerson person))
            {
                person = new HomePerson { account = account, score = Rules.score_start };
                persons.Add(account, person);
            }
            return person;
        }

        public List<Home> OwnedBy(long account)
        {
            List<Home> list = new List<Home>();
            foreach (Home h in homes.Values)
            {
                if (account != 0 && h.owner == account)
                {
                    list.Add(h);
                }
            }
            return list;
        }

        public Home RentedBy(long account)
        {
            foreach (Home h in homes.Values)
            {
                if (h.let != null && h.let.tenant == account)
                {
                    return h;
                }
            }
            return null;
        }

        /// <summary>Every home where somebody lives: rented, own, or with somebody else.</summary>
        public List<Home> HomesOf(long account)
        {
            List<Home> list = new List<Home>();
            foreach (Home h in homes.Values)
            {
                if (h.Lives(account))
                {
                    list.Add(h);
                }
            }
            return list;
        }

        /// <summary>For the clients: these homes, or all that are not simply homes of the town.</summary>
        public HomeStates StatesOf(ICollection<int> numbers, bool first)
        {
            List<Home> list = new List<Home>();
            foreach (Home h in homes.Values)
            {
                if (h.Spot != null && (numbers != null ? numbers.Contains(h.number) : !h.Empty || h.Look.Packed != 0))
                {
                    list.Add(h);
                }
            }
            HomeStates states = new HomeStates(list.Count) { first = first };
            for (int i = 0; i < list.Count; i++)
            {
                states.numbers[i] = list[i].number;
                states.looks[i] = list[i].Look.Packed;
                states.rents[i] = (int)Math.Min(int.MaxValue, RentOf(list[i]));
                states.prices[i] = (int)Math.Min(int.MaxValue, PriceOf(list[i]));
            }
            return states;
        }

        // ---------------------------------------------------------------- for the locks (IHouses)

        public bool LivesElsewhere(long account)
        {
            return MainHome(account) != 0;
        }

        /// <summary>The rented home, else the own one that somebody has the longest, else that of a friend.</summary>
        public int MainHome(long account)
        {
            Home best = null;
            foreach (Home h in homes.Values)
            {
                if (h.Lives(account) && (best == null || Weight(h, account) > Weight(best, account) || Weight(h, account) == Weight(best, account) && h.since < best.since))
                {
                    best = h;
                }
            }
            return best != null ? best.number : 0;
        }

        private static int Weight(Home h, long account)
        {
            return h.let != null && h.let.tenant == account ? 3 : h.Head == account ? 2 : 1;
        }

        public List<long> People(int number)
        {
            List<long> people = new List<long>();
            if (homes.TryGetValue(number, out Home h) && !h.Empty)
            {
                people.Add(h.Head);
                people.AddRange(h.mates);
            }
            return people;
        }

        private void NewLock(Home h)
        {
            locks?.Relock(h.number, People(h.number));
        }

        // ---------------------------------------------------------------- storing

        private void Write(LifeChange change, Home h)
        {
            change.Write(HousingTables.Homes, h.number, h.owner, h.saleCents, h.rentCents, h.paintOk, (int)h.access, h.agent, h.floor, h.wall, h.paper, h.lockLevel, h.alarm,
                Math.Round(h.dirt, 2), h.since);
        }

        private static void WriteLet(LifeChange change, Home h)
        {
            Let l = h.let;
            change.Write(HousingTables.Lets, h.number, l.tenant, l.rent, l.deposit, l.paintOk, (int)l.access, l.contract, l.since, l.paidDay, l.owed, l.late, l.endDay);
        }

        private static void Write(LifeChange change, HomePerson p)
        {
            change.Write(HousingTables.People, p.account, p.score, p.starterUntil, p.paused, p.storeOwed);
        }

        /// <summary>Everybody who has something to do with a home sees it anew, and so does the street.</summary>
        private void Refresh(Home h)
        {
            HomeLooks.Set(h.number, h.Look);
            HomeChanged?.Invoke(h.number);
            life.Notify(h.owner, LifeView.Phone);
            List<long> people = People(h.number);
            for (int i = 0; i < people.Count; i++)
            {
                life.Notify(people[i], LifeView.Phone);
            }
        }

        // ---------------------------------------------------------------- what happened

        private sealed class Note
        {
            public DateTime at;
            public int number;
            public string kind;
            public long account;
            public long cents;
            public string text;
        }

        private const int MostNotes = 12;
        private readonly Dictionary<long, List<Note>> notes = new Dictionary<long, List<Note>>();

        private void Remember(Note n)
        {
            if (!notes.TryGetValue(n.account, out List<Note> list))
            {
                notes[n.account] = list = new List<Note>();
            }
            list.Add(n);
            if (list.Count > MostNotes)
            {
                list.Sort((a, b) => a.at.CompareTo(b.at));
                list.RemoveAt(0);
            }
        }

        /// <summary>A line in the history of somebody (also one who is not here), and in the log of the server.</summary>
        private void Say(LifeChange change, long account, int number, string kind, long cents, string text, bool quiet = false)
        {
            if (account == 0)
            {
                return;
            }
            text = text.Length > 200 ? text.Substring(0, 200) : text;
            Note n = new Note { at = life.Now(), number = number, kind = kind, account = account, cents = cents, text = text };
            change.Write(HousingTables.Log, nextLog++, n.at, number, kind, account, cents, text);
            Remember(n);
            if (!quiet)
            {
                life.TellOwner(account, text);
            }
            LifeWorld.Log("Homes: account " + account + ", home " + number + ", " + kind + ": " + text);
        }

        // ---------------------------------------------------------------- time

        /// <summary>Once a second.</summary>
        public void Second()
        {
            string today = Today;
            if (today != settledDay)
            {
                settledDay = today;
                NewDay(today);
            }
            VisitsSecond();
            BurglarySecond();
            if (++slow >= 5)
            {
                slow = 0;
                CollectDebts();
                DeliveriesSecond();
                StartersBack();
            }
        }

        private void NewDay(string today)
        {
            List<Home> all = new List<Home>(homes.Values);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].let != null)
                {
                    RentDay(all[i], today);
                }
            }
            LoansDay(today);
        }

        // ---------------------------------------------------------------- the starter apartment

        /// <summary>After somebody got or lost a home: the starter apartment is taken back a day later, or handed out again.</summary>
        private void CheckStarter(long account, LifeChange change)
        {
            if (account == 0)
            {
                return;
            }
            HomePerson p = PersonOf(account);
            bool elsewhere = LivesElsewhere(account);
            bool has = locks?.OfOwner(account) != null;
            if (elsewhere && has && p.starterUntil == null)
            {
                p.starterUntil = life.Now().AddHours(Rules.starter_hours);
                Write(change, p);
                Say(change, account, 0, "starter", 0, "You have a new home. The town takes your starter apartment back in " + Hours(Rules.starter_hours) + "; what is in it goes to the storage.");
            }
            else if (!elsewhere && p.starterUntil != null)
            {
                p.starterUntil = null;
                Write(change, p);
            }
        }

        private static string Hours(float hours)
        {
            return hours >= 1.5f ? Math.Round(hours) + " hours" : Math.Max(1, Math.Round(hours * 60f)) + " minutes";
        }

        private void StartersBack()
        {
            List<HomePerson> late = null;
            DateTime now = life.Now();
            foreach (HomePerson p in persons.Values)
            {
                if (p.starterUntil.HasValue && p.starterUntil.Value <= now)
                {
                    (late = late ?? new List<HomePerson>()).Add(p);
                }
            }
            for (int i = 0; late != null && i < late.Count; i++)
            {
                HomePerson p = late[i];
                LifeChange change = new LifeChange();
                p.starterUntil = null;
                SavedApartment starter = LivesElsewhere(p.account) ? locks?.OfOwner(p.account) : null;
                if (starter != null)
                {
                    bool had = StarterToStorage(p, starter.number, change);
                    Say(change, p.account, 0, "starter", 0, "The town took your starter apartment back." + (had ? " What was in it is in the storage of the town." : string.Empty));
                }
                Write(change, p);
                life.Store(change);
                if (starter != null)
                {
                    PutOutside(starter.number);
                    locks.TakeBack(p.account);
                }
            }
        }

        /// <summary>Somebody without any home gets a starter apartment again, at once when they are here and else at the next login.</summary>
        private void BackToStarter(long account)
        {
            if (account != 0 && !LivesElsewhere(account) && life.Online(account))
            {
                SavedApartment home = locks?.OfOwner(account) == null ? locks?.Ensure(account, life.Person(account).username) : null;
                if (home != null)
                {
                    life.TellOwner(account, "The town gave you an apartment: " + HomeService.Address(home.number) + ".");
                }
            }
            locks?.Moved(account);
        }

        private void PutOutside(int number)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                UnityEngine.Vector3? at = life.Where(p.client);
                if (at.HasValue && HomeBook.At(at.Value) == number)
                {
                    StepOut(p.client, number);
                }
            }
        }

        // ---------------------------------------------------------------- money

        private bool Move(string from, string to, long cents, string reason, LifeChange change)
        {
            if (cents <= 0)
            {
                return true;
            }
            if (from != WalletAccounts.External && (from == WalletAccounts.Government || from == CompanyWorld.Escrow))
            {
                CompanyWorld.Ready(from);
            }
            if (to == WalletAccounts.Government || to == CompanyWorld.Escrow)
            {
                CompanyWorld.Ready(to);
            }
            return CompanyWorld.Move(from, MoneyKind.Bank, to, MoneyKind.Bank, cents, reason, change);
        }

        /// <summary>The bank account of somebody, also when they are away; the town for account 0.</summary>
        private string AccountOf(long account)
        {
            return account == 0 ? WalletAccounts.Government : life.OpenAccount(account);
        }

        private long BankOf(long account)
        {
            return Wallets.Service.GetBank(AccountOf(account));
        }
    }
}
