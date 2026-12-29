using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Stealing cars, the things that help against it, and what a stolen car brings: the "theft" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class TheftRules
    {
        /// <summary>The chance that the engine starts once every wire is right: for the cheapest car and for the most expensive one. Players never see it.</summary>
        public float start_most_percent = 75f;
        public float start_least_percent = 25f;
        public float immobiliser_percent = 20f;

        public float wire_seconds = 25f;
        public int wire_mistakes = 2;

        /// <summary>Before the next try, and with an immobiliser.</summary>
        public float retry_seconds = 12f;
        public float retry_immobiliser_seconds = 25f;

        /// <summary>How sure an alarm goes off when a window breaks, and what every failure adds.</summary>
        public float alarm_factory_percent = 65f;
        public float alarm_bought_percent = 90f;
        public float alarm_none_percent = 5f;
        public float alarm_more_percent = 15f;

        /// <summary>The owner of a car without alarm or tracker finds out after this long.</summary>
        public float notice_seconds = 150f;

        /// <summary>Another car of the same owner is left alone for so long: while they play, and while they are away.</summary>
        public float owner_wait_hours = 3f;
        public float away_wait_hours = 72f;

        /// <summary>Of the cars of people who are away, so many can be taken on one day.</summary>
        public float away_percent = 20f;

        /// <summary>How long somebody can go on with a car they began with.</summary>
        public float busy_minutes = 30f;

        public long alarm_cents = 15000;
        public long immobiliser_cents = 12000;
        public long tracker_cents = 10000;

        /// <summary>What the chop shop gives of the value of a car, and at most.</summary>
        [Rule(0d, 100d, "Theft: percent of the value that the chop shop pays for a stolen car")] public float chop_percent = 12f;
        public long chop_most_cents = 90000;
        public float chop_wait_hours = 20f;
        public int chop_cars_per_day = 4;

        /// <summary>What it costs an owner to get a stolen car back. Always more than the chop shop gave, so two friends never earn by it.</summary>
        [Rule(0d, 100d, "Theft: percent of the value that an owner pays to get a stolen car back")] public float back_percent = 15f;
        public long back_least_cents = 2500;
        public long back_most_cents = 120000;

        /// <summary>A stolen car that stands somewhere can be brought back this long after the report, one that is driven all the time after the longer one.</summary>
        public float back_minutes = 10f;
        public float back_driven_minutes = 30f;

        public void Limit()
        {
            start_most_percent = Mathf.Clamp(start_most_percent, 1f, 100f);
            start_least_percent = Mathf.Clamp(start_least_percent, 1f, start_most_percent);
            immobiliser_percent = Mathf.Clamp(immobiliser_percent, 0f, 100f);
            wire_seconds = Mathf.Clamp(wire_seconds, 8f, 120f);
            wire_mistakes = Mathf.Clamp(wire_mistakes, 1, 5);
            retry_seconds = Mathf.Clamp(retry_seconds, 1f, 600f);
            retry_immobiliser_seconds = Mathf.Clamp(retry_immobiliser_seconds, retry_seconds, 600f);
            alarm_factory_percent = Mathf.Clamp(alarm_factory_percent, 0f, 100f);
            alarm_bought_percent = Mathf.Clamp(alarm_bought_percent, 0f, 100f);
            alarm_none_percent = Mathf.Clamp(alarm_none_percent, 0f, 100f);
            alarm_more_percent = Mathf.Clamp(alarm_more_percent, 0f, 100f);
            notice_seconds = Mathf.Clamp(notice_seconds, 0f, 3600f);
            owner_wait_hours = Mathf.Clamp(owner_wait_hours, 0f, 720f);
            away_wait_hours = Mathf.Clamp(away_wait_hours, 0f, 8760f);
            away_percent = Mathf.Clamp(away_percent, 0f, 100f);
            busy_minutes = Mathf.Clamp(busy_minutes, 1f, 240f);
            alarm_cents = Math.Min(Math.Max(alarm_cents, 0), 100000000);
            immobiliser_cents = Math.Min(Math.Max(immobiliser_cents, 0), 100000000);
            tracker_cents = Math.Min(Math.Max(tracker_cents, 0), 100000000);
            chop_percent = Mathf.Clamp(chop_percent, 0f, 80f);
            chop_most_cents = Math.Min(Math.Max(chop_most_cents, 0), 100000000);
            chop_wait_hours = Mathf.Clamp(chop_wait_hours, 0f, 720f);
            chop_cars_per_day = Mathf.Clamp(chop_cars_per_day, 0, 1000);
            back_percent = Mathf.Clamp(back_percent, 0f, 100f);
            back_least_cents = Math.Min(Math.Max(back_least_cents, 0), 100000000);
            back_most_cents = Math.Min(Math.Max(back_most_cents, back_least_cents), 100000000);
            back_minutes = Mathf.Clamp(back_minutes, 0f, 1440f);
            back_driven_minutes = Mathf.Clamp(back_driven_minutes, back_minutes, 2880f);
        }

        private const double CheapCents = 650000d;
        private const double DearCents = 14500000d;

        /// <summary>0 for the cheapest car of the city, 1 for the most expensive one.</summary>
        public static float Class(string tier, long catalogueCents)
        {
            float t = Mathf.Clamp01((float)(Math.Log(Math.Max(catalogueCents, 1L) / CheapCents) / Math.Log(DearCents / CheapCents)));
            return Mathf.Clamp01(t + (tier == "top" ? 0.1f : tier == "super" ? 0.2f : tier == "mid" ? 0.05f : 0f));
        }

        /// <summary>0 to 1. An immobiliser takes a good part off, but never makes it less than the least.</summary>
        public float StartChance(float dear, bool immobiliser)
        {
            float percent = Mathf.Lerp(start_most_percent, start_least_percent, dear) - (immobiliser ? immobiliser_percent : 0f);
            return Mathf.Clamp(percent, start_least_percent, start_most_percent) / 100f;
        }

        /// <summary>Did this car leave the factory with an alarm? The same answer for ever.</summary>
        public static bool FactoryAlarm(string tier, long car)
        {
            int percent = tier == "super" ? 100 : tier == "top" ? 80 : tier == "mid" ? 45 : 12;
            return Hash("alarm/" + car) % 100 < percent;
        }

        public float AlarmChance(bool factory, bool bought, int failures)
        {
            float percent = bought ? alarm_bought_percent : factory ? alarm_factory_percent : alarm_none_percent;
            return Mathf.Min(100f, percent + failures * alarm_more_percent) / 100f;
        }

        public static int Wires(float dear, bool immobiliser)
        {
            return Mathf.Min(6, 3 + Mathf.RoundToInt(dear * 2f) + (immobiliser ? 1 : 0));
        }

        /// <summary>What an owner pays to get a car of this value back.</summary>
        public long BackCents(long value)
        {
            return Math.Min(back_most_cents, Math.Max(back_least_cents, (long)Math.Ceiling(value * (double)back_percent / 100d)));
        }

        /// <summary>What the chop shop gives: never more than four fifths of what the owner pays to get the car back.</summary>
        public long ChopCents(long value)
        {
            return Math.Min(Math.Min(chop_most_cents, (long)Math.Floor(value * (double)chop_percent / 100d)), BackCents(value) * 4 / 5);
        }

        public static uint Hash(string key)
        {
            uint hash = 2166136261;
            for (int i = 0; i < key.Length; i++)
            {
                hash = (hash ^ key[i]) * 16777619;
            }
            return hash ^ hash >> 15;
        }
    }
}
