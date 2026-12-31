using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Kitchen;
using CityGame.Life;
using CityGame.World.Interiors;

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

        /// <summary>The best ones first, because they make a better dish; from the closets before the pockets. Returns the stars of all of them together.</summary>
        private int TakeAtHome(LifeChange change, LifePlayer player, Home h, string plain, int amount)
        {
            int stars = 0;
            Pack pack = life.Items.PackOf(player.owner);
            for (int star = Items.MostStars; star >= 1 && amount > 0; star--)
            {
                ItemDef def = Items.WithStars(plain, star);
                if (star > 1 && def.star != star)
                {
                    continue;
                }
                foreach (HomePiece p in Larder(h, player.owner))
                {
                    for (int i = 0; i < p.things.Length && amount > 0; i++)
                    {
                        StockPlace s = p.things[i];
                        if (s != null && s.item == def.id)
                        {
                            int some = Math.Min(amount, s.amount);
                            s.amount -= some;
                            amount -= some;
                            stars += some * star;
                            WriteThing(change, p, i);
                        }
                    }
                }
                int part = Math.Min(amount, pack.Count(def.id));
                if (part > 0 && pack.Take(def.id, part, change))
                {
                    amount -= part;
                    stars += part * star;
                }
            }
            return stars;
        }

        /// <summary>The stars that the ingredients would have on average, without taking them: 1 for plain ones.</summary>
        private float FreshAtHome(LifePlayer player, Home h, Recipe r)
        {
            int stars = 0;
            int things = 0;
            Pack pack = life.Items.PackOf(player.owner);
            for (int n = 0; n < r.needs.Length; n++)
            {
                int left = r.needs[n].amount;
                things += left;
                for (int star = Items.MostStars; star >= 1 && left > 0; star--)
                {
                    ItemDef def = Items.WithStars(r.needs[n].item, star);
                    if (star > 1 && def.star != star)
                    {
                        continue;
                    }
                    int there = pack.Count(def.id);
                    foreach (HomePiece p in Larder(h, player.owner))
                    {
                        for (int i = 0; i < p.things.Length; i++)
                        {
                            there += p.things[i] != null && p.things[i].item == def.id ? p.things[i].amount : 0;
                        }
                    }
                    int part = Math.Min(left, there);
                    left -= part;
                    stars += part * star;
                }
            }
            return things == 0 ? 1f : stars / (float)things;
        }

        /// <summary>Better than plain only counts when the ingredients have one and a half star on average.</summary>
        private int MostAtHome(float fresh)
        {
            return fresh >= 1.5f ? Rules.home_fresh_stars : Rules.home_cook_stars;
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
            page.text = "Cook with what is in your pockets, closets and fridge. It is cheaper than a restaurant, but it never gets better than " + Rules.home_cook_stars + (Rules.home_cook_stars == 1 ? " star" : " stars")
                + (Rules.home_fresh_stars > Rules.home_cook_stars ? ", or " + Rules.home_fresh_stars + " with fresh ingredients of a farm (2 or 3 stars)." : ".");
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
                    page.Item(def.name + " (" + r.makes + ")" + (FreshAtHome(player, h, r) >= 1.5f ? "   with fresh ingredients" : string.Empty), "make " + r.id, def);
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
            float fresh = FreshAtHome(player, h, r);
            ItemDef dish = Items.WithStars(r.id, Math.Min(MostAtHome(fresh), Recipes.Stars(skill, fresh)));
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

        /// <summary>Why somebody cannot change clothes at this closet (the id of a piece, or "box" in the starter apartment), or null.</summary>
        public string WhyNoWardrobe(LifePlayer player, string piece)
        {
            HomePiece p = PieceIn(player, piece);
            return WhyClosed(player, p) ?? (IsWardrobe(player, p) ? null : "Change your clothes at a closet in your own home.");
        }

        private bool IsWardrobe(LifePlayer player, HomePiece p)
        {
            return HomeBook.IsStarter(p.number) ? p.owner == player.owner : FurnitureBook.Of(p.item).kind == "closet" && HomeAt(p.number).Lives(player.owner);
        }
    }
}
