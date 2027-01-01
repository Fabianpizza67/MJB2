using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Kitchen;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>The kitchen of one company: how dirty it is, how it sells besides the counter, and the recipes that everybody who works there may use.</summary>
    public sealed class CompanyKitchen
    {
        public const int Tables = 1;
        public const int Phone = 2;

        public int dirt;
        public int ways;
        public DateTime? inspected;

        /// <summary>The part of a percent that did not count yet.</summary>
        public float rest;
        public readonly HashSet<string> shared = new HashSet<string>();
    }

    /// <summary>
    /// Kitchens: who knows which recipe, the pages at the stations and cleaning. Cooking itself is in CompanyWorld.Cooking.cs, guests in
    /// CompanyWorld.Guests.cs and the inspector in CompanyWorld.Inspector.cs.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const float CleanEvery = 1.5f;

        private readonly Dictionary<long, CompanyKitchen> kitchens = new Dictionary<long, CompanyKitchen>();
        private readonly Dictionary<long, HashSet<string>> personal = new Dictionary<long, HashSet<string>>();
        private readonly Dictionary<ulong, double> nextClean = new Dictionary<ulong, double>();

        private KitchenRules Kitchens => life.config.kitchen;

        /// <summary>Called once, after the companies are loaded.</summary>
        private void AddKitchen(LifeData data)
        {
            life.TownRules.Add("food_inspections", "Visits of the food inspector to a kitchen per day", 0d, 24d, () => Kitchens.inspections_per_day);
            foreach (LifeRow r in data.Rows(LifeTables.Kitchens))
            {
                if (Find(r.Long(0)) != null)
                {
                    kitchens[r.Long(0)] = new CompanyKitchen { dirt = Mathf.Clamp(r.Int(1), 0, 100), ways = r.Int(2), inspected = r.Time(3) };
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.SharedRecipes))
            {
                Company c = Find(r.Long(0));
                if (c != null && Recipes.Find(r.Text(1)) != null)
                {
                    KitchenOf(c).shared.Add(r.Text(1));
                }
            }
            foreach (LifeRow r in data.Rows(LifeTables.PersonRecipes))
            {
                RecipesOf(r.Long(0)).Add(r.Text(1));
            }
            life.AddMenu("station", AtStation, StationPage, StationAct);
            life.AddMenu("trial", AtStation, TrialPage, TrialAct);
            life.AddMenu("recipes", For(Rights.Cook), RecipesPage, RecipesAct);
            life.AddMenu("table", AtFitting, TablePage, TableAct);
            AddFoodMenus();
        }

        public CompanyKitchen KitchenOf(Company c)
        {
            if (!kitchens.TryGetValue(c.id, out CompanyKitchen k))
            {
                kitchens[c.id] = k = new CompanyKitchen();
            }
            return k;
        }

        private void WriteKitchen(LifeChange change, Company c)
        {
            CompanyKitchen k = KitchenOf(c);
            change.Write(LifeTables.Kitchens, c.id, k.dirt, k.ways, k.inspected);
        }

        public static bool HasKitchen(Company c)
        {
            return c.Can(Ability.Cooks) || c.Can(Ability.Serves);
        }

        // ---------------------------------------------------------------- recipes

        private HashSet<string> RecipesOf(long account)
        {
            if (!personal.TryGetValue(account, out HashSet<string> set))
            {
                personal[account] = set = new HashSet<string>();
            }
            return set;
        }

        /// <summary>Basics, what somebody found or bought, and what the boss shares.</summary>
        public bool Knows(long account, Company c, Recipe recipe)
        {
            return recipe.known || RecipesOf(account).Contains(recipe.id) || c.May(account, Rights.Cook) && KitchenOf(c).shared.Contains(recipe.id);
        }

        /// <summary>Basics, and what somebody found or bought, without a company.</summary>
        public bool KnowsAlone(long account, Recipe recipe)
        {
            return recipe.known || RecipesOf(account).Contains(recipe.id);
        }

        private void Learn(LifeChange change, long account, Recipe recipe)
        {
            if (RecipesOf(account).Add(recipe.id))
            {
                change.Write(LifeTables.PersonRecipes, account, recipe.id, life.Now());
            }
        }

        private static string NeedsText(Recipe recipe)
        {
            string text = string.Empty;
            for (int i = 0; i < recipe.needs.Length; i++)
            {
                text += (i > 0 ? ", " : string.Empty) + ItemService.Amount(recipe.needs[i].item, recipe.needs[i].amount);
            }
            return text;
        }

        private MenuPage RecipesPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            bool boss = c.May(player.owner, Rights.Manage);
            MenuPage page = new MenuPage
            {
                title = "Recipes", text = "Find new ones by combining at the worktop, or buy one for " + Money.Format(Kitchens.recipe_cents) + "." + (boss ? " You choose which of yours the people of " + c.name + " may use." : string.Empty)
            };
            for (int i = 0; i < Recipes.All.Length; i++)
            {
                Recipe r = Recipes.All[i];
                ItemDef def = Items.Find(r.id);
                bool mine = RecipesOf(player.owner).Contains(r.id);
                bool shared = KitchenOf(c).shared.Contains(r.id);
                if (r.known || shared && !mine)
                {
                    page.Line(def.name + ": " + NeedsText(r) + (r.known ? string.Empty : "   (of the boss)"));
                }
                else if (!mine)
                {
                    page.Button("Buy the recipe of " + def.name.ToLowerInvariant() + "   " + Money.Format(Kitchens.recipe_cents), "buy " + r.id, true);
                }
                else if (boss)
                {
                    page.Item(def.name + ": " + NeedsText(r) + "   " + (shared ? "shared: make it secret" : "secret: share it"), "share " + r.id, def);
                }
                else
                {
                    page.Line(def.name + ": " + NeedsText(r) + "   (yours)");
                }
            }
            return page;
        }

        private string RecipesAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            string[] parts = act.Split(' ');
            Recipe r = parts.Length == 2 ? Recipes.Find(parts[1]) : null;
            if (r == null || r.known)
            {
                return null;
            }
            LifeChange change = new LifeChange();
            if (parts[0] == "buy")
            {
                if (RecipesOf(player.owner).Contains(r.id))
                {
                    return "You know that one already.";
                }
                string no = PlayerPays(player, Kitchens.recipe_cents, false, WalletAccounts.External, "Recipe: " + Items.Find(r.id).name.ToLowerInvariant(), change, out _);
                if (no != null)
                {
                    return no;
                }
                Learn(change, player.owner, r);
                life.Store(change);
                return "Now you know how to make " + Items.Find(r.id).name.ToLowerInvariant() + ": " + NeedsText(r) + ".";
            }
            if (parts[0] != "share" || !c.May(player.owner, Rights.Manage))
            {
                return null;
            }
            HashSet<string> shared = KitchenOf(c).shared;
            if (shared.Remove(r.id))
            {
                change.Delete(LifeTables.SharedRecipes, c.id, r.id);
            }
            else if (RecipesOf(player.owner).Contains(r.id))
            {
                shared.Add(r.id);
                change.Write(LifeTables.SharedRecipes, c.id, r.id);
            }
            life.Store(change);
            return null;
        }

        // ---------------------------------------------------------------- dirt

        /// <summary>Makes a kitchen dirtier as part of a change. Whole percents are stored.</summary>
        private void Soil(LifeChange change, Company c, float percent)
        {
            CompanyKitchen k = KitchenOf(c);
            k.rest += percent;
            int whole = Mathf.FloorToInt(k.rest);
            k.rest -= whole;
            if (whole > 0 && k.dirt < 100)
            {
                k.dirt = Mathf.Min(100, k.dirt + whole);
                WriteKitchen(change, c);
            }
        }

        public string Clean(LifePlayer player, Company c)
        {
            CompanyKitchen k = KitchenOf(c);
            if (!c.Works(player.owner) && c.owner != player.owner)
            {
                return "Only for people who work here.";
            }
            if (k.dirt == 0)
            {
                return "Everything is clean.";
            }
            if (nextClean.TryGetValue(player.client, out double wait) && life.Clock() < wait)
            {
                return "One thing at a time.";
            }
            nextClean[player.client] = life.Clock() + CleanEvery;
            k.dirt = Mathf.Max(0, k.dirt - Mathf.RoundToInt(Kitchens.clean_per_turn));
            LifeChange change = new LifeChange();
            WriteKitchen(change, c);
            life.Store(change);
            life.Act(player);
            return k.dirt == 0 ? "Everything is clean now." : "Cleaner: " + k.dirt + "% dirt left.";
        }

        public int Spoiled(Company c)
        {
            int n = InLoose(c, Items.Spoiled);
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; (c.fittings[i].placed || c.fittings[i].kind == FittingKind.Stall) && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    n += s != null && s.item == Items.Spoiled ? s.amount : 0;
                }
            }
            return n;
        }

        /// <summary>Once a second.</summary>
        private void KitchenSecond()
        {
            CookingSecond();
            GuestsSecond();
            InspectorSecond();
        }
    }
}
