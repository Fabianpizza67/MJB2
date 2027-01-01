using UnityEngine;

namespace CityGame.Town
{
    /// <summary>How much police a crime is worth: how many cars come at once, how many more when somebody keeps running, and what else they bring.</summary>
    public static class PoliceForce
    {
        /// <summary>Somebody was killed, or the bank.</summary>
        public const int WorstLevel = 5;
        public const int ArmyLevel = 6;

        /// <summary>1 a small offence, 2 a theft, 3 somebody got hurt, 4 a gun or a robbery, 5 a killing or the bank. 6 is the army.</summary>
        public static int Level(string kind)
        {
            switch (kind)
            {
                case "murder":
                case "bank_robbery": return WorstLevel;
                case "robbery":
                case "captive":
                case "hijacking":
                case "shots":
                case "weapon": return 4;
                case "hit_person":
                case "assault": return 3;
                case "car_theft":
                case "car_alarm":
                case "burglary":
                case "vandalism":
                case "dirty_money":
                case "bike_theft":
                case "crate_theft":
                case "drug_dealing":
                case "pickpocket":
                case "pickpocketing":
                case "unpaid_fine": return 2;
                default: return 1;
            }
        }

        /// <summary>Cars that come at once.</summary>
        public static int First(int level)
        {
            return Mathf.Clamp(level, 1, 4);
        }

        /// <summary>Cars after somebody ran for so long: one more every forty seconds, up to two more.</summary>
        public static int Cars(int level, float ran, int most)
        {
            return Mathf.Min(most, First(level) + Mathf.Clamp(Mathf.FloorToInt(ran / 40f), 0, 2));
        }

        /// <summary>Officers who may run after somebody at the same time.</summary>
        public static int OnFoot(int level)
        {
            return level <= 1 ? 2 : level * 2;
        }

        public static bool Dog(int level, float ran)
        {
            return level >= 2 && ran > (level >= 3 ? 16f : 30f);
        }

        public static bool RoadBlock(int level, float ran)
        {
            return level >= WorstLevel ? ran > 8f : level >= 3 ? ran > 25f : level == 2 ? ran > 60f : ran > 100f;
        }

        public static bool Spikes(int level, float ran)
        {
            return level >= 3 && ran > 45f;
        }

        public static bool Helicopter(int level, float ran)
        {
            return level >= WorstLevel ? ran > 10f : level >= 4 ? ran > 35f : level == 3 && ran > 80f;
        }

        /// <summary>Part of the search time before somebody has got away: for something small they give up sooner.</summary>
        public static float Patience(int level)
        {
            return level <= 1 ? 0.5f : level == 2 ? 1f : level >= WorstLevel ? 2.5f : 1.5f;
        }
    }
}
