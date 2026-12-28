using UnityEngine;

namespace CityGame.Drugs
{
    /// <summary>Where the dealer stands: behind the last warehouse on the docks. Not on the map of the phone.</summary>
    public static class DealerSpot
    {
        public static readonly Vector3 Place = new Vector3(812f, 0.15f, 47f);
        public const float Yaw = 180f;
        public const int Seed = 9341;
    }
}
