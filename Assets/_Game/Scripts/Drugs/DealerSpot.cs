using UnityEngine;

namespace CityGame.Drugs
{
    /// <summary>Where the dealer stands: against the side wall of the last warehouse on the docks. Not on the map of the phone.</summary>
    public static class DealerSpot
    {
        public static readonly Vector3 Place = new Vector3(827.2f, 0.15f, 44f);
        public const float Yaw = 270f;
        public const int Seed = 9341;
    }
}
