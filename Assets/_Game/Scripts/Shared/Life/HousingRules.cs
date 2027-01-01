using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What a sort of home costs at the town, and what fits in it.</summary>
    [Serializable]
    public class HomeTypeRules
    {
        public int rent_cents;
        public int price_cents;

        /// <summary>Pieces of furniture, also the ones that are still in their box.</summary>
        public int most_pieces;

        public HomeTypeRules()
        {
        }

        public HomeTypeRules(int rent, int price, int pieces)
        {
            rent_cents = rent;
            price_cents = price;
            most_pieces = pieces;
        }

        public void Limit()
        {
            rent_cents = Mathf.Clamp(rent_cents, 1, 10000000);
            price_cents = Mathf.Clamp(price_cents, 100, 2000000000);
            most_pieces = Mathf.Clamp(most_pieces, 1, 120);
        }
    }

    /// <summary>Renting, buying, borrowing, living and burglary. All amounts are cents. The server decides with these; clients never see the file.</summary>
    [Serializable]
    public class HousingRules
    {
        public HomeTypeRules small_flat = new HomeTypeRules(1500, 110000, 25);
        public HomeTypeRules flat = new HomeTypeRules(2000, 150000, 25);
        public HomeTypeRules row_house = new HomeTypeRules(4000, 350000, 40);
        public HomeTypeRules detached = new HomeTypeRules(4000, 900000, 60);

        /// <summary>The deposit is this many days of rent.</summary>
        public int deposit_days = 7;
        [Rule(0d, 50d, "Homes: percent of the price that the town takes when a home is sold")] public float sale_fee_percent = 5f;
        public int most_owned = 4;
        public int most_rented_out = 3;
        public int most_mates = 3;

        /// <summary>What a player can ask at most, in percent of what the town asks.</summary>
        public int most_price_percent = 1000;
        public int notice_days = 3;
        public float viewing_minutes = 5f;
        public float visit_after_minutes = 60f;
        public float visit_minutes = 30f;
        public float starter_hours = 24f;

        /// <summary>A home gets this much dirtier every day (out of 100), and is given back in good shape up to this.</summary>
        public float dirt_per_day = 6f;
        public float good_shape_dirt = 35f;

        /// <summary>The part of the deposit that is kept for a home that is as dirty as it can be.</summary>
        public float dirt_deposit_percent = 60f;

        /// <summary>The bank of the town lends with a home behind it.</summary>
        [Rule(1d, 100d, "Homes: percent of the price that somebody pays without the bank")] public float loan_down_percent = 20f;
        [Rule(0d, 200d, "Homes: interest on a whole loan, in percent")] public float loan_interest_percent = 5f;
        [Rule(1d, 3650d, "Homes: days in which a loan is paid back")] public int loan_days = 60;
        public int loan_base_cents = 100000;

        /// <summary>On top of the base: this many days of what somebody earned on average in the last seven days.</summary>
        [Rule(0d, 1000d, "Homes: on top of the base the bank lends this many days of income")] public int loan_income_days = 30;
        public int score_start = 600;
        public int score_day = 2;
        public int score_late = 25;
        public int score_seized = 120;

        /// <summary>A home is lost at the midnight after this many days that were not paid.</summary>
        public int unpaid_days = 2;

        /// <summary>Of what a seized or returned home is worth, this part goes to the loan and the rest back to who had it.</summary>
        [Rule(0d, 90d, "Homes: percent of the worth that the town gives for a home that comes back")] public float buy_back_percent = 70f;
        public int storage_fee_cents = 1500;

        public int paint_cents = 4000;
        public int paper_cents = 6000;
        public int floor_cents = 9000;

        /// <summary>Locks: every level is harder to pick. The first one is in every door.</summary>
        public int lock2_cents = 15000;
        public int lock3_cents = 45000;
        public int alarm_cents = 30000;

        /// <summary>Home cooking gets at most this many stars.</summary>
        public int home_cook_stars = 1;

        /// <summary>And at most this many when the ingredients themselves are better than plain, like fresh produce from a farm.</summary>
        public int home_fresh_stars = 2;

        /// <summary>After a shower somebody gets hungry and thirsty this much slower, for so many minutes.</summary>
        public float shower_percent = 25f;
        public float shower_minutes = 45f;

        /// <summary>Food in a fridge goes off this many times slower.</summary>
        public float fridge_times = 3f;

        /// <summary>Burglary: how long a home is left alone after one, and for homes of people who are away the chance that a burglar finds the lock too good,
        /// how often one such home can be robbed, and how many things are taken at most.</summary>
        public float burglary_wait_hours = 20f;
        public float burglary_away_percent = 12f;
        public float burglary_away_wait_hours = 72f;
        public int burglary_most_things = 4;
        public int burglary_away_most_things = 1;
        public float burglary_minutes = 4f;

        public HomeTypeRules Of(int type)
        {
            return type == 0 ? flat : type == 1 ? row_house : type == 3 ? small_flat : detached;
        }

        public void Limit()
        {
            small_flat.Limit();
            flat.Limit();
            row_house.Limit();
            detached.Limit();
            deposit_days = Mathf.Clamp(deposit_days, 0, 60);
            sale_fee_percent = Mathf.Clamp(sale_fee_percent, 0f, 50f);
            most_owned = Mathf.Clamp(most_owned, 1, 50);
            most_rented_out = Mathf.Clamp(most_rented_out, 0, 50);
            most_mates = Mathf.Clamp(most_mates, 0, 6);
            most_price_percent = Mathf.Clamp(most_price_percent, 100, 100000);
            notice_days = Mathf.Clamp(notice_days, 1, 60);
            viewing_minutes = Mathf.Clamp(viewing_minutes, 1f, 60f);
            visit_after_minutes = Mathf.Clamp(visit_after_minutes, 1f, 10000f);
            visit_minutes = Mathf.Clamp(visit_minutes, 1f, 1440f);
            starter_hours = Mathf.Clamp(starter_hours, 0.01f, 1000f);
            dirt_per_day = Mathf.Clamp(dirt_per_day, 0f, 100f);
            good_shape_dirt = Mathf.Clamp(good_shape_dirt, 0f, 99f);
            dirt_deposit_percent = Mathf.Clamp(dirt_deposit_percent, 0f, 100f);
            loan_down_percent = Mathf.Clamp(loan_down_percent, 1f, 100f);
            loan_interest_percent = Mathf.Clamp(loan_interest_percent, 0f, 200f);
            loan_days = Mathf.Clamp(loan_days, 1, 3650);
            loan_base_cents = Mathf.Clamp(loan_base_cents, 0, 2000000000);
            loan_income_days = Mathf.Clamp(loan_income_days, 0, 1000);
            score_start = Mathf.Clamp(score_start, 300, 850);
            score_day = Mathf.Clamp(score_day, 0, 100);
            score_late = Mathf.Clamp(score_late, 0, 500);
            score_seized = Mathf.Clamp(score_seized, 0, 550);
            unpaid_days = Mathf.Clamp(unpaid_days, 1, 60);
            buy_back_percent = Mathf.Clamp(buy_back_percent, 0f, 90f);
            storage_fee_cents = Mathf.Clamp(storage_fee_cents, 0, 10000000);
            paint_cents = Mathf.Clamp(paint_cents, 0, 10000000);
            paper_cents = Mathf.Clamp(paper_cents, 0, 10000000);
            floor_cents = Mathf.Clamp(floor_cents, 0, 10000000);
            lock2_cents = Mathf.Clamp(lock2_cents, 0, 10000000);
            lock3_cents = Mathf.Clamp(lock3_cents, 0, 10000000);
            alarm_cents = Mathf.Clamp(alarm_cents, 0, 10000000);
            home_cook_stars = Mathf.Clamp(home_cook_stars, 1, 3);
            home_fresh_stars = Mathf.Clamp(home_fresh_stars, home_cook_stars, 3);
            shower_percent = Mathf.Clamp(shower_percent, 0f, 90f);
            shower_minutes = Mathf.Clamp(shower_minutes, 0f, 1440f);
            fridge_times = Mathf.Clamp(fridge_times, 1f, 20f);
            burglary_wait_hours = Mathf.Clamp(burglary_wait_hours, 0f, 1000f);
            burglary_away_percent = Mathf.Clamp(burglary_away_percent, 0f, 100f);
            burglary_away_wait_hours = Mathf.Clamp(burglary_away_wait_hours, 0f, 10000f);
            burglary_most_things = Mathf.Clamp(burglary_most_things, 0, 50);
            burglary_away_most_things = Mathf.Clamp(burglary_away_most_things, 0, 50);
            burglary_minutes = Mathf.Clamp(burglary_minutes, 0.5f, 60f);
        }
    }

    /// <summary>The tables of migration 032.</summary>
    public static class HousingTables
    {
        public static readonly LifeTable Homes = new LifeTable("homes", 1, false, 0,
            "number", "owner_id", "sale_cents", "rent_cents", "paint_ok", "access", "agent_id", "floor_kind", "wall_kind", "paper_kind", "lock_level", "alarm", "dirt", "since");
        public static readonly LifeTable Lets = new LifeTable("home_lets", 1, false, 0,
            "number", "tenant_id", "rent_cents", "deposit_cents", "paint_ok", "access", "contract_id", "since", "paid_day", "owed_cents", "late_days", "end_day");
        public static readonly LifeTable Mates = new LifeTable("home_mates", 2, false, 0, "number", "account_id", "since");
        public static readonly LifeTable Loans = new LifeTable("home_loans", 1, false, 0,
            "id", "account_id", "number", "borrowed_cents", "left_cents", "day_cents", "paid_day", "owed_cents", "late_days", "since");
        public static readonly LifeTable People = new LifeTable("home_people", 1, false, 0, "account_id", "score", "starter_until", "paused", "store_owed");
        public static readonly LifeTable Income = new LifeTable("home_income", 2, false, 0, "account_id", "day", "cents");
        public static readonly LifeTable Pieces = new LifeTable("home_pieces", 1, false, 0,
            "id", "number", "owner_id", "item", "x", "z", "turn", "state", "private_id", "due_at", "y", "colour", "cloth", "picture_id", "link_id", "is_on", "channel_id");
        public static readonly LifeTable Things = new LifeTable("home_things", 2, false, 0, "piece_id", "place", "item", "amount", "mark");
        public static readonly LifeTable Deals = new LifeTable("home_deals", 1, false, 0,
            "contract_id", "kind", "number", "asker_id", "owner_id", "price_cents", "loan_cents", "paint_ok", "access");
        public static readonly LifeTable Log = new LifeTable("home_log", 1, true, 2000, "id", "at", "number", "kind", "account_id", "cents", "detail");
    }
}
