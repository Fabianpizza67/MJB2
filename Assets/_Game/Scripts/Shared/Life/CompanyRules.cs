using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>A van, truck or tractor that companies can have, in cents.</summary>
    [Serializable]
    public sealed class WorkVehiclePrice
    {
        public string model;
        public int buy_cents;
        public int rent_cents;
    }

    /// <summary>Player companies: the "company" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class CompanyRules
    {
        public const float MostTax = 60f;

        public int founding_cents = 5000;

        /// <summary>The most companies of one player; 0 = no limit.</summary>
        public int most_per_player = 0;

        /// <summary>The sales tax at the start; it is part of the price that a customer pays. What the town changes later (F10, a council) is in the database.</summary>
        public float tax_percent = 5f;

        public int rent_per_day_cents = 2000;
        public int rent_unpaid_days = 3;

        /// <summary>For emptying the box at the town hall with what was left in a shop.</summary>
        public int storage_fee_cents = 2500;

        public int shelf_cents = 4000;
        public int register_cents = 6000;
        public int crate_cents = 2500;
        public int sign_cents = 3000;

        /// <summary>Shops that need somebody at the counter can buy this instead. Scanning takes a customer so many seconds for every thing.</summary>
        public int self_checkout_cents = 45000;
        [Rule(0d, 60d, "Companies: seconds that a customer needs for every thing at a self-checkout")] public float scan_seconds = 2f;
        public int key_copy_cents = 1000;

        /// <summary>How many of one thing fit on one place of a shelf, and of a storage crate.</summary>
        public int shelf_place_amount = 40;
        public int crate_place_amount = 100;

        /// <summary>The most a price can be.</summary>
        public int max_price_cents = 100000;

        [Rule(1d, 500d, "Companies: what goods cost by the crate, in percent of what town people pay at most")] public float wholesale_percent = 50f;
        public int wholesale_crate_items = 20;

        /// <summary>Crates of one thing per company and day.</summary>
        public int wholesale_crates_per_day = 10;
        [Rule(0d, 100d, "Companies: percent on top for bringing goods from the wholesale")] public float delivery_percent = 5f;
        public float delivery_minutes = 10f;

        /// <summary>What all town people together spend in player shops on a day at most.</summary>
        [InTownRules] public int npc_city_cents_per_day = 3000000;

        /// <summary>The most that they spend on a day in one shop: a new one, and one that people know after so many days with customers. It grows in between.</summary>
        [InTownRules] public int npc_shop_cents_per_day = 60000;
        [InTownRules] public int npc_shop_known_cents_per_day = 150000;
        [Rule(0d, 365d, "Companies: days with customers until town people know a shop and spend the most there")] public int npc_known_after_days = 7;

        /// <summary>A good shop sells all of that in so many hours of being open with somebody of the company online.</summary>
        [Rule(0.1d, 24d, "Companies: hours online in which a good shop can sell all that town people spend there in a day")] public float npc_full_hours = 1.5f;

        /// <summary>The most that town people spend on a day in all companies of one owner together.</summary>
        [InTownRules] public int npc_owner_cents_per_day = 250000;

        /// <summary>How much more people like goods for every star above the first.</summary>
        [Rule(0d, 200d, "Companies: percent more that people like goods for every star above the first")] public float npc_star_percent = 30f;

        /// <summary>The part of the normal customers that comes while the owner and all staff are offline, and how long it stays normal after the last one left.</summary>
        public float offline_customers_percent = 10f;
        public float offline_after_minutes = 5f;
        public WorkerRules workers = new WorkerRules();

        /// <summary>The pay of the first role of a new company, per day.</summary>
        public int wage_cents = 6000;
        public int max_wage_cents = 50000;

        /// <summary>Roles that one company can make.</summary>
        public int most_roles = 8;

        /// <summary>Pay that is owed longer than this many days closes the company, and its goods are auctioned for the people who worked there.</summary>
        public int wage_unpaid_days = 3;
        public float auction_hours = 24f;

        /// <summary>The first price of a lot, as a part of what the goods are worth in a shop. Without a bid the traders of the town pay this.</summary>
        [Rule(0d, 60d, "Companies: the first price of an auction, in percent of what the goods are worth")] public float auction_start_percent = 25f;
        public int auction_lot_items = 60;

        /// <summary>A bid has to be at least this much higher than the last one.</summary>
        public float auction_step_percent = 5f;

        /// <summary>Vehicles for work: to buy, or to rent by the day.</summary>
        public WorkVehiclePrice[] vehicles =
        {
            new WorkVehiclePrice { model = "akkra_tractor", buy_cents = 200000, rent_cents = 1200 }, new WorkVehiclePrice { model = "lindro_vrachter", buy_cents = 175000, rent_cents = 1200 },
            new WorkVehiclePrice { model = "astrel_kolos", buy_cents = 500000, rent_cents = 2500 }
        };
        public int most_vehicles = 10;

        /// <summary>A bought one loses value every day, down to the least; the dealer gives a part of what it is still worth.</summary>
        [Rule(0d, 100d, "Companies: percent that a bought work vehicle loses every day")] public float vehicle_loss_percent_per_day = 1f;
        [Rule(0d, 100d, "Companies: a work vehicle keeps at least this percent of its price")] public float vehicle_least_percent = 30f;
        [Rule(0d, 90d, "Companies: percent of the value that the dealer gives back for a work vehicle")] public float vehicle_trade_percent = 60f;

        public void Limit()
        {
            founding_cents = Mathf.Clamp(founding_cents, 0, 10000000);
            most_per_player = Mathf.Clamp(most_per_player, 0, 1000);
            tax_percent = Mathf.Clamp(tax_percent, 0f, MostTax);
            rent_per_day_cents = Mathf.Clamp(rent_per_day_cents, 0, 10000000);
            rent_unpaid_days = Mathf.Clamp(rent_unpaid_days, 1, 60);
            storage_fee_cents = Mathf.Clamp(storage_fee_cents, 0, 1000000);
            shelf_cents = Mathf.Clamp(shelf_cents, 0, 1000000);
            register_cents = Mathf.Clamp(register_cents, 0, 1000000);
            crate_cents = Mathf.Clamp(crate_cents, 0, 1000000);
            sign_cents = Mathf.Clamp(sign_cents, 0, 1000000);
            self_checkout_cents = Mathf.Clamp(self_checkout_cents, 0, 10000000);
            scan_seconds = Mathf.Clamp(scan_seconds, 0f, 60f);
            key_copy_cents = Mathf.Clamp(key_copy_cents, 0, 1000000);
            shelf_place_amount = Mathf.Clamp(shelf_place_amount, 1, 200);
            crate_place_amount = Mathf.Clamp(crate_place_amount, 1, 1000);
            max_price_cents = Mathf.Clamp(max_price_cents, 1, 10000000);
            wholesale_percent = Mathf.Clamp(wholesale_percent, 1f, 500f);
            wholesale_crate_items = Mathf.Clamp(wholesale_crate_items, 1, 60);
            wholesale_crates_per_day = Mathf.Clamp(wholesale_crates_per_day, 0, 1000);
            delivery_percent = Mathf.Clamp(delivery_percent, 0f, 100f);
            delivery_minutes = Mathf.Clamp(delivery_minutes, 0f, 1440f);
            npc_city_cents_per_day = Mathf.Clamp(npc_city_cents_per_day, 0, 100000000);
            npc_shop_cents_per_day = Mathf.Clamp(npc_shop_cents_per_day, 0, 100000000);
            npc_shop_known_cents_per_day = Mathf.Clamp(npc_shop_known_cents_per_day, 0, 100000000);
            npc_known_after_days = Mathf.Clamp(npc_known_after_days, 0, 365);
            npc_full_hours = Mathf.Clamp(npc_full_hours, 0.1f, 24f);
            npc_owner_cents_per_day = Mathf.Clamp(npc_owner_cents_per_day, 0, 100000000);
            npc_star_percent = Mathf.Clamp(npc_star_percent, 0f, 200f);
            offline_customers_percent = Mathf.Clamp(offline_customers_percent, 0f, 100f);
            offline_after_minutes = Mathf.Clamp(offline_after_minutes, 0f, 240f);
            workers = workers ?? new WorkerRules();
            workers.Limit();
            wage_cents = Mathf.Clamp(wage_cents, 0, 10000000);
            max_wage_cents = Mathf.Clamp(max_wage_cents, wage_cents, 10000000);
            most_roles = Mathf.Clamp(most_roles, 1, 20);
            wage_unpaid_days = Mathf.Clamp(wage_unpaid_days, 1, 60);
            auction_hours = Mathf.Clamp(auction_hours, 0.01f, 24f * 14f);
            auction_start_percent = Mathf.Clamp(auction_start_percent, 0f, 60f);
            auction_lot_items = Mathf.Clamp(auction_lot_items, 1, 10000);
            auction_step_percent = Mathf.Clamp(auction_step_percent, 0f, 100f);
            vehicles = vehicles ?? new WorkVehiclePrice[0];
            for (int i = 0; i < vehicles.Length; i++)
            {
                vehicles[i].buy_cents = Mathf.Clamp(vehicles[i].buy_cents, 1, 100000000);
                vehicles[i].rent_cents = Mathf.Clamp(vehicles[i].rent_cents, 1, 10000000);
            }
            most_vehicles = Mathf.Clamp(most_vehicles, 0, 100);
            vehicle_loss_percent_per_day = Mathf.Clamp(vehicle_loss_percent_per_day, 0f, 100f);
            vehicle_least_percent = Mathf.Clamp(vehicle_least_percent, 0f, 100f);
            vehicle_trade_percent = Mathf.Clamp(vehicle_trade_percent, 0f, 90f);
        }

        /// <summary>A part of an amount, rounded half up to a whole cent.</summary>
        public static long Part(long cents, float percent)
        {
            return (long)Math.Floor(cents * (double)percent / 100d + 0.5d);
        }
    }
}
