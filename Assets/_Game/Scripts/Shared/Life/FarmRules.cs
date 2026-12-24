using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Something that grows on a field, or animals that live on it.</summary>
    [Serializable]
    public sealed class CropEntry
    {
        public string id;

        /// <summary>What it gives.</summary>
        public string item;

        /// <summary>"crop" (plough, sow and harvest with a tractor), "tree" (planted once, picked by hand) or "animal" (fed, collected at the gate).</summary>
        public string kind = "crop";

        /// <summary>Seed for a whole field, one round of trees, or one animal.</summary>
        public int price_cents = 300;

        /// <summary>Real hours from sown to ripe at a factor of 1. For an animal: the hours for one product.</summary>
        public float hours = 20f;

        /// <summary>Pieces from one square of 4 by 4 metres, or from one tree.</summary>
        public int yield = 4;

        /// <summary>How long it stays good on the field once it is ripe.</summary>
        public float ripe_hours = 48f;

        /// <summary>How well it grows in each month, in percent. January is the first.</summary>
        public int[] months = { 50, 50, 80, 100, 110, 120, 120, 110, 100, 80, 60, 50 };

        public float Month(int month)
        {
            return months != null && months.Length == 12 ? months[Mathf.Clamp(month, 1, 12) - 1] / 100f : 1f;
        }
    }

    /// <summary>The fields in the polder: the "farm" block of life.config.json.</summary>
    [Serializable]
    public sealed class FarmRules
    {
        public int rent_per_day_cents = 500;
        public int rent_unpaid_days = 3;
        public int most_fields = 6;

        /// <summary>Rain helps, a storm does not.</summary>
        public float rain_percent = 125f;
        public float storm_percent = 70f;

        /// <summary>Harvested in this part of the ripe time, and grown at least this well: a star more for each.</summary>
        public float fresh_part = 0.5f;
        public float good_growth_percent = 85f;

        /// <summary>What a field keeps at its gate.</summary>
        public int store_most = 400;

        /// <summary>How fast a tractor may go to do its work, in km/h.</summary>
        public float work_slowest_kmh = 0.5f;
        public float work_fastest_kmh = 20f;

        public int most_cows = 4;
        public int most_chickens = 12;
        public int cow_feed_cents = 300;
        public int chicken_feed_cents = 25;

        /// <summary>One time feeding lasts this long; at most two are given ahead.</summary>
        public float feed_hours = 24f;

        /// <summary>The windmill, for each piece of wheat.</summary>
        public int mill_fee_cents = 3;

        public CropEntry[] crops =
        {
            new CropEntry { id = "wheat", item = "wheat", price_cents = 300, hours = 20f, yield = 4, months = new[] { 60, 60, 80, 100, 110, 120, 130, 120, 100, 90, 70, 60 } },
            new CropEntry { id = "potato", item = "potato", price_cents = 600, hours = 24f, yield = 3 },
            new CropEntry { id = "carrot", item = "carrot", price_cents = 450, hours = 16f, yield = 3 },
            new CropEntry { id = "onion", item = "onion", price_cents = 450, hours = 18f, yield = 3 },
            new CropEntry { id = "tomato", item = "tomato", price_cents = 750, hours = 14f, yield = 2, ripe_hours = 36f, months = new[] { 30, 30, 60, 90, 110, 130, 130, 120, 90, 60, 40, 30 } },
            new CropEntry { id = "apple", item = "apple", kind = "tree", price_cents = 6000, hours = 16f, yield = 8, ripe_hours = 60f, months = new[] { 40, 40, 60, 90, 110, 120, 120, 130, 130, 100, 60, 40 } },
            new CropEntry { id = "pear", item = "pear", kind = "tree", price_cents = 6000, hours = 18f, yield = 8, ripe_hours = 60f, months = new[] { 40, 40, 60, 90, 110, 120, 120, 130, 130, 100, 60, 40 } },
            new CropEntry { id = "cow", item = "milk", kind = "animal", price_cents = 15000, hours = 2f, yield = 1, months = new[] { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100 } },
            new CropEntry { id = "chicken", item = "egg", kind = "animal", price_cents = 1200, hours = 4f, yield = 1, months = new[] { 80, 90, 100, 110, 110, 110, 110, 110, 100, 100, 90, 80 } }
        };

        public CropEntry Crop(string id)
        {
            for (int i = 0; crops != null && i < crops.Length; i++)
            {
                if (crops[i] != null && crops[i].id == id)
                {
                    return crops[i];
                }
            }
            return null;
        }

        public int MostOf(CropEntry animal)
        {
            return animal.id == "cow" ? most_cows : most_chickens;
        }

        public int FeedOf(CropEntry animal)
        {
            return animal.id == "cow" ? cow_feed_cents : chicken_feed_cents;
        }

        public void Limit()
        {
            rent_per_day_cents = Mathf.Clamp(rent_per_day_cents, 0, 1000000);
            rent_unpaid_days = Mathf.Clamp(rent_unpaid_days, 1, 60);
            most_fields = Mathf.Clamp(most_fields, 1, 15);
            rain_percent = Mathf.Clamp(rain_percent, 10f, 500f);
            storm_percent = Mathf.Clamp(storm_percent, 10f, 500f);
            fresh_part = Mathf.Clamp(fresh_part, 0f, 1f);
            good_growth_percent = Mathf.Clamp(good_growth_percent, 0f, 1000f);
            store_most = Mathf.Clamp(store_most, 10, 5000);
            work_slowest_kmh = Mathf.Clamp(work_slowest_kmh, 0.1f, 5f);
            work_fastest_kmh = Mathf.Clamp(work_fastest_kmh, 5f, 60f);
            most_cows = Mathf.Clamp(most_cows, 1, 12);
            most_chickens = Mathf.Clamp(most_chickens, 1, 40);
            cow_feed_cents = Mathf.Clamp(cow_feed_cents, 0, 100000);
            chicken_feed_cents = Mathf.Clamp(chicken_feed_cents, 0, 100000);
            feed_hours = Mathf.Clamp(feed_hours, 0.1f, 240f);
            mill_fee_cents = Mathf.Clamp(mill_fee_cents, 0, 10000);
            for (int i = 0; crops != null && i < crops.Length; i++)
            {
                CropEntry c = crops[i];
                c.price_cents = Mathf.Clamp(c.price_cents, 0, 10000000);
                c.hours = Mathf.Clamp(c.hours, 0.01f, 1000f);
                c.yield = Mathf.Clamp(c.yield, 1, 50);
                c.ripe_hours = Mathf.Clamp(c.ripe_hours, 0.05f, 1000f);
            }
        }
    }
}
