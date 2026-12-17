using CityGame.Economy;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Where the server stores cars, keys and items. Null in development host mode (nothing is saved there). On the online server every
    /// call becomes one job in the write queue: a purchase and what it buys (fuel, a repair, a kit) are stored together or not at all.
    /// </summary>
    public interface IVehiclePersistence
    {
        /// <summary>Writes the whole car (new or changed), with an optional money move that must be stored in the same unit.</summary>
        void SaveVehicle(SavedVehicle vehicle, MoneyMove money);

        void DeleteVehicle(long vehicleId);

        void SaveKey(SavedVehicleKey key, bool delete);

        /// <summary>Writes an item stack (count 0 removes it), with an optional money move in the same unit.</summary>
        void SaveItem(SavedItem item, MoneyMove money);

        void LogAdmin(string by, string action);
    }
}
