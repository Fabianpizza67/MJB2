using System;
using System.Collections.Generic;
using CityGame.Kitchen;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>Somebody who is making something. Only in memory: the ingredients are taken when it is ready, so a crash loses nothing.</summary>
    public sealed class CookJob
    {
        public Company company;
        public Recipe recipe;
        public int step;

        /// <summary>The time on the clock of the server at which the bar of this step began, or below zero.</summary>
        public double started = -1d;
        public int points;

        /// <summary>Counts up with every bar, so the client knows a new one.</summary>
        public int bar;
    }

    /// <summary>
    /// Cooking: choose at the worktop, then walk along the stations. Every step has a bar that the server starts and judges by its own clock; the client
    /// only says "now". Ingredients and dishes change in one stored change at the last step.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const int MostKinds = 4;

        private readonly Dictionary<ulong, CookJob> cooking = new Dictionary<ulong, CookJob>();
        private readonly Dictionary<ulong, List<string>> trials = new Dictionary<ulong, List<string>>();
        private readonly List<ulong> cooksAway = new List<ulong>();
        private int nextBar = 1;

        public CookJob JobOf(ulong client)
        {
            return cooking.TryGetValue(client, out CookJob job) ? job : null;
        }

        private string AtStation(LifePlayer player, string arg)
        {
            string no = AtFitting(player, arg);
            if (no != null)
            {
                return no;
            }
            Read(arg, out Company c, out Fitting f, out _);
            if (f.kind == FittingKind.Workbench)
            {
                return c.May(player.owner, Rights.Build) ? null : "Only for people who make furniture at " + c.name + ".";
            }
            return c.May(player.owner, Rights.Cook) ? null : "Only for the cooks of " + c.name + ".";
        }

        private static FittingKind StationOf(string step)
        {
            return AtBench(step) ? FittingKind.Workbench : step == "bake" ? FittingKind.Oven : step == "cook" ? FittingKind.Stove : FittingKind.Worktop;
        }

        private double SecondsOf(string step)
        {
            return AtBench(step) ? BenchSeconds(step) : step == "bake" ? Kitchens.bake_seconds : step == "cook" ? Kitchens.cook_seconds : step == "mix" ? Kitchens.mix_seconds : Kitchens.cut_seconds;
        }

        private static string DoingText(string step)
        {
            return AtBench(step) ? BenchDoing(step) : step == "bake" ? "in the oven" : step == "cook" ? "on the stove" : step == "mix" ? "mixing" : "cutting";
        }

        private static string GoText(string step)
        {
            return AtBench(step) ? BenchGo(step) : step == "bake" ? "Now it goes in the oven." : step == "cook" ? "Now it goes on the stove." : step == "mix" ? "Now it has to be mixed: at the worktop, or in a mixer." : "Now it has to be cut at the worktop.";
        }

        // ---------------------------------------------------------------- the pages

        private MenuPage StationPage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out Fitting f, out _);
            CompanyKitchen k = KitchenOf(c);
            MenuPage page = new MenuPage { title = ShopFloor.NameOf(f.kind) + " - " + c.name };
            CookJob job = JobOf(player.client);
            if (job != null && job.company != c)
            {
                cooking.Remove(player.client);
                job = null;
            }
            if (job != null)
            {
                string step = job.recipe.steps[job.step];
                string dish = Items.Find(job.recipe.id).name;
                page.text = dish + ", step " + (job.step + 1) + " of " + job.recipe.steps.Length + ". ";
                if (job.started >= 0d)
                {
                    page.text += "Now " + DoingText(step) + ": stop in the green part of the bar.";
                    page.bar = (float)SecondsOf(step) * 2f;
                    page.barGood = Kitchens.good_seconds;
                    page.barBest = Kitchens.perfect_seconds;
                    page.barId = job.bar;
                    page.Button("Now!", "stop " + job.bar);
                }
                else if (f.kind == StationOf(step) || f.kind == FittingKind.Mixer && step == "mix")
                {
                    page.text += GoText(step);
                    page.Button(f.kind == FittingKind.Mixer ? "Let the mixer do it" : "Start", "go");
                }
                else
                {
                    page.text += GoText(step);
                }
                return page.Button("Stop making this (nothing is lost)", "drop");
            }
            if (f.kind == FittingKind.Workbench)
            {
                return BenchPage(player, c, page);
            }
            page.text = "Dirt in the kitchen: " + k.dirt + "%." + (k.dirt >= Kitchens.dirty_from ? " The food inspector gives a fine for this!" : string.Empty);
            if (f.kind == FittingKind.Worktop)
            {
                for (int i = 0; i < Recipes.All.Length; i++)
                {
                    Recipe r = Recipes.All[i];
                    if (!Knows(player.owner, c, r))
                    {
                        continue;
                    }
                    ItemDef def = Items.Find(r.id);
                    string missing = Missing(player, c, r);
                    if (missing == null)
                    {
                        page.Item(def.name + " (" + r.makes + "): " + NeedsText(r), "make " + r.id, def);
                    }
                    else
                    {
                        page.Line(def.name + " (" + r.makes + "): you still need " + missing);
                    }
                }
                page.Button("Try something new", "trial");
                page.Button("Recipes", "recipes");
            }
            else
            {
                page.Line("Choose what to make at a worktop first.");
            }
            return k.dirt > 0 ? page.Button("Clean", "clean") : page;
        }

        private string StationAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out _);
            if (Housing.HousingWorld.PickGroup(player, act))
            {
                return null;
            }
            string[] parts = act.Split(' ');
            switch (parts[0])
            {
                case "clean": return Clean(player, c);
                case "recipes":
                    life.GoTo("recipes:" + c.id);
                    return null;
                case "trial":
                    life.GoTo("trial:" + arg);
                    return null;
                case "drop":
                    cooking.Remove(player.client);
                    return "You put everything back.";
                case "make": return parts.Length != 2 ? null : f.kind == FittingKind.Workbench ? Make(player, c, PlanOf(parts[1])) : f.kind == FittingKind.Worktop ? Make(player, c, Recipes.Find(parts[1])) : null;
                case "go": return StartStep(player, c, f);
                case "stop": return parts.Length == 2 && int.TryParse(parts[1], out int bar) ? StopStep(player, c, bar) : null;
                default: return null;
            }
        }

        private MenuPage TrialPage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out _, out _);
            List<string> chosen = ChosenBy(player.client);
            MenuPage page = new MenuPage { title = "Try something new", text = "Choose two to four things. When it becomes nothing, one of each is lost." };
            List<string> all = Recipes.Ingredients();
            for (int i = 0; i < all.Count; i++)
            {
                int have = Have(player, c, all[i]);
                if (have > 0)
                {
                    page.Item((chosen.Contains(all[i]) ? "[x]  " : "[  ]  ") + Items.Find(all[i]).name + "   (" + have + ")", "pick " + all[i], Items.Find(all[i]));
                }
            }
            if (chosen.Count > 1)
            {
                page.Button("Combine", "combine", true);
            }
            return page.Button("Back", "back");
        }

        private List<string> ChosenBy(ulong client)
        {
            if (!trials.TryGetValue(client, out List<string> list))
            {
                trials[client] = list = new List<string>();
            }
            return list;
        }

        private string TrialAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out _);
            List<string> chosen = ChosenBy(player.client);
            if (act == "back")
            {
                chosen.Clear();
                life.GoTo("station:" + arg);
                return null;
            }
            if (act.StartsWith("pick ", StringComparison.Ordinal))
            {
                string item = act.Substring(5);
                if (!chosen.Remove(item) && Recipes.Ingredients().Contains(item))
                {
                    if (chosen.Count >= MostKinds)
                    {
                        return "At most " + MostKinds + " things.";
                    }
                    chosen.Add(item);
                }
                return null;
            }
            if (act != "combine" || f.kind != FittingKind.Worktop || JobOf(player.client) != null)
            {
                return null;
            }
            string answer = Combine(player, c, chosen);
            if (JobOf(player.client) != null)
            {
                life.GoTo("station:" + arg);
            }
            return answer;
        }

        // ---------------------------------------------------------------- ingredients

        private int Have(LifePlayer player, Company c, string plain)
        {
            int n = 0;
            for (int star = 1; star <= 3; star++)
            {
                ItemDef def = Items.WithStars(plain, star);
                if (star == 1 || def.star == star)
                {
                    n += InCrates(c, def.id) + life.Items.PackOf(player.owner).Count(def.id);
                }
            }
            return n;
        }

        private string Missing(LifePlayer player, Company c, Recipe r)
        {
            string text = null;
            for (int i = 0; i < r.needs.Length; i++)
            {
                int less = r.needs[i].amount - Have(player, c, r.needs[i].item);
                if (less > 0)
                {
                    text = (text == null ? string.Empty : text + ", ") + ItemService.Amount(r.needs[i].item, less);
                }
            }
            return text;
        }

        /// <summary>Takes ingredients from the storage first and then from the pockets, the best first. Gives the sum of their stars.</summary>
        private int TakeNeed(LifeChange change, LifePlayer player, Company c, string plain, int amount)
        {
            int stars = 0;
            Pack pack = life.Items.PackOf(player.owner);
            for (int star = 3; star >= 1 && amount > 0; star--)
            {
                ItemDef def = Items.WithStars(plain, star);
                if (star > 1 && def.star != star)
                {
                    continue;
                }
                int part = Math.Min(amount, InCrates(c, def.id));
                if (part > 0)
                {
                    TakeFromCrates(change, c, def.id, part, out _);
                    amount -= part;
                    stars += part * star;
                }
                part = Math.Min(amount, pack.Count(def.id));
                if (part > 0 && pack.Take(def.id, part, change))
                {
                    amount -= part;
                    stars += part * star;
                }
            }
            return stars;
        }

        // ---------------------------------------------------------------- cooking

        public string Make(LifePlayer player, Company c, Recipe r)
        {
            if (r == null || !Knows(player.owner, c, r) || JobOf(player.client) != null)
            {
                return null;
            }
            string missing = Missing(player, c, r);
            if (missing != null)
            {
                return "You still need " + missing + ".";
            }
            // The page says what to do first.
            cooking[player.client] = new CookJob { company = c, recipe = r };
            return null;
        }

        /// <summary>Free combining: it is a recipe, or one of each is wasted.</summary>
        public string Combine(LifePlayer player, Company c, List<string> kinds)
        {
            if (kinds.Count < 2)
            {
                return "Choose at least two things.";
            }
            for (int i = 0; i < kinds.Count; i++)
            {
                if (Have(player, c, kinds[i]) == 0)
                {
                    kinds.RemoveAt(i);
                    return "You do not have all of that any more.";
                }
            }
            Recipe r = Recipes.Of(kinds);
            LifeChange change = new LifeChange();
            if (r == null)
            {
                for (int i = 0; i < kinds.Count; i++)
                {
                    TakeNeed(change, player, c, kinds[i], 1);
                }
                kinds.Clear();
                Soil(change, c, Kitchens.dirt_per_cooking);
                life.Items.Done(player.owner, change);
                Floored(c);
                return "That became nothing you would want to eat.";
            }
            kinds.Clear();
            bool found = !Knows(player.owner, c, r);
            if (found)
            {
                Learn(change, player.owner, r);
                life.Store(change);
            }
            string first = found ? "You found a recipe: " + Items.Find(r.id).name.ToLowerInvariant() + "! " : "That is " + Items.Find(r.id).name.ToLowerInvariant() + ". ";
            return first + (Make(player, c, r) ?? string.Empty);
        }

        private string StartStep(LifePlayer player, Company c, Fitting f)
        {
            CookJob job = JobOf(player.client);
            if (job == null || job.company != c || job.started >= 0d)
            {
                return null;
            }
            string step = job.recipe.steps[job.step];
            if (f.kind == FittingKind.Mixer && step == "mix")
            {
                // A machine does it well enough, never perfect.
                return Next(player, job, 2);
            }
            if (f.kind != StationOf(step))
            {
                return GoText(step);
            }
            job.started = life.Clock();
            job.bar = nextBar++;
            life.Act(player);
            return null;
        }

        private string StopStep(LifePlayer player, Company c, int bar)
        {
            CookJob job = JobOf(player.client);
            if (job == null || job.company != c || job.started < 0d || job.bar != bar)
            {
                return null;
            }
            double middle = SecondsOf(job.recipe.steps[job.step]);
            double late = life.Clock() - job.started - middle;
            if (late < -middle * 0.6d)
            {
                return "It has only just begun.";
            }
            job.started = -1d;
            return Next(player, job, Recipes.Points(late, Kitchens.perfect_seconds, Kitchens.good_seconds));
        }

        private string Next(LifePlayer player, CookJob job, int points)
        {
            string how = points == 3 ? "Perfect! " : points == 2 ? "Good. " : "Not the best. ";
            if (job.step + 1 < job.recipe.steps.Length)
            {
                job.points += points;
                job.step++;
                return how.TrimEnd();
            }
            return Finish(player, job, points, how);
        }

        /// <summary>The last step: everything that goes in and the dishes that come out are one stored change.</summary>
        private string Finish(LifePlayer player, CookJob job, int points, string how)
        {
            Recipe r = job.recipe;
            Company c = job.company;
            string missing = Missing(player, c, r);
            if (missing != null)
            {
                cooking.Remove(player.client);
                return "Somebody used the ingredients: there is no " + missing + " any more.";
            }
            if (Furniture.FurnitureBook.Of(r.id) != null)
            {
                return FinishPiece(player, job, points, how);
            }
            Pack pack = life.Items.PackOf(player.owner);
            float skill = (job.points + points) / (float)r.steps.Length;
            // Room is asked before anything is taken; what goes out of the pockets only makes more room.
            int kinds = 0;
            int stars = 0;
            for (int star = 1; star <= 3; star++)
            {
                kinds += pack.Room(Items.WithStars(r.id, star)) >= r.makes ? 1 : 0;
            }
            if (kinds < 3)
            {
                return "Make room in your pockets first: it makes " + ItemService.Amount(r.id, r.makes) + ". Then do this step again.";
            }
            LifeChange change = new LifeChange();
            int things = 0;
            for (int i = 0; i < r.needs.Length; i++)
            {
                stars += TakeNeed(change, player, c, r.needs[i].item, r.needs[i].amount);
                things += r.needs[i].amount;
            }
            int best = Recipes.Stars(skill, stars / (float)things);
            ItemDef dish = Items.WithStars(r.id, best);
            pack.Put(dish, r.makes, change);
            Soil(change, c, Kitchens.dirt_per_cooking);
            cooking.Remove(player.client);
            life.Items.Done(player.owner, change);
            Floored(c);
            life.Act(player);
            return how + "Ready: " + ItemService.Amount(dish.id, r.makes) + " in your pockets, " + best + (best == 1 ? " star." : " stars.") + " Put it on a shelf to sell it.";
        }

        /// <summary>Whoever leaves the building stops cooking. Nothing was taken yet.</summary>
        private void CookingSecond()
        {
            cooksAway.Clear();
            foreach (KeyValuePair<ulong, CookJob> pair in cooking)
            {
                if (pair.Value.company.premises == null || !InShop(pair.Key, pair.Value.company, 2f) || life.Blocked(pair.Key) != null)
                {
                    cooksAway.Add(pair.Key);
                }
            }
            for (int i = 0; i < cooksAway.Count; i++)
            {
                cooking.Remove(cooksAway[i]);
            }
        }
    }
}
