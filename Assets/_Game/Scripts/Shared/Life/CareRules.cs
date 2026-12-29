using System;

namespace CityGame.Life
{
    /// <summary>Tests, medicine, operations, the store and the money of the hospital: the "care" part of life.config.json. Every number is also in the F10 panel (tab Hospital).</summary>
    [Serializable]
    public sealed class CareRules
    {
        // ---------------------------------------------------------------- how patients do

        [Rule(0, 60, "how fast a patient gets worse without the right treatment (points of 100 a minute, times the danger 0 to 3)")]
        public float worse_per_minute = 4f;
        [Rule(0, 1, "part of that while no doctor is with them (the nurses help)")]
        public float worse_alone = 0.25f;
        [Rule(0, 1, "part of that with oxygen, and again with a drip")]
        public float worse_helped = 0.6f;
        [Rule(0, 100, "percent chance of a sudden emergency in a minute, times the danger")]
        public float emergency_percent = 6f;
        [Rule(5, 600, "seconds to solve a sudden emergency")]
        public float emergency_seconds = 40f;
        [Rule(0, 100, "points of 100 that an unsolved emergency costs")]
        public float emergency_points = 35f;
        [Rule(20, 900, "seconds to bring back a heart that stands still")]
        public float arrest_seconds = 120f;
        [Rule(0, 100, "points of 100 that a mistake costs the patient")]
        public float mistake_points = 15f;
        [Rule(0, 300, "percent longer healing for a player after every mistake")]
        public float mistake_heal_percent = 20f;
        [Rule(1, 10, "the longest healing after mistakes (1 = normal)")]
        public float mistake_heal_most = 2.5f;
        [Rule(1, 5, "times longer healing for a player whose heart stood still too long")]
        public float saved_heal_factor = 1.5f;
        [Rule(0.1, 100, "percent chance multiplier of side effects of medicine")]
        public float side_effects = 1f;

        // ---------------------------------------------------------------- how long things take

        [Rule(1, 600, "seconds until the answer of a blood test")]
        public float blood_seconds = 25f;
        [Rule(1, 600, "seconds of an X-ray")]
        public float xray_seconds = 6f;
        [Rule(1, 600, "seconds of a scan")]
        public float scan_seconds = 14f;
        [Rule(1, 600, "seconds that somebody needs to push a bed to another room")]
        public float porter_seconds = 10f;
        [Rule(30, 3600, "seconds that sleep medicine works in an operation")]
        public float sleep_seconds = 240f;
        [Rule(1, 10, "seconds of the first timing bar in an operation")]
        public float operation_bar_seconds = 2.4f;
        [Rule(0, 100, "percent chance that something goes wrong in a step of an operation that went well")]
        public float trouble_percent = 5f;
        [Rule(0, 100, "percent chance of the same after a step that went badly")]
        public float trouble_bad_percent = 55f;
        [Rule(1, 60, "minutes after which an unused special room gets its bed back")]
        public float special_minutes = 4f;

        // ---------------------------------------------------------------- the bill of a player

        [Rule(0, 10000000, "bill in cents for a test (X-ray, scan, blood, heart film, echo)")]
        public int bill_test_cents = 400;
        [Rule(0, 10000000, "bill in cents for a medicine")]
        public int bill_medicine_cents = 200;
        [Rule(0, 10000000, "bill in cents for an operation")]
        public int bill_operation_cents = 4000;
        [Rule(0, 10000000, "extra bill in cents when the heart stood still")]
        public int bill_saved_cents = 3000;

        // ---------------------------------------------------------------- the store

        [Rule(0.1, 20, "times the price of supplies (1 = normal)")]
        public float supply_price = 1f;
        [Rule(1, 10080, "real minutes of a normal delivery, also with nobody online")]
        public float delivery_minutes = 60f;
        [Rule(0.1, 10080, "real minutes of an emergency delivery")]
        public float fast_delivery_minutes = 5f;
        [Rule(1, 20, "times the price for an emergency delivery")]
        public float fast_delivery_price = 2.5f;
        [Rule(1, 100, "percent of a full store below which something is called low")]
        public float low_percent = 30f;
        [Rule(1, 1440, "minutes between two looks of the town in the store when there is no chief")]
        public float town_restock_minutes = 10f;
        [Rule(0, 1000, "days without work of the chief after which the town fills the store too")]
        public int town_help_days = 2;

        // ---------------------------------------------------------------- the money of the hospital

        [Rule(0, 1000000000, "money in cents that the town gives the hospital for a day")]
        public int budget_day_cents = 60000;
        [Rule(1, 1000000000, "money in cents for a day that is normal: with less, bills go up and deliveries get smaller")]
        public int budget_normal_cents = 60000;
        [Rule(0, 1000000000, "money in cents that the hospital starts with")]
        public int start_cents = 150000;
        [Rule(0, 1000000000, "money in cents that the town pays for every treated person of the town")]
        public int town_patient_cents = 5000;
        [Rule(0, 500, "percent that bills and the pharmacy get more expensive when there is no budget at all")]
        public float poor_price_percent = 100f;
        [Rule(0, 100, "percent of a delivery that is left out when there is no budget at all")]
        public float poor_supply_percent = 60f;
        [Rule(0, 1000000000, "the most in cents that the chief can ask for at once")]
        public int request_most_cents = 1000000;

        // ---------------------------------------------------------------- the staff

        [Rule(5, 3600, "seconds between two pages to the same doctor")]
        public float pager_seconds = 60f;

        public void Limit()
        {
            RuleFields.Limit(this);
            fast_delivery_minutes = Math.Min(fast_delivery_minutes, delivery_minutes);
        }
    }
}
