using CityGame.Life;

namespace CityGame.Medical
{
    /// <summary>Migration 041: the store, the money, the duty roster and the files of the hospital.</summary>
    public static class CareTables
    {
        public static readonly LifeTable Stock = new LifeTable("hospital_stock", 1, false, 0, "item", "amount");
        public static readonly LifeTable Orders = new LifeTable("hospital_orders", 1, false, 0, "id", "item", "amount", "cents", "fast", "by_id", "ordered_at", "due_at");

        /// <summary>Single numbers of the hospital, like its money.</summary>
        public static readonly LifeTable State = new LifeTable("hospital_state", 1, false, 0, "name", "value");
        public static readonly LifeTable Money = new LifeTable("hospital_money", 2, false, 0, "day", "kind", "cents");

        /// <summary>rights: see StaffRight. roster: seven digits, monday first (0 free, 1 morning, 2 evening, 3 night).</summary>
        public static readonly LifeTable Staff = new LifeTable("hospital_staff", 1, false, 0, "account_id", "rights", "roster", "treated", "mistakes", "page_text");
        public static readonly LifeTable Requests = new LifeTable("hospital_requests", 1, false, 0, "id", "at", "account_id", "cents", "reason", "state", "answered_by");
        public static readonly LifeTable Files = new LifeTable("patient_files", 1, true, 300,
            "id", "at", "account_id", "name", "doctor_id", "about", "notes", "mistakes", "outcome", "cents");
    }
}
