using System;
using System.Collections.Generic;

namespace CityGame.Medical
{
    /// <summary>A medicine of the hospital. The numbers are made for the game and are not advice for real life.</summary>
    public sealed class Medicine
    {
        public string id;
        public string name;
        public string about;
        public string unit = "mg";

        /// <summary>For every kilo of the patient; 0 when everybody gets the same.</summary>
        public float perKilo;

        /// <summary>The dose for everybody, or the most that somebody may get when it goes by weight.</summary>
        public float most;
        public float[] doses;

        /// <summary>Who is allergic to this group may not have it. Null: nobody is.</summary>
        public string allergy;
        public string side;
        public float sidePercent = 8f;

        /// <summary>Only for doctors who may give strong medicine.</summary>
        public bool strong;

        /// <summary>It does harm when it is not needed.</summary>
        public bool onlyWhenNeeded;
        public string[] avoid = new string[0];

        /// <summary>It can take the place of these.</summary>
        public string[] insteadOf = new string[0];

        /// <summary>The number of the right dose for a weight.</summary>
        public int Right(float kilos)
        {
            float right = perKilo > 0f ? Math.Min(perKilo * kilos, most) : most;
            int best = 0;
            for (int i = 1; i < doses.Length; i++)
            {
                best = Math.Abs(doses[i] - right) < Math.Abs(doses[best] - right) ? i : best;
            }
            return best;
        }

        public string Dose(int i)
        {
            return doses[i].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " " + unit;
        }

        public string DoseRule => perKilo > 0f
            ? perKilo.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " " + unit + " for every kilo, never more than " + most.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " " + unit
            : "always " + most.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " " + unit;
    }

    public static class MedicineBook
    {
        public const string Penicillin = "penicillin";
        public const string AspirinKind = "aspirin and ibuprofen";
        public const string Sleep = "sleep";

        private static readonly string[] Bleeders = { "ulcer", "inner_bleed", "skull_bleed", "deep_wound", "open_break" };
        private static readonly string[] BleedersAndAsthma = { "ulcer", "inner_bleed", "skull_bleed", "deep_wound", "open_break", "asthma" };

