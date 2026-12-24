using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Stars, what goods are worth, and food that goes off wherever it is.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void Goods()
        {
            ItemDef two = Items.WithStars("tomato", 2);
            Check(two.id == "tomato.2" && two.star == 2 && two.plain == "tomato" && Items.WithStars("tomato.3", 1).id == "tomato" && Items.WithStars("soda", 3).id == "soda" && two.hunger > Items.Find("tomato").hunger,
                "better food is an item of its own that fills more");
            GoodsRules rules = new GoodsRules();
            Check(rules.ValueOf("tomato") == 55 && rules.ValueOf("tomato.2") == 72 && rules.ValueOf("tomato.3") == 94 && rules.ValueOf("pistol") == 0 && !rules.TownBuys("wheat"), "what goods are worth, with stars");
            GoodsRules old = new GoodsRules { list = new[] { new GoodsEntry("tomato", 80, true) } };
            Check(old.ValueOf("tomato") == 80 && old.ValueOf("egg") == 40, "a file without the newest goods gets their numbers from the game");

            LifeRig rig = Open(out TestWalletService wallet, out Company c, 100000);
            CompanyWorld all = rig.life.Companies;
            bool dear = true;
            for (int i = 0; i < Items.All.Length; i++)
            {
                GoodsEntry g = rules.Of(Items.All[i].id);
                long buy = all.WholesalePrice(Items.All[i].id);
                dear &= g == null || g.export_percent <= 0f || buy == 0 || buy > CompanyRules.Part(g.cents, g.export_percent);
                dear &= Items.All[i].star == 1 || buy == 0;
            }
            Check(dear, "the harbour never buys for more than it sells, and brings in no stars");

            // Fresh milk in the pockets, on the shelf, to a customer: the hour stays with it.
            Fill(rig, c, 0, "milk", 5, "1.00");
            Fitting shelf = Of(c, FittingKind.Shelf);
            int first = shelf.places[0].mark;
            Check(first == Marks.Fresh(Items.Find("milk"), rig.now) && first > 0, "milk from the pockets keeps the minute at which it goes off");
            rig.now = rig.now.AddHours(100d);
            Fill(rig, c, 0, "milk", 5, "1.00");
            int joined = shelf.places[0].mark;
            Check(joined > first && joined < Marks.Fresh(Items.Find("milk"), rig.now), "old and new on one place share a number in between");
            Enter(rig, c, FittingKind.Shelf, Bob);
            all.TakeGoods(rig.life.Player(Bob), c, shelf, 0, 1);
            Enter(rig, c, FittingKind.Register, Bob);
            all.Checkout(rig.life.Player(Bob), c, false);
            Pack bob = rig.life.Items.PackOf(rig.life.OwnerOf(Bob));
            int slot = 0;
            while (bob.ItemAt(slot) != "milk")
            {
                slot++;
            }
            Check(bob.MarkAt(slot) == joined, "a customer gets it as old as it is");

            // Storage crate and back to the shelf.
            all.BuyFitting(rig.life.Player(Ann), c, FittingKind.Crate);
            Fitting crate = Of(c, FittingKind.Crate);
            crate.placed = true;
            LifeChange change = new LifeChange();
            change.Write(LifeTables.Fittings, crate.id, c.id, (int)crate.kind, 0, 0, 0, true);
            all.PutInCrates(change, c, "tomato", 30, 5000);
            all.PutInCrates(change, c, "tomato", 30, 7000);
            all.TakeFromCrates(change, c, "tomato", 10, out int mark);
            rig.life.Store(change);
            Check(mark == 6000 && all.InCrates(c, "tomato") == 50, "crates join and give back the number");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Company again = next.life.Companies.Find(c.id);
            Check(next.life.Companies.InCrates(again, "tomato") == 50 && Of(again, FittingKind.Shelf).places[0].mark == joined, "goods and their numbers are the same after a restart");

            // Time passes: it goes off, everywhere, and nothing is lost or made.
            all.PutIn(rig.life.Player(Ann), c, 60000);
            int milk = shelf.places[0].amount;
            rig.now = rig.now.AddDays(20);
            rig.Pass(45f, 1f);
            Check(shelf.places[0].item == Items.Spoiled && shelf.places[0].amount == milk && shelf.places[0].price == 0 && all.InCrates(c, Items.Spoiled) == 50, "food that is too old is spoiled food, as many as it was");
            Check(bob.Count("milk") == 0 && bob.Count(Items.Spoiled) == 1, "also in the pockets");
            Check(all.MarketPrice(Items.Spoiled) == 0 && all.TakeGoods(rig.life.Player(Bob), c, shelf, 0, 1).Length > 0 && all.BasketOf(Bob) == null, "nobody can buy it");
            Enter(rig, c, FittingKind.Shelf, Ann);
            rig.Choose(Ann, "place:" + c.id + "." + shelf.id + ".0", "Throw it all away");
            Check(shelf.places[0] == null && all.InCrates(c, Items.Spoiled) == 50, "one click throws it away");
            LifeDatabase.Same("goods with stars and hours", rig);
        }
    }
}
