using System;
using CityGame.World;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>Checks Amsterdam time conversion and the mapping from time of day to sun angle and lamps.</summary>
    public static class SelfTestsDayNight
    {
        private const float Sunrise = 8f;
        private const float Sunset = 17f;
        private const float MaxElevation = 20f;

        public static void Run()
        {
            // Time zone: CET in winter, CEST in summer, switching at 01:00 UTC on the last Sundays of March and October.
            SelfTests.Check(SunMath.AmsterdamUtcOffset(Utc(2026, 12, 13, 12, 0)) == 1, "December is UTC+1");
            SelfTests.Check(SunMath.AmsterdamUtcOffset(Utc(2026, 7, 1, 12, 0)) == 2, "July is UTC+2");
            SelfTests.Check(SunMath.AmsterdamUtcOffset(Utc(2026, 3, 29, 0, 59)) == 1, "29 Mar 2026 00:59 UTC still winter time");
            SelfTests.Check(SunMath.AmsterdamUtcOffset(Utc(2026, 3, 29, 1, 0)) == 2, "29 Mar 2026 01:00 UTC summer time");
            SelfTests.Check(SunMath.AmsterdamUtcOffset(Utc(2026, 10, 25, 0, 59)) == 2, "25 Oct 2026 00:59 UTC still summer time");
            SelfTests.Check(SunMath.AmsterdamUtcOffset(Utc(2026, 10, 25, 1, 0)) == 1, "25 Oct 2026 01:00 UTC winter time");
            SelfTests.Check(Mathf.Abs(SunMath.AmsterdamHours(Utc(2026, 12, 13, 23, 30)) - 0.5f) < 0.001f, "23:30 UTC in December is 00:30 in Amsterdam");

            // Sun angle.
            SelfTests.Check(Mathf.Abs(Elevation(8f)) < 0.01f, "sun on the horizon at 08:00");
            SelfTests.Check(Mathf.Abs(Elevation(17f)) < 0.01f, "sun on the horizon at 17:00");
            SelfTests.Check(Mathf.Abs(Elevation(12.5f) - MaxElevation) < 0.01f, "sun highest at 12:30");
            SelfTests.Check(Elevation(10f) > 5f && Elevation(15f) > 5f, "sun up mid-morning and mid-afternoon");
            SelfTests.Check(Elevation(0f) < -10f && Elevation(20f) < 0f && Elevation(6f) < 0f, "sun below the horizon at night");

            Vector3 noon = LightForward(12.5f);
            SelfTests.Check(noon.y < -0.3f, "noon light points down");
            SelfTests.Check(noon.z > 0.9f * new Vector2(noon.x, noon.z).magnitude, "noon sun stands in the south (light shines north)");
            SelfTests.Check(LightForward(9f).x < 0f, "morning sun in the south-east (light shines west)");
            SelfTests.Check(LightForward(16f).x > 0f, "afternoon sun in the south-west (light shines east)");

            // Streetlights.
            SelfTests.Check(SunMath.LampFactor(Elevation(12f)) < 0.001f, "streetlights off at noon");
            SelfTests.Check(SunMath.LampFactor(Elevation(22f)) > 0.999f, "streetlights on at 22:00");
            SelfTests.Check(SunMath.LampFactor(Elevation(7f)) > 0.99f, "streetlights on at 07:00 (before sunrise)");
            SelfTests.Check(Mathf.Abs(SunMath.DeltaHours(23f, 1f) - 2f) < 0.001f, "time wraps across midnight");

            // Scene wiring.
            DayNightCycle cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            SelfTests.Check(cycle != null, "DayNightCycle exists in the scene");
            if (cycle != null)
            {
                SelfTests.Check(cycle.GetComponent<NetworkObject>() != null, "DayNightCycle has a NetworkObject");
            }
            int shadowCasters = 0;
            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].shadows != LightShadows.None)
                {
                    shadowCasters++;
                }
            }
            SelfTests.Check(shadowCasters == 1 && lights.Length <= 3, "only the sun casts shadows (plus at most the shop's 2 shadowless lights)");
        }

        private static float Elevation(float hours)
        {
            return SunMath.Elevation(hours, Sunrise, Sunset, MaxElevation);
        }

        private static Vector3 LightForward(float hours)
        {
            return SunMath.LightRotation(Elevation(hours), SunMath.Azimuth(hours, Sunrise, Sunset)) * Vector3.forward;
        }

        private static DateTime Utc(int y, int mo, int d, int h, int mi)
        {
            return new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Utc);
        }
    }
}
