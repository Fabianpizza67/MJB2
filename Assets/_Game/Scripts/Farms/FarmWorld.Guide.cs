using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Farms
{
    /// <summary>
    /// Helps a farmer along: the next thing to do in the corner of the screen with a marker at the place, and why a tool that is down does nothing.
    /// Only words and a marker: nothing here changes a field.
    /// </summary>
    public sealed partial class FarmWorld
    {
        private const double GuideSeconds = 2d;
        private const double SaySeconds = 3d;
        private const double SameSeconds = 25d;

        /// <summary>What a farmer has to do now.</summary>
        public struct FarmStep
        {
            public string text;
            public Vector3? place;
        }

        /// <summary>Who put the help away, until the server starts again.</summary>

        private readonly Dictionary<long, string> shownStep = new Dictionary<long, string>();
        private readonly Dictionary<long, (string text, double at)> said = new Dictionary<long, (string, double)>();
        private double nextGuide;

        /// <summary>Where the nearest tractor of a company stands, or null when it has none. Replaceable for the self-tests.</summary>
        public Func<Company, Vector3, Vector3?> TractorNear;

        /// <summary>Somebody sits at the wheel of a tractor. Replaceable for the self-tests.</summary>
        public Func<ulong, bool> OnTractor;

        private void AddGuide()
        {
            TractorNear = FindTractor;
            OnTractor = client => VehicleService.Exists && VehicleService.Current.SeatOf(client, out VehicleEntry car) == 0 && VehicleConfigStore.Current.Model(car.modelIndex).kind == "tractor";
        }

        private Vector3? FindTractor(Company c, Vector3 from)
        {
            Vector3? best = null;
            VehicleService cars = life.Cars.Cars();
            foreach (CompanyVehicle v in life.Companies.VehiclesOf(c))
            {
                VehicleEntry car = cars?.FindId(v.car);
                if (car == null || VehicleConfigStore.Current.Model(car.modelIndex).kind != "tractor")
                {
                    continue;
                }
                Vector3 at = VehicleService.PlaceOf(car);
                if (!best.HasValue || Flat(at, from) < Flat(best.Value, from))
                {
                    best = at;
                }
            }
            return best;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            return (a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z);
        }

        // ---------------------------------------------------------------- the next step

        /// <summary>For the Help app. The way is only shown to who asked for it there or in the Fields app.</summary>
        public void FillTask(LifePlayer player, TaskView view)
        {
            FarmStep? step = NextStep(player);
            if (!step.HasValue)
            {
                return;
            }
            view.Todo(step.Value.text);
            if (step.Value.place.HasValue && player.wayFarm && !view.marker)
            {
                view.marker = true;
                view.x = step.Value.place.Value.x;
                view.y = step.Value.place.Value.y;
                view.z = step.Value.place.Value.z;
            }
        }

        /// <summary>The most useful thing that this player can do for a farm now, or null when there is nothing to do but wait.</summary>
        public FarmStep? NextStep(LifePlayer player)
        {
            Vector3? here = life.Where(player.client);
            if (!here.HasValue)
            {
                return null;
            }
            foreach (Company c in life.Companies.With(player.owner, Rights.Farm))
            {
                if (!c.Can(Ability.Farms) || c.closed || c.frozen)
                {
                    continue;
                }
                List<FarmField> mine = Of(c);
                FarmStep? best = mine.Count == 0 ? FirstField(player, c, here.Value) : null;
                int rank = int.MaxValue;
                for (int i = 0; i < mine.Count; i++)
                {
                    FarmStep? step = StepOn(player, c, mine[i], here.Value, out int now);
                    // The field somebody stands on goes first, so the marker does not jump about.
                    now = now * 2 + (PolderPlan.At(here.Value.x, here.Value.z, out _) == mine[i].index ? 0 : 1);
                    if (step.HasValue && now < rank)
                    {
                        rank = now;
                        best = step;
                    }
                }
                if (best.HasValue)
                {
                    return best;
                }
            }
            return null;
        }

        private FarmStep? FirstField(LifePlayer player, Company c, Vector3 here)
        {
            if (!c.May(player.owner, Rights.Manage))
            {
                return null;
            }
            if (CompanyWorld.Funds(c) < Rules.rent_per_day_cents)
            {
                return new FarmStep { text = c.name + " needs money to rent a field: " + Money.Format(Rules.rent_per_day_cents) + " a day, and more for seed and a tractor. Company app, " + c.name + ", Money." };
            }
            Vector3? best = null;
            for (int i = 0; i < fields.Length; i++)
            {
                Vector3 sign = PolderPlan.Sign(i);
                if (fields[i].company == 0 && (!best.HasValue || Flat(sign, here) < Flat(best.Value, here)))
                {
                    best = sign;
                }
            }
            return best.HasValue ? new FarmStep { text = "Rent a field for " + c.name + ": walk up to the post of a free field in the polder and press {Player/Interact}.", place = best } : (FarmStep?)null;
        }

        /// <summary>What a field needs from this player. A lower rank is more urgent.</summary>
        private FarmStep? StepOn(LifePlayer player, Company c, FarmField f, Vector3 here, out int rank)
        {
            string name = PolderPlan.Name(f.index);
            Vector3 sign = PolderPlan.Sign(f.index);
            CropEntry crop = Rules.Crop(f.crop);
            bool helped = c.workers.hired;
            rank = 0;
            if (f.ripe.HasValue && crop != null)
            {
                if (RoomIn(f) < crop.yield)
                {
                    return new FarmStep { text = "The post of " + name + " is full: take what lies there away before you harvest more.", place = sign };
                }
                if (crop.kind == "tree")
                {
                    int tree = First(f, CellState.Sown, PolderPlan.Trees);
                    return tree < 0 ? (FarmStep?)null : new FarmStep { text = "Pick the " + crop.id + "s on " + name + ": walk up to a tree and press {Player/Interact}.", place = PolderPlan.Tree(f.index, tree) };
                }
                return WithTractor(player, c, f, FarmTool.Harvest, "Harvest " + name + ": " + f.Count(CellState.Sown) + " squares to go.", here, s => s == CellState.Sown);
            }
            rank = 1;
            if (crop != null && crop.kind == "animal" && !(f.fed.HasValue && f.fed.Value > life.Now()))
            {
                return new FarmStep { text = "The " + crop.id + "s on " + name + " are hungry: feed them at the post of the field ({Player/Interact}).", place = sign };
            }
            rank = 2;
            if (crop != null && crop.kind == "crop" && f.seeds > 0 && !helped)
            {
                int rough = f.Count(CellState.Rough) + f.Count(CellState.Picked);
                int ready = f.Count(CellState.Ploughed);
                bool sow = ready > 0 && (rough == 0 || ready >= f.seeds || ToolOf(player.owner) == FarmTool.Sow);
                return sow ? WithTractor(player, c, f, FarmTool.Sow, "Sow " + name + ": " + Math.Min(ready, f.seeds) + " squares to go.", here, s => s == CellState.Ploughed)
                    : rough > 0 ? WithTractor(player, c, f, FarmTool.Plough, "Plough " + name + ": " + rough + " squares to go.", here, s => s == CellState.Rough || s == CellState.Picked) : null;
            }
            rank = 3;
            if (f.Stored > 0 && (crop == null || crop.kind != "crop"))
            {
                return new FarmStep
                {
                    text = f.Stored + " pieces wait at the post of " + name + ". Press {Player/Interact} there to pack a crate or fill your pockets. The harbour, bakeries and restaurants buy them.", place = sign
                };
            }
            rank = 4;
            return crop == null ? new FarmStep { text = "Choose what grows on " + name + ": press {Player/Interact} at its post.", place = sign } : (FarmStep?)null;
        }

        private FarmStep? WithTractor(LifePlayer player, Company c, FarmField f, FarmTool tool, string work, Vector3 here, Func<CellState, bool> todo)
        {
            if (!OnTractor(player.client))
            {
                Vector3? tractor = TractorNear(c, here);
                if (tractor.HasValue)
                {
                    return new FarmStep { text = work + " Get in the tractor of " + c.name + ".", place = tractor };
                }
                IslandBuilding dealer = CityPlaces.Named(CityPlaces.Dealer);
                return c.May(player.owner, Rights.Spend) && dealer != null
                    ? new FarmStep { text = work + " You need a tractor: rent or buy one for " + c.name + " at the car dealer. It is brought to the polder.", place = LifeWorld.DoorOf(dealer) }
                    : new FarmStep { text = work + " " + c.name + " has no tractor yet: ask who runs it to rent one at the car dealer." };
            }
            Vector3 best = PolderPlan.Sign(f.index);
            float least = float.MaxValue;
            for (int i = 0; i < f.cells.Length; i++)
            {
                Vector3 at = PolderPlan.Middle(f.index, i);
                if (todo(f.cells[i]) && Flat(at, here) < least)
                {
                    least = Flat(at, here);
                    best = at;
                }
            }
            return new FarmStep
            {
                text = work + (ToolOf(player.owner) == tool ? " Drive over them, slower than " + Mathf.RoundToInt(Rules.work_fastest_kmh) + " km/h."
                    : " First put the tool down: Fields app on your phone, \"" + UseText(tool) + "\"."), place = best
            };
        }

        private static string UseText(FarmTool tool)
        {
            return tool == FarmTool.Up ? "Lift the tool" : "Use it to " + tool.ToString().ToLowerInvariant();
        }

        /// <summary>Every two seconds: whose line in the corner has to change.</summary>
        private void GuideSecond(double clock)
        {
            if (clock < nextGuide)
            {
                return;
            }
            nextGuide = clock + GuideSeconds;
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                FarmStep? step = NextStep(p);
                string now = step.HasValue ? step.Value.text + step.Value.place : string.Empty;
                shownStep.TryGetValue(p.owner, out string before);
                if (now != (before ?? string.Empty))
                {
                    shownStep[p.owner] = now;
                    life.Notify(p.owner, LifeView.Task);
                }
            }
        }

        private void WayRow(MenuPage page, LifePlayer player)
        {
            page.Button(player.wayFarm ? "Stop showing the way" : "Show me where, with a column of light", "guide");
        }

        /// <summary>In the Help app, under the things to do: only when the next step of the farm is at a place.</summary>
        public void HelpRow(LifePlayer player, MenuPage page)
        {
            FarmStep? next = NextStep(player);
            if (next.HasValue && next.Value.place.HasValue)
            {
                page.Button(player.wayFarm ? "Stop showing the way for the farm" : "Farm: show me where, with a column of light", "wayfarm");
            }
        }

        public string SwitchWay(LifePlayer player)
        {
            player.wayFarm = !player.wayFarm;
            life.Notify(player.owner, LifeView.Task);
            return player.wayFarm ? "A column of light shows the place." : "Hidden.";
        }

        // ---------------------------------------------------------------- why nothing happens

        /// <summary>Tells somebody something about their work, and not the same thing over and over.</summary>
        private void Say(LifePlayer player, string text, bool always)
        {
            double clock = life.Clock();
            if (!always && said.TryGetValue(player.owner, out (string text, double at) last) && clock - last.at < (last.text == text ? SameSeconds : SaySeconds))
            {
                return;
            }
            said[player.owner] = (text, clock);
            life.Tell(player.client, text);
        }

        /// <summary>Why the tool behind a tractor does nothing at a place, or null when there is nothing to say about it.</summary>
        private string WhyNothing(LifePlayer player, FarmTool tool, FarmField f, int cell, float kmh)
        {
            if (tool == FarmTool.Up || f == null || !(kmh >= Rules.work_slowest_kmh))
            {
                return null;
            }
            Company c = CompanyOf(f);
            string name = PolderPlan.Name(f.index);
            if (c == null)
            {
                return "Nobody rents " + name + ". Rent it at its post first.";
            }
            if (!c.May(player.owner, Rights.Farm))
            {
                return name + " belongs to " + c.name + ". You do not work on it.";
            }
            if (c.frozen)
            {
                return "The town froze " + c.name + ".";
            }
            if (kmh > Rules.work_fastest_kmh)
            {
                return "Too fast for the tool: stay under " + Mathf.RoundToInt(Rules.work_fastest_kmh) + " km/h.";
            }
            CropEntry crop = Rules.Crop(f.crop);
            if (crop != null && crop.kind != "crop")
            {
                return "There are " + crop.id + (crop.kind == "tree" ? " trees" : "s") + " on " + name + ": no work for a tractor.";
            }
            CellState here = f.cells[cell];
            if (tool == FarmTool.Plough)
            {
                return f.Count(CellState.Rough) + f.Count(CellState.Picked) > 0 ? null : f.Count(CellState.Ploughed) == 0 ? name + " is sown already." : AfterPlough(f);
            }
            if (tool == FarmTool.Sow)
            {
                return crop == null ? "There is no seed for " + name + ": choose what grows here at its post." : f.seeds == 0 ? AfterSow(f, crop)
                    : here == CellState.Rough || here == CellState.Picked ? "This square is not ploughed yet. Plough first, then sow." : null;
            }
            return crop == null ? "There is nothing to harvest on " + name + "." : !f.ripe.HasValue ? "The " + crop.id + " is not ripe yet." : here == CellState.Sown && RoomIn(f) < crop.yield
                ? "The post of " + name + " is full. Take away what lies there, then harvest on." : null;
        }

        private string AfterPlough(FarmField f)
        {
            return PolderPlan.Name(f.index) + " is ploughed. " + (f.crop.Length == 0 ? "Now choose what grows here, at its post." : "Now sow: Fields app on your phone, \"" + UseText(FarmTool.Sow) + "\".");
        }

        private string AfterSow(FarmField f, CropEntry crop)
        {
            return f.ripe.HasValue ? "The " + crop.id + " is ripe: harvest it." : PolderPlan.Name(f.index) + " is sown. " + "The " + crop.id + " is ripe in about " + HoursLeft(f, crop)
                + " hours, also while you are away. You get a message.";
        }

        private string AfterHarvest(FarmField f)
        {
            return PolderPlan.Name(f.index) + " is harvested: " + f.Stored + " pieces lie at its post. Pack them in crates there and sell them at the harbour, or offer them to other companies with the Freight app.";
        }

        private double HoursLeft(FarmField f, CropEntry crop)
        {
            double rate = Math.Max(0.01d, crop.Month(DutchTime.FromUtc(life.Now()).Month) * Weather());
            return Math.Max(1d, Math.Round((1d - f.grown) * crop.hours / rate));
        }

        /// <summary>The last square of a piece of work: what comes next.</summary>
        private string AfterWork(FarmField f, FarmTool tool)
        {
            CropEntry crop = Rules.Crop(f.crop);
            switch (tool)
            {
                case FarmTool.Plough: return f.Count(CellState.Rough) + f.Count(CellState.Picked) == 0 ? AfterPlough(f) : null;
                case FarmTool.Sow: return crop != null && f.seeds == 0 ? AfterSow(f, crop) : null;
                default: return crop == null && f.Count(CellState.Sown) == 0 ? AfterHarvest(f) : null;
            }
        }
    }
}
