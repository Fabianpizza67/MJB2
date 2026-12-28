using CityGame.Life;

namespace CityGame.Medical
{
    /// <summary>Migration 037.</summary>
    public static class MedicalTables
    {
        /// <summary>injury = part of the body times 4 plus the kind (Injury.Key).</summary>
        public static readonly LifeTable Injuries = new LifeTable("body_injuries", 2, false, 0,
            "account_id", "injury", "severity", "bleeding", "bandaged", "treated", "seconds_left");

        /// <summary>One row for everybody who is sick, or who logged out in a hospital bed.</summary>
        public static readonly LifeTable Bodies = new LifeTable("body_states", 1, false, 0, "account_id", "sickness", "sick_seconds", "in_bed", "saved_at");

        /// <summary>The papers and the working life of doctors. asked_at: wants to be hired and waits for an answer.</summary>
        public static readonly LifeTable Doctors = new LifeTable("doctor_papers", 1, false, 0,
            "account_id", "course_at", "passed_at", "asked_at", "days", "last_day", "treat_day", "treated", "skill_sum", "chief_since", "chief_days");

        public static readonly LifeTable Log = new LifeTable("hospital_log", 1, true, 1000, "id", "at", "kind", "account_id", "doctor_id", "amount_cents", "detail");
    }
}
