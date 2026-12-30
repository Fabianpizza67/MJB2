using System;

namespace CityGame.Life
{
    /// <summary>Hold-ups, robberies, safes, the bank, dirty money, evidence and what protects people against all of it: the "crime" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class CrimeRules
    {
        // ---- protection
        [Rule(0d, 1440d, "Minutes that somebody is left alone after a crime against them")] public float safe_minutes = 5f;
        public long poor_below_cents = 5000;
        [Rule(0d, 100d, "Percent of the cash that a robber gets from somebody who is poor")] public float poor_percent = 10f;

        // ---- hold-ups and ropes
        [Rule(1d, 20d, "How far a hold-up reaches, in metres")] public float holdup_metres = 6f;
        public long citizen_least_cents = 800;
        public long citizen_most_cents = 4500;
        [Rule(0d, 1440d, "Minutes before the same robber gets something from the people of the town again")] public float citizen_wait_minutes = 4f;
        [Rule(0.5d, 30d, "Minutes that somebody stays tied up at most")] public float tie_minutes = 30f;
        [Rule(1d, 60d, "Seconds that tying somebody up takes")] public float tie_seconds = 4f;
        [Rule(1d, 60d, "Seconds that cutting somebody loose takes")] public float cut_seconds = 2f;
        [Rule(1d, 600d, "Tries to get loose before a rope gives way, on average")] public float struggle_tries = 45f;

        // ---- shops and registers
        public long register_least_cents = 6000;
        public long register_most_cents = 16000;
        [Rule(0d, 100d, "Percent of the money in the register of a player's shop that a robber gets")] public float company_percent = 25f;
        public long company_most_cents = 30000;
        [Rule(0d, 50d, "Things out of the stock that a robber gets as well")] public int company_stock = 3;
        [Rule(3d, 600d, "Seconds that robbing a register takes")] public float register_seconds = 25f;
        [Rule(1d, 10080d, "Minutes before the same register can be robbed again")] public float register_wait_minutes = 180f;
        [Rule(1d, 10080d, "Minutes before the same robber can rob a register again")] public float robber_wait_minutes = 60f;

        // ---- safes in homes
        [Rule(2d, 12d, "Numbers of a safe that have to be found")] public int safe_numbers = 6;
        [Rule(1d, 60d, "Seconds for every number of a safe")] public float safe_number_seconds = 12f;
        [Rule(1d, 20d, "Mistakes that lock a safe")] public int safe_mistakes = 2;
        [Rule(0.1d, 720d, "Hours that a safe stays locked after that")] public float safe_wait_hours = 20f;
        [Rule(0d, 100d, "Percent of the things in a safe that a thief can carry away")] public float safe_percent = 35f;

        // ---- the bank
        [Rule(1d, 12d, "People that a bank heist needs, close to the vault")] public int heist_team = 2;
        [Rule(10d, 3600d, "Seconds that drilling the vault takes")] public float heist_drill_seconds = 240f;
        [Rule(0d, 100d, "Percent chance every ten seconds that the drill gets stuck")] public float heist_jam_percent = 14f;
        public long heist_least_cents = 180000;
        public long heist_most_cents = 320000;
        [Rule(1d, 720d, "Hours before the vault is full again")] public float heist_wait_hours = 24f;
        [Rule(0d, 40d, "Police officers of the town at a bank heist")] public int heist_police = 8;

        // ---- trucks
        [Rule(1d, 60d, "Seconds that a driver has to get out when somebody points a gun at them")] public float truck_out_seconds = 5f;

        // ---- dirty money
        [Rule(0d, 90d, "Percent that is lost when dirty money goes through the register of a company")] public float launder_cost_percent = 25f;
        public long launder_day_cents = 150000;
        public long launder_most_cents = 40000;
        [Rule(0d, 100d, "Percent chance that the tax office notices one time of cleaning money")] public float launder_notice_percent = 6f;
        [Rule(1d, 365d, "Days that the books show that money was cleaned")] public float books_days = 7f;

        // ---- evidence
        [Rule(0d, 100d, "Percent chance that a camera recognises somebody")] public float camera_percent = 70f;
        [Rule(0d, 100d, "Percent chance of fingerprints without gloves")] public float prints_percent = 60f;
        [Rule(0d, 100d, "Percent chance of DNA after a fight or a broken window")] public float dna_percent = 45f;
        [Rule(0d, 100d, "Percent chance that a witness knows the face again")] public float witness_percent = 40f;
        [Rule(1d, 365d, "Days that evidence is kept")] public float evidence_days = 14f;
        [Rule(1d, 240d, "Minutes that traces stay on a place where something happened")] public float traces_minutes = 45f;

        // ---- punishment
        [Rule(1d, 1440d, "Minutes in jail for killing somebody")] public float murder_minutes = 90f;
        [Rule(1d, 1440d, "Minutes in jail for a bank heist")] public float heist_minutes = 60f;
        [Rule(1d, 1440d, "Minutes in jail for holding somebody captive")] public float captive_minutes = 25f;
        [Rule(1d, 20d, "People killed in a short time before the soldiers come")] public int army_kills = 3;
        [Rule(0d, 20d, "Soldiers that come")] public int army_soldiers = 6;
        [Rule(1d, 240d, "Minutes that a killing counts for that")] public float army_minutes = 20f;
        [Rule(1d, 30d, "Minutes that a citizen can hold a criminal for the police")] public float hold_minutes = 10f;

        // ---- the black market
        public BlackMarketPrice[] market =
        {
            new BlackMarketPrice { item = "knife", cents = 2500 }, new BlackMarketPrice { item = "lockdrill", cents = 45000 }, new BlackMarketPrice { item = "rope", cents = 900 },
            new BlackMarketPrice { item = "gloves", cents = 1500 }, new BlackMarketPrice { item = "dock_pistol", cents = 95000 }, new BlackMarketPrice { item = "shotgun", cents = 180000 },
            new BlackMarketPrice { item = "rifle", cents = 260000 }, new BlackMarketPrice { item = "carbine", cents = 420000 }, new BlackMarketPrice { item = "ammo", cents = 250 },
            new BlackMarketPrice { item = "shells", cents = 400 }, new BlackMarketPrice { item = "rifle_rounds", cents = 500 }
        };
        [Rule(0d, 100d, "Guns that the dealer sells to one person on a day")] public int market_guns_per_day = 1;
        [Rule(0d, 100d, "Percent of the price that the dealer pays for a stolen gun")] public float market_buy_percent = 30f;

        // ---- how much somebody can carry
        [Rule(0d, 10d, "Long guns that somebody can carry")] public int carry_long_guns = 1;
        [Rule(0d, 10d, "Pistols that somebody can carry")] public int carry_pistols = 2;
        [Rule(0d, 1000d, "Rounds of one kind that somebody can carry outside a gun")] public int carry_rounds = 96;

        public void Limit()
        {
            RuleFields.Limit(this);
            citizen_most_cents = Math.Max(citizen_least_cents, citizen_most_cents);
            register_most_cents = Math.Max(register_least_cents, register_most_cents);
            heist_most_cents = Math.Max(heist_least_cents, heist_most_cents);
            market = market ?? new BlackMarketPrice[0];
            for (int i = 0; i < market.Length; i++)
            {
                market[i].cents = Math.Min(Math.Max(market[i].cents, 1), 100000000);
            }
        }

        public long PriceOf(string item)
        {
            for (int i = 0; i < market.Length; i++)
            {
                if (market[i].item == item)
                {
                    return market[i].cents;
                }
            }
            return 0;
        }
    }

    /// <summary>What the man at the docks asks for something.</summary>
    [Serializable]
    public sealed class BlackMarketPrice
    {
        public string item;
        public long cents;
    }
}
