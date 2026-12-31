using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Farms
{
    /// <summary>The page at the gate of a field, of a tree and of the windmill, the list on the phone, and the tools of the admins.</summary>
    public sealed partial class FarmWorld
    {
        private const float GateReach = 5f;
        private const float TreeReach = 4.5f;

        private void AddPages()
        {
            life.AddMenu("field", AtGate, GatePage, GateAct);
            life.AddMenu("tree", AtTree, TreePage, TreeAct);
            life.AddMenu("windmill", (p, a) => Near(p, PolderPlan.Mill, 6f), (p, a) => MillPage(p), (p, a, act, t) => act == "mill" ? Mill(p) : null);
            life.AddMenu("farm", null, (p, a) => ListPage(p), (p, a, act, t) => ListAct(p, act));
        }

        private string Near(LifePlayer player, Vector3 place, float reach)
        {
            Vector3? at = life.Where(player.client);
            return !at.HasValue || new Vector2(at.Value.x - place.x, at.Value.z - place.z).magnitude > reach ? "Walk up to it first." : life.Blocked(player.client);
        }

        private string AtGate(LifePlayer player, string arg)
        {
            FarmField f = int.TryParse(arg, out int index) ? Field(index) : null;
            return f == null ? "That is not here." : Near(player, PolderPlan.Sign(index), GateReach);
        }

        /// <summary>What somebody should know about a field.</summary>
        private string About(FarmField f)
        {
            CropEntry crop = Rules.Crop(f.crop);
            if (crop == null)
            {
                return f.Count(CellState.Ploughed) + " of " + PolderPlan.Cells + " squares are ploughed. Nothing grows here.";
            }
            if (crop.kind == "animal")
            {
                bool fed = f.fed.HasValue && f.fed.Value > life.Now();
                return f.animals + " " + crop.id + (f.animals == 1 ? string.Empty : "s") + ", " + (fed ? "fed for another " + Math.Ceiling((f.fed.Value - life.Now()).TotalHours) + " hours." : "hungry: they give nothing until they are fed.");
            }
            if (f.ripe.HasValue)
            {
                double left = crop.ripe_hours - (life.Now() - f.ripe.Value).TotalHours;
                return "The " + crop.id + " is ripe, " + StarsOf(f, crop) + " of 3 stars. Harvest it within " + Math.Max(1d, Math.Round(left)) + " hours, or it rots.";
            }
            int sown = f.Count(CellState.Sown);
            string text = crop.kind == "tree" ? PolderPlan.Trees + " " + crop.id + " trees" : "The " + crop.id + " is sown on " + sown + " of " + PolderPlan.Cells + " squares";
            return text + (sown == 0 ? "." : ", grown " + Math.Round(f.grown * 100d) + "%. Ripe in about " + HoursLeft(f, crop) + " hours.");
        }

        private MenuPage GatePage(LifePlayer player, string arg)
        {
            FarmField f = Field(int.Parse(arg));
            Company c = CompanyOf(f);
            MenuPage page = new MenuPage { title = PolderPlan.Name(f.index) };
            if (c == null)
            {
                page.text = "For rent from the town: " + Money.Format(Rules.rent_per_day_cents) + " a day.";
                foreach (Company mine in life.Companies.With(player.owner, Rights.Manage))
                {
                    if (mine.Can(Ability.Farms))
                    {
                        page.Button("Rent it for " + mine.name, "rent " + mine.id, true);
                    }
                }
                return page.rows.Count > 0 ? page : page.Line("Only a farm can rent it. You can start one at the town hall.");
            }
            page.text = "Rented by " + c.name + (f.unpaid > 0 ? ", " + f.unpaid + " days of rent are open" : string.Empty) + ".\n" + About(f);
            life.Freight.StoreRows(page, player, c);
            if (!c.May(player.owner, Rights.Farm | Rights.Restock))
            {
                return page;
            }
            FarmStep? next = c.May(player.owner, Rights.Farm) && life.Where(player.client).HasValue ? StepOn(player, c, f, life.Where(player.client).Value, out _) : null;
            if (next.HasValue)
            {
                page.text += "\nNext: " + next.Value.text;
            }
            foreach (KeyValuePair<string, FarmPile> pile in f.store)
            {
                page.Item("At the gate: " + ItemService.Amount(pile.Key, pile.Value.amount) + ". Take what fits in your pockets", "take " + pile.Key, Items.Find(pile.Key));
            }
            if (c.May(player.owner, Rights.Farm))
            {
                Choices(page, f);
            }
            ToolRows(page, player);
            if (c.May(player.owner, Rights.Manage))
            {
                if (f.crop.Length > 0)
                {
                    page.Button("Clear the field: what grows or lives here is gone", "clear", true);
                }
                page.Button("Give the field back to the town", "leave", true);
            }
            return page;
        }

        private void Choices(MenuPage page, FarmField f)
        {
            CropEntry now = Rules.Crop(f.crop);
            if (now != null && now.kind == "animal")
            {
                page.Button("Feed them: " + Money.Format((long)Rules.FeedOf(now) * f.animals) + " for " + Mathf.RoundToInt(Rules.feed_hours) + " hours", "feed");
                if (f.animals < Rules.MostOf(now))
                {
                    page.Button("Buy one more " + now.id + ": " + Money.Format(now.price_cents), "grow " + now.id);
                }
            }
            for (int i = 0; now == null && i < Rules.crops.Length; i++)
            {
                CropEntry crop = Rules.crops[i];
                ItemDef def = Items.Find(crop.item);
                if (def != null)
                {
                    page.Item((crop.kind == "crop" ? "Sow " + crop.id : crop.kind == "tree" ? "Plant " + PolderPlan.Trees + " " + crop.id + " trees" : "Meadow with a " + crop.id) + ": " + Money.Format(crop.price_cents),
                        "grow " + crop.id, def);
                }
            }
        }

        private void ToolRows(MenuPage page, LifePlayer player)
        {
            FarmTool now = ToolOf(player.owner);
            page.Line("Tool behind your tractor: " + (now == FarmTool.Up ? "up" : now.ToString().ToLowerInvariant()) + ".");
            for (FarmTool tool = FarmTool.Up; tool <= FarmTool.Harvest; tool++)
            {
                if (tool != now)
                {
                    page.Button(tool == FarmTool.Up ? "Lift the tool" : "Use it to " + tool.ToString().ToLowerInvariant(), "tool " + (int)tool);
                }
            }
        }

        private string ToolAct(LifePlayer player, string act)
        {
            return int.TryParse(act.Substring(5), out int tool) && tool >= 0 && tool <= 3 ? SetTool(player, (FarmTool)tool) : null;
        }

        private string GateAct(LifePlayer player, string arg, string act, string typed)
        {
            FarmField f = Field(int.Parse(arg));
            Company c = CompanyOf(f);
            if (act.StartsWith("rent ", StringComparison.Ordinal))
            {
                return long.TryParse(act.Substring(5), out long id) ? Rent(player, life.Companies.Find(id), f.index) : null;
            }
            if (c == null)
            {
                return null;
            }
            if (life.Freight.StoreAct(player, act, out string freight))
            {
                return freight;
            }
            if (act.StartsWith("take ", StringComparison.Ordinal))
            {
                return TakeOut(player, f, act.Substring(5));
            }
            if (act.StartsWith("grow ", StringComparison.Ordinal))
            {
                return Choose(player, f, act.Substring(5));
            }
            if (act.StartsWith("tool ", StringComparison.Ordinal))
            {
                return ToolAct(player, act);
            }
            switch (act)
            {
                case "feed": return Feed(player, f);
                case "clear": return Clear(player, f);
                case "leave": return Leave(player, f);
                default: return null;
            }
        }

        // ---------------------------------------------------------------- a tree, the windmill, the phone

        private static bool Tree(string arg, out int field, out int tree)
        {
            string[] parts = arg.Split('.');
            tree = -1;
            field = -1;
            return parts.Length == 2 && int.TryParse(parts[0], out field) && int.TryParse(parts[1], out tree) && field >= 0 && field < PolderPlan.Count && tree >= 0 && tree < PolderPlan.Trees;
        }

        private string AtTree(LifePlayer player, string arg)
        {
            return Tree(arg, out int field, out int tree) ? Near(player, PolderPlan.Tree(field, tree), TreeReach) : "That is not here.";
        }

        private MenuPage TreePage(LifePlayer player, string arg)
        {
            Tree(arg, out int field, out int tree);
            FarmField f = Field(field);
            MenuPage page = new MenuPage { title = "Tree " + (tree + 1), text = About(f) };
            return f.ripe.HasValue && f.cells[tree] == CellState.Sown ? page.Button("Pick the fruit", "pick") : page.Line(f.ripe.HasValue ? "This one is picked." : "Not ripe yet.");
        }

        private string TreeAct(LifePlayer player, string arg, string act, string typed)
        {
            Tree(arg, out int field, out int tree);
            return act == "pick" ? Pick(player, Field(field), tree) : null;
        }

        private MenuPage MillPage(LifePlayer player)
        {
            return new MenuPage { title = "Windmill", text = "The miller makes flour of your wheat: one for one, for " + Money.Format(Rules.mill_fee_cents) + " each. Good wheat becomes good flour." }
                .Button("Mill all the wheat in my pockets", "mill");
        }

        private MenuPage ListPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Fields", text = "The fields are in the polder, west of the canal. Every field has a gate at its north side." };
            foreach (Company c in life.Companies.With(player.owner, Rights.Farm | Rights.Office))
            {
                foreach (FarmField f in Of(c))
                {
                    page.Line(PolderPlan.Name(f.index) + " (" + c.name + "): " + About(f) + (f.Stored > 0 ? " At the gate: " + f.Stored + " pieces." : string.Empty));
                }
            }
            int free = 0;
            for (int i = 0; i < fields.Length; i++)
            {
                free += fields[i].company == 0 ? 1 : 0;
            }
            page.Line(free + " of " + fields.Length + " fields are for rent, " + Money.Format(Rules.rent_per_day_cents) + " a day. Rent one at the post of the field.");
            if (!life.Companies.With(player.owner, Rights.Farm).Exists(c => c.Can(Ability.Farms)))
            {
                return page.Line("You need a farm to rent one. Start it at the company desk in the town hall.");
            }
            FarmStep? next = NextStep(player);
            if (next.HasValue)
            {
                page.Line("Next: " + next.Value.text + (next.Value.place.HasValue && player.wayFarm ? " A column of light shows the place." : string.Empty));
            }
            ToolRows(page, player);
            WayRow(page, player);
            return page;
        }

        private string ListAct(LifePlayer player, string act)
        {
            return act == "guide" ? SwitchWay(player) : act.StartsWith("tool ", StringComparison.Ordinal) ? ToolAct(player, act) : null;
        }

        // ---------------------------------------------------------------- admins

        public const string Help =
              "  fields                               all fields: who rents them and what grows\n"
            + "  field <number>                       one field, with what lies at its gate\n"
            + "  growfield <number>                   makes it ripe now\n"
            + "  freefield <number>                   back to the town; the harvest goes to the storage of the company\n";

        private string NameOf(FarmField f)
        {
            Company c = CompanyOf(f);
            return c != null ? c.name : "a company that is gone";
        }

        public static bool IsAdminCommand(string name)
        {
            return name == "fields" || name == "field" || name == "growfield" || name == "freefield";
        }

        public string Admin(string by, string name, List<string> args)
        {
            if (!IsAdminCommand(name))
            {
                return null;
            }
            if (name == "fields")
            {
                string text = "Fields: " + fields.Length;
                for (int i = 0; i < fields.Length; i++)
                {
                    text += "\n" + (i + 1) + "\t" + (fields[i].company == 0 ? "for rent" : NameOf(fields[i]) + "\t" + About(fields[i]) + "\t" + fields[i].Stored + " at the gate");
                }
                return text;
            }
            FarmField f = args.Count > 0 && int.TryParse(args[0], out int number) ? Field(number - 1) : null;
            if (f == null)
            {
                return "Give the number of a field, 1 to " + fields.Length + ".";
            }
            if (f.company == 0)
            {
                return PolderPlan.Name(f.index) + " is for rent.";
            }
            if (name == "growfield")
            {
                CropEntry crop = Rules.Crop(f.crop);
                if (crop == null || crop.kind == "animal" || f.Count(CellState.Sown) == 0)
                {
                    return "Nothing grows there.";
                }
                f.grown = 1d;
                f.hours = Math.Max(f.hours, 1d);
                f.care = Math.Max(f.care, 1d);
                f.ripe = f.ripe ?? life.Now();
                Done(f, new LifeChange());
                life.LogAdmin(by, "made " + PolderPlan.Name(f.index) + " ripe");
                return PolderPlan.Name(f.index) + " is ripe.";
            }
            if (name == "freefield")
            {
                GiveUp(f, "Taken back by the town");
                life.LogAdmin(by, "took back " + PolderPlan.Name(f.index));
                return PolderPlan.Name(f.index) + " is for rent again.";
            }
            string about = PolderPlan.Name(f.index) + ", " + NameOf(f) + ": " + About(f);
            foreach (KeyValuePair<string, FarmPile> pile in f.store)
            {
                about += "\n" + ItemService.Amount(pile.Key, pile.Value.amount);
            }
            return about;
        }
    }
}
