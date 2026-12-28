using CityGame.Life;

namespace CityGame.Drugs
{
    /// <summary>Migration 037.</summary>
    public static class DrugTables
    {
        /// <summary>Everybody who ever used or sold something: addiction, what still works, and what they sold today.</summary>
        public static readonly LifeTable Users = new LifeTable("drug_users", 1, false, 0,
            "account_id", "points", "points_at", "last_drug", "last_use", "crash_seconds", "sold_day", "sold_dealer", "sold_buyers", "detox_paid");

        /// <summary>Plant tents and lab tables in homes and buildings.</summary>
        public static readonly LifeTable Pieces = new LifeTable("drug_pieces", 1, false, 0,
            "id", "account_id", "kind", "home", "company", "x", "y", "z", "yaw", "drug", "grown_seconds", "watered_at", "dry_seconds");
    }
}
