using CityGame.Life;

namespace CityGame.Crime
{
    /// <summary>Migration 042: dirty money, ropes, broken things, evidence and what has to wait before it can happen again.</summary>
    public static class CrimeTables
    {
        /// <summary>dirty_cents: how much of the cash is stolen. safe_until: nobody does them anything before this. guns_day and guns: bought at the docks.</summary>
        public static readonly LifeTable People = new LifeTable("crime_people", 1, false, 0,
            "account_id", "dirty_cents", "safe_until", "tied_until", "tied_by", "kills", "wash_day", "wash_cents", "guns_day", "guns");

        /// <summary>Only what belongs to players: the town repairs its own things.</summary>
        public static readonly LifeTable Broken = new LifeTable("broken_things", 1, false, 0, "id", "kind", "place", "part", "owner_id", "by_id", "broken_at");
        public static readonly LifeTable Evidence = new LifeTable("crime_evidence", 1, false, 2000, "id", "at", "kind", "way", "actor_id", "place", "detail", "officer_id");
        public static readonly LifeTable Waits = new LifeTable("crime_waits", 1, false, 0, "name", "until_at");

        /// <summary>Money that was cleaned, as an officer finds it in the books of a company.</summary>
        public static readonly LifeTable Washed = new LifeTable("crime_washed", 1, false, 1000, "id", "at", "company_id", "account_id", "cents", "noticed");

        /// <summary>Migration 043: stolen notes that a player as cashier took, by who paid with them. company_id 0: the supermarket that is no company.</summary>
        public static readonly LifeTable Drawers = new LifeTable("crime_drawers", 2, false, 0, "company_id", "account_id", "cents");

        /// <summary>Migration 044: what the dealer at the docks has, and what he gets for somebody who asked.</summary>
        public static readonly LifeTable DockStock = new LifeTable("dock_stock", 1, false, 0, "item", "amount", "demand", "restocked_at");
        public static readonly LifeTable DockRequests = new LifeTable("dock_requests", 1, false, 0, "id", "account_id", "item", "amount", "paid_cents", "ready_at");
    }
}
