using System;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Freight.EditorTools;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Furniture companies: from wood at the harbour to a chair in a home, orders, deliveries, theft, the limits of town people, and a restart.</summary>
    public static partial class SelfTestsHousing
    {
        private const int Hall = 290;

        private static void FurnitureTrade()
        {
            Making();
            Selling();
            Ordering();
            Moving();
            HarbourRange();
            StoreOfTheTown();
            ImportedPieces();
            EveryBusinessRoom();
            DecoratedShop();
            TownBuysFurniture();
            RestartWithBoxes();
            OldStorage();
        }

        /// <summary>Ann has a furniture company with a workbench, a crate and one place in the showroom; Bob rents a row house.</summary>
        private static Rig Workshop(out Company c, long bank = 5000000)
        {
            Rig r = Make(bank);
            CompanyWorld all = r.rig.life.Companies;
            all.Hour = () => 12f;
            all.Watched = b => false;
            LifePlayer ann = r.rig.life.Player(Ann);
            string no = all.Found(ann, "Ann Wood", out c, CompanyTypes.Furniture);
            no = no ?? all.Rent(ann, c, Hall);
            Check(c.Has(FittingKind.Showroom, true) && c.Has(FittingKind.Register, true) && !c.Has(FittingKind.Shelf, false), "a furniture company starts with a showroom place and a register: " + no);
            foreach (FittingKind kind in new[] { FittingKind.Workbench, FittingKind.Crate })
            {
                no = all.BuyFitting(ann, c, kind);
                Fitting f = c.fittings.FindLast(o => o.kind == kind);
                float x = 0f;
                float z = -5f;
                bool room = ShopFloor.Find(ShopFloor.Of(Hall), c.fittings, kind, ref x, ref z, 0);
                InHall(r, Ann, c, FittingKind.Register);
                no = room ? all.Place(Ann, f.id, x, z, 0) : "no room";
                Check(no == null, kind + " stands in the hall: " + no);
            }
            c.premises.open = true;
            return r;
        }

        private static Fitting PartOf(Company c, FittingKind kind)
        {
            return c.fittings.Find(f => f.kind == kind && f.placed);
        }

        private static void InHall(Rig r, ulong who, Company c, FittingKind kind)
        {
            Fitting f = PartOf(c, kind);
            r.rig.places[who] = ShopFloor.World(ShopFloor.Of(Hall), f, ShopFloor.Size(kind).y * 0.5f + 0.5f);
        }

        private static string KeyOf(Company c, FittingKind kind)
        {
            return (kind == FittingKind.Workbench ? "station:" : "shelf:") + c.id + "." + PartOf(c, kind).id;
        }

        private static void Stock(Rig r, Company c, string item, int amount)
        {
            LifeChange change = new LifeChange();
            r.rig.life.Companies.PutInCrates(change, c, item, amount, 0);
            r.rig.life.Store(change);
        }

        /// <summary>Makes one design; every bar is stopped this many seconds from the middle.</summary>
        private static string Build(Rig r, Company c, string design, float late)
        {
            InHall(r, Ann, c, FittingKind.Workbench);
            string key = KeyOf(c, FittingKind.Workbench);
            r.rig.Choose(Ann, key, "Other furniture");
            r.rig.Choose(Ann, key, FurnitureBook.GroupNames[Array.IndexOf(FurnitureBook.Groups, FurnitureBook.Of(design).group)] + " (");
            string answer = r.rig.Choose(Ann, key, FurnitureBook.Of(design).name);
            FurnitureRules rules = r.rig.life.config.furniture;
            foreach (string step in FurnitureBook.Of(design).steps)
            {
                r.rig.Choose(Ann, key, "Start");
                r.rig.clock += (step == "saw" ? rules.saw_seconds : step == "weld" ? rules.weld_seconds : rules.assemble_seconds) + late;
                answer = r.rig.Choose(Ann, key, "Now!");
            }
            return answer;
        }

        /// <summary>One in the showroom, for a price.</summary>
        private static void Show(Rig r, Company c, string item, int amount, long price)
        {
            PartOf(c, FittingKind.Showroom).places[0] = new StockPlace { item = item, amount = amount, price = price };
        }

        private static int CratesNow(Rig r)
        {
            int n = 0;
            foreach (Crate c in r.rig.life.Freight.Crates)
            {
                n++;
            }
            return n;
        }

        // ---------------------------------------------------------------- making

        private static void Making()
        {
            Rig r = Workshop(out Company c);
            LifeWorld life = r.rig.life;
            life.WalletOf(Ann);
            CompanyWorld.Ready(c.Account);
            CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, 100000, "test", new LifeChange());
            r.rig.desk = DeskKind.Wholesale;
            string answer = r.rig.Choose(Ann, "wholesale:" + c.id, "x Planks");
            Crate crate = LooseCrates.Standing(r.rig, c).Find(x => x.item == "wood");
            Check(crate != null && crate.amount == 10 && crate.Outside, "wood is bought by the crate: " + answer);
            r.rig.places[Ann] = crate.at;
            Check(life.Freight.Grab(life.Player(Ann), crate.id, 99).Contains("too big") && r.rig.Count(Ann, "wood") == 0, "wood is too big for pockets");
            answer = r.rig.Choose(Ann, "crate:" + crate.id, "Pick it up");
            Check(life.Freight.CarriedBy(1) == crate && crate.company == c.id, "it goes along in a crate: " + answer);
            r.rig.desk = null;
            InHall(r, Ann, c, FittingKind.Crate);
            answer = r.rig.Choose(Ann, "freight", "Give it to");
            Check(life.Companies.InCrates(c, "wood") == 10 && life.Freight.CarriedBy(1) == null, "and into the hall: " + answer);

            answer = Build(r, c, "f_chair", 0f);
            Check(life.Companies.InCrates(c, "f_chair.3") == 1 && life.Companies.InCrates(c, "wood") == 8, "perfect steps give three stars: " + answer);
            Build(r, c, "f_chair", 1f);
            Build(r, c, "f_chair", 2f);
            Check(life.Companies.InCrates(c, "f_chair.2") == 1 && life.Companies.InCrates(c, "f_chair") == 1 && life.Companies.InCrates(c, "wood") == 4, "good steps two, poor steps one");
            Check(!r.rig.Read(Ann, KeyOf(c, FittingKind.Workbench)).Contains("Wardrobe: 6") && r.rig.Read(Ann, KeyOf(c, FittingKind.Workbench)).Contains("still need"), "what there is no wood for cannot be made");

            // Two people cannot use the same wood twice.
            string key = KeyOf(c, FittingKind.Workbench);
            r.rig.Choose(Ann, key, "Dining table");
            LifeChange gone = new LifeChange();
            life.Companies.TakeFromCrates(gone, c, "wood", 2, out _);
            for (int i = 0; i < 3; i++)
            {
                r.rig.Choose(Ann, key, "Start");
                r.rig.clock += 5d;
                answer = r.rig.Choose(Ann, key, "Now!");
            }
            Check(life.Companies.InCrates(c, "f_table") + life.Companies.InCrates(c, "f_table.2") + life.Companies.InCrates(c, "f_table.3") == 0 && life.Companies.InCrates(c, "wood") == 2, "wood that is gone makes nothing: " + answer);
            InHall(r, Bob, c, FittingKind.Workbench);
            Check(r.rig.Read(Bob, key).StartsWith("(closed)", StringComparison.Ordinal), "a stranger does not use the workbench");
        }

        // ---------------------------------------------------------------- the showroom

        private static void Selling()
        {
            Rig r = Workshop(out Company c);
            LifeWorld life = r.rig.life;
            int home = First(HomeType.Row);
            Take(r, Bob, home, "Rent this home");
            Stock(r, c, "f_chair.2", 3);
            InHall(r, Ann, c, FittingKind.Showroom);
            Fitting show = PartOf(c, FittingKind.Showroom);
            string answer = r.rig.Choose(Ann, "place:" + c.id + "." + show.id + ".0", "From the crates");
            Check(show.places[0] != null && show.places[0].amount == 3 && show.places[0].price > 0, "the showroom is filled from the storage: " + answer);
            r.rig.Choose(Ann, "place:" + c.id + "." + show.id + ".0", "Set this price", "20");
            InHall(r, Bob, c, FittingKind.Showroom);
            string key = KeyOf(c, FittingKind.Showroom);
            Check(r.rig.Read(Bob, key).Contains("3 ready"), "Bob sees the chair");
            life.Companies.TakeGoods(life.Player(Bob), c, show, 0, 1);
            Check(show.places[0].reserved == 0 && life.Companies.BasketOf(Bob) == null, "furniture does not go in a basket");
            long bob = r.Bank(Bob);
            long firm = r.wallet.GetBank(c.Account);
            answer = r.rig.Choose(Bob, key, "Take the crate along");
            Crate box = life.Freight.CarriedBy(2);
            long tax = CompanyRules.Part(2000, life.TownRules.Number(TownRuleBook.SalesTax));
            Check(box != null && FreightWorld.OwnerOf(box) == 2 && r.Bank(Bob) == bob - 2000 && r.wallet.GetBank(c.Account) == firm + 2000 - tax - Money.CardFee(2000) && show.places[0].amount == 2,
                "Bob buys one: the money, the tax and the box are right: " + answer);
            answer = r.rig.Choose(Bob, key, "Take the crate along");
            Check(r.Bank(Bob) == bob - 2000 && show.places[0].amount == 2, "with full hands nothing is sold: " + answer);
            Check(life.Companies.BuyShown(life.Player(Bob), c, show, home, 100) != null && r.Bank(Bob) == bob - 2000, "an old price is refused");

            GoIn(r, Bob, home);
            HomePiece shown = null;
            r.World.PlacingWanted += (who, p) => shown = p;
            answer = r.rig.Choose(Bob, "furnish:" + home, "Put down the");
            Home h = r.World.Look(home);
            Check(shown != null && shown.id == -box.id && h.pieces.Count == 0 && life.Freight.CarriedBy(2) == box, "the screen shows the chair, and the box is still in the arms: " + answer);
            HomeFloor.Find(h.Spot, h.pieces, FurnitureBook.Of("f_chair"), 0, out float x, out float z);
            Check(r.World.Place(Cor, -box.id, x, z, 0) != null && r.World.Place(Bob, -box.id, 900f, z, 0) != null && CratesNow(r) == 1, "not by somebody else, not outside");
            Check(r.World.Place(Bob, -box.id, x, z, 0) == null && h.pieces.Count == 1 && h.pieces[0].item == "f_chair.2" && h.pieces[0].state == PieceState.Placed && CratesNow(r) == 0, "at home the box becomes a chair, once");
            r.World.Place(Bob, -box.id, x, z, 0);
            Check(h.pieces.Count == 1, "placing twice gives nothing");

            InHall(r, Bob, c, FittingKind.Showroom);
            bob = r.Bank(Bob);
            answer = r.rig.Choose(Bob, key, "Have it brought");
            Check(r.Bank(Bob) == bob - 2000 - life.config.furniture.delivery_cents && h.pieces.Count == 2 && h.pieces[1].state == PieceState.Coming, "a delivery is paid and on its way: " + answer);
            r.rig.now = r.rig.now.AddMinutes(life.config.furniture.delivery_minutes + 1f);
            r.rig.Pass(6f);
            Crate came = Only(r, 2, "f_chair.2");
            Check(h.pieces.Count == 1 && came != null && came.Outside && (came.at - CrateSpots.Of(home).Place).magnitude < 12f, "and arrives in a crate outside the front door");
            while (h.pieces.Count < life.config.housing.row_house.most_pieces)
            {
                r.World.TestPiece(2, home, "f_stool", null, life).state = PieceState.Placed;
            }
            r.rig.places[Bob] = came.at;
            life.Freight.PickUp(life.Player(Bob), came.id);
            GoIn(r, Bob, home);
            Check(r.World.Place(Bob, -came.id, x, z, 0).Contains("no room") && life.Freight.CarriedBy(2) == came, "nothing more is put down in a full home");
            life.Freight.PutDown(life.Player(Bob));
            InHall(r, Bob, c, FittingKind.Showroom);
            Check(life.Companies.BuyShown(life.Player(Cor), c, show, home, 2000) != null, "or to the home of somebody else");
            c.premises.open = false;
            Check(life.Companies.BuyShown(life.Player(Bob), c, show, 0, 2000) != null && life.Freight.CarriedBy(2) == null, "a closed shop sells nothing");
        }

        private static void Ordering()
        {
            Rig r = Workshop(out Company c);
            LifeWorld life = r.rig.life;
            long Waits() => r.wallet.GetBank(WalletAccounts.ForShop("escrow"));
            InHall(r, Ann, c, FittingKind.Showroom);
            Fitting show = PartOf(c, FittingKind.Showroom);
            r.rig.Choose(Ann, "place:" + c.id + "." + show.id + ".0", "Living room");
            string answer = r.rig.Choose(Ann, "place:" + c.id + "." + show.id + ".0", "Only a model: Armchair");
            long price = show.places[0] != null ? show.places[0].price : 0;
            Check(price > 0 && show.places[0].amount == 0, "a model without stock: " + answer);
            InHall(r, Bob, c, FittingKind.Showroom);
            string key = KeyOf(c, FittingKind.Showroom);
            long bob = r.Bank(Bob);
            long before = Waits();
            r.rig.Choose(Bob, key, "Fetch it here");
            Check(r.Bank(Bob) == bob - price && Waits() == before + price && life.Companies.OrdersAt(c).Count == 1, "an order is paid and waits apart");
            r.rig.Choose(Bob, "myfurniture", "Cancel that order");
            Check(r.Bank(Bob) == bob && Waits() == before && life.Companies.OrdersAt(c).Count == 0, "cancelling gives all of it back");
            r.rig.Choose(Bob, "myfurniture", "Cancel that order");
            Check(r.Bank(Bob) == bob, "but only once");

            r.rig.Choose(Bob, key, "Fetch it here");
            FurnitureOrder o = life.Companies.OrdersAt(c)[0];
            Check(life.Companies.SendOrder(life.Player(Ann), c, o).Contains("none yet"), "nothing to send yet");
            Stock(r, c, "f_armchair.3", 1);
            long firm = r.wallet.GetBank(c.Account);
            InHall(r, Ann, c, FittingKind.Showroom);
            answer = r.rig.Choose(Ann, "cofurniture:" + c.id, "Send it");
            Check(o.ready && Waits() == before && r.wallet.GetBank(c.Account) > firm && life.Companies.InCrates(c, "f_armchair.3") == 0, "a better one is sent, the company is paid: " + answer);
            r.rig.Choose(Bob, "myfurniture", "Cancel");
            Check(r.Bank(Bob) == bob - price, "a finished order is not cancelled");
            answer = r.rig.Choose(Bob, key, "Your order is ready");
            Check(life.Freight.CarriedBy(2)?.item == "f_armchair.3" && life.Companies.OrdersOf(2).Count == 0, "Bob fetches it: " + answer);
            r.rig.Choose(Bob, key, "Your order is ready");
            Check(CratesNow(r) == 1, "once");

            // Too late, and a company that stops.
            r.rig.Choose(Cor, key, "Fetch it here");
            InHall(r, Cor, c, FittingKind.Showroom);
            long cor = r.Bank(Cor);
            r.rig.Choose(Cor, key, "Fetch it here");
            Check(r.Bank(Cor) == cor - price, "Cor orders");
            r.rig.now = r.rig.now.AddHours(life.config.furniture.order_hours + 1f);
            r.rig.Pass(7f);
            Check(r.Bank(Cor) == cor && Waits() == before, "what is not made in time is paid back");
            c.premises.unpaidDays = 0;
            r.rig.Choose(Cor, key, "Fetch it here");
            bool open = life.Companies.OrdersOf(3).Count == 1;
            life.Companies.GiveUp(c, "a test");
            r.rig.Pass(7f);
            Check(open && r.Bank(Cor) == cor && Waits() == before, "also when the company loses its building");
        }

        // ---------------------------------------------------------------- moving, stealing

        private static void Moving()
        {
            Rig r = Workshop(out _);
            LifeWorld life = r.rig.life;
            int home = First(HomeType.Row);
            Take(r, Bob, home, "Rent this home");
            Home h = r.World.Look(home);
            HomePiece p = PutDown(r, Bob, home, "f_dresser");
            Check(!r.rig.Read(Bob, "own:" + p.id).Contains("take it along"), "a closet that stands is packed first");
            r.rig.Choose(Bob, "own:" + p.id, "Pack it");
            string answer = r.rig.Choose(Bob, "own:" + p.id, "Pick up the box");
            Crate box = life.Freight.CarriedBy(2);
            Check(h.pieces.Count == 0 && box != null && box.item == "f_dresser", "furniture goes along in its box: " + answer);
            r.rig.places[Bob] = new Vector3(2000f, 0f, 2000f);
            life.Freight.PutDown(life.Player(Bob));
            r.rig.places[Cor] = r.rig.places[Bob];
            Check(life.Freight.PickUp(life.Player(Cor), box.id).Contains("only") && life.Freight.CarriedBy(3) == null, "the first hour nobody else touches it");
            r.rig.now = r.rig.now.AddHours(1.1);
            life.Freight.PickUp(life.Player(Cor), box.id);
            Check(!r.rig.told.Exists(t => t.StartsWith(Bob + ":", StringComparison.Ordinal) && t.Contains("carries off")), "a friend next to you helps");
            life.Freight.PutDown(life.Player(Cor));
            r.rig.places[Bob] = new Vector3(2200f, 0f, 2000f);
            life.Freight.PickUp(life.Player(Cor), box.id);
            Check(r.rig.told.Exists(t => t.StartsWith(Bob + ":", StringComparison.Ordinal) && t.Contains("carries off")), "a stranger steals");
            life.Freight.PutDown(life.Player(Cor));
            r.rig.now = r.rig.now.AddHours(life.config.freight.free_hours + 1f);
            r.rig.Pass(7f);
            Check(CratesNow(r) == 1 && life.Freight.IsFree(box), "what is left on the street stays there, for everybody");

            HomePiece full = PutDown(r, Bob, home, "f_dresser");
            r.rig.Give(Bob, "apple", 3);
            r.rig.Choose(Bob, "piece:" + full.id, "Put in 3");
            r.rig.Choose(Bob, "own:" + full.id, "Pack it");
            Crate heavy = life.Freight.CarriedBy(2);
            Check(heavy != null && heavy.piece == full.id && full.HasThings && h.pieces.Count == 0, "a dresser goes along with what is in it");
            HomeFloor.Find(h.Spot, h.pieces, FurnitureBook.Of("f_dresser"), 0, out float x, out float z);
            GoIn(r, Bob, home);
            answer = r.World.Place(Bob, -heavy.id, x, z, 0);
            Check(answer == null && h.pieces.Count == 1 && h.pieces[0] == full && full.things[0].amount == 3 && life.Freight.Find(heavy.id) == null, "and it is the same one when it stands again: " + answer);
        }

        private static void HarbourRange()
        {
            Rig r = Make(100000);
            LifeWorld life = r.rig.life;
            r.rig.desk = DeskKind.Wholesale;
            long price = r.World.HarbourPrice(FurnitureBook.Of("f_stool"));
            Check(price == 2400 && r.World.HarbourPrice(FurnitureBook.Of("f_sofa")) == 0, "the harbour sells plain things, dearer than they are worth: " + price);
            string answer = r.rig.Choose(Bob, "harbourhome:f_stool", "Take the crate along");
            Check(r.Bank(Bob) == 100000 - price && life.Freight.CarriedBy(2)?.item == "f_stool", "for everybody: " + answer);
            life.Freight.PutDown(life.Player(Bob));
            r.rig.Choose(Bob, "harbourhome:f_sofa", "Take the crate along");
            Check(r.Bank(Bob) == 100000 - price && life.Freight.CarriedBy(2) == null, "but no sofas");
            r.rig.desk = null;
            Check(r.rig.Read(Bob, "harbourhome").StartsWith("(closed)", StringComparison.Ordinal), "only at the harbour");
            bool dearer = true;
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                long buy = r.World.HarbourPrice(d);
                dearer &= buy == 0 || buy > life.Companies.MarketPrice(d.id);
                dearer &= !FurnitureBook.Made(d) || d.wood * life.Companies.WholesalePrice("wood") + d.metal * life.Companies.WholesalePrice("metal") < d.price * 0.75f;
            }
            Check(dearer, "nobody lives from the harbour, and making pays for every design");
        }

        // ---------------------------------------------------------------- town people

        private static void TownBuysFurniture()
        {
            Rig r = Workshop(out Company c);
            CompanyWorld all = r.rig.life.Companies;
            for (int step = 0; step < 24 * 8; step++)
            {
                Show(r, c, "f_bed", 3, 9000);
                all.DemandStep(1800f);
            }
            string day = DutchTime.Day(r.rig.now);
            long spent = all.DayOf(c.id, day).npc;
            Check(spent >= 9000 && spent <= r.rig.life.config.company.npc_shop_cents_per_day && spent % 9000 == 0, "town people save for a bed, within the limit of a shop: " + spent);
            Rig dear = Workshop(out Company other);
            for (int step = 0; step < 24; step++)
            {
                Show(dear, other, "f_bed", 3, 12001);
                dear.rig.life.Companies.DemandStep(1800f);
            }
            Check(dear.rig.life.Companies.DayOf(other.id, day).npc == 0, "and buy nothing that is too dear");
        }

        // ---------------------------------------------------------------- a restart

        private static void RestartWithBoxes()
        {
            Rig r = Workshop(out Company c);
            LifeWorld life = r.rig.life;
            int home = First(HomeType.Row);
            Take(r, Bob, home, "Rent this home");
            Stock(r, c, "f_lamp", 3);
            InHall(r, Ann, c, FittingKind.Showroom);
            string place = "place:" + c.id + "." + PartOf(c, FittingKind.Showroom).id + ".0";
            r.rig.Choose(Ann, place, "From the crates");
            InHall(r, Bob, c, FittingKind.Showroom);
            InHall(r, Cor, c, FittingKind.Showroom);
            string key = KeyOf(c, FittingKind.Showroom);
            r.rig.Choose(Bob, key, "Take the crate along");
            r.rig.Choose(Bob, key, "Have it brought");
            r.rig.Choose(Cor, key, "Take the crate along");
            life.Freight.PutDown(life.Player(Cor));
            r.rig.Choose(Cor, key, "Fetch it here");
            Check(life.Companies.OrdersOf(3).Count == 1, "Cor ordered a lamp");
            StoreReplay replay = new StoreReplay(r.rig);
            Check(replay.money.TryGetValue(WalletAccounts.ForAccount(2), out long moved) && moved == r.Bank(Bob) - 5000000, "what is stored is what Bob paid");
            Rig back = Make(0, replay.data, r);
            Company same = back.rig.life.Companies.Find(c.id);
            Fitting show = PartOf(same, FittingKind.Showroom);
            Check(same.type.id == CompanyTypes.Furniture && show != null && show.places[0].item == "f_lamp" && show.places[0].amount == 0 && PartOf(same, FittingKind.Workbench) != null, "the company is the same after a restart");
            int bobs = 0;
            foreach (Crate crate in back.rig.life.Freight.Crates)
            {
                bobs += FreightWorld.OwnerOf(crate) == 2 ? 1 : 0;
            }
            Home h = back.World.Look(home);
            Check(CratesNow(back) == 2 && bobs == 1 && h.pieces.Count == 1 && h.pieces[0].state == PieceState.Coming, "every lamp is there once");
            Check(back.rig.life.Companies.OrdersOf(3).Count == 1, "and the order still waits");
            back.rig.now = back.rig.now.AddMinutes(30);
            back.rig.Pass(6f);
            Check(h.pieces.Count == 0 && CratesNow(back) == 3, "the delivery comes after the restart");
        }
    }
}
