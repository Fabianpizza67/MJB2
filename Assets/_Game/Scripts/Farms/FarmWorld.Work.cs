using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Farms
{
    /// <summary>The work on a field: seed, the tractor with its tools, picking trees, animals, and the goods at the gate for vans and pockets.</summary>
    public sealed partial class FarmWorld
    {
        private const float StepSeconds = 0.2f;

        /// <summary>The tool hangs this far behind the middle of the tractor.</summary>
        private const float Behind = 2.6f;
        private float stepIn;

        public FarmTool ToolOf(long owner)
        {
            return tools.TryGetValue(owner, out FarmTool tool) ? tool : FarmTool.Up;
        }

        public string SetTool(LifePlayer player, FarmTool tool)
        {
            tools[player.owner] = tool;
            return tool == FarmTool.Up ? "The tool is up: you can drive over everything." : "The tool is down: " + tool.ToString().ToLowerInvariant() + ". Drive slowly over your field.";
        }

        /// <summary>Every frame of the server: about five times a second every tractor does its work where it really is.</summary>
        public void Step(float seconds)
        {
            stepIn -= seconds;
            if (stepIn > 0f || !VehicleService.Exists)
            {
                return;
            }
            stepIn = StepSeconds;
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                if (car.net == null || car.net.Authority == null || car.net.Seats.Count == 0 || VehicleConfigStore.Current.Model(car.modelIndex).kind != "tractor")
                {
                    continue;
                }
                VehicleState s = car.net.Authority.State;
                Drive(car.net.Driver, s.position, s.yaw, s.SpeedKmh);
            }
        }

        /// <summary>A tractor at a place, with the tool of its driver behind it. Returns what was done to a square, or null.</summary>
        public string Drive(ulong driver, Vector3 at, float yaw, float kmh)
        {
            LifePlayer player = life.Player(driver);
            FarmTool tool = player != null ? ToolOf(player.owner) : FarmTool.Up;
            if (tool == FarmTool.Up || !(kmh >= Rules.work_slowest_kmh))
            {
                return null;
            }
            Vector3 place = at - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * Behind;
            FarmField f = Field(PolderPlan.At(place.x, place.z, out int cell));
            Company c = f != null ? CompanyOf(f) : null;
            string done = c == null || c.frozen || !c.May(player.owner, Rights.Farm) || kmh > Rules.work_fastest_kmh ? null : Work(f, cell, tool);
            string say = f == null ? null : done != null ? AfterWork(f, tool) : WhyNothing(player, tool, f, cell, kmh);
            if (say != null)
            {
                Say(player, say, done != null);
            }
            return done;
        }

        private string Work(FarmField f, int cell, FarmTool tool)
        {
            CropEntry crop = Rules.Crop(f.crop);
            if (crop != null && crop.kind != "crop")
            {
                return null;
            }
            CatchUp(f);
            // It may have rotted a moment ago.
            crop = Rules.Crop(f.crop);
            LifeChange change = new LifeChange();
            string done = null;
            switch (tool)
            {
                case FarmTool.Plough:
                    if (f.cells[cell] == CellState.Rough || f.cells[cell] == CellState.Picked)
                    {
                        f.cells[cell] = CellState.Ploughed;
                        done = "ploughed";
                    }
                    break;
                case FarmTool.Sow:
                    if (crop != null && f.cells[cell] == CellState.Ploughed && f.seeds > 0 && f.ripe == null)
                    {
                        SowOne(f, cell);
                        done = "sown";
                    }
                    break;
                case FarmTool.Harvest:
                    if (crop != null && f.ripe.HasValue && f.cells[cell] == CellState.Sown && RoomIn(f) >= crop.yield)
                    {
                        HarvestOne(f, crop, cell, StarsOf(f, crop), change);
                        done = "harvested";
                    }
                    break;
            }
            if (done != null)
            {
                Done(f, change);
            }
            return done;
        }

        /// <summary>Later squares have to catch up: the whole field is as far as its average.</summary>
        private static void SowOne(FarmField f, int cell)
        {
            int sown = f.Count(CellState.Sown);
            f.grown = f.grown * sown / (sown + 1);
            f.cells[cell] = CellState.Sown;
            f.seeds--;
        }

        /// <summary>One square goes to the gate. After the last one the field is free for something else. The caller has checked that it fits.</summary>
        private void HarvestOne(FarmField f, CropEntry crop, int cell, int stars, LifeChange change)
        {
            PutAway(change, f, Items.WithStars(crop.item, stars), crop.yield);
            f.cells[cell] = CellState.Picked;
            if (f.Count(CellState.Sown) == 0)
            {
                f.crop = string.Empty;
                f.seeds = 0;
                Rest(f);
            }
        }

        /// <summary>A tree is empty. After the last one the next fruit begins to grow.</summary>
        private void PickedOne(FarmField f, int tree)
        {
            f.cells[tree] = CellState.Picked;
            for (int i = 0; i < PolderPlan.Trees; i++)
            {
                if (f.cells[i] != CellState.Picked)
                {
                    return;
                }
            }
            NextRound(f);
        }

        /// <summary>One star, one more for harvesting in time, and one more when the season and the rain were good to it.</summary>
        public int StarsOf(FarmField f, CropEntry crop)
        {
            bool fresh = f.ripe.HasValue && (life.Now() - f.ripe.Value).TotalHours <= crop.ripe_hours * Rules.fresh_part;
            bool good = f.hours > 0d && f.care / f.hours * 100d >= Rules.good_growth_percent;
            return 1 + (fresh ? 1 : 0) + (good ? 1 : 0);
        }

        // ---------------------------------------------------------------- choosing what grows

        private bool Pay(long who, Company c, long cents, string what, LifeChange change)
        {
            CompanyWorld.Ready(c.Account);
            if (!CompanyWorld.Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, "Farm: " + what, change))
            {
                return false;
            }
            life.Companies.Book(change, c, "farm", -cents, 0, who, what);
            return true;
        }

        private static string Short(Company c, long cents)
        {
            return c.name + " does not have " + Money.Format(cents) + " in its account.";
        }

        /// <summary>Buys the seed for a whole field, plants an orchard, or puts one animal on a meadow.</summary>
        public string Choose(LifePlayer player, FarmField f, string id)
        {
            Company c = CompanyOf(f);
            CropEntry crop = Rules.Crop(id);
            if (c == null || crop == null || !c.May(player.owner, Rights.Farm) || c.frozen)
            {
                return "You may not do that.";
            }
            bool more = crop.kind == "animal" && f.crop == id;
            if (f.crop.Length > 0 && !more)
            {
                return "There is something on this field already.";
            }
            if (more && f.animals >= Rules.MostOf(crop))
            {
                return "There is no room for more: at most " + Rules.MostOf(crop) + " on one field.";
            }
            CatchUp(f);
            LifeChange change = new LifeChange();
            if (!Pay(player.owner, c, crop.price_cents, crop.kind == "animal" ? "a " + crop.id : crop.kind == "tree" ? crop.id + " trees" : "seed, " + crop.id, change))
            {
                return Short(c, crop.price_cents);
            }
            f.crop = id;
            if (!more)
            {
                Rest(f);
            }
            if (crop.kind == "animal")
            {
                if (more && f.fed.HasValue && f.fed.Value > life.Now())
                {
                    // The feed that is there is shared with the new one, so nobody feeds one and then buys the others.
                    f.fed = life.Now().AddHours((f.fed.Value - life.Now()).TotalHours * f.animals / (f.animals + 1));
                }
                f.animals++;
                Done(f, change);
                return "There " + (f.animals == 1 ? "is one " + crop.id : "are " + f.animals + " " + crop.id + "s") + " on the field now. They only give something while they are fed.";
            }
            if (crop.kind == "tree")
            {
                f.SetAll(CellState.Rough);
                NextRound(f);
                Done(f, change);
                return PolderPlan.Trees + " " + crop.id + " trees are planted. The fruit is picked by hand.";
            }
            f.seeds = PolderPlan.Cells;
            Done(f, change);
            return "The seed is on the field. Plough, sow and harvest with a tractor; choose its tool on this page or with your phone.";
        }

        public string Feed(LifePlayer player, FarmField f)
        {
            Company c = CompanyOf(f);
            CropEntry animal = Rules.Crop(f.crop);
            if (c == null || animal == null || animal.kind != "animal" || f.animals == 0 || !c.May(player.owner, Rights.Farm) || c.frozen)
            {
                return "There is nothing to feed.";
            }
            DateTime now = life.Now();
            DateTime until = f.fed.HasValue && f.fed.Value > now ? f.fed.Value : now;
            if ((until - now).TotalHours > Rules.feed_hours)
            {
                return "They have enough for now.";
            }
            long cents = (long)Rules.FeedOf(animal) * f.animals;
            CatchUp(f);
            LifeChange change = new LifeChange();
            if (!Pay(player.owner, c, cents, "feed for " + f.animals + " " + animal.id + (f.animals == 1 ? string.Empty : "s"), change))
            {
                return Short(c, cents);
            }
            f.fed = until.AddHours(Rules.feed_hours);
            Done(f, change);
            return "Fed. That is enough for " + Math.Round((f.fed.Value - now).TotalHours) + " hours.";
        }

        /// <summary>Takes away what grows, trees or animals. Nothing comes back for it.</summary>
        public string Clear(LifePlayer player, FarmField f)
        {
            Company c = CompanyOf(f);
            if (c == null || !c.May(player.owner, Rights.Manage))
            {
                return "You may not do that.";
            }
            Clean(f);
            Done(f, new LifeChange());
            return "The field is empty.";
        }

        // ---------------------------------------------------------------- by hand

        /// <summary>Picks one tree: into the pockets what fits, and the rest goes to the gate.</summary>
        public string Pick(LifePlayer player, FarmField f, int tree)
        {
            Company c = CompanyOf(f);
            CropEntry crop = Rules.Crop(f.crop);
            if (c == null || crop == null || crop.kind != "tree" || tree < 0 || tree >= PolderPlan.Trees || !c.May(player.owner, Rights.Farm))
            {
                return "There is nothing to pick for you.";
            }
            CatchUp(f);
            LifeChange change = new LifeChange();
            if (!f.ripe.HasValue || f.cells[tree] != CellState.Sown)
            {
                return f.cells[tree] == CellState.Picked ? "This tree is picked already." : "The fruit is not ripe yet.";
            }
            ItemDef def = Items.WithStars(crop.item, StarsOf(f, crop));
            Pack pack = life.Items.PackOf(player.owner);
            int inPockets = Math.Min(crop.yield, pack.Room(def));
            if (crop.yield - inPockets > RoomIn(f))
            {
                return "Your pockets and the gate are full.";
            }
            if (inPockets > 0)
            {
                pack.Put(def, inPockets, change);
            }
            PutAway(change, f, def, crop.yield - inPockets);
            PickedOne(f, tree);
            Write(change, f);
            life.Items.Done(player.owner, change);
            Changed?.Invoke(f.index);
            return ItemService.Amount(def.id, crop.yield) + (inPockets == crop.yield ? " in your pockets." : ", " + (crop.yield - inPockets) + " of them at the gate.");
        }

        public string TakeOut(LifePlayer player, FarmField f, string item)
        {
            Company c = CompanyOf(f);
            ItemDef def = Items.Find(item);
            if (c == null || def == null || !c.May(player.owner, Rights.Farm | Rights.Restock) || !f.store.TryGetValue(item, out FarmPile pile))
            {
                return "There is nothing to take.";
            }
            int part = Math.Min(pile.amount, life.Items.PackOf(player.owner).Room(def));
            if (part <= 0)
            {
                return "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            TakeAway(change, f, item, part, out int mark);
            life.Items.PackOf(player.owner).Put(def, part, change, mark);
            life.Items.Done(player.owner, change);
            Changed?.Invoke(f.index);
            return ItemService.Amount(item, part) + " in your pockets.";
        }

        /// <summary>The windmill: wheat from the pockets becomes as much flour, just as good.</summary>
        public string Mill(LifePlayer player)
        {
            Pack pack = life.Items.PackOf(player.owner);
            LifeChange change = new LifeChange();
            int all = 0;
            for (int star = 1; star <= 3; star++)
            {
                all += pack.Count(Items.WithStars("wheat", star).id);
            }
            if (all == 0)
            {
                return "You have no wheat with you.";
            }
            long cents = (long)all * Rules.mill_fee_cents;
            string no = life.Companies.PlayerPays(player, cents, false, WalletAccounts.Government, "Windmill", change, out _);
            if (no != null)
            {
                return no;
            }
            life.Companies.BookTown(change, "mill", cents, 0, all + " wheat");
            for (int star = 1; star <= 3; star++)
            {
                string wheat = Items.WithStars("wheat", star).id;
                int n = pack.Count(wheat);
                if (n > 0)
                {
                    pack.Take(wheat, n, change);
                    // Flour takes the room of the wheat: they stack the same (see the self-test).
                    pack.Put(Items.WithStars("flour", star), n, change);
                }
            }
            life.Items.Done(player.owner, change);
            return all + " flour, for " + Money.Format(cents) + ".";
        }

        // ---------------------------------------------------------------- vans at the gate

        private sealed class Gate : IGoodsStore
        {
            public FarmWorld farm;
            public FarmField field;

            public Company Company => farm.CompanyOf(field);
            public string Name => PolderPlan.Name(field.index);
            public Vector3 Place => PolderPlan.Sign(field.index);
            public bool Main => true;

            public List<KeyValuePair<string, int>> Goods
            {
                get
                {
                    List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>();
                    foreach (KeyValuePair<string, FarmPile> pair in field.store)
                    {
                        list.Add(new KeyValuePair<string, int>(pair.Key, pair.Value.amount));
                    }
                    return list;
                }
            }

            public int Room(string item)
            {
                return farm.RoomIn(field);
            }

            public bool Take(LifeChange change, string item, int amount, out int mark)
            {
                return TakeAway(change, field, item, amount, out mark);
            }

            public bool Put(LifeChange change, string item, int amount, int mark)
            {
                if (amount <= 0 || amount > farm.RoomIn(field) || Items.Find(item) == null)
                {
                    return false;
                }
                farm.PutAway(change, field, Items.Find(item), amount, mark);
                return true;
            }

            public void Changed()
            {
                farm.Changed?.Invoke(field.index);
            }
        }

        /// <summary>The numbers of the fields of a company.</summary>
        public List<int> FieldsOf(long company)
        {
            List<int> list = new List<int>();
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].company == company)
                {
                    list.Add(i);
                }
            }
            return list;
        }

        /// <summary>The posts of all fields of a company, as places where goods are.</summary>
        public List<IGoodsStore> StoresOf(Company c)
        {
            List<IGoodsStore> list = new List<IGoodsStore>();
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].company == c.id)
                {
                    list.Add(new Gate { farm = this, field = fields[i] });
                }
            }
            return list;
        }

        private IGoodsStore StoreNear(Vector3 at, float metres)
        {
            FarmField best = null;
            float nearest = metres;
            for (int i = 0; i < fields.Length; i++)
            {
                Vector3 sign = PolderPlan.Sign(i);
                float away = new Vector2(at.x - sign.x, at.z - sign.z).magnitude;
                if (fields[i].company != 0 && away <= nearest)
                {
                    nearest = away;
                    best = fields[i];
                }
            }
            return best != null ? new Gate { farm = this, field = best } : null;
        }
    }
}
