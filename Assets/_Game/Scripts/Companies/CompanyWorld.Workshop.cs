using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Kitchen;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>
    /// Making furniture. The steps at the workbench work like cooking (see CompanyWorld.Cooking.cs): the server starts and judges every bar, and wood,
    /// metal and the finished box change in one stored change at the last step. Stars come from how well the steps went.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private readonly Dictionary<string, Recipe> plans = new Dictionary<string, Recipe>(StringComparer.Ordinal);

        /// <summary>What town people are saving for in a furniture shop, by company. Only in memory.</summary>
        private readonly Dictionary<long, string> dreams = new Dictionary<long, string>();

        private FurnitureRules Furnish => life.config.furniture;

        private static readonly Dictionary<string, GoodsEntry> Worth = new Dictionary<string, GoodsEntry>(StringComparer.Ordinal);

        /// <summary>Every design is worth what is written with it. Town people buy it; the harbour does not bring it to companies.</summary>
        private static GoodsEntry FurnitureGoods(string plain)
        {
            FurnitureDesign d = FurnitureBook.Of(plain);
            if (!FurnitureBook.Made(d))
            {
                return null;
            }
            if (!Worth.TryGetValue(d.id, out GoodsEntry entry))
            {
                Worth[d.id] = entry = new GoodsEntry(d.id, d.price, true);
            }
            return entry;
        }

        // ---------------------------------------------------------------- where things go

        private static bool IsPiece(string item)
        {
            return FurnitureBook.Made(FurnitureBook.Of(item));
        }

        /// <summary>Furniture is shown on its own platforms and clothes on racks; other big things are only stored.</summary>
        private static bool Suits(FittingKind kind, string item)
        {
            ItemDef def = Items.Find(item);
            return kind == FittingKind.Showroom ? IsPiece(item) : kind == FittingKind.ClothesRack || ShopFloor.IsMannequin(kind) ? def?.clothes != null : Stores(kind) || def == null || !def.big && def.clothes == null;
        }

        /// <summary>How many of something fit on one place of a storage crate.</summary>
        private int CrateMost(string item)
        {
            return Items.Find(item)?.big != true ? Rules.crate_place_amount : IsPiece(item) ? Furnish.crate_pieces : Furnish.crate_material;
        }

        // ---------------------------------------------------------------- the workbench

        private static bool AtBench(string step)
        {
            return step == "saw" || step == "weld" || step == "assemble";
        }

        private double BenchSeconds(string step)
        {
            return step == "saw" ? Furnish.saw_seconds : step == "weld" ? Furnish.weld_seconds : Furnish.assemble_seconds;
        }

        private static string BenchDoing(string step)
        {
            return step == "saw" ? "sawing" : step == "weld" ? "welding" : "putting it together";
        }

        private static string BenchGo(string step)
        {
            return step == "saw" ? "Now the wood has to be sawn." : step == "weld" ? "Now the metal has to be welded." : "Now it has to be put together.";
        }

        /// <summary>A design as something with steps and needs. Null for what cannot be made.</summary>
        private Recipe PlanOf(string id)
        {
            FurnitureDesign d = FurnitureBook.Of(id);
            if (!FurnitureBook.Made(d) || d.id != id)
            {
                return null;
            }
            if (!plans.TryGetValue(id, out Recipe plan))
            {
                List<Need> needs = new List<Need>();
                if (d.wood > 0)
                {
                    needs.Add(new Need { item = FurnitureBook.Wood, amount = d.wood });
                }
                if (d.metal > 0)
                {
                    needs.Add(new Need { item = FurnitureBook.Metal, amount = d.metal });
                }
                plans[id] = plan = new Recipe { id = id, makes = 1, known = true, steps = d.steps, needs = needs.ToArray() };
            }
            return plan;
        }

        private MenuPage BenchPage(LifePlayer player, Company c, MenuPage page)
        {
            page.text = "In the storage: " + ItemService.Amount(FurnitureBook.Wood, InCrates(c, FurnitureBook.Wood)) + " and " + ItemService.Amount(FurnitureBook.Metal, InCrates(c, FurnitureBook.Metal))
                + ". The harbour sells both by the crate.";
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                Recipe plan = PlanOf(d.id);
                if (plan == null)
                {
                    continue;
                }
                int asked = AskedFor(c, d.id);
                string text = d.name + (asked > 0 ? " (" + asked + " ordered)" : string.Empty) + ": ";
                string missing = Missing(player, c, plan);
                if (missing == null)
                {
                    page.Item(text + NeedsText(plan) + ", worth " + Money.Format(MarketPrice(d.id)), "make " + d.id, Items.Find(d.id));
                }
                else
                {
                    page.Line(text + "you still need " + missing);
                }
            }
            return page;
        }

        /// <summary>The last step: the wood and metal go, and the box comes in the storage.</summary>
        private string FinishPiece(LifePlayer player, CookJob job, int points, string how)
        {
            Company c = job.company;
            Recipe r = job.recipe;
            float skill = (job.points + points) / (float)r.steps.Length;
            int star = skill >= Furnish.star3_points - 0.001f ? 3 : skill >= Furnish.star2_points - 0.001f ? 2 : 1;
            string item = Items.WithStars(r.id, star).id;
            if (CrateRoom(c, item) < 1)
            {
                return "There is no room for it in the storage crates. Make room, then do this step again.";
            }
            LifeChange change = new LifeChange();
            for (int i = 0; i < r.needs.Length; i++)
            {
                TakeNeed(change, player, c, r.needs[i].item, r.needs[i].amount);
            }
            PutInCrates(change, c, item, 1, 0);
            cooking.Remove(player.client);
            life.Items.Done(player.owner, change);
            Floored(c);
            life.Act(player);
            return how + "Ready: " + FurnitureBook.NameOf(item).ToLowerInvariant() + ". The box is in the storage crates." + (AskedFor(c, r.id) > 0 ? " Somebody ordered one: see the orders in the showroom." : string.Empty);
        }

        // ---------------------------------------------------------------- town people

        /// <summary>How much town people want something, next to its price: 1 for ordinary goods.</summary>
        private static float Wanted(string item)
        {
            FurnitureDesign d = FurnitureBook.Of(item);
            return d != null && d.demand > 0f ? d.demand : 1f;
        }

        /// <summary>
        /// Nobody buys a wardrobe because a stool is cheaper: people choose one thing in the shop and save for it, within the limits of the day. Null while
        /// there is not enough yet.
        /// </summary>
        private Basket WishPiece(Company c, long most, long today)
        {
            dreams.TryGetValue(c.id, out string dream);
            Fitting shelf = null;
            int place = 0;
            double best = 0d;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; Shown(f, null) && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    long market = s != null && s.Free > 0 && s.price > 0 && s.price <= today ? MarketPrice(s.item) : 0;
                    if (market == 0 || s.price > market)
                    {
                        continue;
                    }
                    double luck = s.item == dream ? double.MaxValue : life.random.NextDouble() * (0.2d + (market - s.price) / (double)market) * StarPull(s.item) * Wanted(s.item);
                    if (shelf == null || luck > best)
                    {
                        best = luck;
                        shelf = f;
                        place = p;
                    }
                }
            }
            if (shelf == null)
            {
                dreams.Remove(c.id);
                return null;
            }
            StockPlace chosen = shelf.places[place];
            if (chosen.price > most)
            {
                dreams[c.id] = chosen.item;
                return null;
            }
            dreams.Remove(c.id);
            chosen.reserved++;
            Basket basket = new Basket { company = c };
            basket.lines.Add(new BasketLine { fitting = shelf, place = place, item = chosen.item, amount = 1, price = chosen.price });
            return basket;
        }
    }
}
