using System;

namespace CityGame.Life
{
    /// <summary>Injuries, lying on the ground, the ambulance and the hospital: the "medical" part of life.config.json. Every number is also in the F10 panel (tab Hospital).</summary>
    [Serializable]
    public sealed class MedicalRules
    {
        // ---------------------------------------------------------------- injuries

        [Rule(0, 1440, "minutes of playing in which a new player cannot get injured or knocked out")]
        public float new_player_minutes = 60f;
        [Rule(1, 100, "health that a new player always keeps")]
        public float new_player_least_health = 25f;
        [Rule(1, 100, "damage from which a hit leaves an injury")]
        public float injury_from_damage = 5f;
        [Rule(5, 200, "damage from which an injury is serious")]
        public float serious_from_damage = 25f;
        [Rule(5, 300, "damage from which an injury is very serious")]
        public float grave_from_damage = 50f;
        [Rule(0, 100, "percent chance that a serious hit breaks a bone")]
        public float break_percent = 45f;
        [Rule(0, 60, "health lost per minute for every step of bleeding")]
        public float bleed_per_minute = 5f;
        [Rule(0.5, 60, "minutes until bleeding gets one step worse")]
        public float bleed_worse_minutes = 3f;
        [Rule(5, 100, "health that comes back by itself at most with a serious injury")]
        public float cap_serious = 60f;
        [Rule(5, 100, "health that comes back by itself at most with a small injury")]
        public float cap_minor = 85f;
        [Rule(0.1, 240, "minutes until a small injury has healed")]
        public float heal_minor_minutes = 4f;
        [Rule(0.1, 240, "minutes until a serious injury has healed after treatment")]
        public float heal_serious_minutes = 9f;
        [Rule(0.1, 240, "minutes until a very serious injury has healed after treatment")]
        public float heal_grave_minutes = 15f;
        [Rule(1, 50, "times longer that a serious injury takes without a doctor")]
        public float untreated_factor = 5f;
        [Rule(0.2, 1, "walking pace with a hurt leg (1 = normal)")]
        public float limp_pace = 0.6f;
        [Rule(0, 15, "degrees that aim is off with a hurt arm")]
        public float shake_degrees = 4f;
        [Rule(0, 100, "percent of blurred sight with a head injury")]
        public float blur_percent = 60f;

        // ---------------------------------------------------------------- running and sickness

        [Rule(3, 3600, "seconds of running until somebody is out of breath")]
        public float sprint_seconds = 40f;
        [Rule(1, 600, "seconds of walking until all breath is back")]
        public float sprint_rest_seconds = 20f;
        [Rule(0, 100, "percent chance to get sick from spoiled food")]
        public float spoiled_sick_percent = 70f;
        [Rule(0.5, 240, "minutes that somebody is sick from spoiled food")]
        public float spoiled_sick_minutes = 6f;
        [Rule(1, 600, "minutes in the rain outside until somebody catches a cold")]
        public float rain_minutes = 12f;
        [Rule(0.5, 240, "minutes that a cold lasts")]
        public float cold_minutes = 8f;
        [Rule(0, 100, "percent chance that it is the flu instead of a cold")]
        public float flu_percent = 25f;
        [Rule(0.5, 240, "minutes that the flu lasts")]
        public float flu_minutes = 12f;
        [Rule(0.5, 1440, "minutes that pneumonia or an infected wound lasts without a doctor")]
        public float pneumonia_minutes = 40f;
        [Rule(0, 1440, "minutes that a serious cut can be open until it gets infected (0 = never)")]
        public float infection_minutes = 25f;

        // ---------------------------------------------------------------- lying on the ground

        [Rule(10, 3600, "seconds on the ground until the hospital comes for somebody")]
        public float down_seconds = 180f;
        [Rule(0, 600, "seconds on the ground until giving up is possible")]
        public float give_up_seconds = 5f;
        [Rule(10, 3600, "most seconds that carrying and helping can add to the time on the ground")]
        public float down_extra_seconds = 420f;
        [Rule(3, 600, "seconds until the ambulance of the town leaves when no doctor is at work")]
        public float npc_ambulance_after_seconds = 12f;
        [Rule(5, 600, "seconds that the ambulance of the town drives at most")]
        public float npc_ambulance_seconds = 60f;
        [Rule(5, 100, "health of somebody who arrives in the hospital")]
        public float hospital_health = 40f;
        [Rule(5, 100, "health of somebody who is brought round on the street")]
        public float round_health = 30f;
        [Rule(5, 100, "health that a first aid kit brings back at most")]
        public float kit_health = 55f;
        [Rule(5, 600, "seconds that somebody who logged out stays knocked out after a hit")]
        public float absent_knockout_seconds = 60f;

