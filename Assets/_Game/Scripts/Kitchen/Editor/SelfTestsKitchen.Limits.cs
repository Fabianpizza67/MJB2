using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Kitchen.EditorTools
{
    /// <summary>What the town spends at tables, what guests want, and food that goes off while somebody has it.</summary>
    public static partial class SelfTestsKitchen
    {
        /// <summary>Guests who wait have money with them that nobody else can count on any more.</summary>
        private static void LastMoney()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, FittingKind.Table, FittingKind.Table, FittingKind.Table);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Fitting shelf = Of(c, FittingKind.Shelf);
            Stand(rig, c, shelf, Ann);
            rig.Give(Ann, "tomato_soup", 3);
            all.PutGoods(ann, c, shelf, 0, "tomato_soup", 3);
            long market = all.MarketPrice("tomato_soup");
            long plate = market + CompanyRules.Part(market, rig.life.config.kitchen.table_extra_percent);
            rig.life.config.company.npc_shop_cents_per_day = (int)(plate * 2 + plate / 2);
            int came = 0;
            foreach (Fitting table in c.fittings.FindAll(f => f.kind == FittingKind.Table && f.placed))
            {
                came += all.GuestComes(c, table) != null ? 1 : 0;
            }
            Check(came == 2, "three tables, but the town has money for two plates here: " + came + " guests");
            all.SetPrice(ann, c, "tomato_soup", (market / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            for (int i = 0; i < 2; i++)
            {
                GuestOrder g = all.Guests[0];
                At(rig, c, FittingKind.Register, "guest " + g.id);
                rig.places[Ann] = ShopFloor.World(ShopFloor.Of(c.premises.building), g.table, 1f);
                MenuPage page = rig.life.Open(Ann, "table:" + c.id + "." + g.table.id, out _);
                rig.life.Choose(Ann, page.key, page.serial, "serve", string.Empty, out _);
            }
            long spent = all.TownSpent(DutchTime.Day(rig.now));
            Check(all.Guests.Count == 0 && spent == plate * 2 && spent <= rig.life.config.company.npc_shop_cents_per_day, "together they pay no more than the limit of the shop: " + spent);
            Check(all.GuestComes(c, Of(c, FittingKind.Table)) == null, "and then nobody comes any more today");
        }

        private static void OnlyCooked()
        {
            LifeRig rig = Open(out _, out Company c, FittingKind.Table);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Fitting shelf = Of(c, FittingKind.Shelf);
            Stand(rig, c, shelf, Ann);
            rig.Give(Ann, "apple", 5);
            all.PutGoods(ann, c, shelf, 0, "apple", 5);
            GuestOrder nobody = null;
            for (int i = 0; i < 20; i++)
            {
                nobody = nobody ?? all.GuestComes(c, Of(c, FittingKind.Table));
            }
            Check(nobody == null, "nobody sits down at a table for an apple");
            rig.Give(Ann, "omelette", 1);
            all.PutGoods(ann, c, shelf, 1, "omelette", 1);
            GuestOrder g = all.GuestComes(c, Of(c, FittingKind.Table));
            Check(g != null && g.dish == "omelette", "but they do for something that was cooked");
        }

        /// <summary>Food goes off at its time, also when it is set apart for somebody.</summary>
        private static void WentOff()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, FittingKind.Table);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Fitting shelf = Of(c, FittingKind.Shelf);
            Stand(rig, c, shelf, Ann, Bob);
            all.SetOpen(ann, c, true);
            rig.life.config.kitchen.phone_waits_seconds = 1000000f;
            rig.life.config.kitchen.guest_waits_seconds = 1000000f;
            rig.Give(Ann, "omelette", 6);
            all.PutGoods(ann, c, shelf, 0, "omelette", 6);
            StockPlace s = shelf.places[0];
            all.SetWay(c, CompanyKitchen.Phone, true);
            string ordered = rig.Choose(Bob, "dishes:" + c.id, Items.Find("omelette").name);
            all.TakeGoods(rig.life.Player(Bob), c, shelf, 0, 2);
            GuestOrder g = all.GuestComes(c, Of(c, FittingKind.Table));
            At(rig, c, FittingKind.Register, "guest " + (g != null ? g.id : 0));
            Stand(rig, c, shelf, Bob);
            Check(g != null && s.reserved == 4 && all.BasketOf(Bob) != null, "one by phone, two in a basket and one on a plate are set apart: " + s.reserved + " (" + ordered + ")");
            long bob = wallet.GetBank(Wallets.PlayerAccount(Bob)) + wallet.GetCash(Wallets.PlayerAccount(Bob));
            rig.told.Clear();
            rig.now = rig.now.AddHours(Items.Find("omelette").keeps + 1f);
            rig.Pass(25f);
            Check(shelf.places[0].item == Items.Spoiled && shelf.places[0].amount == 6 && shelf.places[0].reserved == 0, "all six went off at their time");
            Check(all.BasketOf(Bob) == null && !HasOrder(all, 2) && rig.told.Exists(t => t.StartsWith(Bob + ":") && t.Contains("went off")), "the basket is empty, the order is over, and Bob hears why");
            string fetch = At(rig, c, FittingKind.Register, "fetch 1", Bob);
            Check(rig.Count(Bob, "omelette") == 0 && wallet.GetBank(Wallets.PlayerAccount(Bob)) + wallet.GetCash(Wallets.PlayerAccount(Bob)) == bob, "nobody pays for it: " + fetch);
        }

        private static bool HasOrder(CompanyWorld all, long customer)
        {
            foreach (GuestOrder g in all.Guests)
            {
                if (g.customer == customer)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