        public static readonly Medicine[] All =
        {
            new Medicine { id = "paracetamol", name = "Paracetamol", about = "Against light pain and fever.", perKilo = 15f, most = 1000f, doses = new[] { 250f, 500f, 1000f, 3000f }, side = "They feel a bit sick.", sidePercent = 2f, insteadOf = new[] { "ibuprofen" } },
            new Medicine { id = "ibuprofen", name = "Ibuprofen", about = "Against pain with a swelling. Bad for the stomach and for people who bleed.", perKilo = 8f, most = 600f, doses = new[] { 200f, 400f, 600f, 1600f }, allergy = AspirinKind, side = "Their stomach burns.", sidePercent = 8f, avoid = BleedersAndAsthma },
            new Medicine { id = "morphine", name = "Morphine", about = "Against heavy pain. Too much and somebody forgets to breathe.", perKilo = 0.1f, most = 10f, doses = new[] { 2f, 5f, 8f, 10f, 30f }, side = "They get sleepy and sick.", sidePercent = 15f, strong = true, avoid = new[] { "overdose", "collapsed_lung", "skull_bleed", "low_sugar" }, insteadOf = new[] { "paracetamol", "ibuprofen" } },
            new Medicine { id = "amoxicillin", name = "Amoxicillin", about = "Kills most bacteria. Does nothing against a virus. Not for people who are allergic to penicillin.", perKilo = 12f, most = 1000f, doses = new[] { 250f, 500f, 1000f, 4000f }, allergy = Penicillin, side = "They get a rash and an upset belly.", sidePercent = 8f },
            new Medicine { id = "ceftriaxone", name = "Ceftriaxone", about = "The strong one against bacteria, straight into the blood. Also for people who are allergic to penicillin.", perKilo = 28f, most = 2000f, doses = new[] { 500f, 1000f, 2000f, 6000f }, side = "Their belly is upset.", sidePercent = 10f, insteadOf = new[] { "amoxicillin" } },
            new Medicine { id = "tetanus", name = "Tetanus shot", about = "Protects against a disease from dirt in wounds. Everybody gets the same.", unit = "ml", most = 0.5f, doses = new[] { 0.1f, 0.5f, 2f }, side = "Their arm is sore.", sidePercent = 12f },
            new Medicine { id = "inhaler", name = "Salbutamol inhaler", about = "Opens the small pipes of the lungs.", unit = "puffs", most = 4f, doses = new[] { 1f, 4f, 15f }, side = "Their hands shake and their heart beats faster.", sidePercent = 15f },
            new Medicine { id = "heparin", name = "Heparin", about = "Keeps blood from clotting. Deadly for people who bleed.", unit = "units", perKilo = 80f, most = 8000f, doses = new[] { 2500f, 5000f, 6500f, 8000f, 20000f }, side = "A small wound does not stop bleeding.", sidePercent = 10f, strong = true, avoid = Bleeders, insteadOf = new[] { "aspirin" } },
            new Medicine { id = "aspirin", name = "Aspirin", about = "Keeps a clot in the heart from growing.", most = 300f, doses = new[] { 80f, 300f, 1000f }, allergy = AspirinKind, side = "Their stomach burns.", sidePercent = 8f, avoid = BleedersAndAsthma },
            new Medicine { id = "nitro", name = "Nitroglycerin", about = "A spray under the tongue that makes the vessels wide. The pressure falls.", unit = "mg", most = 0.4f, doses = new[] { 0.1f, 0.4f, 2f }, side = "The pressure falls and their head hurts.", sidePercent = 15f, avoid = new[] { "inner_bleed", "allergy", "deep_wound", "ulcer" } },
            new Medicine { id = "betablocker", name = "Beta blocker", about = "Slows the heart down. Not for people with asthma.", most = 50f, doses = new[] { 10f, 50f, 200f }, side = "They get dizzy, the pulse is low.", sidePercent = 10f, avoid = new[] { "asthma", "allergy", "inner_bleed" } },
            new Medicine { id = "antisick", name = "Ondansetron", about = "Against being sick.", most = 4f, doses = new[] { 1f, 4f, 16f }, side = "They get a headache.", sidePercent = 6f },
            new Medicine { id = "acidblocker", name = "Acid blocker", about = "Turns off the acid of the stomach, so a sore can heal.", most = 80f, doses = new[] { 20f, 80f, 300f }, side = "They get a headache.", sidePercent = 4f },
            new Medicine { id = "clotdissolver", name = "Clot dissolver", about = "Melts a clot in the brain. Only after a scan that shows no blood.", perKilo = 0.9f, most = 90f, doses = new[] { 20f, 50f, 70f, 90f, 200f }, side = "Their gums bleed.", sidePercent = 18f, strong = true, onlyWhenNeeded = true, avoid = Bleeders },
            new Medicine { id = "diazepam", name = "Diazepam", about = "Calms the brain and stops a seizure. It makes the breath slow.", perKilo = 0.15f, most = 10f, doses = new[] { 2f, 5f, 10f, 40f }, side = "They get very sleepy.", sidePercent = 15f, strong = true, avoid = new[] { "overdose", "stroke", "skull_bleed" } },
            new Medicine { id = "glucose", name = "Glucose", about = "Sugar straight into the blood.", unit = "g", most = 25f, doses = new[] { 5f, 25f, 100f }, side = "Their arm burns.", sidePercent = 4f, avoid = new[] { "high_sugar" } },
            new Medicine { id = "insulin", name = "Insulin", about = "Brings the sugar down. Deadly for somebody whose sugar is not high.", unit = "units", perKilo = 0.1f, most = 10f, doses = new[] { 2f, 5f, 8f, 10f, 40f }, side = "They get shaky.", sidePercent = 10f, strong = true, onlyWhenNeeded = true, avoid = new[] { "low_sugar" } },
            new Medicine { id = "adrenaline", name = "Adrenaline", about = "Opens the throat, lifts the pressure and wakes up a heart that stands still.", most = 0.5f, doses = new[] { 0.1f, 0.5f, 5f }, side = "Their heart races.", sidePercent = 20f, onlyWhenNeeded = true, avoid = new[] { "heart_attack", "rhythm" } },
            new Medicine { id = "antihistamine", name = "Antihistamine", about = "Against itching and red bumps.", most = 10f, doses = new[] { 2f, 10f, 50f }, side = "They get sleepy.", sidePercent = 12f },
            new Medicine { id = "antidote", name = "Antidote (naloxone)", about = "Pushes morphine and things like it out of the way. Harmless for everybody else.", most = 0.4f, doses = new[] { 0.1f, 0.4f, 4f }, side = "They wake up angry.", sidePercent = 10f },
            new Medicine { id = Sleep, name = "Sleep medicine", about = "For operations. By weight: too little and they wake up, too much and the pressure falls.", perKilo = 2f, most = 220f, doses = new[] { 60f, 100f, 140f, 180f, 220f, 500f }, side = "The pressure falls a little.", sidePercent = 10f, strong = true, onlyWhenNeeded = true }
        };

        private static readonly Dictionary<string, Medicine> ById = Make();

        private static Dictionary<string, Medicine> Make()
        {
            Dictionary<string, Medicine> all = new Dictionary<string, Medicine>();
            for (int i = 0; i < All.Length; i++)
            {
                all.Add(All[i].id, All[i]);
            }
            return all;
        }

        public static Medicine Find(string id)
        {
            return id != null && ById.TryGetValue(id, out Medicine m) ? m : null;
        }
    }
}
