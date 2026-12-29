using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What one step of tuning costs in a garage that asks 100%, with the work.</summary>
    [Serializable]
    public sealed class TuningPrice
    {
        /// <summary>The part and the step, like "spoiler_2".</summary>
        public string id;
        public int cents;

        public TuningPrice()
        {
        }

        public TuningPrice(string id, int cents)
        {
            this.id = id;
            this.cents = cents;
        }
    }

    /// <summary>Garages of players, the garage of the town that helps when there are none, and towing: the "garage" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class GarageRules
    {
        /// <summary>What a new garage asks. The owner changes it on the phone.</summary>
        public int labour_cents = 250;
        [Rule(50d, 400d, "Garages: what a new garage asks for repairs, in percent of the damage")] public float repair_percent = 100f;
        [Rule(50d, 400d, "Garages: what a new garage asks for tuning, in percent of the list")] public float tuning_percent = 100f;
        public int tow_cents = 5000;

        /// <summary>The most work and the most percent that an owner can ask.</summary>
        public int most_labour_cents = 20000;
        public int most_tow_cents = 50000;

        /// <summary>The garage of the town, for when no player mechanic is at work: dearer and slower. The first job of a car also costs the call-out of the cars block.</summary>
        [Rule(100d, 500d, "Town garage: what it asks, in percent of the damage and of the tuning list")] public float town_percent = 150f;
        public int town_labour_cents = 500;
        [Rule(1d, 1800d, "Town garage: seconds for every job")] public float town_job_seconds = 45f;

        /// <summary>The tow service of the town, for when no garage can come.</summary>
        public int town_tow_cents = 7500;
        [Rule(1d, 3600d, "Town tow service: seconds until the car is at the garage")] public float town_tow_seconds = 120f;

        /// <summary>A garage has this long to come for a car; then the tow service of the town brings it for the same money.</summary>
        [Rule(1d, 240d, "Garages: minutes to fetch a car before the town does it")] public float tow_wait_minutes = 10f;

        /// <summary>Work that was paid and is not done after this long is paid back.</summary>
        [Rule(0.1d, 720d, "Garages: hours until work that was not done is paid back")] public float order_hours = 24f;

        /// <summary>How far from the walls of the garage a car may stand.</summary>
        public float reach_metres = 25f;

        /// <summary>Less damage than this (of 100) is hammered and filled, without a new part.</summary>
        [Rule(1d, 100d, "Garages: from this much damage (of 100) a new part is needed")] public int part_from_points = 50;

        /// <summary>The bars of the work: how many, how long the first one is, and how near the middle counts.</summary>
        [Rule(1d, 8d, "Garages: bars in a row for one repair")] public int work_rounds = 3;
        public float work_seconds = 2.2f;
        public float work_best_seconds = 0.09f;
        public float work_good_seconds = 0.2f;
        [Rule(0d, 100d, "Garages: how well the bars must go for the work to be good, in percent")] public float work_least_percent = 50f;

        /// <summary>Another colour, and taking a part off again.</summary>
        public int paint_cents = 7500;
        public int remove_cents = 1500;
        public TuningPrice[] tuning = Defaults();

        private static readonly TuningPrice[] BuiltIn = Defaults();

        private static TuningPrice[] Defaults()
        {
            return new[]
            {
                new TuningPrice("spoiler_1", 6000), new TuningPrice("spoiler_2", 12000), new TuningPrice("spoiler_3", 20000), new TuningPrice("splitter_1", 9000), new TuningPrice("skirts_1", 8000),
                new TuningPrice("engine_1", 30000), new TuningPrice("engine_2", 65000), new TuningPrice("engine_3", 120000), new TuningPrice("exhaust_1", 9000), new TuningPrice("exhaust_2", 16000),
                new TuningPrice("windows_1", 5000), new TuningPrice("windows_2", 9000), new TuningPrice("interior_1", 18000), new TuningPrice("interior_2", 26000)
            };
        }

        /// <summary>The list price of a step, 0 when there is none.</summary>
        public long TuningCents(string id)
        {
            for (int i = 0; i < tuning.Length; i++)
            {
                if (tuning[i].id == id)
                {
                    return tuning[i].cents;
                }
            }
            return 0;
        }

        public void Limit()
        {
            labour_cents = Mathf.Clamp(labour_cents, 0, 1000000);
            repair_percent = Mathf.Clamp(repair_percent, 50f, 400f);
            tuning_percent = Mathf.Clamp(tuning_percent, 50f, 400f);
            tow_cents = Mathf.Clamp(tow_cents, 0, 10000000);
            most_labour_cents = Mathf.Clamp(most_labour_cents, 0, 10000000);
            most_tow_cents = Mathf.Clamp(most_tow_cents, 0, 10000000);
            town_percent = Mathf.Clamp(town_percent, 100f, 500f);
            town_labour_cents = Mathf.Clamp(town_labour_cents, 0, 10000000);
            town_job_seconds = Mathf.Clamp(town_job_seconds, 1f, 1800f);
            town_tow_cents = Mathf.Clamp(town_tow_cents, 0, 10000000);
            town_tow_seconds = Mathf.Clamp(town_tow_seconds, 1f, 3600f);
            tow_wait_minutes = Mathf.Clamp(tow_wait_minutes, 1f, 240f);
            order_hours = Mathf.Clamp(order_hours, 0.1f, 720f);
            reach_metres = Mathf.Clamp(reach_metres, 5f, 80f);
            part_from_points = Mathf.Clamp(part_from_points, 1, 100);
            work_rounds = Mathf.Clamp(work_rounds, 1, 8);
            work_seconds = Mathf.Clamp(work_seconds, 0.8f, 10f);
            work_good_seconds = Mathf.Clamp(work_good_seconds, 0.03f, 2f);
            work_best_seconds = Mathf.Clamp(work_best_seconds, 0.02f, work_good_seconds);
            work_least_percent = Mathf.Clamp(work_least_percent, 0f, 100f);
            paint_cents = Mathf.Clamp(paint_cents, 0, 10000000);
            remove_cents = Mathf.Clamp(remove_cents, 0, 10000000);
            List<TuningPrice> all = new List<TuningPrice>();
            for (int i = 0; i < BuiltIn.Length; i++)
            {
                // What is not in the file of an older server has the price from here.
                TuningPrice own = Array.Find(tuning ?? BuiltIn, t => t != null && t.id == BuiltIn[i].id) ?? new TuningPrice(BuiltIn[i].id, BuiltIn[i].cents);
                own.cents = Mathf.Clamp(own.cents, 0, 100000000);
                all.Add(own);
            }
            tuning = all.ToArray();
        }
    }
}
