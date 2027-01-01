using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Crates, orders between companies, deliveries and the harbour: the "freight" block of life.config.json.</summary>
    [Serializable]
    public sealed class FreightRules
    {
        /// <summary>The most things in one crate.</summary>
        public int crate_items = 40;

        /// <summary>An ordinary car takes one crate for every so many litres of boot.</summary>
        public float car_litres_per_crate = 220f;

        /// <summary>A crate outside is only for its owner this long. Then taking it is theft, until it has stood there so long that it is for everybody.</summary>
        [Rule(0d, 48d, "Crates: hours that only the owner can touch a crate outside")] public float owner_hours = 1f;
        [Rule(1d, 720d, "Crates: hours after which a crate outside is free for everybody")] public float free_hours = 72f;

        /// <summary>Spoiled food that is free for everybody is cleared away by the town after this many more hours.</summary>
        public float waste_hours = 24f;

        /// <summary>How many crates somebody moves at once with a hand truck and with a pallet cart. Fixed: every client draws them.</summary>
        public const int HandTruck = 4;
        public const int PalletCart = 10;

        /// <summary>What these cost at the hardware counter.</summary>
        public int hand_truck_cents = 4500;
        public int pallet_cart_cents = 14000;

        /// <summary>The crate buyer pays this much of what the goods are worth.</summary>
        [Rule(1d, 95d, "Crates: what the crate buyer pays, in percent of the worth")] public float buyer_percent = 45f;

        /// <summary>And no more than this in one day for the crates of one person.</summary>
        [Rule(0d, 100000000d, "Crates: cents that the crate buyer pays one person in a day")] public int buyer_day_cents = 50000;

        /// <summary>Points of damage (all parts of a vehicle together) in one hit from which crates can break, and the chance for each crate.</summary>
        public float break_damage = 14f;
        public float break_percent = 35f;

        public int most_offers = 30;
        public int most_orders = 12;
        public int most_order_items = 400;

        /// <summary>Hours for the supplier to answer, and then for somebody to take the delivery.</summary>
        public float answer_hours = 24f;

        /// <summary>Hours to fetch goods yourself.</summary>
        public float fetch_hours = 72f;

        /// <summary>Minutes that a driver has.</summary>
        public float ride_minutes = 45f;

        /// <summary>The guarantee of a driver is what the goods are worth. For things without a known worth it is their price, up to this much for one.</summary>
        public int unknown_worth_cents = 1000;

        /// <summary>The most that a delivery company can ask to start with and for a kilometre, and what a posted delivery can pay.</summary>
        public int most_start_cents = 20000;
        public int most_km_cents = 20000;
        public int most_posted_cents = 50000;

        /// <summary>The courier of the town: slow and dear, but always there.</summary>
        public int courier_start_cents = 3000;
        public int courier_km_cents = 1500;
        public float courier_minutes = 30f;
        public float courier_minutes_per_km = 10f;

        /// <summary>The harbour never pays more than this part of what the same thing costs by the crate.</summary>
        [Rule(0d, 90d, "Freight: the harbour never pays more than this percent of the price by the crate")] public float export_most_percent = 70f;

        public void Limit()
        {
            crate_items = Mathf.Clamp(crate_items, 1, 200);
            car_litres_per_crate = Mathf.Clamp(car_litres_per_crate, 50f, 5000f);
            owner_hours = Mathf.Clamp(owner_hours, 0f, 48f);
            free_hours = Mathf.Clamp(free_hours, Mathf.Max(1f, owner_hours), 720f);
            waste_hours = Mathf.Clamp(waste_hours, 0f, 720f);
            hand_truck_cents = Mathf.Clamp(hand_truck_cents, 0, 10000000);
            pallet_cart_cents = Mathf.Clamp(pallet_cart_cents, 0, 10000000);
            buyer_percent = Mathf.Clamp(buyer_percent, 1f, 95f);
            buyer_day_cents = Mathf.Clamp(buyer_day_cents, 0, 100000000);
            unknown_worth_cents = Mathf.Clamp(unknown_worth_cents, 0, 1000000);
            break_damage = Mathf.Clamp(break_damage, 1f, 600f);
            break_percent = Mathf.Clamp(break_percent, 0f, 100f);
            most_offers = Mathf.Clamp(most_offers, 1, 100);
            most_orders = Mathf.Clamp(most_orders, 1, 100);
            most_order_items = Mathf.Clamp(most_order_items, 1, 5000);
            answer_hours = Mathf.Clamp(answer_hours, 0.05f, 720f);
            fetch_hours = Mathf.Clamp(fetch_hours, 0.05f, 720f);
            ride_minutes = Mathf.Clamp(ride_minutes, 1f, 1440f);
            most_start_cents = Mathf.Clamp(most_start_cents, 0, 1000000);
            most_km_cents = Mathf.Clamp(most_km_cents, 0, 1000000);
            most_posted_cents = Mathf.Clamp(most_posted_cents, 0, 1000000);
            courier_start_cents = Mathf.Clamp(courier_start_cents, 0, 1000000);
            courier_km_cents = Mathf.Clamp(courier_km_cents, 0, 1000000);
            courier_minutes = Mathf.Clamp(courier_minutes, 0.1f, 1440f);
            courier_minutes_per_km = Mathf.Clamp(courier_minutes_per_km, 0f, 600f);
            export_most_percent = Mathf.Clamp(export_most_percent, 0f, 90f);
        }
    }

    /// <summary>Migration 028; out_at and piece_id are of migration 048.</summary>
    public static class FreightTables
    {
        public static readonly LifeTable Crates = new LifeTable("crates", 1, false, 0,
            "id", "company_id", "item", "amount", "mark", "place", "holder", "x", "y", "z", "yaw", "freight_id", "made_at", "out_at", "piece_id");
        public static readonly LifeTable Offers = new LifeTable("supply_offers", 2, false, 0, "company_id", "item", "price_cents");
        public static readonly LifeTable Deals = new LifeTable("supply_deals", 2, false, 0, "company_a", "company_b", "since");
        public static readonly LifeTable Freights = new LifeTable("freights", 1, false, 0,
            "id", "seller_id", "buyer_id", "item", "amount", "unit_cents", "state", "way", "carrier_id", "driver_id", "fee_cents", "guarantee_cents", "packed", "arrived", "lost",
            "mark", "made_at", "due_at");
        public static readonly LifeTable Carriers = new LifeTable("carrier_prices", 1, false, 0, "company_id", "start_cents", "km_cents");
        public static readonly LifeTable Harbour = new LifeTable("harbour_bought", 1, false, 0, "item", "day", "amount");
    }
}