        // ---------------------------------------------------------------- the hospital

        [Rule(0, 10000000, "bill in cents for a visit")]
        public int bill_visit_cents = 1500;
        [Rule(0, 10000000, "bill in cents for a ride in an ambulance")]
        public int bill_ambulance_cents = 2000;
        [Rule(0, 10000000, "bill in cents for a small injury")]
        public int bill_minor_cents = 1000;
        [Rule(0, 10000000, "bill in cents for a serious injury")]
        public int bill_serious_cents = 2500;
        [Rule(0, 500, "percent that the doctor of the town costs more")]
        public float npc_extra_percent = 25f;
        [Rule(0, 10000000, "the highest bill in cents")]
        public int bill_most_cents = 15000;
        [Rule(0, 100000000, "money in the bank in cents that a bill never touches")]
        public int bill_keep_cents = 10000;
        [Rule(1, 3600, "seconds that the doctor of the town needs for a small injury")]
        public float npc_minor_seconds = 30f;
        [Rule(1, 3600, "seconds that the doctor of the town needs for a serious injury")]
        public float npc_serious_seconds = 75f;
        [Rule(0.1, 10, "healing time after perfect work of a doctor (1 = normal)")]
        public float skill_best_factor = 0.5f;
        [Rule(0.1, 10, "healing time after bad work of a doctor (1 = normal)")]
        public float skill_worst_factor = 1.6f;
        [Rule(0, 1, "skill (0 to 1) below which a treatment fails")]
        public float skill_needed = 0.34f;
        [Rule(1, 10, "seconds of one step of a treatment, for a small injury")]
        public float step_seconds = 2.6f;

        // ---------------------------------------------------------------- the people who work there

        [Rule(0, 10000000, "price in cents of the course for doctors")]
        public int course_cents = 25000;
        [Rule(0, 1440, "minutes between the course and the exam")]
        public float course_minutes = 5f;
        [Rule(0, 10000000, "pay in cents of a doctor for a day")]
        public int doctor_least_cents = 10000;
        [Rule(0, 10000000, "pay in cents of a doctor for a day of good work")]
        public int doctor_most_cents = 20000;
        [Rule(1, 1000, "good treatments in a day for the highest pay")]
        public int doctor_treatments = 5;
        [Rule(0, 10000000, "pay in cents of a new chief for a day")]
        public int chief_least_cents = 50000;
        [Rule(0, 10000000, "pay in cents of a chief who stayed long")]
        public int chief_most_cents = 85000;
        [Rule(0, 10000000, "cents that the pay of the chief grows for every day of work")]
        public int chief_growth_cents = 2500;
        [Rule(0, 1000, "days of work as a doctor before somebody can become chief")]
        public int chief_after_days = 3;
        [Rule(1, 1000, "days without work after which the chief loses the job")]
        public int chief_absent_days = 14;
        [Rule(0, 1000, "days after which somebody who wants to be a doctor may start without an answer of the chief")]
        public int answer_days = 2;
        [Rule(1, 20, "ambulances of the hospital")]
        public int ambulances = 2;

        // ---------------------------------------------------------------- pharmacy and the people of the town

        [Rule(1, 10000000, "price in cents of a first aid kit")]
        public int kit_cents = 2500;
        [Rule(1, 10000000, "price in cents of a bandage")]
        public int bandage_cents = 600;
        [Rule(1, 10000000, "price in cents of pills against stomach ache and colds")]
        public int pills_cents = 900;
        [Rule(0, 1440, "minutes between hurt people of the town while a doctor works (0 = none)")]
        public float town_patient_minutes = 5f;
        [Rule(0, 6, "most hurt people of the town at the same time")]
        public int town_patients = 2;

        public void Limit()
        {
            RuleFields.Limit(this);
            serious_from_damage = Math.Max(serious_from_damage, injury_from_damage);
            grave_from_damage = Math.Max(grave_from_damage, serious_from_damage);
            doctor_most_cents = Math.Max(doctor_most_cents, doctor_least_cents);
            chief_most_cents = Math.Max(chief_most_cents, chief_least_cents);
        }
    }
}
