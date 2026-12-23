using System;
using System.Globalization;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>Limits of the phone. Every number can be changed in player.config.json on the server.</summary>
    [Serializable]
    public sealed class PhoneConfig
    {
        public int max_text_length = 300;

        /// <summary>A player can send this many texts in text_rate_seconds.</summary>
        public int text_rate_count = 10;
        public float text_rate_seconds = 20f;
        public int max_contacts = 200;
        public int max_notes = 50;
        public int max_note_length = 1000;
        public float call_ring_seconds = 25f;
        public float share_distance_m = 4f;

        /// <summary>This many different players reporting one player within report_window_hours switch their texting off.</summary>
        public int report_threshold = 3;
        public float report_window_hours = 24f;
        public float texting_off_minutes = 30f;
        public int report_context_messages = 30;
        public int pin_attempts = 5;
        public float pin_wait_seconds = 60f;
    }

    /// <summary>Health, damage and collapsing.</summary>
    [Serializable]
    public sealed class HealthConfig
    {
        public float max_health = 100f;
        public float respawn_health = 50f;

        /// <summary>Hit by a car: damage = car_hit_per_kmh_squared x speed x speed, nothing below car_hit_min_kmh.</summary>
        public float car_hit_min_kmh = 4f;
        public double car_hit_per_kmh_squared = 0.02;

        /// <summary>People in a car that crashes: damage for every km/h above crash_min_kmh.</summary>
        public float crash_min_kmh = 45f;
        public double crash_per_kmh = 1.2;

        /// <summary>Damage for every metre fallen beyond fall_min_m.</summary>
        public float fall_min_m = 3f;
        public float fall_per_m = 8f;

        /// <summary>Jumping out of a moving car: nothing below jump_out_min_kmh, then damage for every km/h above it.</summary>
        public float jump_out_min_kmh = 15f;
        public double jump_out_per_kmh = 1.9;

        /// <summary>Below this speed jumping out never kills somebody (it leaves at least 1 health).</summary>
        public float jump_out_safe_kmh = 60f;

        /// <summary>The part of the car's speed the player takes along when they fall out.</summary>
        public float jump_out_speed_share = 0.5f;

        public float regen_wait_seconds = 15f;
        public float regen_per_second = 0.25f;
        public float regen_fed_factor = 2f;
        public float collapse_seconds = 4f;
        public float cash_pickup_seconds = 300f;

        /// <summary>So long somebody can swim, or stay under the water, before they are exhausted. Then drowning takes this much health every second.</summary>
        public float swim_seconds = 100f;
        public float dive_seconds = 25f;
        public float drown_per_second = 2.5f;

        /// <summary>On dry land the strength is back after this time.</summary>
        public float swim_rest_seconds = 20f;
    }

    /// <summary>The contents of player.config.json.</summary>
    [Serializable]
    public sealed class PlayerConfig
    {
        public PhoneConfig phone = new PhoneConfig();
        public HealthConfig health = new HealthConfig();

        /// <summary>Reads the text; a number that is missing keeps its default. Throws FormatException with the reason when it cannot be used.</summary>
        public static PlayerConfig Parse(string json)
        {
            PlayerConfig config;
            try
            {
                config = JsonUtility.FromJson<PlayerConfig>(json);
            }
            catch (ArgumentException e)
            {
                throw new FormatException("not valid JSON (" + e.Message + ")");
            }
            if (config == null || config.phone == null || config.health == null)
            {
                throw new FormatException("the file is empty");
            }
            PhoneConfig p = config.phone;
            Need(p.max_text_length, 1, 1000, "phone.max_text_length");
            Need(p.text_rate_count, 1, 1000, "phone.text_rate_count");
            Need(p.text_rate_seconds, 1, 3600, "phone.text_rate_seconds");
            Need(p.max_contacts, 1, 1000, "phone.max_contacts");
            Need(p.max_notes, 0, 500, "phone.max_notes");
            Need(p.max_note_length, 1, 4000, "phone.max_note_length");
            Need(p.call_ring_seconds, 3, 120, "phone.call_ring_seconds");
            Need(p.share_distance_m, 0.5f, 50, "phone.share_distance_m");
            Need(p.report_threshold, 1, 100, "phone.report_threshold");
            Need(p.report_window_hours, 0.01f, 720, "phone.report_window_hours");
            Need(p.texting_off_minutes, 0, 43200, "phone.texting_off_minutes");
            Need(p.report_context_messages, 1, PhoneConversation.KeepMessages, "phone.report_context_messages");
            Need(p.pin_attempts, 1, 100, "phone.pin_attempts");
            Need(p.pin_wait_seconds, 1, 3600, "phone.pin_wait_seconds");
            HealthConfig h = config.health;
            Need(h.max_health, 1, 255, "health.max_health");
            Need(h.respawn_health, 1, h.max_health, "health.respawn_health");
            Need(h.car_hit_min_kmh, 0, 500, "health.car_hit_min_kmh");
            Need(h.car_hit_per_kmh_squared, 0, 100, "health.car_hit_per_kmh_squared");
            Need(h.crash_min_kmh, 0, 500, "health.crash_min_kmh");
            Need(h.crash_per_kmh, 0, 100, "health.crash_per_kmh");
            Need(h.fall_min_m, 1.5f, 1000, "health.fall_min_m");
            Need(h.fall_per_m, 0, 1000, "health.fall_per_m");
            Need(h.jump_out_min_kmh, 5, 500, "health.jump_out_min_kmh");
            Need(h.jump_out_per_kmh, 0, 100, "health.jump_out_per_kmh");
            Need(h.jump_out_safe_kmh, h.jump_out_min_kmh, 500, "health.jump_out_safe_kmh");
            Need(h.jump_out_speed_share, 0, 1, "health.jump_out_speed_share");
            Need(h.regen_wait_seconds, 0, 3600, "health.regen_wait_seconds");
            Need(h.regen_per_second, 0, 100, "health.regen_per_second");
            Need(h.regen_fed_factor, 1, 100, "health.regen_fed_factor");
            Need(h.collapse_seconds, 1, 60, "health.collapse_seconds");
            Need(h.cash_pickup_seconds, 5, 3600, "health.cash_pickup_seconds");
            Need(h.swim_seconds, 5, 36000, "health.swim_seconds");
            Need(h.dive_seconds, 5, 36000, "health.dive_seconds");
            Need(h.drown_per_second, 0, 100, "health.drown_per_second");
            Need(h.swim_rest_seconds, 1, 3600, "health.swim_rest_seconds");
            return config;
        }

        private static void Need(double value, float min, float max, string name)
        {
            if (!(value >= min && value <= max))
            {
                throw new FormatException(name + " must be between " + min.ToString(CultureInfo.InvariantCulture) + " and "
                    + max.ToString(CultureInfo.InvariantCulture));
            }
        }
    }
}
