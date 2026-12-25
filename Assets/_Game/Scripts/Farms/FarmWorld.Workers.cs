using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Farms
{
    /// <summary>
    /// Town workers on the fields of a farm that hired them: they harvest what is ripe, pick fruit, feed hungry animals, and plough and sow where the boss
    /// bought seed. They are slower than somebody with a tractor, and what they bring to the gate is always plain. They choose nothing themselves: without
    /// seed, without money for feed or with a full gate they wait, and waiting is not paid.
    /// </summary>
    public sealed partial class FarmWorld
    {
        /// <summary>In the order in which it is done.</summary>
        private enum FieldJob
        {
            Harvest,
            Pick,
            Feed,
            Plough,
            Sow,
            None
        }

        /// <summary>The minutes that already went into the piece of work they are doing now, per company. Only in memory.</summary>
        private readonly Dictionary<long, float> halfDone = new Dictionary<long, float>();

        private WorkerRules Workers => life.config.company.workers;

        /// <summary>A piece of the day of the town workers of one company. Returns the minutes in which there was something to do.</summary>
        public float WorkFields(Company c, float minutes)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].company == c.id)
                {
                    CatchUp(fields[i]);
                }
            }
            halfDone.TryGetValue(c.id, out float before);
            float left = minutes;
            while (true)
            {
                FieldJob job = NextJob(c, out FarmField f, out int cell, out string wait);
                if (job == FieldJob.None)
                {
                    before = 0f;
                    c.workers.why = wait;
                    break;
                }
                c.workers.why = "working on " + PolderPlan.Name(f.index) + ".";
                float needs = Mathf.Max(0f, MinutesOf(job) - before);
                if (left < needs)
                {
                    before += left;
                    left = 0f;
                    break;
                }
                left -= needs;
                before = 0f;
                Do(c, f, cell, job);
            }
            halfDone[c.id] = before;
            return minutes - left;
        }

        private float MinutesOf(FieldJob job)
        {
            return job == FieldJob.Pick ? Workers.minutes_per_tree : job == FieldJob.Feed ? Workers.minutes_per_feeding : Workers.minutes_per_square;
        }

        /// <summary>The most urgent work on all fields of a company, or why they wait.</summary>
        private FieldJob NextJob(Company c, out FarmField field, out int cell, out string wait)
        {
            FieldJob best = FieldJob.None;
            field = null;
            cell = -1;
            wait = "waiting: nothing is ripe, and there is no field with seed to sow.";
            for (int i = 0; i < fields.Length; i++)
            {
                FarmField f = fields[i];
                CropEntry crop = f.company == c.id ? Rules.Crop(f.crop) : null;
                if (crop == null)
                {
                    continue;
                }
                FieldJob job = JobOn(c, f, crop, out int at, ref wait);
                if (job < best)
                {
                    best = job;
                    field = f;
                    cell = at;
                }
            }
            return best;
        }

        private FieldJob JobOn(Company c, FarmField f, CropEntry crop, out int cell, ref string wait)
        {
            cell = 0;
            if (crop.kind == "animal")
            {
                if (f.animals == 0 || f.fed.HasValue && f.fed.Value > life.Now())
                {
                    return FieldJob.None;
                }
                if (RoomIn(f) <= 0)
                {
                    wait = "waiting: the gate of " + PolderPlan.Name(f.index) + " is full.";
                    return FieldJob.None;
                }
                if (c.frozen || CompanyWorld.Funds(c) < (long)Rules.FeedOf(crop) * f.animals)
                {
                    wait = "waiting: there is no money for feed on " + PolderPlan.Name(f.index) + ".";
                    return FieldJob.None;
                }
                return FieldJob.Feed;
            }
            if (f.ripe.HasValue)
            {
                cell = First(f, CellState.Sown, crop.kind == "tree" ? PolderPlan.Trees : PolderPlan.Cells);
                if (cell >= 0 && RoomIn(f) < crop.yield)
                {
                    wait = "waiting: the gate of " + PolderPlan.Name(f.index) + " is full.";
                    return FieldJob.None;
                }
                return cell < 0 ? FieldJob.None : crop.kind == "tree" ? FieldJob.Pick : FieldJob.Harvest;
            }
            int ploughed = crop.kind == "crop" ? f.Count(CellState.Ploughed) : 0;
            if (crop.kind != "crop" || f.seeds <= 0)
            {
                return FieldJob.None;
            }
            // First all the ground that there is seed for, then the seed.
            if (ploughed < f.seeds)
            {
                cell = Mathf.Max(First(f, CellState.Picked, PolderPlan.Cells), First(f, CellState.Rough, PolderPlan.Cells));
                if (cell >= 0)
                {
                    return FieldJob.Plough;
                }
            }
            cell = First(f, CellState.Ploughed, PolderPlan.Cells);
            return cell >= 0 ? FieldJob.Sow : FieldJob.None;
        }

        private static int First(FarmField f, CellState state, int of)
        {
            for (int i = 0; i < of; i++)
            {
                if (f.cells[i] == state)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>One piece of work, in one stored change.</summary>
        private void Do(Company c, FarmField f, int cell, FieldJob job)
        {
            CropEntry crop = Rules.Crop(f.crop);
            LifeChange change = new LifeChange();
            switch (job)
            {
                case FieldJob.Plough:
                    f.cells[cell] = CellState.Ploughed;
                    break;
                case FieldJob.Sow:
                    SowOne(f, cell);
                    break;
                case FieldJob.Harvest:
                    HarvestOne(f, crop, cell, 1, change);
                    c.workers.made += crop.yield;
                    break;
                case FieldJob.Pick:
                    PutAway(change, f, Items.Find(crop.item), crop.yield);
                    PickedOne(f, cell);
                    c.workers.made += crop.yield;
                    break;
                case FieldJob.Feed:
                    if (!Pay(0, c, (long)Rules.FeedOf(crop) * f.animals, "feed for " + f.animals + " " + crop.id + (f.animals == 1 ? string.Empty : "s") + ", by the town workers", change))
                    {
                        return;
                    }
                    f.fed = life.Now().AddHours(Rules.feed_hours);
                    break;
            }
            Done(f, change);
        }
    }
}
