using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Kitchen;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Grocery shops: what only they can import, price tags, a cashier or a self-checkout, and what it is good for.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void Groceries()
        {
            LifeRig rig = OpenKind(CompanyTypes.Grocery, out TestWalletService wallet, out Company c, FittingKind.Crate, FittingKind.SelfCheckout);
            CompanyWorld all = rig.life.Companies;
            string start = all.Found(rig.life.Player(Bob), "Groene Hoek", out Company plain) ?? all.Rent(rig.life.Player(Bob), plain, Shop + 1);
            Check(start == null, "Bob has a normal shop: " + start);
            all.PutIn(rig.life.Player(Bob), plain, 100000);
            rig.desk = DeskKind.Wholesale;

            // Every special thing: for sale to a grocery shop only, never in the supermarket, and good for a dish.
            string wrong = string.Empty;
            List<string> kitchen = Recipes.Ingredients();
            int special = 0;
            int cooking = 0;
            string mine = rig.Read(Ann, "wholesale:" + c.id + ".b");
            string his = rig.Read(Bob, "wholesale:" + plain.id + ".b");
            foreach (ItemDef def in Items.All)
            {
                GoodsEntry g = def.clothes == null ? rig.life.config.goods.Of(def.id) : null;
                if (g == null || !g.grocer)
                {
                    continue;
                }
                special++;
                cooking += kitchen.Contains(def.id) ? 1 : 0;
                bool ok = mine.Contains(def.name) && !his.Contains(def.name) && !System.Array.Exists(rig.life.config.shops.supermarket, p => p.item == def.id) && all.WholesalePrice(def.id) > 0
                    && all.WholesalePrice(def.id) < all.MarketPrice(def.id) && all.BuyCrate(rig.life.Player(Bob), plain, def.id, false).Contains("only sells that to grocery shops");
                wrong += ok ? string.Empty : " " + def.id;
            }
            Check(special >= 10 && cooking >= 8 && wrong.Length == 0, special + " things only for grocery shops, " + cooking + " of them for cooking; not right:" + wrong);
            Check(mine.Contains("Bag of flour") && !mine.Contains("Clothes: choose"), "and the normal goods, without clothes");
            foreach (Recipe r in Recipes.All)
            {
                long goods = 0;
                bool rare = false;
                foreach (Need n in r.needs)
                {
                    rare |= rig.life.config.goods.Of(n.item).grocer;
                    goods += all.MarketPrice(n.item) * n.amount;
                }
                Check(!rare || all.MarketPrice(r.id) * r.makes > goods, r.id + " is worth more than what goes in: " + all.MarketPrice(r.id) * r.makes + " and " + goods);
            }

            // By hand onto the shelf, with a price tag, and bought at the self-checkout.
            rig.desk = null;
            Enter(rig, c, FittingKind.Shelf, Ann, Bob, Cor);
            Fill(rig, c, 0, "rice", 5, "1,50");
            Fill(rig, c, 1, "tomato.2", 5, "0,60");
            Fitting shelf = Of(c, FittingKind.Shelf);
            Check(shelf.places[0].price == 150 && shelf.places[1].price == 60 && rig.Read(Bob, "shelf:" + c.id + "." + shelf.id).Contains("Tomato (2 stars)"), "stocked by hand, with the owner's prices");
            all.TakeGoods(rig.life.Player(Bob), c, shelf, 0, 1);
            all.TakeGoods(rig.life.Player(Bob), c, shelf, 1, 3);
            rig.places[Ann] = new UnityEngine.Vector3(0f, 0f, 900f);
            Enter(rig, c, FittingKind.Register, Bob);
            Check(rig.Read(Bob, Use(c, FittingKind.Register)).Contains("Nobody is at the counter"), "nobody at the counter");
            Enter(rig, c, FittingKind.SelfCheckout, Bob);
            long bank = wallet.GetBank(Wallets.PlayerAccount(Bob));
            rig.Choose(Bob, Use(c, FittingKind.SelfCheckout), "Scan your things");
            rig.Pass(4f * rig.life.config.company.scan_seconds - 1f);
            Check(rig.Choose(Bob, Use(c, FittingKind.SelfCheckout), "Pay").Contains("no row"), "four things take a while");
            rig.Pass(2f);
            string paid = rig.Choose(Bob, Use(c, FittingKind.SelfCheckout), "Pay with your bank card");
            Check(bank - wallet.GetBank(Wallets.PlayerAccount(Bob)) == 330 && rig.Count(Bob, "rice") == 1 && rig.Count(Bob, "tomato.2") == 3, "paid: " + paid);

            // The town buys here too, and hired people fill the shelf.
            LifeChange change = new LifeChange();
            all.PutInCrates(change, c, "crisps", 40, 0);
            rig.life.Store(change);
            all.HireWorkers(rig.life.Player(Ann), c, true);
            for (int i = 0; i < 20; i++)
            {
                all.WorkerStep(60f);
            }
            Check(System.Array.Exists(shelf.places, s => s != null && s.item == "crisps"), "town workers fill the shelf");
            Check(SoldToTown(rig, c, 3) > 0 && all.DayOf(c.id, Tuesday).npc <= rig.life.config.company.npc_shop_cents_per_day, "and the town buys, within the limits");
        }
    }
}
