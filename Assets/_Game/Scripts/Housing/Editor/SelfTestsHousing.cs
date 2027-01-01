using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Homes;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Papers;
using CityGame.Papers.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Homes: renting, buying, loans, debts, losing a home, the storage, roommates and a restart. The other file has living and burglary.</summary>
    public static partial class SelfTestsHousing
    {
        internal const ulong Ann = LifeRig.Ann;
        internal const ulong Bob = LifeRig.Bob;
        internal const ulong Cor = LifeRig.Cor;

        internal static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "housing: " + what);
        }

        private static void SignOfEveryHome()
        {
            Scene.HomeSigns.Clear();
            Scene.HomeSigns.SetTown(new[] { 1, 2, 3, 4 }, new[] { 10, 20, 30, 40 });
            int right = 0;
            foreach (HomeSpot spot in HomeBook.All)
            {
                right += Scene.HomeSigns.AskedFor(spot.number) == new Vector2Int((int)spot.type + 1, ((int)spot.type + 1) * 10) ? 1 : 0;
            }
            Scene.HomeSigns.Clear();
            SelfTests.Check(right == HomeBook.All.Count && right > 0, "homes: every kind of home has its price on the sign (" + right + ")");
        }

        public static void Run()
        {
            IWalletService before = Wallets.Current;
            try
            {
                SignOfEveryHome();
                RentFromTown();
                RentDays();
                Evicted();
                Buying();
                Loans();
                Seized();
                BetweenPlayers();
                DoubleSale();
                Mates();
                Starter();
                Viewings();
                Admins();
                Restart();
                Living();
                FurnitureTrade();
            }
            finally
            {
                Wallets.SetService(before);
                HomeLooks.Clear();
            }
        }

        // ---------------------------------------------------------------- help

        internal sealed class Rig
        {
            public LifeRig rig;
            public HomeService homes;
            public TestWalletService wallet;
            public HousingWorld World => rig.life.Housing;
            public long Bank(ulong who) => wallet.GetBank(rig.life.WalletOf(who));
        }

        internal static Rig Make(long bank, LifeData data = null, Rig old = null)
        {
            HomeLooks.Clear();
            Rig r = new Rig { wallet = old != null ? old.wallet : new TestWalletService() };
            Wallets.SetService(r.wallet);
            r.rig = new LifeRig(null, data);
            r.rig.life.WalletOf = id => WalletAccounts.ForAccount(r.rig.owners[id]);
            r.rig.life.OpenWallet = (account, cash, money) => r.wallet.Open(account, cash, money);
            r.wallet.Open(WalletAccounts.ForAccount(1), 0, bank);
            r.wallet.Open(WalletAccounts.ForAccount(2), 0, bank);
            r.wallet.Open(WalletAccounts.ForAccount(3), 0, bank);
            r.homes = old != null ? old.homes : new HomeService(null, null, new CharacterSettings(), new List<int> { 101, 102, 103 });
            r.homes.OwnerOf = id => r.rig.owners[id];
            r.homes.CanReach = (id, kind) => r.rig.desk == kind;
            r.homes.InFrontOf = id => r.rig.inFront;
            r.homes.Tell = (id, text) => { };
            r.homes.InsideOf = id => 0;
            r.homes.AtDoor = (id, number) => true;
            r.World.Connect(r.homes);
            r.wallet.Moved += r.World.OnMoney;
            if (old == null)
            {
                r.homes.Ensure(1, "Ann");
                r.homes.Ensure(2, "Bob");
                r.homes.Ensure(3, "Cor");
            }
            else
            {
                r.rig.now = old.rig.now;
            }
            r.rig.Join(Ann, Bob, Cor);
            r.rig.Pass(1f);
            return r;
        }

        internal static int First(HomeType type)
        {
            foreach (HomeSpot spot in HomeBook.All)
            {
                if (spot.type == type)
                {
                    return spot.number;
                }
            }
            return 0;
        }

        internal static Contract Waiting(Rig r)
        {
            foreach (Contract c in r.rig.life.Papers.All)
            {
                if (c.state == ContractState.Open)
                {
                    return c;
                }
            }
            return null;
        }

        internal static string Sign(Rig r, ulong who, Contract c)
        {
            r.rig.clock += 5d;
            return r.rig.life.Papers.Do(who, PaperAsk.Sign, new PaperRequest { id = c.id, version = c.version, strokes = SelfTestsPapers.Scribble((int)who) });
        }

        internal static void NextDay(Rig r)
        {
            r.rig.now = r.rig.now.AddDays(1);
            r.rig.Pass(1f);
        }

        /// <summary>Rents or buys a home of the town. What it said, null when it went well.</summary>
        internal static string Take(Rig r, ulong who, int number, string button)
        {
            string answer = r.rig.Choose(who, "home:" + number, button);
            Contract c = Waiting(r);
            return c == null ? answer ?? "no paper" : Sign(r, who, c);
        }

        internal static bool Key(Rig r, ulong who, int number)
        {
            return r.homes.HasKey(r.rig.owners[who], number);
        }

        // ---------------------------------------------------------------- the town

        private static void RentFromTown()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            HousingRules rules = r.rig.life.config.housing;
            Check(r.World.Offered(flat, true) == rules.flat.rent_cents && r.World.Offered(flat, false) == rules.flat.price_cents, "the town offers every flat");
            Check(r.homes.WhyShut(Ann, flat) != null, "a home of nobody is locked");
            Check(Take(r, Ann, flat, "Rent this home") == null, "Ann rents a flat of the town");
            Home h = r.World.Look(flat);
            long first = rules.flat.rent_cents * (rules.deposit_days + 1L);
            Check(h.let != null && h.let.tenant == 1 && r.Bank(Ann) == 100000 - first, "she paid the deposit and the first day: " + r.Bank(Ann));
            Check(r.wallet.GetBank(Companies.CompanyWorld.Escrow) == h.let.deposit, "the town holds the deposit");
            Check(Key(r, Ann, flat) && !Key(r, Bob, flat) && r.homes.WhyShut(Ann, flat) == null && r.homes.WhyShut(Bob, flat) != null, "only she has a key");
            Check(HomeLooks.Of(flat).lived && r.World.Offered(flat, true) == 0, "it is lived in, and not offered any more");
            Check(r.rig.Count(Ann, PaperWorld.Item) == 1, "she has the paper");
            Check(Take(r, Bob, flat, "Rent this home") == "no row with Rent this home", "nobody else can rent it");
            Check(Take(r, Ann, First(HomeType.Row), "Rent this home") != null, "nobody rents two homes");
            Check(r.rig.Choose(Ann, "homemine:" + flat, "Stop renting") != null && h.let == null && r.Bank(Ann) == 100000 - rules.flat.rent_cents, "she leaves and gets the whole deposit: " + r.Bank(Ann));
            Check(!Key(r, Ann, flat) && r.homes.WhyShut(Ann, flat) != null && r.wallet.GetBank(Companies.CompanyWorld.Escrow) == 0, "her key fits no more");
            Rig poor = Make(1000);
            Check(Take(poor, Ann, flat, "Rent this home") != null && poor.World.Look(flat).let == null && poor.Bank(Ann) == 1000, "without money there is no paper");
        }

        private static void RentDays()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            HousingRules rules = r.rig.life.config.housing;
            Take(r, Ann, flat, "Rent this home");
            long before = r.Bank(Ann);
            NextDay(r);
            Check(r.Bank(Ann) == before - rules.flat.rent_cents, "a night costs the rent");
            r.rig.Pass(20f);
            Check(r.Bank(Ann) == before - rules.flat.rent_cents, "only once");
            r.rig.now = r.rig.now.AddDays(3);
            r.rig.Pass(2f);
            Check(r.Bank(Ann) == before - 4 * rules.flat.rent_cents, "days that the server was off are asked later");
            r.rig.life.Leave(Ann);
            NextDay(r);
            Check(r.wallet.GetBank(WalletAccounts.ForAccount(1)) == before - 5 * rules.flat.rent_cents, "also while she is away");
            Check(r.World.PersonOf(1).score > rules.score_start, "paying on time is good for the score");
            r.World.Admin("test", "pausecosts", new List<string> { "Ann" });
            NextDay(r);
            NextDay(r);
            Check(r.wallet.GetBank(WalletAccounts.ForAccount(1)) == before - 5 * rules.flat.rent_cents, "nothing while it is paused");
            r.World.Admin("test", "resumecosts", new List<string> { "Ann" });
            r.rig.Pass(5f);
            Check(r.wallet.GetBank(WalletAccounts.ForAccount(1)) == before - 5 * rules.flat.rent_cents, "the days of the pause are free");
            NextDay(r);
            Check(r.wallet.GetBank(WalletAccounts.ForAccount(1)) == before - 6 * rules.flat.rent_cents, "then it goes on");
        }

        private static void Evicted()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            HousingRules rules = r.rig.life.config.housing;
            Take(r, Ann, flat, "Rent this home");
            LifeChange change = new LifeChange();
            HomePiece closet = r.World.TestPiece(1, flat, "f_wardrobe", change);
            closet.things[0] = new Companies.StockPlace { item = "apple", amount = 5, mark = 999999 };
            r.wallet.TryTransfer(WalletAccounts.ForAccount(1), MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, r.Bank(Ann), "spent");
            NextDay(r);
            Check(r.World.DebtOf(1) == rules.flat.rent_cents && r.World.Look(flat).let != null, "one night is owed");
            r.wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, WalletAccounts.ForAccount(1), MoneyKind.Bank, 200, "a little");
            r.rig.Pass(6f);
            Check(r.World.DebtOf(1) == rules.flat.rent_cents - 200 && r.Bank(Ann) == 0, "what comes in is taken");
            r.wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, WalletAccounts.ForAccount(1), MoneyKind.Bank, 1000, "more");
            r.rig.Pass(6f);
            Check(r.World.DebtOf(1) == 0 && r.Bank(Ann) == 1000 - (rules.flat.rent_cents - 200), "until it is paid");
            r.wallet.TryTransfer(WalletAccounts.ForAccount(1), MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, r.Bank(Ann), "spent");
            NextDay(r);
            NextDay(r);
            Check(r.World.Look(flat).let != null, "after one day unpaid she still lives there");
            NextDay(r);
            Check(r.World.Look(flat).let == null && !Key(r, Ann, flat), "after two days she is out");
            Crate crate = Only(r, 1, "f_wardrobe");
            Check(closet.number == HousingWorld.Packed && closet.things[0].amount == 5 && crate != null && crate.piece == closet.id && crate.Outside && !crate.since.HasValue, "her closet with the apples stands in a crate outside");
            r.rig.places[Ann] = crate.at;
            r.rig.places[Bob] = crate.at;
            Check(r.rig.Choose(Ann, "crate:" + crate.id, "Take out: 5").StartsWith("You took") && r.rig.Count(Ann, "apple") == 5 && !closet.HasThings && r.rig.life.Freight.Find(crate.id) == crate, "she can take the apples out of it where it stands");
            Check(r.World.PersonOf(1).score < rules.score_start, "the score went down");
            Check(r.Bank(Ann) > 0, "what is left of the deposit is hers: " + r.Bank(Ann));
            Check(r.homes.OfOwner(1) != null, "she still has, or got back, a starter apartment");
        }

        // ---------------------------------------------------------------- buying and loans

        private static void Buying()
        {
            Rig r = Make(400000);
            int row = First(HomeType.Row);
            HousingRules rules = r.rig.life.config.housing;
            Check(Take(r, Ann, row, "Buy it for") == null && r.World.Look(row).owner == 1 && r.Bank(Ann) == 400000 - rules.row_house.price_cents, "Ann buys a row house");
            Check(Key(r, Ann, row) && r.World.DebtOf(1) == 0, "with a key and no debt");
            NextDay(r);
            Check(r.Bank(Ann) == 400000 - rules.row_house.price_cents, "an owner pays no rent");
            Check(r.rig.Choose(Ann, "homemine:" + row, "Sell it to the town") == "Sold to the town." && r.World.Look(row).owner == 0
                && r.Bank(Ann) == 400000 - rules.row_house.price_cents + r.World.TownPays(r.World.Look(row)), "and sells it to the town for less");
        }

        private static void Loans()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            HousingRules rules = r.rig.life.config.housing;
            long limit = r.World.LimitOf(1);
            Check(limit == rules.loan_base_cents, "somebody new can borrow for a flat: " + limit);
            Check(Take(r, Ann, flat, "Buy it with a loan") == null, "Ann buys a flat with a loan");
            long down = rules.flat.price_cents / 10;
            Check(r.Bank(Ann) == 100000 - down && r.World.Look(flat).owner == 1, "ten percent down: " + r.Bank(Ann));
            Check(r.World.LimitOf(1) < limit, "she can borrow less now");
            long before = r.Bank(Ann);
            NextDay(r);
            long day = before - r.Bank(Ann);
            long all = (long)Math.Round((rules.flat.price_cents - down) * 1.05);
            Check(day == (all + rules.loan_days - 1) / rules.loan_days, "a small payment every night: " + day);
            Check(r.rig.Choose(Ann, "homebank", "Pay this amount", "-20") == "Type an amount, like 25.", "no negative amounts");
            Check(r.rig.Choose(Ann, "homebank", "Pay this amount", "100").StartsWith("Paid.", StringComparison.Ordinal) && r.Bank(Ann) == before - day - 10000, "she pays more");
            Check(r.rig.Choose(Ann, "homemine:" + flat, "Sell it to the town").StartsWith("The loan is higher", StringComparison.Ordinal), "a home with a bigger loan is not for the town");
            r.wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, WalletAccounts.ForAccount(1), MoneyKind.Bank, 7000, "Pay from Test");
            Check(r.World.IncomeOf(1) == 1000, "pay counts as income");
            r.wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, WalletAccounts.ForAccount(1), MoneyKind.Bank, 7000, "a gift");
            Check(r.World.IncomeOf(1) == 1000, "a gift does not");
        }

        private static void Seized()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            HousingRules rules = r.rig.life.config.housing;
            Take(r, Ann, flat, "Buy it with a loan");
            r.wallet.TryTransfer(WalletAccounts.ForAccount(1), MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, r.Bank(Ann), "spent");
            LifeChange change = new LifeChange();
            HomePiece bed = r.World.TestPiece(1, flat, "f_bed", change);
            NextDay(r);
            NextDay(r);
            Check(r.World.Look(flat).owner == 1, "one day late is not lost");
            NextDay(r);
            Check(r.World.Look(flat).owner == 0 && Only(r, 1, "f_bed") != null && r.World.Piece(bed.id) == null && r.World.LimitOf(1) < rules.loan_base_cents, "two days late: the town has the flat, she has the bed");
            Check(!Key(r, Ann, flat) && r.World.Offered(flat, true) > 0, "it is offered again");
            r.wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, WalletAccounts.ForAccount(1), MoneyKind.Bank, 50000, "luck");
            int other = First(HomeType.Row);
            Check(Take(r, Ann, other, "Rent this home") == null, "she rents another home");
            Crate crate = Only(r, 1, "f_bed");
            Check(r.rig.Read(Ann, "homes").Contains("Crates of yours outside: 1"), "her phone says where her bed is");
            r.rig.places[Ann] = crate.at;
            Check(r.rig.Choose(Ann, "crate:" + crate.id, "Pick it up").Length > 0 && r.rig.life.Freight.CarriedBy(1) == crate, "she carries it off, for nothing");
            GoIn(r, Ann, other);
            Home home = r.World.Look(other);
            HomeFloor.Find(home.Spot, home.pieces, FurnitureBook.Of("f_bed"), 0, out float x, out float z);
            string no = r.World.Place(Ann, -crate.id, x, z, 0);
            Check(no == null && home.pieces.Count == 1 && home.pieces[0].item == "f_bed" && home.pieces[0].owner == 1 && r.rig.life.Freight.CarriedBy(1) == null && r.rig.life.Freight.CountOf(1) == 0, "and puts it in the new home: " + no);
            Check(r.World.Place(Ann, -crate.id, x, z, 0) != null && home.pieces.Count == 1, "only once");
        }

        // ---------------------------------------------------------------- between players

        private static void BetweenPlayers()
        {
            Rig r = Make(500000);
            int row = First(HomeType.Row);
            HousingRules rules = r.rig.life.config.housing;
            Take(r, Ann, row, "Buy it for");
            Check(r.rig.Choose(Ann, "homeoffer:" + row, "Offer it for rent", "-5").StartsWith("Type an amount", StringComparison.Ordinal), "no negative rent");
            r.rig.Choose(Ann, "homeoffer:" + row, "Offer it for rent", "12,50");
            Check(r.World.Offered(row, true) == 1250, "Ann offers it for 12.50 a day");
            Check(r.rig.Choose(Ann, "home:" + row, "Rent this home").StartsWith("no row", StringComparison.Ordinal), "not to herself");
            r.rig.Choose(Bob, "home:" + row, "Rent this home");
            Contract c = Waiting(r);
            Check(c != null && c.signers.Count == 2 && Sign(r, Bob, c) != null && r.World.Look(row).let == null, "with only his name nothing happens");
            long ann = r.Bank(Ann);
            long bob = r.Bank(Bob);
            Check(Sign(r, Ann, c) == null && r.World.Look(row).let != null && r.Bank(Ann) == ann + 1250 && r.Bank(Bob) == bob - 8 * 1250, "both signed: rent and deposit");
            Check(Key(r, Bob, row) && !Key(r, Ann, row), "the landlord has no key");
            Check(r.homes.WhyShut(Ann, row) != null, "and does not come in");
            r.rig.Choose(Ann, "homemine:" + row, "Visit your tenant");
            Check(r.homes.WhyShut(Ann, row) != null, "a visit is announced first");
            r.rig.Pass(rules.visit_after_minutes * 60f + 5f, 30f);
            Check(r.homes.WhyShut(Ann, row) == null, "then the door opens");
            NextDay(r);
            Check(r.Bank(Ann) == ann + 2 * 1250, "the rent comes every night");
            Check(r.rig.Choose(Bob, "home:" + row, "Buy").StartsWith("no row", StringComparison.Ordinal), "it is not for sale");
            r.rig.Choose(Ann, "homeoffer:" + row, "Offer it for sale", "3000");
            ann = r.Bank(Ann);
            r.rig.Choose(Cor, "home:" + row, "Buy it for");
            c = Waiting(r);
            Sign(r, Cor, c);
            Check(Sign(r, Ann, c) == null && r.World.Look(row).owner == 3 && r.World.Look(row).let.tenant == 2 && r.Bank(Ann) == ann + 300000 - 15000, "Cor buys it with the tenant in it, 5% for the town");
            Check(Key(r, Bob, row), "Bob keeps his key");
            long cor = r.Bank(Cor);
            NextDay(r);
            Check(r.Bank(Cor) == cor + 1250, "Cor gets the rent now");
            r.rig.Choose(Cor, "homemine:" + row, "End the rent");
            Check(r.World.Look(row).let.endDay.Length > 0, "the landlord ends it");
            for (int i = 0; i <= rules.notice_days; i++)
            {
                NextDay(r);
            }
            Check(r.World.Look(row).let == null && r.World.Look(row).owner == 3 && Key(r, Cor, row) && !Key(r, Bob, row), "after the notice Bob is out and the owner has the key");
        }

        private static void DoubleSale()
        {
            Rig r = Make(500000);
            int row = First(HomeType.Row);
            Take(r, Ann, row, "Buy it for");
            r.rig.Choose(Ann, "homeoffer:" + row, "Offer it for sale", "1000");
            r.rig.Choose(Bob, "home:" + row, "Buy it for");
            Contract forBob = Waiting(r);
            Sign(r, Bob, forBob);
            r.rig.Choose(Cor, "home:" + row, "Buy it for");
            Contract forCor = null;
            foreach (Contract c in r.rig.life.Papers.All)
            {
                forCor = c.state == ContractState.Open && c != forBob ? c : forCor;
            }
            Sign(r, Cor, forCor);
            long bob = r.Bank(Bob);
            long cor = r.Bank(Cor);
            Check(Sign(r, Ann, forBob) == null && r.World.Look(row).owner == 2 && r.Bank(Bob) == bob - 100000, "sold to Bob");
            Check(Sign(r, Ann, forCor) != null && r.World.Look(row).owner == 2 && r.Bank(Cor) == cor, "and not to Cor too");
            Check(r.rig.life.Papers.Find(forCor.id) == null, "that paper is gone");
            Check(r.rig.Choose(Ann, "homemine:" + row, "Sell it to the town").StartsWith("That is not your home", StringComparison.Ordinal), "Ann has nothing to sell any more");
        }

        // ---------------------------------------------------------------- living together, the starter apartment

        private static void Mates()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            HousingRules rules = r.rig.life.config.housing;
            Take(r, Ann, flat, "Rent this home");
            r.rig.inFront = Bob;
            r.rig.Choose(Ann, "homemine:" + flat, "Ask the person in front");
            Check(r.rig.Choose(Bob, "homes", "Yes, live there") == string.Empty && r.World.Look(flat).mates.Contains(2) && Key(r, Bob, flat), "Bob comes to live there, with a key");
            long ann = r.Bank(Ann);
            long bob = r.Bank(Bob);
            NextDay(r);
            Check(r.Bank(Ann) == ann - rules.flat.rent_cents / 2 && r.Bank(Bob) == bob - rules.flat.rent_cents / 2, "they share the rent");
            LifeChange change = new LifeChange();
            HomePiece closet = r.World.TestPiece(1, flat, "f_dresser", change);
            closet.state = PieceState.Placed;
            closet.x = HomeBook.Of(flat).inside.center.x;
            closet.z = HomeBook.Of(flat).inside.center.z;
            r.rig.places[Ann] = r.rig.places[Bob] = HousingWorld.PlaceOf(closet);
            r.rig.Give(Bob, "apple", 3);
            Check(r.rig.Choose(Bob, "piece:" + closet.id, "Only I") == "Only you can open it now.", "Bob takes the empty closet for himself");
            Check(r.rig.Choose(Bob, "piece:" + closet.id, "Put in").StartsWith("You put", StringComparison.Ordinal) && r.rig.Count(Bob, "apple") == 0 && closet.things[0].amount == 3, "his apples lie in it");
            Check(r.rig.Read(Ann, "piece:" + closet.id).StartsWith("(closed)", StringComparison.Ordinal), "Ann cannot open it");
            Check(r.rig.Read(Cor, "piece:" + closet.id).StartsWith("(closed)", StringComparison.Ordinal), "and Cor is not even there");
            r.rig.Choose(Ann, "homemine:" + flat, "Send Bob");
            Check(!r.World.Look(flat).mates.Contains(2) && !Key(r, Bob, flat) && closet.only == 0 && !closet.HasThings, "Ann sends him away");
            Crate box = Only(r, 2, FurnitureBook.MovingBox);
            Check(box != null && box.Outside && r.World.Piece(box.piece).things[0].amount == 3, "his apples wait in a moving box outside");
            r.rig.places[Bob] = box.at;
            r.rig.places[Cor] = box.at;
            Check(!r.rig.Read(Cor, "crate:" + box.id).Contains("Take out"), "nobody else can look in it");
            r.rig.Choose(Bob, "crate:" + box.id, "Pick it up");
            Check(r.rig.Choose(Bob, "freight", "Take out: 3").StartsWith("You took") && r.rig.Count(Bob, "apple") == 3 && r.rig.life.Freight.CarriedBy(2) == null && r.World.Piece(box.piece) == null, "he takes them out, and the empty box is gone");
        }

        /// <summary>The one crate of a person with this in it. Null when there are none or more.</summary>
        private static Crate Only(Rig r, long owner, string item)
        {
            Crate one = null;
            int n = 0;
            foreach (Crate c in r.rig.life.Freight.Crates)
            {
                if (FreightWorld.OwnerOf(c) == owner && c.item == item)
                {
                    one = c;
                    n++;
                }
            }
            return n == 1 ? one : null;
        }

        private static void Starter()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            HousingRules rules = r.rig.life.config.housing;
            LifeChange change = new LifeChange();
            HomePiece box = r.World.StarterBox(1);
            Check(box != null && box.number == r.homes.OfOwner(1).number && r.World.StarterBox(1) == box, "a box for things in the starter apartment");
            box.things[0] = new Companies.StockPlace { item = "water", amount = 2 };
            Take(r, Ann, flat, "Rent this home");
            r.rig.Pass(10f);
            Check(r.homes.OfOwner(1) != null, "it is still hers");
            r.rig.now = r.rig.now.AddHours(rules.starter_hours + 0.1);
            r.rig.Pass(6f);
            Check(r.homes.OfOwner(1) == null && box.number == HousingWorld.Packed && box.things[0].amount == 2 && Only(r, 1, FurnitureBook.MovingBox).Outside, "after a day it is taken back, and the water stands at her new door");
            Check(r.homes.Ensure(1, "Ann") == null, "the next login gives no new one");
            Check(r.homes.HomeOf(1) == flat, "she wakes up in the new home");
            r.rig.Choose(Ann, "homemine:" + flat, "Stop renting");
            Check(r.homes.OfOwner(1) != null, "without a home she gets a starter apartment again");
            Check(r.World.StarterBox(1) != box && !r.World.StarterBox(1).HasThings && r.World.Piece(box.id).things[0].amount == 2, "with an empty box: her water still stands outside");
        }

        private static void Viewings()
        {
            Rig r = Make(500000);
            int row = First(HomeType.Row);
            r.rig.places[Bob] = Vector3.zero;
            Check(r.rig.Choose(Bob, "home:" + row, "Look inside").StartsWith("Walk to the front door", StringComparison.Ordinal), "a viewing is at the door");
            Vector3 door = HousingWorld.Outside(row, out _);
            Check(HomeBook.At(door) == 0, "outside is outside");
            r.rig.places[Bob] = door;
            int opened = 0;
            r.World.DoorOpened += n => opened = n;
            r.rig.Choose(Bob, "home:" + row, "Look inside");
            Check(opened == row, "the door goes open for a viewing");
            Check(r.homes.WhyShut(Bob, row) == null && r.homes.WhyShut(Cor, row) != null, "the agent of the town lets him in");
            HomeBook.ArrivalSpot(row, out Vector3 hall, out _);
            Check(HomeBook.At(hall) == row, "inside is inside");
            r.rig.places[Bob] = hall;
            r.rig.Pass(r.rig.life.config.housing.viewing_minutes * 60f + 5f, 5f);
            Check(HomeBook.At(r.rig.places[Bob]) == 0 && r.homes.WhyShut(Bob, row) != null, "after the viewing he is outside");
            Take(r, Ann, row, "Buy it for");
            r.rig.Choose(Ann, "homeoffer:" + row, "Offer it for sale", "4000");
            r.rig.inFront = Cor;
            r.rig.Choose(Ann, "homeoffer:" + row, "Make the person in front");
            r.rig.places[Bob] = door;
            r.rig.Choose(Bob, "home:" + row, "Look inside");
            Check(r.homes.WhyShut(Bob, row) != null, "the owner or agent has to say yes");
            Check(r.rig.Choose(Cor, "homes", "Let Bob").Contains("can go in") && r.homes.WhyShut(Bob, row) == null, "the agent lets him in");
        }

        private static void Admins()
        {
            Rig r = Make(500000);
            int row = First(HomeType.Row);
            Take(r, Ann, row, "Buy it for");
            Check(r.World.Admin("test", "homes", new List<string>()).Contains("Ann"), "the list has the home of Ann");
            Check(r.World.Admin("test", "homeinfo", new List<string> { row.ToString() }).Contains("Owner: Ann"), "about one home");
            Check(r.World.Admin("test", "setscore", new List<string> { "Ann", "700" }).Contains("700") && r.World.PersonOf(1).score == 700, "the score is set");
            r.World.Admin("test", "takehome", new List<string> { row.ToString() });
            Check(r.World.Look(row).owner == 0, "the town has it back");
            Check(r.World.Admin("test", "something", new List<string>()) == null, "other commands are for others");
        }

        private static void Restart()
        {
            Rig r = Make(500000);
            int flat = First(HomeType.Flat);
            int row = First(HomeType.Row);
            Take(r, Ann, flat, "Buy it with a loan");
            Take(r, Bob, row, "Rent this home");
            r.World.TestPiece(1, flat, "f_table", null, r.rig.life);
            r.rig.Choose(Cor, "home:" + First(HomeType.Detached), "Rent this home");
            Contract open = Waiting(r);
            StoreReplay replay = new StoreReplay(r.rig);
            LifeData data = replay.data;
            Check(replay.money.TryGetValue(WalletAccounts.ForAccount(1), out long moved) && moved == r.Bank(Ann) - 500000, "what is stored is what she paid");
            Rig back = Make(0, data, r);
            Home h = back.World.Look(flat);
            Check(h.owner == 1 && h.pieces.Count == 1 && back.World.Look(row).let.tenant == 2 && back.World.LimitOf(1) == r.World.LimitOf(1), "after a restart everything is the same");
            Check(back.World.DealOf(open.id) != null && Sign(back, Cor, back.rig.life.Papers.Find(open.id)) == null && back.World.Look(First(HomeType.Detached)).let.tenant == 3, "a paper that waited can still be signed");
            long bob = back.Bank(Bob);
            NextDay(back);
            Check(back.Bank(Bob) == bob - r.rig.life.config.housing.row_house.rent_cents, "and the rent goes on");
        }
    }
}
