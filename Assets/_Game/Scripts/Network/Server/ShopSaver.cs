#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System.Collections.Generic;
using CityGame.Net;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>Gives shops what was loaded at start and queues their changes for the store.</summary>
    public sealed class ShopSaver : IShopPersistence
    {
        private readonly List<SavedShop> loaded;
        private readonly WriteQueue queue;

        public ShopSaver(List<SavedShop> loaded, WriteQueue queue)
        {
            this.loaded = loaded;
            this.queue = queue;
        }

        public SavedShop Load(string shopId)
        {
            return loaded.Find(shop => shop.shopId == shopId);
        }

        public void SaveOwner(string shopId, long ownerAccountId, string ownerName)
        {
            queue.Add(new ShopOwnerJob { shopId = shopId, ownerAccountId = ownerAccountId, ownerName = ownerName });
        }

        public void SaveBox(string shopId, string item, int count, int unitCost)
        {
            queue.Add(new ShopBoxJob { shopId = shopId, item = item, count = count, unitCost = unitCost });
        }

        public void SaveSlot(string shopId, int slot, SavedSlot state)
        {
            queue.Add(new ShopSlotJob { shopId = shopId, slot = slot, state = state });
        }
    }
}
#endif
