using System;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// The places at the water and the timetable of the ships. Every computer works out from the clock where the ships are, so nothing about them is
    /// sent over the network. They are only to look at.
    /// </summary>
    public static class Harbour
    {
        /// <summary>Where somebody walks off the ferry, looking past the terminal at the street.</summary>
        public static readonly Vector3 Landing = new Vector3(804f, 0.25f, 98f);
        public const float LandingYaw = 180f;

        public const float FerryX = 804f;
        public const float FerryLength = 44f;
        public const float FerryFar = 330f;
        private const double FerryEvery = 1200d;
        private const double FerryStays = 300d;
        private const double FerrySails = 80d;

        public const float CargoFar = 560f;
        public const float CargoZ = 60f;
        private const double CargoSails = 150d;

        /// <summary>The middle of the ferry when it lies with its bow at the quay, plus a number of metres out at sea.</summary>
        public static Vector3 Ferry(float away)
        {
            return new Vector3(FerryX, MapLayout.WaterLevel, MapLayout.MainNorthZ + 0.9f + FerryLength * 0.5f + away);
        }

        /// <summary>How far the ferry is from the quay in metres; the far end means it is not there. One comes every 20 minutes.</summary>
        public static float FerryAway(DateTime utc)
        {
            double t = (utc - DateTime.UnixEpoch).TotalSeconds % FerryEvery;
            return Away(t, FerrySails, FerryStays, FerryFar);
        }

        /// <summary>
        /// The cargo ship: small ones at 7, 11, 15 and 19 hours Dutch time for almost two hours, and on Saturday a big one instead of the one of
        /// 15 hours that stays for almost three.
        /// </summary>
        public static float CargoAway(DateTime dutch, out bool big)
        {
            big = false;
            int hour = dutch.Hour;
            for (int arrives = 7; arrives <= 19; arrives += 4)
            {
                bool large = arrives == 15 && dutch.DayOfWeek == DayOfWeek.Saturday;
                double t = (dutch - dutch.Date).TotalSeconds - arrives * 3600d;
                double stays = (large ? 170d : 110d) * 60d;
                if (t >= 0d && t < stays + 2d * CargoSails)
                {
                    big = large;
                    return Away(t, CargoSails, stays, CargoFar);
                }
            }
            return CargoFar;
        }

        private static float Away(double t, double sails, double stays, float far)
        {
            if (t < sails)
            {
                float left = 1f - (float)(t / sails);
                return far * left * left;
            }
            if (t < sails + stays)
            {
                return 0f;
            }
            float gone = Mathf.Clamp01((float)((t - sails - stays) / sails));
            return far * gone * gone;
        }
    }
}
