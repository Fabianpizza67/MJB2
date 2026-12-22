using System;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>
    /// Fees, starting money and the arrival area, from Resources/CharacterSettings.json (edit that file, not the code).
    /// The server charges what its own copy says; the client only shows its copy. Money is in euro cents.
    /// </summary>
    [Serializable]
    public class CharacterSettings
    {
        public const string ResourceName = "CharacterSettings";

        /// <summary>Given once to a newly made character (never to accounts that existed before character creation).</summary>
        public long starting_money_cents = 50000;

        /// <summary>"bank" or "cash".</summary>
        public string starting_money_to = "bank";

        public long fee_name_change_cents = 5000;
        public long fee_look_change_cents = 2500;
        public long fee_lost_id_cents = 1500;
        public long fee_gender_change_cents = 5000;

        /// <summary>A new key and lock for your own apartment, at the town hall.</summary>
        public long fee_lost_key_cents = 1000;

        /// <summary>A copy of a key, at the locksmith.</summary>
        public long fee_key_copy_cents = 500;

        /// <summary>How long somebody who logs out stays where they are. After that they are at home in bed.</summary>
        public float stay_after_logout_minutes = 15f;

        /// <summary>Where a new character steps into the world (temporary: near the town hall, later the harbour).</summary>
        public float arrival_x = -45f;
        public float arrival_y = 0.2f;
        public float arrival_z = 64.5f;
        public float arrival_yaw = 0f;

        /// <summary>The arrival area (a box on the ground): inside it a new character may redo everything for free.</summary>
        public float arrival_area_center_x = -35f;
        public float arrival_area_center_z = 65f;
        public float arrival_area_half_x = 23f;
        public float arrival_area_half_z = 4f;

        public Vector3 ArrivalPosition => new Vector3(arrival_x, arrival_y, arrival_z);

        public bool StartingMoneyToBank => !string.Equals(starting_money_to, "cash", StringComparison.OrdinalIgnoreCase);

        /// <summary>True for a point inside the arrival area (height is ignored).</summary>
        public bool InArrivalArea(Vector3 point)
        {
            return Mathf.Abs(point.x - arrival_area_center_x) <= arrival_area_half_x && Mathf.Abs(point.z - arrival_area_center_z) <= arrival_area_half_z;
        }

        private static CharacterSettings current;

        /// <summary>The settings from the resource file (loaded once; defaults when the file is missing or broken).</summary>
        public static CharacterSettings Current
        {
            get
            {
                if (current == null)
                {
                    TextAsset file = Resources.Load<TextAsset>(ResourceName);
                    current = Parse(file != null ? file.text : null);
                }
                return current;
            }
        }

        /// <summary>Reads settings JSON; anything missing or broken keeps its default. <paramref name="warn"/> logs a broken file.</summary>
        public static CharacterSettings Parse(string json, bool warn = true)
        {
            CharacterSettings settings = new CharacterSettings();
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    JsonUtility.FromJsonOverwrite(json, settings);
                }
                catch (ArgumentException)
                {
                    if (warn)
                    {
                        Debug.LogWarning("CharacterSettings.json could not be read; the defaults are used.");
                    }
                }
            }
            settings.Clamp();
            return settings;
        }

        private void Clamp()
        {
            starting_money_cents = Math.Max(0, starting_money_cents);
            fee_name_change_cents = Math.Max(0, fee_name_change_cents);
            fee_look_change_cents = Math.Max(0, fee_look_change_cents);
            fee_lost_id_cents = Math.Max(0, fee_lost_id_cents);
            fee_gender_change_cents = Math.Max(0, fee_gender_change_cents);
            stay_after_logout_minutes = Mathf.Clamp(stay_after_logout_minutes, 0f, 240f);
            fee_lost_key_cents = Math.Max(0, fee_lost_key_cents);
            fee_key_copy_cents = Math.Max(0, fee_key_copy_cents);
            arrival_area_half_x = Mathf.Max(1f, arrival_area_half_x);
            arrival_area_half_z = Mathf.Max(1f, arrival_area_half_z);
        }
    }
}
