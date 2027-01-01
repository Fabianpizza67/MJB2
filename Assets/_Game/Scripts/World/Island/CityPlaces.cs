using System.Collections.Generic;

namespace CityGame.World.Island
{
    /// <summary>
    /// Offices and warehouses of the map that have a use of their own, so nobody can rent them, and the number of a building in the map (that number is
    /// what is stored for a rented shop, so buildings in Island.json must keep their order).
    /// </summary>
    public static class CityPlaces
    {
        /// <summary>The harbour workers bring their crates here.</summary>
        public const string PortStore = "Havenloods";
        public const string Dealer = "Autohuis";
        public const string Garage = "Garage";
        public const string DrivingSchool = "Rijschool";

        /// <summary>The furniture store of the town, by the harbour.</summary>
        public const string FurnitureStore = "Meubelhal";

        private static Dictionary<IslandBuilding, int> numbers;

        public static bool Taken(IslandBuilding b)
        {
            return b.name == PortStore || b.name == Dealer || b.name == Garage || b.name == DrivingSchool || b.name == FurnitureStore;
        }

        public static IslandBuilding Named(string name)
        {
            IslandBuilding[] all = IslandData.Current.buildings;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name)
                {
                    return all[i];
                }
            }
            return null;
        }

        /// <summary>The place of a building in the list of the map, or -1.</summary>
        public static int NumberOf(IslandBuilding b)
        {
            if (numbers == null)
            {
                Dictionary<IslandBuilding, int> made = new Dictionary<IslandBuilding, int>();
                IslandBuilding[] all = IslandData.Current.buildings;
                for (int i = 0; i < all.Length; i++)
                {
                    made[all[i]] = i;
                }
                numbers = made;
            }
            return b != null && numbers.TryGetValue(b, out int number) ? number : -1;
        }
    }
}
