using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The "town" part of life.config.json: how many people, cars and police the computer plays. Admins can change the first four in the game.</summary>
    [Serializable]
    public sealed class TownRules
    {
        /// <summary>Percent of the normal numbers. 0 = none, 200 = twice as many.</summary>
        public int people_percent = 100;
        public int traffic_percent = 100;
        public int police_percent = 100;
        public bool paused;

        /// <summary>People and vehicles around somebody who plays alone, and around each player when it is full.</summary>
        public int people_alone = 72;
        public int people_crowded = 18;
        public int traffic_alone = 20;
        public int traffic_crowded = 6;

        /// <summary>From this many players online it counts as full.</summary>
        public int crowded_from = 40;

        /// <summary>Never more than this in the whole city.</summary>
        public int people_most = 220;
        public int traffic_most = 60;

        /// <summary>How long nobody of the police may see somebody before they escaped: this, and then the search of the area. One and a half times that search for something serious.</summary>
        public float escape_seconds = 25f;
        public float hunt_seconds = 50f;

        /// <summary>How long they are remembered for something serious.</summary>
        public float search_minutes = 10f;
        /// <summary>How long a driver has to pull over.</summary>
        public float stop_seconds = 16f;
        public float arrest_minutes = 4f;
        public float arrest_most_minutes = 12f;
        public float ambulance_seconds = 14f;

        /// <summary>With a player officer at work this close, the police of the computer leave it to them for so long.</summary>
        public float officer_metres = 300f;
        public float officer_seconds = 45f;

        public void Limit()
        {
            people_percent = Mathf.Clamp(people_percent, 0, 300);
            traffic_percent = Mathf.Clamp(traffic_percent, 0, 300);
            police_percent = Mathf.Clamp(police_percent, 0, 300);
            people_alone = Mathf.Clamp(people_alone, 0, 150);
            people_crowded = Mathf.Clamp(people_crowded, 0, people_alone);
            traffic_alone = Mathf.Clamp(traffic_alone, 0, 60);
            traffic_crowded = Mathf.Clamp(traffic_crowded, 0, traffic_alone);
            crowded_from = Mathf.Clamp(crowded_from, 2, 500);
            people_most = Mathf.Clamp(people_most, 0, 300);
            traffic_most = Mathf.Clamp(traffic_most, 0, 100);
            escape_seconds = Mathf.Clamp(escape_seconds, 5f, 600f);
            hunt_seconds = Mathf.Clamp(hunt_seconds, 0f, 600f);
            search_minutes = Mathf.Clamp(search_minutes, 0f, 120f);
            stop_seconds = Mathf.Clamp(stop_seconds, 5f, 120f);
            arrest_minutes = Mathf.Clamp(arrest_minutes, 0.5f, 60f);
            arrest_most_minutes = Mathf.Clamp(arrest_most_minutes, arrest_minutes, 120f);
            ambulance_seconds = Mathf.Clamp(ambulance_seconds, 2f, 120f);
            officer_metres = Mathf.Clamp(officer_metres, 0f, 2000f);
            officer_seconds = Mathf.Clamp(officer_seconds, 0f, 600f);
        }

        /// <summary>How many belong around each player with so many online.</summary>
        public static int Share(int alone, int crowded, int players, int full, int percent)
        {
            float t = Mathf.Clamp01((players - 1f) / Mathf.Max(1f, full - 1f));
            // Quickly down for the first few players, slower after that.
            return Mathf.RoundToInt(Mathf.Lerp(alone, crowded, Mathf.Sqrt(t)) * percent / 100f);
        }
    }
}
