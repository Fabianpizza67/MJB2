using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Kitchen;
using CityGame.Life;

namespace CityGame.Housing
{
    /// <summary>
    /// At home: cooking for yourself with the recipes and bars of the kitchens of companies, a shower, and other clothes. Ingredients come out of the
    /// pockets and the closets and fridges of the home, in the same stored change as the dish.
    /// </summary>
    public sealed partial class HousingWorld
    {
        private sealed class HomeCook
        {
            public int number;
            public Recipe recipe;
            public int step;
            public double started = -1d;
            public int points;
            public int bar;
        }

        private readonly Dictionary<long, HomeCook> cooks = new Dictionary<long, HomeCook>();
        private readonly Dictionary<long, DateTime> freshUntil = new Dictionary<long, DateTime>();
        private int nextBar = 1;

        private void AddKitchenMenus()
        {
            life.AddMenu("homecook", (p, a) => AtHomeDesk(p, a, World.Interiors.DeskKind.HomeKitchen), (p, a) => CookPage(p, Look(NumberIn(a))), (p, a, act, t) => CookAct(p, Look(NumberIn(a)), act));
            life.AddMenu("homebath", (p, a) => AtHomeDesk(p, a, World.Interiors.DeskKind.HomeBath), (p, a) => BathPage(p), (p, a, act, t) => act == "shower" ? Shower(p) : null);
            life.AddMenu("clothes", MayFurnish, ClothesPage, (p, a, act, t) => Wear(p, act));
        }

        private string AtHomeDesk(LifePlayer player, string arg, World.Interiors.DeskKind kind)
        {
            Home h = Look(NumberIn(arg));
            return h == null || !h.Lives(player.owner) ? "You do not live here." : !IsInside(player, h.number) || !life.CanReach(player.client, kind) ? "Stand next to it first." : life.Blocked(player.client);
        }

        // ---------------------------------------------------------------- cooking

        /// <summary>The closets and fridges of a home that somebody may take food from.</summary>
        private IEnumerable<HomePiece> Larder(Home h, long account)
        {
            for (int i = 0; i < h.pieces.Count; i++)
            {
                HomePiece p = h.pieces[i];
                if (p.state == PieceState.Placed && (p.only == 0 || p.only == account) && FurnitureBook.Of(p.item).Stores)
                {
                    yield return p;
                }
            }
        }

        private int HaveAtHome(LifePlayer player, Home h, string plain)
        {
            int n = 0;
            Pack pack = life.Items.PackOf(player.owner);
            for (int star = 1; star <= Items.MostStars; star++)
            {
                ItemDef def = Items.WithStars(plain, star);
                n += star == 1 || def.star == star ? pack.Count(def.id) : 0;
            }
            foreach (HomePiece p in Larder(h, player.owner))
            {
                for (int i = 0; i < p.things.Length; i++)
                {
                    n += p.things[i] != null && Items.Find(p.things[i].item).plain == plain ? p.things[i].amount : 0;
                }
            }
            return n;
        }

        private string MissingAtHome(LifePlayer player, Home h, Recipe r)
        {
            string text = null;
            for (int i = 0; i < r.needs.Length; i++)
            {
                int less = r.needs[i].amount - HaveAtHome(player, h, r.needs[i].item);
                if (less > 0)
                {
                    text = (text == null ? string.Empty : text + ", ") + ItemService.Amount(r.needs[i].item, less);
                }
            }
            return text;
        }

        /// <summary>From the closets first, then from the pockets; the plain ones first, because the best ones are wasted at home.</summary>
        private void TakeAtHome(LifeChange change, LifePlayer player, Home h, string plain, int amount)
        {
            foreach (HomePiece p in Larder(h, player.owner))
            {
                for (int i = 0; i < p.things.Length && amount > 0; i++)
                {
                    StockPlace s = p.things[i];
                    if (s != null && Items.Find(s.item).plain == plain)
                    {
                        int part = Math.Min(amount, s.amount);
                        s.amount -= part;
                        amount -= part;
                        WriteThing(change, p, i);
                    }
                }
            }
            Pack pack = life.Items.PackOf(player.owner);
            for (int star = 1; star <= Items.MostStars && amount > 0; star++)
            {
                ItemDef def = Items.WithStars(plain, star);
                int part = star == 1 || def.star == star ? Math.Min(amount, pack.Count(def.id)) : 0;
                if (part > 0 && pack.Take(def.id, part, change))
                {
                    amount -= part;
                }
            }
        }

