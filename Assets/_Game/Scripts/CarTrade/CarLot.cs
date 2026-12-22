using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>The marked places of the car park near the dealer: new cars are brought here, and the school car waits here.</summary>
    public static class CarLot
    {
        // Car park P8, across the street from the dealer.
        private static readonly Rect Area = Rect.MinMaxRect(720f, 24f, 746f, 40f);

        private static List<Vector4> bays;

        /// <summary>x, y, z and yaw of every place.</summary>
        public static IReadOnlyList<Vector4> Bays
        {
            get
            {
                if (bays == null)
                {
                    List<Vector4> found = new List<Vector4>();
                    float[] spots = MainlandData.Current.spots;
                    for (int i = 0; i + 6 <= spots.Length; i += 6)
                    {
                        if (Area.Contains(new Vector2(spots[i], spots[i + 1])))
                        {
                            found.Add(new Vector4(spots[i], spots[i + 5] + 0.2f, spots[i + 1], spots[i + 2]));
                        }
                    }
                    bays = found;
                }
                return bays;
            }
        }
    }
}
