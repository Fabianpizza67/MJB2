using System;

namespace CityGame.Net
{
    /// <summary>A player's saved place in the world.</summary>
    [Serializable]
    public struct SavedPosition
    {
        /// <summary>False for a character that was never saved (new account): use the default spawn.</summary>
        public bool exists;
        public float x;
        public float y;
        public float z;
        public float yaw;
    }

    /// <summary>One shelf slot as stored. Stock counts the shelf plus items in unpaid baskets.</summary>
    [Serializable]
    public struct SavedSlot
    {
        /// <summary>Item id (not the catalog index, so reordering the catalog is safe). Empty = free slot.</summary>
        public string item;
        public int stock;
        public int price;
        public int unitCost;

        public bool Same(SavedSlot other)
        {
            return (item ?? string.Empty) == (other.item ?? string.Empty) && stock == other.stock && price == other.price && unitCost == other.unitCost;
        }
    }

    /// <summary>Owner, carried delivery box and shelves of one shop.</summary>
    [Serializable]
    public class SavedShop
    {
        public string shopId;

        /// <summary>0 = nobody owns the shop.</summary>
        public long ownerAccountId;
        public string ownerName = string.Empty;
        public long fundsCents;
        public string boxItem = string.Empty;
        public int boxCount;
        public int boxUnitCost;
        public SavedSlot[] slots = new SavedSlot[0];
    }

    /// <summary>Clock and weather.</summary>
    [Serializable]
    public struct SavedWorld
    {
        public bool exists;
        public float timeOfDay;
        public float clockOffsetHours;
        public int dayCount;
        public bool raining;
        public float wetness;
        public DateTime savedAtUtc;

        /// <summary>An admin set a storm (it also rains then).</summary>
        public bool storm;

        /// <summary>The clock stands still at <see cref="timeOfDay"/>.</summary>
        public bool clockFrozen;
    }

    /// <summary>What admins changed for the people and traffic of the computer. Null = never changed, so life.config.json decides.</summary>
    public struct SavedTown
    {
        public int? people;
        public int? traffic;
        public int? police;
        public bool? paused;
    }

    /// <summary>
    /// Where the shop keeps its state. Null in development host mode (nothing is saved there); the dedicated
    /// server provides one that reads what was loaded at start and queues every change for the database.
    /// </summary>
    public interface IShopPersistence
    {
        /// <summary>The stored shop, or null when it was never saved.</summary>
        SavedShop Load(string shopId);

        void SaveOwner(string shopId, long ownerAccountId, string ownerName);

        void SaveBox(string shopId, string item, int count, int unitCost);

        void SaveSlot(string shopId, int slot, SavedSlot state);
    }
}