        private double StepSeconds(string step)
        {
            KitchenRules k = life.config.kitchen;
            return step == "bake" ? k.bake_seconds : step == "cook" ? k.cook_seconds : step == "mix" ? k.mix_seconds : k.cut_seconds;
        }

        private MenuPage CookPage(LifePlayer player, Home h)
        {
            MenuPage page = new MenuPage { title = "Your kitchen" };
            if (cooks.TryGetValue(player.owner, out HomeCook job) && job.number == h.number)
            {
                string step = job.recipe.steps[job.step];
                page.text = Items.Find(job.recipe.id).name + ", step " + (job.step + 1) + " of " + job.recipe.steps.Length + ": " + (step == "bake" ? "bake it" : step == "cook" ? "cook it" : step == "mix" ? "mix it" : "cut it") + ".";
                if (job.started >= 0d)
                {
                    page.text += " Stop in the green part of the bar.";
                    page.bar = (float)StepSeconds(step) * 2f;
                    page.barGood = life.config.kitchen.good_seconds;
                    page.barBest = life.config.kitchen.perfect_seconds;
                    page.barId = job.bar;
                    page.Button("Now!", "stop " + job.bar);
                }
                else
                {
                    page.Button("Start", "start");
                }
                return page.Button("Stop making this (nothing is lost)", "drop");
            }
            foreach (HomePiece p in Larder(h, player.owner))
            {
                Spoil(p);
            }
            page.text = "Cook with what is in your pockets, closets and fridge. It is cheaper than a restaurant, but it never gets better than " + Rules.home_cook_stars + (Rules.home_cook_stars == 1 ? " star." : " stars.");
            for (int i = 0; i < Recipes.All.Length; i++)
            {
                Recipe r = Recipes.All[i];
                if (!life.Companies.KnowsAlone(player.owner, r))
                {
                    continue;
                }
                ItemDef def = Items.Find(r.id);
                string missing = MissingAtHome(player, h, r);
                if (missing == null)
                {
                    page.Item(def.name + " (" + r.makes + ")", "make " + r.id, def);
                }
                else
                {
                    page.Line(def.name + " (" + r.makes + "): you still need " + missing);
                }
            }
            return page;
        }

        private string CookAct(LifePlayer player, Home h, string act)
        {
            cooks.TryGetValue(player.owner, out HomeCook job);
            if (act.StartsWith("make ", StringComparison.Ordinal))
            {
                Recipe r = Recipes.Find(act.Substring(5));
                if (r == null || !life.Companies.KnowsAlone(player.owner, r))
                {
                    return null;
                }
                string missing = MissingAtHome(player, h, r);
                if (missing != null)
                {
                    return "You still need " + missing + ".";
                }
                cooks[player.owner] = new HomeCook { number = h.number, recipe = r };
                return null;
            }
            if (job == null || job.number != h.number)
            {
                return null;
            }
            if (act == "drop")
            {
                cooks.Remove(player.owner);
                return "You put everything back.";
            }
            if (act == "start" && job.started < 0d)
            {
                job.started = life.Clock();
                job.bar = nextBar++;
                life.Act(player);
                return null;
            }
            if (NumberAfter(act, "stop") != job.bar || job.started < 0d)
            {
                return null;
            }
            double middle = StepSeconds(job.recipe.steps[job.step]);
            double late = life.Clock() - job.started - middle;
            if (late < -middle * 0.6d)
            {
                return "It has only just begun.";
            }
            job.started = -1d;
            int points = Recipes.Points(late, life.config.kitchen.perfect_seconds, life.config.kitchen.good_seconds);
            string how = points == 3 ? "Perfect! " : points == 2 ? "Good. " : "Not the best. ";
            if (job.step + 1 < job.recipe.steps.Length)
            {
                job.points += points;
                job.step++;
                return how.TrimEnd();
            }
            return CookReady(player, h, job, points, how);
        }

