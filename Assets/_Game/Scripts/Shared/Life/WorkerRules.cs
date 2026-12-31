using System;
using UnityEngine;

namespace CityGame.Life
{
    [Serializable]
    public sealed class WorkerNeed
    {
        public string item;
        public int number = 1;
    }

    /// <summary>Something simple that town workers make: what goes in, what comes out, and the minutes it takes them.</summary>
    [Serializable]
    public sealed class WorkerRecipe
    {
        /// <summary>The kind of company, like "bakery".</summary>
        public string company;
        public string product;
        public int amount = 1;
        public float minutes = 6f;
        public WorkerNeed[] needs = new WorkerNeed[0];

        public WorkerRecipe()
        {
        }

        public WorkerRecipe(string company, string product, int amount, float minutes, params WorkerNeed[] needs)
        {
            this.company = company;
            this.product = product;
            this.amount = amount;
            this.minutes = minutes;
            this.needs = needs;
        }
    }

    /// <summary>Town people who work for a company without a player: part of the "company" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class WorkerRules
    {
        /// <summary>What a full day of town workers costs at least. They are always this much dearer than the best paid role of the company.</summary>
        [InTownRules] public int day_cents = 9000;
        [Rule(100d, 1000d, "Companies: a full day of town workers costs at least this percent of the best paid role")] public float over_best_role_percent = 125f;

        /// <summary>The hours of work in a full day. Only time in which there was something to do is paid.</summary>
        public float day_hours = 8f;

        /// <summary>How fast they work while nobody of the company is online.</summary>
        public float offline_speed_percent = 50f;

        /// <summary>They stop making something when there are this many of it.</summary>
        public int most_stock = 40;
        public float minutes_per_shelf = 1f;

        /// <summary>Helping one customer at the counter of a clothing or grocery shop.</summary>
        public float minutes_per_customer = 1.5f;

        /// <summary>On the fields of a farm: ploughing, sowing or harvesting one square of 4 by 4 metres, picking one tree, and feeding the animals of one field.</summary>
        public float minutes_per_square = 0.3f;
        public float minutes_per_tree = 2f;
        public float minutes_per_feeding = 5f;

        /// <summary>A farm without a building has no opening hours: these are the hours on its fields.</summary>
        public int field_from_hour = 7;
        public int field_until_hour = 19;

        public WorkerRecipe[] recipes =
        {
            new WorkerRecipe("bakery", "bread_roll", 4, 6f, new WorkerNeed { item = "flour", number = 1 }),
            new WorkerRecipe("bakery", "bread", 1, 6f, new WorkerNeed { item = "flour", number = 1 }),
            new WorkerRecipe("restaurant", "fries", 1, 6f, new WorkerNeed { item = "potato", number = 2 }),
            new WorkerRecipe("restaurant", "tomato_soup", 1, 8f, new WorkerNeed { item = "tomato", number = 2 }, new WorkerNeed { item = "onion", number = 1 })
        };

        public void Limit()
        {
            day_cents = Mathf.Clamp(day_cents, 0, 10000000);
            over_best_role_percent = Mathf.Clamp(over_best_role_percent, 100f, 1000f);
            day_hours = Mathf.Clamp(day_hours, 0.5f, 24f);
            offline_speed_percent = Mathf.Clamp(offline_speed_percent, 0f, 100f);
            most_stock = Mathf.Clamp(most_stock, 1, 10000);
            minutes_per_shelf = Mathf.Clamp(minutes_per_shelf, 0.05f, 600f);
            minutes_per_customer = Mathf.Clamp(minutes_per_customer, 0f, 600f);
            minutes_per_square = Mathf.Clamp(minutes_per_square, 0.02f, 600f);
            minutes_per_tree = Mathf.Clamp(minutes_per_tree, 0.05f, 600f);
            minutes_per_feeding = Mathf.Clamp(minutes_per_feeding, 0.05f, 600f);
            field_from_hour = Mathf.Clamp(field_from_hour, 0, 23);
            field_until_hour = Mathf.Clamp(field_until_hour, 0, 24);
            recipes = recipes ?? new WorkerRecipe[0];
            for (int i = 0; i < recipes.Length; i++)
            {
                recipes[i].amount = Mathf.Clamp(recipes[i].amount, 1, 100);
                recipes[i].minutes = Mathf.Clamp(recipes[i].minutes, 0.1f, 1440f);
                recipes[i].needs = recipes[i].needs ?? new WorkerNeed[0];
                for (int n = 0; n < recipes[i].needs.Length; n++)
                {
                    recipes[i].needs[n].number = Mathf.Clamp(recipes[i].needs[n].number, 1, 1000);
                }
            }
        }
    }
}
