using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Kitchens of companies, their guests and the food inspection: the "kitchen" block of life.config.json.</summary>
    [Serializable]
    public sealed class KitchenRules
    {
        public int worktop_cents = 15000;
        public int oven_cents = 35000;
        public int stove_cents = 30000;
        public int fridge_cents = 30000;
        public int table_cents = 8000;
        public int mixer_cents = 25000;

        /// <summary>The middle of the timing bar of a step.</summary>
        public float cut_seconds = 4f;
        public float mix_seconds = 5f;
        public float bake_seconds = 8f;
        public float cook_seconds = 7f;

        /// <summary>This close to the middle is worth three stars, and this close two.</summary>
        public float perfect_seconds = 0.45f;
        public float good_seconds = 1.2f;

        /// <summary>What one recipe costs that somebody does not know yet.</summary>
        public int recipe_cents = 7500;

        /// <summary>Percent of dirt for one time cooking and one guest, and what one time cleaning takes away.</summary>
        public float dirt_per_cooking = 3f;
        public float dirt_per_guest = 1f;
        public float clean_per_turn = 20f;

        /// <summary>From here on (0 to 100) the inspector gives a fine.</summary>
        public float dirty_from = 60f;
        public float inspections_per_day = 1f;
        public int fine_dirty_cents = 7500;
        public int fine_spoiled_cents = 10000;

        /// <summary>Guests at a table pay this much more than the price on the shelf.</summary>
        [Rule(0d, 200d, "Kitchens: percent on top of the price for a guest at a table")] public float table_extra_percent = 20f;

        /// <summary>About how long a table stays empty, how long a guest waits for the plate, and how long an order by phone waits.</summary>
        public float guest_every_seconds = 60f;
        public float guest_waits_seconds = 240f;

        /// <summary>So long somebody eats after the plate came; then the table is free again.</summary>
        public float guest_eats_seconds = 25f;
        public float phone_every_seconds = 180f;
        public float phone_waits_seconds = 900f;

        public void Limit()
        {
            worktop_cents = Mathf.Clamp(worktop_cents, 0, 10000000);
            oven_cents = Mathf.Clamp(oven_cents, 0, 10000000);
            stove_cents = Mathf.Clamp(stove_cents, 0, 10000000);
            fridge_cents = Mathf.Clamp(fridge_cents, 0, 10000000);
            table_cents = Mathf.Clamp(table_cents, 0, 10000000);
            mixer_cents = Mathf.Clamp(mixer_cents, 0, 10000000);
            cut_seconds = Mathf.Clamp(cut_seconds, 1f, 60f);
            mix_seconds = Mathf.Clamp(mix_seconds, 1f, 60f);
            bake_seconds = Mathf.Clamp(bake_seconds, 1f, 60f);
            cook_seconds = Mathf.Clamp(cook_seconds, 1f, 60f);
            perfect_seconds = Mathf.Clamp(perfect_seconds, 0.1f, 10f);
            good_seconds = Mathf.Clamp(good_seconds, perfect_seconds, 20f);
            recipe_cents = Mathf.Clamp(recipe_cents, 0, 10000000);
            dirt_per_cooking = Mathf.Clamp(dirt_per_cooking, 0f, 100f);
            dirt_per_guest = Mathf.Clamp(dirt_per_guest, 0f, 100f);
            clean_per_turn = Mathf.Clamp(clean_per_turn, 1f, 100f);
            dirty_from = Mathf.Clamp(dirty_from, 1f, 100f);
            inspections_per_day = Mathf.Clamp(inspections_per_day, 0f, 24f);
            fine_dirty_cents = Mathf.Clamp(fine_dirty_cents, 0, 10000000);
            fine_spoiled_cents = Mathf.Clamp(fine_spoiled_cents, 0, 10000000);
            table_extra_percent = Mathf.Clamp(table_extra_percent, 0f, 200f);
            guest_every_seconds = Mathf.Clamp(guest_every_seconds, 5f, 86400f);
            guest_waits_seconds = Mathf.Clamp(guest_waits_seconds, 30f, 3600f);
            guest_eats_seconds = Mathf.Clamp(guest_eats_seconds, 0f, 3600f);
            phone_every_seconds = Mathf.Clamp(phone_every_seconds, 5f, 86400f);
            phone_waits_seconds = Mathf.Clamp(phone_waits_seconds, 30f, 7200f);
        }
    }
}