        private string CookReady(LifePlayer player, Home h, HomeCook job, int points, string how)
        {
            Recipe r = job.recipe;
            string missing = MissingAtHome(player, h, r);
            if (missing != null)
            {
                cooks.Remove(player.owner);
                return "There is no " + missing + " any more.";
            }
            float skill = (job.points + points) / (float)r.steps.Length;
            ItemDef dish = Items.WithStars(r.id, Math.Min(Rules.home_cook_stars, Recipes.Stars(skill, 1f)));
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.Room(dish) < r.makes)
            {
                return "Make room in your pockets first: it makes " + ItemService.Amount(r.id, r.makes) + ". Then do this step again.";
            }
            LifeChange change = new LifeChange();
            for (int i = 0; i < r.needs.Length; i++)
            {
                TakeAtHome(change, player, h, r.needs[i].item, r.needs[i].amount);
            }
            pack.Put(dish, r.makes, change);
            h.dirt = Math.Min(100.0, h.dirt + 1.0);
            Write(change, h);
            cooks.Remove(player.owner);
            life.Items.Done(player.owner, change);
            life.Act(player);
            return how + "Ready: " + ItemService.Amount(dish.id, r.makes) + " in your pockets.";
        }

        // ---------------------------------------------------------------- the bathroom

        private bool Fresh(long account)
        {
            return freshUntil.TryGetValue(account, out DateTime until) && until > life.Now();
        }

        /// <summary>How fast somebody gets hungry and thirsty: slower for a while after a shower.</summary>
        public float NeedsSpeed(long account)
        {
            return Fresh(account) ? 1f - Rules.shower_percent / 100f : 1f;
        }

        private MenuPage BathPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Your bathroom" };
            page.text = Fresh(player.owner) ? "You feel fresh until " + DutchTime.FromUtc(freshUntil[player.owner]).ToString("H:mm") + "." : "After a shower you feel fresh: you get hungry and thirsty more slowly for " + Minutes(Rules.shower_minutes) + ".";
            return Fresh(player.owner) ? page : page.Button("Take a shower", "shower");
        }

        private string Shower(LifePlayer player)
        {
            if (Fresh(player.owner))
            {
                return "You are clean already.";
            }
            freshUntil[player.owner] = life.Now().AddMinutes(Rules.shower_minutes);
            life.Act(player);
            return "That feels good. You are fresh.";
        }

        // ---------------------------------------------------------------- clothes

        private MenuPage ClothesPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Your clothes" };
            CharacterLooks now = CharacterService.Current?.LooksOf(player.client) ?? CharacterLooks.Default;
            bool bottoms = arg.EndsWith(".b", StringComparison.Ordinal);
            string[] names = bottoms ? CharacterCatalog.BottomNames : CharacterCatalog.TopNames;
            page.text = bottoms ? "Trousers" : "Shirts and sweaters";
            for (int i = 0; i < names.Length; i++)
            {
                if (i == (bottoms ? now.bottom : now.top))
                {
                    page.Line(names[i] + ": you wear it");
                }
                else
                {
                    page.Button(names[i], (bottoms ? "bottom " : "top ") + i);
                }
            }
            return page.Button(bottoms ? "Shirts and sweaters" : "Trousers", "go clothes:" + NumberIn(arg) + (bottoms ? string.Empty : ".b"));
        }

        private string Wear(LifePlayer player, string act)
        {
            long top = NumberAfter(act, "top");
            long bottom = NumberAfter(act, "bottom");
            return top < 0 && bottom < 0 ? Go(act) : CharacterService.Current?.ChangeClothes(player.client, (int)top, (int)bottom);
        }
    }
}
