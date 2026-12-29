namespace CityGame.Life
{
    /// <summary>Migration 039: garages, towing, car dealers, rides and things in the boot of a car.</summary>
    public static class RoadTables
    {
        /// <summary>Work that somebody paid for and that is not done yet. The money waits apart. Company 0 is the garage of the town.</summary>
        public static readonly LifeTable Jobs = new LifeTable("garage_jobs", 1, false, 0, "id", "company_id", "vehicle_id", "customer_id", "kind", "value", "price_cents", "due_at", "until_at");
        public static readonly LifeTable GaragePrices = new LifeTable("garage_prices", 1, false, 0, "company_id", "labour_cents", "repair_percent", "tuning_percent", "tow_cents");

        /// <summary>A car that has to be brought to a garage (0 = that of the town), by the garage or by the town (by_company 0).</summary>
        public static readonly LifeTable Tows = new LifeTable("garage_tows", 1, false, 0, "id", "by_company", "to_company", "vehicle_id", "customer_id", "price_cents", "due_at");

        public static readonly LifeTable DealerCars = new LifeTable("dealer_cars", 1, false, 0,
            "vehicle_id", "company_id", "price_cents", "cost_cents", "test_drive", "shown", "used", "x", "y", "z", "yaw", "since");
        public static readonly LifeTable DealerOrders = new LifeTable("dealer_orders", 1, false, 0, "id", "company_id", "model", "paint", "paid_cents", "due_at");
        public static readonly LifeTable TestDrives = new LifeTable("dealer_test_drives", 1, false, 0, "vehicle_id", "company_id", "account_id", "deposit_cents", "until_at");

        /// <summary>Every paid ride, for the driver and for admins.</summary>
        public static readonly LifeTable Rides = new LifeTable("rides", 1, true, 1000, "id", "driver_id", "customer_id", "vehicle_id", "metres", "price_cents", "ended_at");

        public static readonly LifeTable Boot = new LifeTable("vehicle_items", 2, false, 0, "vehicle_id", "slot", "item", "amount", "mark");
    }
}
