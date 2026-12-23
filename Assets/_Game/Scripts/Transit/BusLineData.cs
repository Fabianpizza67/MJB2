namespace CityGame.Transit
{
    /// <summary>Where the bus drives and stops. Checked against everything solid in the city by the self-test "Buses".</summary>
    public static class BusLineData
    {
        /// <summary>Road points in driving order; the numbers are the turning loop at the racetrack.</summary>
        public static readonly string[] Route =
        {
            "m19", "m29", "m36", "c27", "c28", "c29", "c30", "c31", "c32", "c33", "c34", "c35", "c36", "803 -405.6", "811 -412", "822 -412", "822 -396", "811 -396", "803 -402.6", "c36", "c35", "c34", "c33",
            "c32", "c31", "c30", "c29", "c28", "c27", "m36", "m37", "m31", "m41", "m22", "m6", "m5", "m4", "m3", "m2", "m1", "m0", "isl_cn", "isl_bn", "isl_an", "ne", "n_east", "n_mid", "n_west",
            "s_west", "s_mid", "s_east", "se", "isl_as", "isl_ab", "m25", "m26", "m27", "m17", "m18"
        };

        /// <summary>The first one is where a lap starts.</summary>
        public static readonly BusStop[] Stops =
        {
            Stop("Market square", 600f, -119.5f, 4.4f, 0.15f), Stop("Racetrack", 743f, -402.4f, 3.9f, 0f), Stop("Oosterdijk", 820f, -331.5f, 3.9f, 0f), Stop("Vestingweg", 986.5f, -110f, 6.4f, 0f),
            Stop("Harbour", 880f, 14.5f, 4.4f, 0.15f), Stop("Marina", 670f, 14.5f, 4.4f, 0.15f), Stop("Oosterkade", 540f, 14.5f, 4.4f, 0.15f), Stop("Zonnekade", 410f, 14.5f, 4.4f, 0.15f),
            Stop("Lindenkade", 219f, 14.5f, 4.4f, 0.15f), Stop("Winkelstraat", 60f, 14.5f, 4.4f, 0.15f), Stop("Town hall", -35f, 14.5f, 4.4f, 0.15f), Stop("Parkweg", 30f, -14.5f, 4.4f, 0.15f),
            Stop("Polderlaan", 176.5f, -110f, 3.9f, 0.15f), Stop("Supermarket", 480f, -119.5f, 4.4f, 0.15f)
        };

        /// <summary>
        /// Kept free for a tram later: a strip beside the bus on these streets (from x, z to x, z), this wide, in the middle of the road or its left lane.
        /// Nothing of the bus line stands in it; the self-test watches that. There is no tram.
        /// </summary>
        public const float TramWidth = 2.6f;

        public static readonly float[] TramStrips =
        {
            // Market square to the harbour and along the canal to the town hall.
            392f, -116.4f, 650f, -116.4f, 648.4f, -118f, 648.4f, 13f, 985f, 11.4f, -115f, 11.4f
        };

        private static BusStop Stop(string name, float x, float z, float side, float ground)
        {
            return new BusStop { name = name, near = new UnityEngine.Vector2(x, z), side = side, ground = ground };
        }
    }
}
