using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Clothing shops: buying at the harbour, racks, mannequins, the fitting room, a cashier or a self-checkout, and the people of the town.</summary>
    public static partial class SelfTestsCompanies
    {
        /// <summary>The group for clothing and grocery shops, apart so it is quick.</summary>
        public static void RunShops()
        {
            ClothesStock();
            ClothesCustomers();
            ClothesTown();
            Designs();
            Groceries();
        }

        /// <summary>Ann has an open shop of this kind with a register, a first shelf or rack, and more fittings.</summary>
        private static LifeRig OpenKind(string kind, out TestWalletService wallet, out Company c, params FittingKind[] more)
        {
            wallet = LifeRig.Money(5000000, 5000000);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            CompanyWorld all = rig.life.Companies;
            all.Hour = () => 12f;
            all.Watched = b => false;
            string no = all.Found(rig.life.Player(Ann), "Anns Zaak", out c, kind) ?? all.Rent(rig.life.Player(Ann), c, Shop);
            Check(no == null, "a new " + kind + " is there: " + no);
            all.PutIn(rig.life.Player(Ann), c, 3000000);
            Enter(rig, c, FittingKind.Register, Ann, Bob, Cor);
            foreach (FittingKind k in more)
            {
                string answer = all.BuyFitting(rig.life.Player(Ann), c, k);
                Fitting f = c.fittings[c.fittings.Count - 1];
                float x = 0f, z = -4f;
                if (!f.placed && ShopFloor.Find(ShopFloor.Of(Shop), c.fittings, k, ref x, ref z, 0))
                {
                    answer = all.Place(Ann, f.id, x, z, 0);
                }
                Check(f.kind == k && f.placed, ShopFloor.NameOf(k) + " stands in the shop: " + answer);
            }
            all.SetOpen(rig.life.Player(Ann), c, true);
            return rig;
        }

        private static string Wear(ClothesSlot slot, int number, int colour = 0)
        {
            ClothesKind kind = ClothesCatalog.At(slot, number);
            return ClothesCatalog.ItemOf(kind, kind.colours[colour]);
        }

        private static string Use(Company c, FittingKind kind)
        {
            return (kind == FittingKind.FittingRoom ? "fitroom:" : kind == FittingKind.SelfCheckout ? "scan:" : kind == FittingKind.Register ? "till:" : "shelf:") + c.id + "." + Of(c, kind).id;
        }

        private static void ClothesStock()
        {
            LifeRig rig = OpenKind(CompanyTypes.Clothing, out TestWalletService wallet, out Company c, FittingKind.Crate, FittingKind.Shelf, FittingKind.MannequinMan);
            CompanyWorld all = rig.life.Companies;
            Check(Of(c, FittingKind.ClothesRack) != null && c.fittings.Find(f => f.kind == FittingKind.ClothesRack).placed, "it starts with a rack");
            rig.desk = DeskKind.KeyCounter;
            string hardware = rig.Read(Ann, "hardware:" + c.id);
            Check(hardware.Contains("Fitting room") && hardware.Contains("Mannequin, woman") && hardware.Contains("Self-checkout") && !hardware.Contains("Showroom") && !hardware.Contains("Oven"), "it can buy what fits a clothing shop: " + hardware.Replace("\n", " | "));

            // The harbour: part of the body, kind, colour.
            rig.desk = DeskKind.Wholesale;
            ClothesKind shirt = ClothesCatalog.At(ClothesSlot.Top, 1);
            string red = Wear(ClothesSlot.Top, 1);
            string other = Wear(ClothesSlot.Top, 1, 1);
            string wholesale = rig.Read(Ann, "wholesale:" + c.id + ".b");
            Check(wholesale.Contains("Clothes: choose") && !wholesale.Contains(Items.Find(red).name), "the harbour does not list every colour on one page");
            rig.Choose(Ann, "wholesale:" + c.id + ".b", "Clothes: choose");
            Check(rig.Read(Ann, "import:" + c.id + ".b").Contains(ClothesCatalog.SlotNames[(int)ClothesSlot.Top]) && rig.Read(Ann, "import:" + c.id + ".b." + (int)ClothesSlot.Top).Contains(shirt.name), "first the part of the body, then the kind");
            long before = wallet.GetBank(c.Account);
            string key = "import:" + c.id + ".b." + (int)ClothesSlot.Top + ".1";
            string colour = ClothesCatalog.ColourName(shirt.colours[0]);
            string bought = rig.Choose(Ann, key, char.ToUpperInvariant(colour[0]) + colour.Substring(1));
            long price = all.WholesalePrice(red);
            int pieces = rig.life.config.clothes.crate_pieces;
            Check(price == CompanyRules.Part(all.MarketPrice(red), 50f) && all.MarketPrice(red) == rig.life.config.clothes.Of(shirt).cents && before - wallet.GetBank(c.Account) >= price * pieces, "half of what it is worth, from the account of the company: " + bought);
            rig.Pass(rig.life.config.company.delivery_minutes * 60f + 5f);
            Check(all.InCrates(c, red) == pieces, "a crate of one colour came: " + all.InCrates(c, red) + " / " + bought);
            all.BuyCrate(rig.life.Player(Ann), c, other, true);
            rig.Pass(rig.life.config.company.delivery_minutes * 60f + 5f);

            // Nobody else can buy clothes there.
            string no = all.Found(rig.life.Player(Bob), "Groene Hoek", out Company plain) ?? all.Rent(rig.life.Player(Bob), plain, Shop + 1);
            Check(no == null, "Bob has a normal shop: " + no);
            all.PutIn(rig.life.Player(Bob), plain, 100000);
            Check(no == null && all.BuyCrate(rig.life.Player(Bob), plain, red, false).Contains("only sells clothes to clothing shops") && !rig.Read(Bob, "wholesale:" + plain.id).Contains("Clothes: choose")
                && rig.Read(Bob, "import:" + plain.id + ".b").Contains("only sells clothes"), "the harbour has no clothes for other shops");
            rig.desk = null;

            // On the rack, never on a shelf.
            Fitting rack = Of(c, FittingKind.ClothesRack);
            Enter(rig, c, FittingKind.ClothesRack, Ann, Bob, Cor);
            string hung = rig.Choose(Ann, "place:" + c.id + "." + rack.id + ".0", ItemService.Amount(red, pieces));
            Check(rack.places[0] != null && rack.places[0].item == red && rack.places[0].amount == pieces && rack.places[0].price == all.MarketPrice(red) || rack.places[0]?.price > 0, "out of the crate onto the rack, with a first price: " + hung + " / " + rig.Read(Ann, "place:" + c.id + "." + rack.id + ".0").Replace("\n", " | "));
            rig.Choose(Ann, "place:" + c.id + "." + rack.id + ".1", ItemService.Amount(other, pieces));
            all.SetPrice(rig.life.Player(Ann), c, red, "7");
            Check(rack.places[0].price == 700 && rack.places[1].price != 700, "a price for one colour");
            string every = rig.Choose(Ann, "place:" + c.id + "." + rack.id + ".0", "every colour", "8,50");
            Check(rack.places[0].price == 850 && rack.places[1].price == 850, "or for all colours together: " + every);
            Fitting shelf = Of(c, FittingKind.Shelf);
            rig.Give(Ann, other);
            Check(all.PutGoods(rig.life.Player(Ann), c, shelf, 0, other, 1) != null && shelf.places[0] == null, "clothes do not lie on a shelf");
            rig.Give(Ann, "apple");
            all.PutGoods(rig.life.Player(Ann), c, rack, 5, "apple", 1);
            Check(rack.places[5] == null, "and apples do not hang on a rack");

            // Worn clothes are not sold.
            string worn = Wear(ClothesSlot.Top, 2);
            LifeChange change = new LifeChange();
            Check(rig.life.Items.PackOf(rig.life.Player(Ann).owner).Put(Items.Find(worn), 1, change, ClothesMark.Make(300, 0)), "Ann has a worn shirt");
            rig.life.Items.Done(rig.life.Player(Ann).owner, change);
            string refused = all.PutGoods(rig.life.Player(Ann), c, rack, 5, worn, 1);
            Check(refused.Contains("Only new clothes") && rack.places[5] == null && rig.Count(Ann, worn) == 1, "worn clothes cannot be sold: " + refused);

            // The mannequin.
            Fitting doll = Of(c, FittingKind.MannequinMan);
            Enter(rig, c, FittingKind.MannequinMan, Ann, Bob, Cor);
            float pull = all.Pull(c);
            string dressed = rig.Choose(Ann, "shelf:" + c.id + "." + doll.id + "." + (int)ClothesSlot.Top, "From your pockets");
            Check(doll.places[(int)ClothesSlot.Top] != null && rig.Count(Ann, other) == 0, "a mannequin wears one new shirt out of the pocket: " + dressed);
            Check(Math.Abs(all.Pull(c) - pull) < 0.0001f, "one thing on it does not bring people");
            foreach (string piece in new[] { Wear(ClothesSlot.Bottom, 1), Wear(ClothesSlot.Shoes, 1) })
            {
                rig.Give(Ann, piece);
                rig.Choose(Ann, "shelf:" + c.id + "." + doll.id + "." + (int)ClothesCatalog.Of(piece).slot, "From your pockets");
            }
            Check(all.Pull(c) > pull * 1.05f, "three things do: " + pull + " to " + all.Pull(c));
            Check(rig.Read(Bob, "shelf:" + c.id + "." + doll.id).Contains(Items.Find(other).name) && all.TakeGoods(rig.life.Player(Bob), c, doll, (int)ClothesSlot.Top, 1) != null && all.BasketOf(Bob) == null, "customers see it, and cannot take it");
            int crates = all.InCrates(c, other);
            rig.Choose(Ann, "shelf:" + c.id + "." + doll.id + "." + (int)ClothesSlot.Top, "Take it off");
            Check(doll.places[(int)ClothesSlot.Top] == null && all.InCrates(c, other) == crates + 1, "undressed, back in the storage");

            Company again = new LifeRig(null, new StoreReplay(rig).data).life.Companies.Find(c.id);
            Check(again.type.id == CompanyTypes.Clothing && Of(again, FittingKind.ClothesRack).places[0].price == 850 && Of(again, FittingKind.MannequinMan).places[(int)ClothesSlot.Bottom] != null, "all of it is there after a restart");
        }

        private static string Worn(WornClothes look, ClothesSlot slot)
        {
            ClothesKind kind = ClothesCatalog.At(slot, look.Kind(slot));
            return kind != null ? ClothesCatalog.ItemOf(kind, look.Colour(slot)) : null;
        }

        private static void Hang(LifeRig rig, Company c, int place, string item, int amount, long price)
        {
            Of(c, FittingKind.ClothesRack).places[place] = new StockPlace { item = item, amount = amount, price = price };
        }

        private static void ClothesCustomers()
        {
            LifeRig rig = OpenKind(CompanyTypes.Clothing, out TestWalletService wallet, out Company c, FittingKind.FittingRoom, FittingKind.SelfCheckout);
            CompanyWorld all = rig.life.Companies;
            Dictionary<ulong, WornClothes> seen = new Dictionary<ulong, WornClothes>();
            rig.life.Clothing.LooksOf = client => new CharacterLooks { top = 7, bottom = 3 };
            rig.life.Clothing.Show = (client, look) => seen[client] = look;
            rig.life.Clothing.Join(rig.life.Player(Bob));
            string shirt = Wear(ClothesSlot.Top, 5);
            string coat = Wear(ClothesSlot.Jacket, 5);
            Hang(rig, c, 0, shirt, 4, 1000);
            Hang(rig, c, 1, coat, 4, 9000);
            Fitting rack = Of(c, FittingKind.ClothesRack);
            Enter(rig, c, FittingKind.ClothesRack, Ann, Bob, Cor);
            string took = all.TakeGoods(rig.life.Player(Bob), c, rack, 0, 1);
            all.TakeGoods(rig.life.Player(Bob), c, rack, 1, 1);
            Check(all.BasketOf(Bob)?.Things == 2 && rig.Read(Bob, "shelf:" + c.id + "." + rack.id + ".b").Contains("fitting room"), "two things over the arm: " + took);

            // Trying on.
            string own = rig.life.Clothing.Of(rig.life.Player(Bob).owner).On(ClothesSlot.Top)?.item;
            Enter(rig, c, FittingKind.FittingRoom, Bob);
            string tried = rig.Choose(Bob, Use(c, FittingKind.FittingRoom), "Try on: " + Items.Find(shirt).name);
            Check(Worn(seen[Bob], ClothesSlot.Top) == shirt && rig.life.Clothing.Of(rig.life.Player(Bob).owner).On(ClothesSlot.Top)?.item == own && rig.Count(Bob, shirt) == 0, "it is seen on Bob, and is not Bob's: " + tried);
            rig.Choose(Bob, Use(c, FittingKind.FittingRoom), "Try on: " + Items.Find(coat).name);
            Check(Worn(seen[Bob], ClothesSlot.Jacket) == coat && Worn(seen[Bob], ClothesSlot.Top) == shirt, "a coat over it");
            rig.Choose(Bob, Use(c, FittingKind.FittingRoom), "Take off again: " + Items.Find(shirt).name);
            Check(Worn(seen[Bob], ClothesSlot.Top) == own, "and the own shirt again");
            Check(rig.Choose(Cor, Use(c, FittingKind.FittingRoom), "Try on") != null && !seen.ContainsKey(Cor), "Cor has nothing to try");

            // Nobody at the counter.
            Enter(rig, c, FittingKind.Register, Bob);
            rig.places[Ann] = new UnityEngine.Vector3(0f, 0f, 900f);
            string bob = Wallets.PlayerAccount(Bob);
            long money = wallet.GetBank(bob);
            Check(rig.Read(Bob, Use(c, FittingKind.Register)).Contains("Nobody is at the counter") && rig.Choose(Bob, Use(c, FittingKind.Register), "bank card").Contains("no row") && wallet.GetBank(bob) == money, "nobody at the counter: not paid there");

            // The self-checkout takes time.
            Enter(rig, c, FittingKind.SelfCheckout, Bob, Cor);
            Check(rig.Choose(Bob, Use(c, FittingKind.SelfCheckout), "Pay").Contains("no row"), "first everything has to be scanned");
            rig.Choose(Bob, Use(c, FittingKind.SelfCheckout), "Scan your things");
            Check(rig.Read(Bob, Use(c, FittingKind.SelfCheckout)).Contains("0 of 2") && rig.Read(Cor, Use(c, FittingKind.SelfCheckout)).Contains("Take something first"), "scanning starts");
            rig.Pass(2.1f, 2.1f);
            Check(rig.Read(Bob, Use(c, FittingKind.SelfCheckout)).Contains("1 of 2") && rig.Choose(Bob, Use(c, FittingKind.SelfCheckout), "Pay").Contains("no row"), "one after two seconds");
            rig.Pass(2.1f, 2.1f);
            long till = wallet.GetBank(c.Account);
            string paid = rig.Choose(Bob, Use(c, FittingKind.SelfCheckout), "Pay with your bank card");
            Check(wallet.GetBank(bob) == money - 10000 && wallet.GetBank(c.Account) > till && rig.Count(Bob, shirt) == 1 && rig.Count(Bob, coat) == 1 && all.BasketOf(Bob) == null, "paid for both: " + paid);
            Check(Worn(seen[Bob], ClothesSlot.Jacket) != coat, "what was tried on goes in the bag");
            Pack pack = rig.life.Items.PackOf(rig.life.Player(Bob).owner);
            for (int i = 0; i < pack.Size; i++)
            {
                Check(pack.ItemAt(i) != coat || pack.MarkAt(i) == 0, "and is new");
            }

            // Changing into it in the fitting room.
            Enter(rig, c, FittingKind.FittingRoom, Bob);
            string on = rig.Choose(Bob, Use(c, FittingKind.FittingRoom), "Put on: " + Items.Find(coat).name);
            Check(Worn(seen[Bob], ClothesSlot.Jacket) == coat && rig.Count(Bob, coat) == 0, "now Bob wears the coat: " + on);

            // With Ann in the shop the counter works.
            Enter(rig, c, FittingKind.Register, Ann);
            Enter(rig, c, FittingKind.ClothesRack, Cor);
            all.TakeGoods(rig.life.Player(Cor), c, rack, 0, 1);
            Enter(rig, c, FittingKind.Register, Cor);
            string cash = rig.Choose(Cor, Use(c, FittingKind.Register), "Pay with cash");
            Check(rig.Count(Cor, shirt) == 1 && all.BasketOf(Cor) == null, "with somebody at the counter it is paid there: " + cash);
            Check(rack.places[0].amount == 2 && rack.places[0].reserved == 0 && rack.places[1].amount == 3, "the rack is right: " + rack.places[0].amount + " and " + rack.places[1].amount);
        }

        private static long SoldToTown(LifeRig rig, Company c, int hours)
        {
            long before = rig.life.Companies.DayOf(c.id, Tuesday).npc;
            for (int i = 0; i < hours * 60; i++)
            {
                rig.life.Companies.DemandStep(60f);
            }
            return rig.life.Companies.DayOf(c.id, Tuesday).npc - before;
        }

        private static void ClothesTown()
        {
            LifeRig rig = OpenKind(CompanyTypes.Clothing, out TestWalletService wallet, out Company c, FittingKind.Crate);
            CompanyWorld all = rig.life.Companies;
            for (int i = 0; i < 6; i++)
            {
                string item = Wear(i < 3 ? ClothesSlot.Top : ClothesSlot.Jacket, i + 1);
                Hang(rig, c, i, item, 500, all.MarketPrice(item) * 8 / 10);
            }
            float all6 = all.Pull(c);
            string second = Wear(ClothesSlot.Top, 1, 1);
            Hang(rig, c, 6, second, 500, all.MarketPrice(second) * 8 / 10);
            Check(Math.Abs(all.Pull(c) - all6) < 0.0001f, "the same shirt in another colour is not more choice");
            long limit = rig.life.config.company.npc_shop_cents_per_day;
            rig.places[Ann] = new UnityEngine.Vector3(0f, 0f, 900f);
            Check(SoldToTown(rig, c, 4) == 0, "without anybody at the counter nobody can pay");

            // Town workers stand at the counter, fill the rack, and get paid for it.
            Fitting rack = Of(c, FittingKind.ClothesRack);
            LifeChange change = new LifeChange();
            all.PutInCrates(change, c, Wear(ClothesSlot.Top, 9), 8, 0);
            rig.life.Store(change);
            rack.places[6] = null;
            string hired = all.HireWorkers(rig.life.Player(Ann), c, true);
            for (int i = 0; i < 30; i++)
            {
                all.WorkerStep(60f);
            }
            Check(Array.Exists(rack.places, s => s != null && s.item == Wear(ClothesSlot.Top, 9) && s.price > 0), "they fill the rack from the storage: " + hired);
            long bill = c.workers.Bill;
            long sold = SoldToTown(rig, c, 1);
            long cost = c.workers.Bill - bill;
            Check(sold > 0 && cost > 0 && cost < sold / 4, "they sell, and helping customers is paid: " + sold + " sold, " + cost + " for them");
            Enter(rig, c, FittingKind.Register, Ann);
            bill = c.workers.Bill;
            long helped = SoldToTown(rig, c, 4);
            Check(helped > 3000 && c.workers.Bill == bill, "with Ann at the counter the workers are not paid for it: " + helped);
            Check(all.DayOf(c.id, Tuesday).npc <= limit && all.DayOf(c.id, Tuesday).npc > limit / 2, "and the limit of the day stays: " + all.DayOf(c.id, Tuesday).npc + " of " + limit);

            LifeRig quiet = OpenKind(CompanyTypes.Clothing, out _, out Company alone, FittingKind.SelfCheckout);
            Hang(quiet, alone, 0, Wear(ClothesSlot.Top, 3), 500, quiet.life.Companies.MarketPrice(Wear(ClothesSlot.Top, 3)) / 2);
            quiet.places[Ann] = new UnityEngine.Vector3(0f, 0f, 900f);
            Check(SoldToTown(quiet, alone, 6) > 0, "a self-checkout is enough for the town too");
        }
    }
}
