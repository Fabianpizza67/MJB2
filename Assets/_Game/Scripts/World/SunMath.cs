using System;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Pure time and sun maths for the day-night cycle, kept free of scene state so it can be tested.
    /// Hours are local Amsterdam time of day in [0, 24).
    /// </summary>
    public static class SunMath
    {
        /// <summary>
        /// UTC offset of Europe/Amsterdam in hours: +1 (CET), or +2 (CEST) from the last Sunday of March
        /// 01:00 UTC until the last Sunday of October 01:00 UTC (EU rule). Implemented by hand so it works
        /// identically on Windows, macOS and Linux servers without depending on installed time zone data.
        /// </summary>
        public static int AmsterdamUtcOffset(DateTime utc)
        {
            DateTime summerStart = LastSundayUtc(utc.Year, 3);
            DateTime summerEnd = LastSundayUtc(utc.Year, 10);
            return utc >= summerStart && utc < summerEnd ? 2 : 1;
        }

        public static float AmsterdamHours(DateTime utc)
        {
            DateTime local = utc.AddHours(AmsterdamUtcOffset(utc));
            return (float)local.TimeOfDay.TotalHours;
        }

        /// <summary>
        /// Position of the sun on its daily circle in degrees: 0 at sunrise, 180 at sunset, 360 at the next sunrise.
        /// Day and night are stretched separately so sunrise and sunset land on the given hours.
        /// </summary>
        public static float SunAngle(float hours, float sunrise, float sunset)
        {
            float dayLength = sunset - sunrise;
            float sinceSunrise = Mathf.Repeat(hours - sunrise, 24f);
            if (sinceSunrise <= dayLength)
            {
                return sinceSunrise / dayLength * 180f;
            }
            return 180f + (sinceSunrise - dayLength) / (24f - dayLength) * 180f;
        }

        /// <summary>Sun height above the horizon in degrees (negative at night).</summary>
        public static float Elevation(float hours, float sunrise, float sunset, float maxElevation)
        {
            return Mathf.Sin(SunAngle(hours, sunrise, sunset) * Mathf.Deg2Rad) * maxElevation;
        }

        /// <summary>
        /// Compass direction the sun stands in (0 = north, 90 = east, 180 = south).
        /// Rough December path: rises in the south-east (125), sets in the south-west (235).
        /// </summary>
        public static float Azimuth(float hours, float sunrise, float sunset)
        {
            return Mathf.Repeat(125f + SunAngle(hours, sunrise, sunset) / 180f * 110f, 360f);
        }

        /// <summary>Rotation for the directional light: it shines away from the sun's position.</summary>
        public static Quaternion LightRotation(float elevation, float azimuth)
        {
            return Quaternion.Euler(elevation, azimuth + 180f, 0f);
        }

        /// <summary>0 by day, 1 at night; streetlights fade in as the sun drops below about +3 degrees.</summary>
        public static float LampFactor(float elevation)
        {
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, 3f, elevation));
        }

        /// <summary>Signed shortest difference between two times of day, in hours (-12..12).</summary>
        public static float DeltaHours(float from, float to)
        {
            return Mathf.Repeat(to - from + 12f, 24f) - 12f;
        }

        private static DateTime LastSundayUtc(int year, int month)
        {
            DateTime last = new DateTime(year, month, DateTime.DaysInMonth(year, month), 1, 0, 0, DateTimeKind.Utc);
            return last.AddDays(-(int)last.DayOfWeek);
        }
    }
}
