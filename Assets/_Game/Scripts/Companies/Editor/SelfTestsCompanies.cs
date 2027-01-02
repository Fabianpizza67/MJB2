using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Freight.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Companies of players: founding, renting, fittings, stock and prices. The other files have sales, staff and a whole day.</summary>
    public static partial class SelfTestsCompanies
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;
        private const int Shop = 290;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "companies: " + what);
        }

        public static void Run()
        {
            Floors();
            Founding();
            Renting();
            Hardware();
            Stocking();
            Buying();
            TwoAtOnce();
            Interrupted();
            Wholesaling();
            Goods();
            Town();
            Demand();
            Offline();
            HiredHands();
            FieldHands();
            Working();
            Roles();
            OldStaff();
            Unpaid();
            Auction();
            Admins();
            WorkVehicles();
            PayOfToday();
            OwedAndOpen();
            OpenRent();
            WhoMayWhat();
            TradersOfTheTown();
            AloneAgain();
            InWhichShop();
            Market();
            Robbed();
            Washing();
            WholeDay();
        }

        private static Company FirstOf(LifeRig rig)
        {
            foreach (Company c in rig.life.Companies.All)
            {
                return c;
            }
            return null;
        }

        /// <summary>Ann has a company with an open shop, a filled till and everybody in it.</summary>
        private static LifeRig Open(out TestWalletService wallet, out Company c, long money = 50000)
        {
            wallet = LifeRig.Money(money, money);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            rig.life.Companies.Hour = () => 12f;
            rig.life.Companies.Watched = b => false;
            string no = rig.life.Companies.Found(rig.life.Player(Ann), "Anns Winkel", out c);
            no = no ?? rig.life.Companies.Rent(rig.life.Player(Ann), c, Shop);
            Check(no == null, "the test shop is there: " + no);
            Enter(rig, c, FittingKind.Shelf, Ann, Bob, Cor);
            rig.life.Companies.SetOpen(rig.life.Player(Ann), c, true);
            return rig;
        }

        private static Fitting Of(Company c, FittingKind kind)
        {
            return c.fittings.Find(f => f.kind == kind);
        }

        /// <summary>Everybody stands in front of a fitting.</summary>
        private static void Enter(LifeRig rig, Company c, FittingKind kind, params ulong[] who)
        {
            for (int i = 0; i < who.Length; i++)
            {
                rig.places[who[i]] = ShopFloor.World(ShopFloor.Of(c.premises.building), Of(c, kind), 1.2f);
            }
        }

        private static string Key(Company c, FittingKind kind, string more = "")
        {
            return (kind == FittingKind.Register ? "till:" : "shelf:") + c.id + "." + Of(c, kind).id + more;
        }

        /// <summary>Ann puts something on a place of the first shelf, for a price.</summary>
        private static void Fill(LifeRig rig, Company c, int place, string item, int number, string price)
        {
            rig.Give(Ann, item, number);
            string answer = rig.life.Companies.PutGoods(rig.life.Player(Ann), c, Of(c, FittingKind.Shelf), place, item, int.MaxValue);
            Check(Of(c, FittingKind.Shelf).places[place] != null && Of(c, FittingKind.Shelf).places[place].amount >= number, "on the shelf: " + answer);
            rig.life.Companies.SetPrice(rig.life.Player(Ann), c, item, price);
        }

        private static void Floors()
        {
            Check(ShopFloor.Rentable.Count > 40 && ShopFloor.CanRent(Shop) && !ShopFloor.CanRent(320), "there are buildings to rent, and never the supermarket: " + ShopFloor.Rentable.Count);
            int bad = 0;
            foreach (int building in ShopFloor.Rentable)
            {
                IslandBuilding b = ShopFloor.Of(building);
                List<Fitting> list = new List<Fitting>();
                for (FittingKind kind = FittingKind.Shelf; kind <= FittingKind.Crate; kind++)
                {
                    Fitting f = new Fitting { id = list.Count + 1, kind = kind, placed = true };
                    bool ok = ShopFloor.Start(b, list, kind, out f.x, out f.z, out f.turn);
                    ok &= ShopFloor.WhyNot(b, list, kind, f.x, f.z, f.turn, 0) == null && ShopFloor.Inside(b, ShopFloor.World(b, f, 0.85f), 0f);
                    list.Add(f);
                    bad += ok ? 0 : 1;
                }
            }
            Check(bad == 0, "the first shelf, register and crate fit in every building, with room in front of them: " + bad + " do not");
            IslandBuilding shop = ShopFloor.Of(Shop);
            List<Fitting> one = new List<Fitting> { new Fitting { id = 1, kind = FittingKind.Shelf, placed = true, x = 0f, z = -5f } };
            Check(ShopFloor.WhyNot(shop, one, FittingKind.Shelf, 0f, -5f, 90, 0) != null && ShopFloor.WhyNot(shop, one, FittingKind.Shelf, 0f, -5.5f, 0, 0) == null, "two things cannot stand in each other, but back to back is fine");
            Check(ShopFloor.WhyNot(shop, one, FittingKind.Shelf, 30f, -5f, 0, 0) != null && ShopFloor.WhyNot(shop, one, FittingKind.Crate, shop.door, -1f, 0, 0) != null
                && ShopFloor.WhyNot(shop, one, FittingKind.Crate, 1.1f, -3f, 0, 0) == null && ShopFloor.WhyNot(shop, one, FittingKind.Crate, float.NaN, -3f, 0, 0) != null, "not outside, in the doorway or nowhere");
        }

        private static void Founding()
        {
            TestWalletService wallet = LifeRig.Money(0, 45000);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            string ann = Wallets.PlayerAccount(Ann);
            const string Start = "cofound:bakery";
            Check(rig.Choose(Ann, Start, "Start the company", "Test").Contains("Walk up"), "only at the desk");
            rig.desk = DeskKind.CompanyDesk;
            string kinds = rig.Read(Ann, "companydesk");
            for (int i = 0; i < CompanyTypes.All.Length; i++)
            {
                Check(kinds.Contains("Start a new company: " + CompanyTypes.All[i].name.ToLowerInvariant()), "the desk offers a " + CompanyTypes.All[i].id);
            }
            foreach (string bad in new[] { "", "ab", "123", "Shop!", "<b>Shop</b>", new string('a', 25), "Fuck shop" })
            {
                rig.Choose(Ann, Start, "Start the company", bad);
            }
            rig.Choose(Ann, "cofound:casino", "Start the company", "Casino");
            Check(rig.life.Companies.Count == 0 && wallet.GetBank(ann) == 45000, "bad names and unknown kinds start nothing and cost nothing");
            string answer = rig.Choose(Ann, Start, "Start the company", "  Bakkerij   Zon 2 ");
            Company c = FirstOf(rig);
            Check(c != null && c.name == "Bakkerij Zon 2" && wallet.GetBank(ann) == 40000 && wallet.GetBank(WalletAccounts.Government) == 5000, "started for the fee, which the town gets: " + answer);
            Check(c.type.id == CompanyTypes.Bakery && c.Can(Ability.Cooks) && !c.Can(Ability.Farms) && c.roles.Count == 3 && c.Newcomer.name == "Baker", "it is a bakery, with roles to start with");
            Check(rig.Choose(Bob, Start, "Start the company", "bakkerij zon2").Contains("already") && wallet.GetBank(Wallets.PlayerAccount(Bob)) == 45000, "a name exists once");
            foreach (string more in new[] { "Tweede", "Derde", "Vierde", "Vijfde" })
            {
                rig.Choose(Ann, "cofound:shop", "Start the company", more);
            }
            Check(rig.life.Companies.OwnedBy(1).Count == 5 && wallet.GetBank(ann) == 20000, "as many as you like");
            rig.life.config.company.most_per_player = 5;
            rig.Choose(Ann, "cofound:shop", "Start the company", "Zesde");
            Check(rig.life.Companies.OwnedBy(1).Count == 5 && wallet.GetBank(ann) == 20000, "or as many as the config file says");
            MenuPage page = rig.life.Open(Bob, "cofound:shop", out _);
            string act = page.rows.Find(r => r.text.StartsWith("Start the")).act;
            rig.life.Choose(Bob, page.key, page.serial, act, "Dubbel", out _);
            rig.life.Choose(Bob, page.key, page.serial, act, "Dubbel twee", out _);
            Check(rig.life.Companies.OwnedBy(2).Count == 1 && wallet.GetBank(Wallets.PlayerAccount(Bob)) == 40000, "a double click starts one company");
            rig.Choose(Ann, "cologo:" + c.id, "Picture");
            rig.Choose(Bob, "cologo:" + c.id, "Picture");
            Check(c.icon == 1, "only the owner changes the logo");
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "7.77" });
            rig.Choose(Ann, "companydesk", "Stop Bakkerij");
            Check(rig.life.Companies.Find(c.id) == null && wallet.GetBank(ann) == 20777 && wallet.GetBank(c.Account) == 0, "a company that stops gives its money to the owner");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.Count == 5 && next.life.Companies.Search("dubbel") != null && next.life.Companies.Search("Tweede").roles.Count == 2, "the others are there after a restart");
            LifeDatabase.Same("starting companies", rig);
        }

        private static void Renting()
        {
            TestWalletService wallet = LifeRig.Money(0, 50000);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            CompanyWorld all = rig.life.Companies;
            all.Hour = () => 12f;
            all.Found(rig.life.Player(Ann), "Een", out Company a);
            all.Found(rig.life.Player(Bob), "Twee", out Company b);
            rig.desk = DeskKind.CompanyDesk;
            Check(rig.Read(Ann, "premises").Contains("Marktstraat 1 "), "the list has the free buildings");
            string address = "rent:" + Shop;
            MenuPage anns = rig.life.Open(Ann, address, out _);
            MenuPage bobs = rig.life.Open(Bob, address, out _);
            rig.life.Choose(Ann, address, anns.serial, anns.rows[0].act, string.Empty, out string got);
            rig.life.Choose(Bob, address, bobs.serial, bobs.rows[0].act, string.Empty, out string late);
            Check(all.At(Shop) == a && b.premises == null && wallet.GetBank(Wallets.PlayerAccount(Bob)) == 45000, "two want one building: the first gets it, the other pays nothing: " + got + " / " + late);
            Check(wallet.GetBank(Wallets.PlayerAccount(Ann)) == 43000 && wallet.GetBank(WalletAccounts.Government) == 12000, "the first day is paid at once");
            Check(a.Has(FittingKind.Shelf, true) && a.Has(FittingKind.Register, true) && a.fittings.Count == 2, "with a shelf and a register");
            Check(all.Rent(rig.life.Player(Ann), a, Shop + 1).Contains("already") && all.Rent(rig.life.Player(Bob), b, 320).Contains("not for rent"), "one building per company, and never the supermarket");
            IslandBuilding shop = ShopFloor.Of(Shop);
            rig.places[Ann] = rig.places[Bob] = shop.World(new Vector3(shop.door, 0f, 2f));
            Check(all.WhyShut(Ann, shop) == null && all.WhyShut(Bob, shop) != null, "closed: only the key opens the door");
            rig.places[Bob] = shop.World(new Vector3(shop.door, 0f, -3f));
            Check(all.WhyShut(Bob, shop) == null, "but nobody is ever locked in");
            rig.places[Bob] = rig.places[Ann];
            all.SetOpen(rig.life.Player(Ann), a, true);
            Check(all.WhyShut(Bob, shop) == null, "open: everybody can walk in");
            all.SetHours(rig.life.Player(Ann), a, "18-22");
            Check(all.WhyShut(Bob, shop) != null && a.premises.from == 18, "outside the hours it is closed");
            all.SetHours(rig.life.Player(Ann), a, "20-13");
            Check(all.IsOpen(a) && all.SetHours(rig.life.Player(Ann), a, "x-4").Contains("Type") && all.SetHours(rig.life.Player(Bob), a, "1-2").Contains("may not"), "hours can go over midnight, and only the owner sets them");

            // Key copies.
            rig.desk = DeskKind.KeyCounter;
            Check(!rig.Read(Bob, "hardware").Contains("For Een") && all.GiveKey(rig.life.Player(Ann), a).Contains("Stand in front"), "no key without a company");
            rig.inFront = Bob;
            Check(all.GiveKey(rig.life.Player(Ann), a).Contains("only key"), "the owner keeps one key");
            rig.Choose(Ann, "hardware:" + a.id, "Copy of the shop key");
            rig.Choose(Ann, "company", "Give a key");
            a.premises.open = false;
            Check(all.HasKey(2, a) && a.keys[1] == 1 && all.WhyShut(Bob, shop) == null, "a copy can be given away and opens the door");

            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Company again = next.life.Companies.Find(a.id);
            Check(again.premises != null && again.premises.building == Shop && again.premises.from == 20 && again.keys.Count == 2 && again.fittings.Count == 2 && again.fittings[0].placed
                && Mathf.Approximately(again.fittings[1].x, a.fittings[1].x), "all of it is there after a restart");
            LeftBuilding(rig, next, again);
        }

        /// <summary>The town needs a building that a company rented in an older version: goods and fittings are kept, and the owner hears it.</summary>
        private static void LeftBuilding(LifeRig first, LifeRig rig, Company c)
        {
            int store = World.Island.CityPlaces.NumberOf(World.Island.CityPlaces.Named(World.Island.CityPlaces.FurnitureStore));
            Fitting shelf = c.fittings[0];
            LifeChange change = new LifeChange();
            change.Delete(LifeTables.Premises, c.premises.building);
            change.Write(LifeTables.Premises, store, c.id, rig.now, "2026-12-30", 0, true, 20, 4);
            change.Write(LifeTables.Stock, shelf.id, 0, "apple", 7, 50L, 0);
            rig.life.Store(change);
            LifeRig next = new LifeRig(null, new StoreReplay(first, rig).data);
            Company after = next.life.Companies.Find(c.id);
            next.Pass(6f);
            Check(after.premises == null && after.fittings.Count == 0 && LooseCrates.Of(next, after, FittingItem.Of(FittingKind.Shelf)) == 1 && LooseCrates.Of(next, after, FittingItem.Of(FittingKind.Register)) == 1 && LooseCrates.Of(next, after, "apple") == 7,
                "who rented the building of the new store keeps the goods and the fittings");
            bool gone = true;
            foreach (LifeRow r in new StoreReplay(first, rig, next).Rows(LifeTables.Premises))
            {
                gone &= r.Long(1) != c.id;
            }
            Check(gone, "and it happens only once");
        }

        private static void Hardware()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c);
            CompanyWorld all = rig.life.Companies;
            string ann = Wallets.PlayerAccount(Ann);
            long before = wallet.GetBank(ann);
            Check(all.BuyFitting(rig.life.Player(Bob), c, FittingKind.Shelf).Contains("may not") && c.fittings.Count == 2, "somebody else cannot buy for the company");
            all.TestBuy(rig.life.Player(Ann), c, FittingKind.Crate);
            Check(wallet.GetBank(ann) == before - 2500 && c.fittings.Count == 3 && !c.fittings[2].placed, "the owner pays when the account is empty");
            all.PutIn(rig.life.Player(Ann), c, 20000);
            all.BuyFitting(rig.life.Player(Ann), c, FittingKind.Sign);
            all.BuyFitting(rig.life.Player(Ann), c, FittingKind.Sign);
            Check(wallet.GetBank(c.Account) == 17000 && c.fittings.FindAll(f => f.kind == FittingKind.Sign).Count == 1, "one sign, from the account of the company");
            Fitting crate = c.fittings[2];
            IslandBuilding b = ShopFloor.Of(Shop);
            rig.places[Bob] = rig.places[Cor] = b.World(new Vector3(b.door, 0f, 5f));
            rig.places[Ann] = b.World(new Vector3(-3f, 0f, -8f));
            float x = 0f;
            float z = -6f;
            Check(ShopFloor.Find(b, c.fittings, FittingKind.Crate, ref x, ref z, 0), "there is room for a crate");
            Check(all.Place(Bob, crate.id, x, z, 0) != null && all.Place(Ann, crate.id, x, z, 47) != null && all.Place(Ann, crate.id, 40f, z, 0) != null && !crate.placed, "not by others, not half a step turned, not outside");
            string no = all.Place(Ann, crate.id, x, z, 0);
            Check(no == null && crate.placed, "the crate stands: " + no);
            rig.Give(Ann, "apple", 10);
            all.PutGoods(rig.life.Player(Ann), c, crate, 0, "apple", 10);
            Check(all.PickUp(Ann, crate.id).Contains("Empty") && crate.placed, "a full crate is not picked up");
            Check(all.Place(Ann, crate.id, x, z + 0.25f, 0) == null && crate.places[0].amount == 10, "but it can be moved with what is in it");
            rig.places[Ann] = b.World(new Vector3(x, 0f, z + 1f));
            Check(all.Place(Ann, crate.id, x, z + 1f, 0) == "Somebody is standing there.", "never on top of a person");
        }

        private static void Stocking()
        {
            LifeRig rig = Open(out _, out Company c);
            CompanyWorld all = rig.life.Companies;
            Fitting shelf = Of(c, FittingKind.Shelf);
            string place = "place:" + c.id + "." + shelf.id + ".0";
            rig.Give(Ann, "apple", 30);
            Check(rig.Read(Bob, place).Contains("closed") && rig.Read(Bob, Key(c, FittingKind.Shelf)).Contains("empty"), "a customer does not fill shelves");
            string answer = rig.Choose(Ann, place, "From your pockets");
            Check(shelf.places[0].amount == 20 && rig.Count(Ann, "apple") == 10 && shelf.places[0].price == 41, "twenty on a place, for a little under the supermarket: " + answer);
            string page = rig.Read(Ann, place);
            Check(page.Contains("Wholesale") && page.Contains("people pay at most"), "the owner sees what others ask");
            rig.Choose(Ann, place, "Set this price", "0,43");
            Check(shelf.places[0].price == 43, "the price is set");
            rig.Choose(Ann, place, "Set this price", "-5");
            rig.Choose(Ann, place, "Set this price", "999999");
            Check(shelf.places[0].price == 43, "and only to something sensible");
            rig.Choose(Ann, place, "Take 1 in");
            Check(shelf.places[0].amount == 19 && rig.Count(Ann, "apple") == 11, "one can be taken back");
            Check(all.PutGoods(rig.life.Player(Ann), c, shelf, 0, "bread_roll", 5).Contains("does not go") && all.PutGoods(rig.life.Player(Ann), c, shelf, 1, "pistol", 1).Contains("does not go"), "nothing appears that is not in the pockets");
            rig.places[Ann] = Vector3.zero;
            Check(rig.Read(Ann, place).Contains("Walk up"), "only when standing at the shelf");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Fitting again = next.life.Companies.Find(c.id).FittingOf(shelf.id);
            Check(again.places[0].amount == 19 && again.places[0].price == 43 && next.life.Items.PackOf(1).Count("apple") == 11, "the shelf is the same after a restart");
            LifeDatabase.Same("stock and prices", rig);
        }
    }
}
