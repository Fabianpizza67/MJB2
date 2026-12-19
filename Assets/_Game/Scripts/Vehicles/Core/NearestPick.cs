using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Picks the nearest few of a list without making garbage: who gets a real light, who gets the full sound.</summary>
    public static class NearestPick
    {
        /// <summary>
        /// Fills <paramref name="picked"/> with the places of the nearest ones, nearest first, and returns how many. A distance under zero comes
        /// before all others (the own car); anything beyond <paramref name="farthest"/> is left out.
        /// </summary>
        public static int Pick(float[] distances, int count, float farthest, int most, int[] picked)
        {
            most = Mathf.Min(most, picked.Length);
            int found = 0;
            for (int i = 0; i < count; i++)
            {
                float d = distances[i];
                if (most == 0 || !(d <= farthest) || found == most && d >= distances[picked[found - 1]])
                {
                    continue;
                }
                int at = found < most ? found++ : most - 1;
                while (at > 0 && distances[picked[at - 1]] > d)
                {
                    picked[at] = picked[at - 1];
                    at--;
                }
                picked[at] = i;
            }
            return found;
        }
    }
}
