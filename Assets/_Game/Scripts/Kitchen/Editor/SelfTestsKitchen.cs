using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Kitchen.EditorTools
{
    /// <summary>Kitchens: recipes, cooking step by step, the fridge, guests at tables, orders by phone, dirt, the inspector, and everything after a restart.</summary>
    public static partial class SelfTestsKitchen
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const int Shop = 290;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "kitchen: " + what);
        }

        public static void Run()
        {
            foreach (Action part in new Action[] { RecipeList, Baking, Finding, Cold, Tables, Phoned, Inspecting, LastMoney, OnlyCooked, WentOff, SeenGuests, SeenWorkers, Again })
            {
                try
                {
                    part();
                }
                catch (Exception e)
                {
                    Check(false, part.Method.Name + " stopped: " + e.ToString().Replace("\n", " | ").Replace("\r", string.Empty));
                }
            }
        }

        private static void RecipeList()
        {
            HashSet<string> sets = new HashSet<string>();
            bool items = true;
            bool steps = true;
            bool own = true;
            int basics = 0;
            foreach (Recipe r in Recipes.All)
            {
                items &= Items.Find(r.id) != null && Items.Find(r.id).stars && Items.Find(r.id).stack >= 1 && r.makes > 0;
                List<string> kinds = new List<string>();
                foreach (Need n in r.needs)
                {
                    items &= Items.Find(n.item) != null && n.amount > 0;
                    kinds.Add(n.item);
                }
                kinds.Sort(StringComparer.Ordinal);
                own &= sets.Add(string.Join("+", kinds)) && Recipes.Of(kinds) == r;
                foreach (string s in r.steps)
                {
                    steps &= s == "cut" || s == "mix" || s == "bake" || s == "cook";
                }
                basics += r.known ? 1 : 0;
            }
            Check(items, "every recipe and every ingredient is a real item");
            Check(own, "every recipe has a set of ingredients of its own");
            Check(steps && basics >= 5 && basics < Recipes.All.Length, "known basics and recipes to find: " + basics + " of " + Recipes.All.Length);
            Check(Recipes.Stars(3f, 1f) == 2 && Recipes.Stars(3f, 2f) == 3 && Recipes.Stars(1f, 1f) == 1 && Recipes.Stars(1f, 3f) == 2 && Recipes.Stars(3f, 3f) == 3 && Recipes.Stars(2f, 1f) == 2,
                "three stars need skill and good ingredients");
            Check(Recipes.Points(0.3, 0.45f, 1.2f) == 3 && Recipes.Points(-1.0, 0.45f, 1.2f) == 2 && Recipes.Points(2.0, 0.45f, 1.2f) == 1, "the middle of the bar is best");
        }

        /// <summary>Ann has a restaurant with a full kitchen that is open; Bob stands in it.</summary>
        private static LifeRig Open(out TestWalletService wallet, out Company c, params FittingKind[] kinds)
        {
            wallet = LifeRig.Money(5000000, 5000000);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            CompanyWorld all = rig.life.Companies;
            all.Hour = () => 12f;
            all.Watched = b => false;
            LifePlayer ann = rig.life.Player(Ann);
            string no = all.Found(ann, "Anns Keuken", out c);
            c.type = CompanyTypes.Find("restaurant");
            no = no ?? all.Rent(ann, c, Shop);
            foreach (FittingKind kind in kinds)
            {
                all.BuyFitting(ann, c, kind);
                Fitting f = c.fittings.FindLast(o => o.kind == kind);
                float x = 0f;
                float z = -4f;
                if (ShopFloor.Find(ShopFloor.Of(Shop), c.fittings, kind, ref x, ref z, 0))
                {
                    Stand(rig, c, c.fittings[0], Ann);
                    no = no ?? all.Place(Ann, f.id, x, z, 0);
                }
            }
            Check(no == null, "the test kitchen is there: " + no);
            Stand(rig, c, c.fittings[0], Ann, Bob);
            return rig;
        }

        private static void Stand(LifeRig rig, Company c, Fitting f, params ulong[] who)
        {
            foreach (ulong w in who)
            {
                rig.places[w] = ShopFloor.World(ShopFloor.Of(c.premises.building), f, 1f);
            }
        }

        private static Fitting Of(Company c, FittingKind kind)
        {
            return c.fittings.Find(f => f.kind == kind);
        }

        private static string At(LifeRig rig, Company c, FittingKind kind, string act, ulong who = Ann)
        {
            Fitting f = Of(c, kind);
            Stand(rig, c, f, who);
            string key = (kind == FittingKind.Register ? "till:" : kind == FittingKind.Table ? "table:" : f.places.Length > 0 ? "shelf:" : "station:") + c.id + "." + f.id;
            MenuPage page = rig.life.Open(who, key, out string no);
            if (page == null)
            {
                return "NO PAGE: " + no;
            }
            rig.life.Choose(who, page.key, page.serial, act, string.Empty, out string answer);
            return answer ?? string.Empty;
        }

        private static string Bar(LifeRig rig, Company c, FittingKind kind, double wait)
        {
            At(rig, c, kind, "go");
            rig.clock += wait;
            return At(rig, c, kind, "stop " + rig.life.Companies.JobOf(Ann).bar);
        }

        private static void Baking()
        {
            LifeRig rig = Open(out _, out Company c, FittingKind.Worktop, FittingKind.Oven, FittingKind.Mixer, FittingKind.Crate);
            CompanyWorld all = rig.life.Companies;
            KitchenRules rules = rig.life.config.kitchen;
            rig.Give(Ann, "flour", 4);
            rig.Give(Ann, "butter", 2);
            string answer = At(rig, c, FittingKind.Worktop, "make bread");
            Check(all.JobOf(Ann) != null && rig.Count(Ann, "flour") == 4, "bread is begun, nothing is taken yet: " + answer);
            Check(At(rig, c, FittingKind.Oven, "go").Contains("mixed") && all.JobOf(Ann).step == 0, "the oven does nothing before it is mixed");
            answer = Bar(rig, c, FittingKind.Worktop, 0.2);
            Check(answer.Contains("just begun") && all.JobOf(Ann).step == 0, "a double click does not finish a step: " + answer);
            rig.clock += rules.mix_seconds - 0.2;
            answer = At(rig, c, FittingKind.Worktop, "stop " + all.JobOf(Ann).bar);
            Check(answer.StartsWith("Perfect") && all.JobOf(Ann).step == 1, "in the middle it is perfect: " + answer);
            At(rig, c, FittingKind.Oven, "go");
            int bar = all.JobOf(Ann).bar;
            rig.clock += rules.bake_seconds;
            At(rig, c, FittingKind.Oven, "stop " + (bar - 1));
            Check(all.JobOf(Ann) != null, "an old bar does not count");
            answer = At(rig, c, FittingKind.Oven, "stop " + bar);
            Check(rig.Count(Ann, "bread.2") == 2 && rig.Count(Ann, "flour") == 2 && rig.Count(Ann, "butter") == 1 && all.JobOf(Ann) == null, "two breads with two stars from basic things, ingredients gone once: " + answer);
            At(rig, c, FittingKind.Oven, "stop " + bar);
            Check(rig.Count(Ann, "bread.2") == 2, "the same click again gives nothing");

            // From the storage, the best first, with a machine for one step and bad timing for the other.
            LifeChange change = new LifeChange();
            all.PutInCrates(change, c, "flour.3", 2, 0);
            all.PutInCrates(change, c, "butter", 1, 0);
            rig.life.Store(change);
            At(rig, c, FittingKind.Worktop, "make bread");
            answer = At(rig, c, FittingKind.Mixer, "go");
            Check(answer.StartsWith("Good") && all.JobOf(Ann).step == 1, "the mixer does one step: " + answer);
            At(rig, c, FittingKind.Oven, "go");
            rig.clock += rules.bake_seconds + 3d;
            answer = At(rig, c, FittingKind.Oven, "stop " + all.JobOf(Ann).bar);
            Check(rig.Count(Ann, "bread.2") == 4 && all.InCrates(c, "flour.3") == 0 && all.InCrates(c, "butter") == 0 && rig.Count(Ann, "butter") == 1 && rig.Count(Ann, "flour") == 2, "the best ingredients make up for it: " + answer);

            // Somebody else uses the ingredients in the meantime.
            At(rig, c, FittingKind.Worktop, "make bread");
            Bar(rig, c, FittingKind.Worktop, rules.mix_seconds);
            rig.life.Items.PackOf(rig.life.OwnerOf(Ann)).Take("butter", 1, new LifeChange());
            answer = Bar(rig, c, FittingKind.Oven, rules.bake_seconds);
            Check(rig.Count(Ann, "bread.2") == 4 && rig.Count(Ann, "flour") == 2 && all.JobOf(Ann) == null, "without ingredients nothing comes out: " + answer);
            Check(At(rig, c, FittingKind.Worktop, "make bread", Bob).StartsWith("NO PAGE"), "a guest cannot cook here");
        }

        private static void Finding()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, FittingKind.Worktop);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Recipe tart = Recipes.Find("pear_tart");
            Check(!all.Knows(ann.owner, c, tart) && all.Make(ann, c, tart) == null && all.JobOf(Ann) == null, "a secret recipe cannot be made by who does not know it");
            foreach (string item in new[] { "flour", "butter", "sugar" })
            {
                rig.Give(Ann, item, 3);
            }
            string answer = all.Combine(ann, c, new List<string> { "flour", "sugar" });
            Check(rig.Count(Ann, "flour") == 2 && rig.Count(Ann, "sugar") == 2 && rig.Count(Ann, "butter") == 3, "what becomes nothing costs one of each: " + answer);
            rig.Give(Ann, "pear", 3);
            answer = all.Combine(ann, c, new List<string> { "pear", "sugar", "flour", "butter" });
            Check(all.Knows(ann.owner, c, tart) && all.JobOf(Ann) != null && rig.Count(Ann, "pear") == 3, "found, and it is begun at once: " + answer);

            Recipe cake = Recipes.Find("carrot_cake");
            long before = wallet.GetCash(Wallets.PlayerAccount(Ann)) + wallet.GetBank(Wallets.PlayerAccount(Ann));
            answer = rig.Choose(Ann, "recipes:" + c.id, "carrot cake");
            long paid = before - wallet.GetCash(Wallets.PlayerAccount(Ann)) - wallet.GetBank(Wallets.PlayerAccount(Ann));
            Check(all.Knows(ann.owner, c, cake) && paid == rig.life.config.kitchen.recipe_cents, "bought for " + paid + ": " + answer);
            long bob = rig.life.OwnerOf(Bob);
            c.staff.Add(new Staff { account = bob, state = StaffState.Works, rights = Rights.Cook });
            Check(!all.Knows(bob, c, cake), "the people of the boss do not know it while it is secret");
            rig.Choose(Ann, "recipes:" + c.id, "secret: share it");
            Check(all.Knows(bob, c, cake) != all.Knows(bob, c, tart), "one is shared, the other is still secret");
        }

        private static void Cold()
        {
            LifeRig rig = Open(out _, out Company c, FittingKind.Fridge, FittingKind.Crate);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Fitting fridge = Of(c, FittingKind.Fridge);
            Fitting crate = Of(c, FittingKind.Crate);
            rig.Pass(1f);
            rig.Give(Ann, "omelette", 3);
            Pack pack = rig.life.Items.PackOf(ann.owner);
            int Mark()
            {
                for (int i = 0; i < Pack.Most; i++)
                {
                    if (pack.ItemAt(i) == "omelette")
                    {
                        return pack.MarkAt(i);
                    }
                }
                return 0;
            }
            int fresh = Mark();
            Stand(rig, c, fridge, Ann);
            bool never = true;
            for (int i = 0; i < 20; i++)
            {
                all.PutGoods(ann, c, fridge, 0, "omelette", 3);
                all.TakeBack(ann, c, fridge, 0, 3);
                never &= Mark() <= fresh && Mark() >= fresh - 20;
            }
            Check(never && rig.Count(Ann, "omelette") == 3, "going in and out of the fridge never makes it fresher");
            all.PutGoods(ann, c, fridge, 0, "omelette", 3);
            rig.Give(Ann, "omelette", 3);
            all.PutGoods(ann, c, crate, 0, "omelette", 3);
            float keeps = Items.Find("omelette").keeps;
            rig.now = rig.now.AddHours(keeps * 1.5f);
            rig.Pass(40f);
            Check(crate.places[0].item == Items.Spoiled && fridge.places[0].item == "omelette" && fridge.places[0].amount == 3, "after one and a half times its life it went off in the crate, not in the fridge");
            Check(all.Spoiled(c) == 3, "the inspector sees three spoiled things");
        }

        private static long Sum(TestWalletService wallet, Company c)
        {
            return wallet.GetBank(c.Account) + wallet.GetBank(WalletAccounts.Government);
        }

        private static void Tables()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, FittingKind.Table);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            Fitting shelf = Of(c, FittingKind.Shelf);
            Stand(rig, c, shelf, Ann);
            rig.Give(Ann, "tomato_soup", 3);
            all.PutGoods(ann, c, shelf, 0, "tomato_soup", 3);
            Check(all.GuestComes(c, Of(c, FittingKind.Table)) != null, "a guest who sees soup on the counter sits down");
            GuestOrder g = all.Guests[0];
            long price = shelf.places[0].price;
            long before = Sum(wallet, c);
            string answer = At(rig, c, FittingKind.Table, "serve");
            Check(all.Guests.Count == 1 && shelf.places[0].amount == 3, "no plate, no money: " + answer);
            answer = At(rig, c, FittingKind.Register, "guest " + g.id);
            Check(g.carrier == Ann && shelf.places[0].reserved == 1 && shelf.places[0].amount == 3, "the plate is set apart: " + answer);
            Check(At(rig, c, FittingKind.Register, "guest " + g.id).Contains("faster"), "a plate is taken once");
            answer = At(rig, c, FittingKind.Table, "serve");
            long total = price + CompanyRules.Part(price, rig.life.config.kitchen.table_extra_percent);
            Check(Sum(wallet, c) - before == total && shelf.places[0].amount == 2 && shelf.places[0].reserved == 0 && all.Guests.Count == 0, "the guest pays once, a little more than at the counter: " + answer);
            At(rig, c, FittingKind.Table, "serve");
            Check(Sum(wallet, c) - before == total && shelf.places[0].amount == 2, "a second click gives nothing");

            all.GuestComes(c, Of(c, FittingKind.Table));
            At(rig, c, FittingKind.Register, "guest " + all.Guests[0].id);
            rig.places[Ann] = Vector3.zero;
            rig.Pass(2f);
            Check(all.Guests.Count == 1 && all.Guests[0].carrier == ulong.MaxValue && shelf.places[0].reserved == 0, "walking out with a plate puts it back");
            rig.Pass(rig.life.config.kitchen.guest_waits_seconds + 2f);
            Check(all.Guests.Count == 0 && shelf.places[0].amount == 2 && shelf.places[0].reserved == 0, "a guest who waits too long leaves, and nothing is lost");

            all.SetOpen(ann, c, true);
            Stand(rig, c, shelf, Ann);
            all.SetWay(c, CompanyKitchen.Tables, true);
            rig.life.config.kitchen.guest_every_seconds = 5f;
            for (int i = 0; i < 200 && all.Guests.Count == 0; i++)
            {
                rig.Pass(1f);
            }
            Check(all.Guests.Count == 1, "with tables switched on and somebody there, guests come by themselves");
            all.SetWay(c, CompanyKitchen.Tables, false);
            rig.Pass(60f);
            Check(all.Guests.Count == 0, "switched off nobody comes");
        }

        private static void Phoned()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, FittingKind.Worktop);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            GuestOrder g = null;
            for (int i = 0; i < 100 && g == null; i++)
            {
                g = all.GuestComes(c, null);
            }
            Check(g != null && g.table == null, "somebody orders by phone");
            string answer = At(rig, c, FittingKind.Register, "guest " + g.id);
            long before = Sum(wallet, c);
            Check(all.Guests.Count == 1 && answer.Contains("no "), "it still has to be made: " + answer);
            Fitting shelf = Of(c, FittingKind.Shelf);
            Stand(rig, c, shelf, Ann);
            rig.Give(Ann, g.dish + ".2", 1);
            all.PutGoods(ann, c, shelf, 3, g.dish + ".2", 1);
            long price = shelf.places[3].price;
            answer = At(rig, c, FittingKind.Register, "guest " + g.id);
            Check(all.Guests.Count == 0 && Sum(wallet, c) - before == price && shelf.places[3].amount == 0, "handed over and paid once: " + answer);

            // Bob orders with his own phone.
            rig.Give(Ann, "fries", 1);
            Stand(rig, c, shelf, Ann);
            all.PutGoods(ann, c, shelf, 4, "fries", 1);
            all.SetOpen(ann, c, true);
            rig.places[Bob] = Vector3.zero;
            Check(rig.Read(Bob, "food").Contains("Nobody"), "nothing to order while the owner has it switched off");
            all.SetWay(c, CompanyKitchen.Phone, true);
            answer = rig.Choose(Bob, "dishes:" + c.id, Items.Find("fries").name);
            GuestOrder own = all.Guests[all.Guests.Count - 1];
            Check(own.customer == rig.life.OwnerOf(Bob) && shelf.places[4].reserved == 1, "set apart for Bob: " + answer);
            Check(At(rig, c, FittingKind.Register, "guest " + own.id).Contains("faster") && At(rig, c, FittingKind.Register, "fetch " + own.id).Contains("over"), "nobody else can take it");
            before = Sum(wallet, c);
            long card = wallet.GetBank(Wallets.PlayerAccount(Bob));
            price = shelf.places[4].price;
            answer = At(rig, c, FittingKind.Register, "fetch " + own.id, Bob);
            At(rig, c, FittingKind.Register, "fetch " + own.id, Bob);
            Check(rig.Count(Bob, "fries") == 1 && card - wallet.GetBank(Wallets.PlayerAccount(Bob)) == price && Sum(wallet, c) - before == price - Money.CardFee(price) && shelf.places[4].amount == 0, "Bob pays once and has the fries: " + answer);
        }

        private static void Inspecting()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, FittingKind.Worktop);
            CompanyWorld all = rig.life.Companies;
            KitchenRules rules = rig.life.config.kitchen;
            rig.life.Admin("Tester", "givecompany", new List<string> { c.id.ToString(), "120" });
            string answer = all.Inspect(c);
            long town = wallet.GetBank(WalletAccounts.Government);
            Check(answer.Contains("all is well"), "a clean kitchen has nothing to fear");
            all.KitchenOf(c).dirt = 80;
            answer = all.Inspect(c);
            Check(wallet.GetBank(WalletAccounts.Government) - town == rules.fine_dirty_cents, "a dirty one pays: " + answer);
            answer = all.Inspect(c);
            Check(wallet.GetBank(c.Account) == 0 && wallet.GetBank(WalletAccounts.Government) - town == 12000, "never more than there is in the account: " + answer);
            List<Fine> fines = rig.life.OpenFines(rig.life.OwnerOf(Ann));
            Check(fines.Count == 1 && fines[0].cents == 2 * rules.fine_dirty_cents - 12000 && rig.told.Exists(t => t.StartsWith(Ann + ":") && t.Contains("food hygiene")), "the rest is a fine for the owner: an empty account makes nothing free");
            int before = all.KitchenOf(c).dirt;
            answer = At(rig, c, FittingKind.Worktop, "clean");
            Check(all.KitchenOf(c).dirt == before - Mathf.RoundToInt(rules.clean_per_turn), "cleaning helps: " + answer);
            At(rig, c, FittingKind.Worktop, "clean");
            Check(all.KitchenOf(c).dirt == before - Mathf.RoundToInt(rules.clean_per_turn), "but not twice in one moment");
            rules.inspections_per_day = 24f;
            all.KitchenOf(c).inspected = null;
            for (int i = 0; i < 20 && !all.KitchenOf(c).inspected.HasValue; i++)
            {
                rig.Pass(1800f);
            }
            Check(all.KitchenOf(c).inspected.HasValue, "the inspector comes by himself");
        }

        /// <summary>The next server knows the same, and the real database keeps all of it.</summary>
        private static void Again()
        {
            LifeRig rig = Open(out _, out Company c, FittingKind.Worktop, FittingKind.Oven, FittingKind.Fridge, FittingKind.Table);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            rig.Choose(Ann, "recipes:" + c.id, "carrot cake");
            rig.Choose(Ann, "recipes:" + c.id, "secret: share it");
            all.SetWay(c, CompanyKitchen.Tables, true);
            rig.Give(Ann, "flour", 2);
            rig.Give(Ann, "butter", 1);
            Stand(rig, c, Of(c, FittingKind.Fridge), Ann);
            all.PutGoods(ann, c, Of(c, FittingKind.Fridge), 0, "butter", 1);
            At(rig, c, FittingKind.Worktop, "make bread");
            Bar(rig, c, FittingKind.Worktop, rig.life.config.kitchen.mix_seconds);
            Bar(rig, c, FittingKind.Oven, rig.life.config.kitchen.bake_seconds);
            all.KitchenOf(c).dirt = 50;
            all.Clean(ann, c);
            all.Inspect(c);
            rig.Pass(3f);
            LifeData data = LifeDatabase.Same("kitchen", rig);
            Check(rig.Count(Ann, "bread.2") == 2, "bread from flour in the pockets and butter from the fridge");
            if (data == null)
            {
                return;
            }
            LifeRig next = new LifeRig(null, data);
            Company d = next.life.Companies.Find(c.id);
            CompanyKitchen k = next.life.Companies.KitchenOf(d);
            Check(k.dirt == all.KitchenOf(c).dirt && k.ways == CompanyKitchen.Tables && k.inspected.HasValue && k.shared.Contains("carrot_cake"), "after a restart the kitchen is as it was");
            Check(d.fittings.Exists(f => f.kind == FittingKind.Fridge && f.placed) && next.life.Companies.Knows(rig.life.OwnerOf(Ann), d, Recipes.Find("carrot_cake")), "with its fittings and recipes");
        }
    }
}
