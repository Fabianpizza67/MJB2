using System.Collections.Generic;
using CityGame.World.Island;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The buildings that a company rents now: their rooms are made empty, for the fittings of the owner. Rooms are worked out on other threads, so
    /// the list is never changed, only replaced.
    /// </summary>
    public static class RentedRooms
    {
        private static volatile HashSet<IslandBuilding> rented = new HashSet<IslandBuilding>();

        public static bool Has(IslandBuilding b)
        {
            return rented.Contains(b);
        }

        /// <summary>Main thread. The rooms that are there now change at once.</summary>
        public static void Set(IslandBuilding b, bool isRented)
        {
            if (b == null || rented.Contains(b) == isRented)
            {
                return;
            }
            HashSet<IslandBuilding> next = new HashSet<IslandBuilding>(rented);
            if (isRented)
            {
                next.Add(b);
            }
            else
            {
                next.Remove(b);
            }
            rented = next;
            if (InteriorStreamer.Instance != null)
            {
                InteriorStreamer.Instance.Rebuild(b);
            }
        }
    }
}
