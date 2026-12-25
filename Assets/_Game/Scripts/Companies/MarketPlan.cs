using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// Where the stalls of the market stand: around the bike shop on the Marktplein, the square beside the Kaasmarkt with its bus stop. The same numbers on
    /// the server and on every client. The number of a stall is stored, so new ones only go at the end.
    /// </summary>
    public static class MarketPlan
    {
        public const string Square = "Marktplein";

        /// <summary>Kinds of goods on one stall.</summary>
        public const int Places = 8;

        /// <summary>From the middle of a stall, for somebody who wants to do something there.</summary>
        public const float Reach = 3.2f;

        public const float HalfWidth = 1.2f;
        public const float HalfDeep = 0.5f;
        public const float TableTop = 0.86f;

        private const float Ground = 0.15f;

        /// <summary>The middle of each stall, and which way its front looks (90 is east).</summary>
        private static readonly Vector3[] Spots =
        {
            new Vector3(592.3f, Ground, -133.2f), new Vector3(592.3f, Ground, -137.6f), new Vector3(592.3f, Ground, -142f), new Vector3(596.6f, Ground, -146.6f),
            new Vector3(600.8f, Ground, -146.6f), new Vector3(607f, Ground, -132.6f), new Vector3(607f, Ground, -137f)
        };

        private static readonly float[] Yaws = { 90f, 90f, 90f, 0f, 0f, 270f, 270f };

        public static int Count => Spots.Length;

        /// <summary>For the map: x and z.</summary>
        public static Vector2 Middle => new Vector2(599f, -133f);

        public static Vector3 At(int stall)
        {
            return Spots[stall];
        }

        public static float Yaw(int stall)
        {
            return Yaws[stall];
        }

        public static string NameOf(int stall)
        {
            return "Stall " + (stall + 1) + " on the " + Square;
        }

        /// <summary>A place on the ground so many metres before the table; negative is behind it, where the seller stands.</summary>
        public static Vector3 Front(int stall, float metres, float side = 0f)
        {
            return Spots[stall] + Quaternion.Euler(0f, Yaws[stall], 0f) * new Vector3(side, 0f, metres < 0f ? metres - HalfDeep : metres + HalfDeep);
        }

        /// <summary>How far somebody is from the middle of a stall, over the ground.</summary>
        public static float Metres(int stall, Vector3 from)
        {
            return new Vector2(from.x - Spots[stall].x, from.z - Spots[stall].z).magnitude;
        }

        /// <summary>
        /// The way of a customer: along the walk of the street, over the grass and around the hut to the stall, and the same way back. The seed says where before
        /// the table they stand, so that not everybody has the same spot.
        /// </summary>
        public static Vector3[] Way(int stall, int seed, out Vector3[] back)
        {
            Vector3 front = Front(stall, 0.6f, (seed % 3 - 1) * 0.65f);
            bool east = Yaws[stall] == 270f;
            bool south = Yaws[stall] == 0f;
            float lane = east ? 605f : 594.6f;
            float turn = south ? -144.2f : front.z;
            System.Collections.Generic.List<Vector3> way = new System.Collections.Generic.List<Vector3>
            {
                new Vector3(east ? 618f : 584f, Ground, -124.2f), new Vector3(lane, Ground, -124.2f), new Vector3(lane, Ground, -126f), new Vector3(lane, 0f, -126.3f), new Vector3(lane, 0f, -129.7f),
                new Vector3(lane, Ground, -130.2f), new Vector3(lane, Ground, turn)
            };
            if (south)
            {
                way.Add(new Vector3(front.x, Ground, turn));
            }
            way.Add(front);
            Vector3[] there = way.ToArray();
            way.Reverse();
            back = way.ToArray();
            return there;
        }
    }
}
