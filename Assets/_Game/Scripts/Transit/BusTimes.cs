using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>When a bus leaves from a stop, from the few numbers that every computer knows of it.</summary>
    public static class BusTimes
    {
        /// <param name="next">The stop the bus goes to.</param>
        /// <param name="stopped">The stop where it stands now, or -1.</param>
        /// <param name="start">When its lap started.</param>
        /// <param name="late">Seconds behind the timetable. A bus that is early waits for its time.</param>
        public static float Seconds(BusLine line, int stop, int next, int stopped, double start, float late, double now)
        {
            // The lap in which it comes here: this one when the stop still has to come.
            int to = next == 0 ? line.stops.Length : next;
            bool first = stopped == 0;
            double planned = start + line.stops[stop].due;
            if (stop != stopped && (first ? stop == 0 : stop < to))
            {
                planned += line.lap;
            }
            return Mathf.Max(0f, (float)(planned - now) + Mathf.Max(0f, late));
        }

        public static string Text(float seconds)
        {
            return seconds < 45f ? "now" : Mathf.RoundToInt(seconds / 60f) + " min";
        }

        public static string LateText(float late)
        {
            int s = Mathf.RoundToInt(Mathf.Abs(late));
            return s < 20 ? "on time" : (s / 60) + ":" + (s % 60).ToString("00") + (late > 0f ? " late" : " early");
        }
    }
}
