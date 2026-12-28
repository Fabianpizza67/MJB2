using System;

namespace CityGame.Life
{
    /// <summary>
    /// The invented drugs of the city: the "drugs" part of life.config.json. Every number is also in the F10 panel (tab Drugs). Nothing in here has anything
    /// to do with a real substance, a real plant or a real way of making something.
    /// </summary>
    [Serializable]
    public sealed class DrugRules
    {
        // ---------------------------------------------------------------- growing and cooking

        [Rule(0.1, 10080, "minutes until a plant is ripe")]
        public float grow_minutes = 60f;
        [Rule(1, 1440, "minutes until a plant needs water again")]
        public float water_minutes = 20f;
        [Rule(1, 50, "leaves of a ripe plant with good care")]
        public int harvest = 6;
        [Rule(1, 50, "leaves for one time cooking")]
        public int leaves_per_cook = 3;
        [Rule(1, 50, "portions from one time cooking")]
        public int portions_per_cook = 4;
        [Rule(2, 8, "steps of cooking")]
        public int cook_steps = 4;
        [Rule(1, 10, "seconds of one step of cooking")]
        public float cook_seconds = 2.8f;
        [Rule(1, 10, "most plant tents and lab tables together in one building")]
        public int most_per_building = 4;

        // ---------------------------------------------------------------- effects

        [Rule(1, 60, "shortest boost in seconds")]
        public float boost_least_seconds = 4f;
        [Rule(1, 60, "longest boost in seconds (three stars)")]
        public float boost_most_seconds = 10f;
        [Rule(0, 60, "shortest crash in minutes (three stars)")]
        public float crash_least_minutes = 2f;
        [Rule(0, 60, "longest crash in minutes (one star)")]
        public float crash_most_minutes = 10f;
        [Rule(1, 2, "running speed during the boost of Zwirl (1 = normal)")]
        public float fast_pace = 1.35f;
        [Rule(0, 100, "percent of damage that is not felt during the boost of Grumm")]
        public float numb_percent = 80f;
        [Rule(1, 5, "times harder that a punch is during the boost of Bonk (not in the game yet)")]
        public float punch_factor = 2f;
        [Rule(0.3, 1, "walking pace during a crash (1 = normal)")]
        public float crash_pace = 0.85f;
        [Rule(0, 100, "percent of blurred sight during a crash")]
        public float crash_blur_percent = 45f;
        [Rule(0, 15, "degrees that aim is off during a crash")]
        public float crash_shake_degrees = 3f;
        [Rule(0, 100, "health lost when a second portion comes on top of the first")]
        public float too_much_damage = 35f;

        // ---------------------------------------------------------------- addiction

        [Rule(1, 100, "points of one use; addiction starts at addict_at")]
        public float points_per_use = 20f;
        [Rule(1, 1000, "points at which somebody is addicted")]
        public float addict_at = 100f;
        [Rule(1, 1000, "most points that somebody can have")]
        public float points_most = 200f;
        [Rule(0, 1000, "points that go away in an hour, also while logged out")]
        public float points_fade_per_hour = 3f;
        [Rule(0.5, 1440, "minutes between two waves of withdrawal")]
        public float wave_every_minutes = 9f;
        [Rule(5, 3600, "seconds that a wave lasts")]
        public float wave_seconds = 50f;
        [Rule(0, 10000000, "price in cents of help from a doctor against addiction")]
        public int detox_cents = 12000;
        [Rule(1, 1000, "points that this help takes away")]
        public float detox_points = 70f;

        // ---------------------------------------------------------------- selling

        [Rule(1, 10000000, "price in cents of a bag of seeds at the docks")]
        public int seeds_cents = 1500;
        [Rule(1, 10000000, "price in cents of a plant tent at the docks")]
        public int tent_cents = 6000;
        [Rule(1, 10000000, "price in cents of a lab table at the docks")]
        public int table_cents = 9000;
        [Rule(0, 10000000, "cents that the dealer pays for a portion with one star")]
        public int dealer_cents = 500;
        [Rule(0, 10000000, "cents that a buyer in the city pays for a portion with one star")]
        public int buyer_cents = 1100;
        [Rule(0, 500, "percent more for every star above the first")]
        public float star_percent = 35f;
        [Rule(0, 10000, "portions that the dealer takes from one person in a day")]
        public int dealer_per_day = 20;
        [Rule(0, 10000, "portions that people of the town take from one person in a day")]
        public int buyers_per_day = 6;
        [Rule(0, 100, "percent of the people of the town who buy")]
        public float buyer_percent = 6f;
        [Rule(0, 100, "percent of the other people who tell the police")]
        public float report_percent = 35f;

        // ---------------------------------------------------------------- police

        [Rule(1, 1440, "minutes that a drug test still shows something")]
        public float test_minutes = 45f;
        [Rule(1, 50, "metres from which a police dog smells drugs on somebody")]
        public float dog_person_metres = 5f;
        [Rule(1, 100, "metres from which a police dog smells a lab in a building")]
        public float dog_lab_metres = 16f;
        [Rule(1, 1440, "minutes that the police may enter after a dog smelled a lab")]
        public float raid_minutes = 10f;
        [Rule(0, 100, "portions from which having drugs counts as selling")]
        public int dealing_from = 5;
        [Rule(0, 1440, "minutes in a cell for a lab")]
        public float lab_cell_minutes = 10f;

        public void Limit()
        {
            RuleFields.Limit(this);
            boost_most_seconds = Math.Max(boost_most_seconds, boost_least_seconds);
            crash_most_minutes = Math.Max(crash_most_minutes, crash_least_minutes);
            points_most = Math.Max(points_most, addict_at);
        }
    }
}
