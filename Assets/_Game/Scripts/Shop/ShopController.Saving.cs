using CityGame.Net;
using CityGame.Network;
using Unity.Collections;
using Unity.Netcode;

namespace CityGame.Shop
{
    /// <summary>
    /// Keeping the shop after a restart (online server only). The owner is remembered by account, so the shop
    /// stays theirs while they are offline. Every change of owner, carried box or shelf is handed to
    /// <see cref="Persistence"/> in the frame it happens. Without persistence (host mode) nothing here does anything.
    /// </summary>
    public partial class ShopController
    {
        private readonly NetworkVariable<FixedString64Bytes> ownerName = new NetworkVariable<FixedString64Bytes>();

        private long ownerAccountId;
        private SavedSlot[] savedSlots;
        private string savedBoxItem = string.Empty;
        private int savedBoxCount;
        private bool saveDirty;

        /// <summary>Server: where the shop is stored. Set by the online server before the network starts.</summary>
        public static IShopPersistence Persistence { get; set; }

        /// <summary>True when somebody owns the shop, online or not.</summary>
        public bool IsOwned => ownerName.Value.Length > 0;

        public string OwnerName => ownerName.Value.ToString();

        /// <summary>Server: account id of the owner, 0 for nobody or a host session player.</summary>
        public long OwnerAccountId => ownerAccountId;

        private void SpawnSaving()
        {
            ownerName.OnValueChanged += OnOwnerNameChanged;
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += OnClientEntered;
                RestoreSaved();
            }
        }

        private void DespawnSaving()
        {
            ownerName.OnValueChanged -= OnOwnerNameChanged;
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnClientEntered;
            }
        }

        private void RestoreSaved()
        {
            ownerAccountId = 0;
            savedSlots = new SavedSlot[slots.Count];
            savedBoxItem = string.Empty;
            savedBoxCount = 0;
            SavedShop saved = Persistence?.Load(shopId);
            if (saved == null)
            {
                return;
            }
            ownerAccountId = saved.ownerAccountId;
            ownerName.Value = new FixedString64Bytes(ownerAccountId != 0 ? saved.ownerName : string.Empty);
            for (int i = 0; i < slots.Count && i < saved.slots.Length; i++)
            {
                SavedSlot slot = saved.slots[i];
                savedSlots[i] = slot;
                int item = string.IsNullOrEmpty(slot.item) ? -1 : catalog.IndexOf(slot.item);
                if (item < 0 || slot.stock <= 0)
                {
                    continue;
                }
                slots[i] = new SlotState
                {
                    item = (byte)item, count = (byte)System.Math.Min(slot.stock, ShopRules.SlotCapacity), price = slot.price, unitCost = slot.unitCost
                };
            }
            int box = string.IsNullOrEmpty(saved.boxItem) ? -1 : catalog.IndexOf(saved.boxItem);
            if (box >= 0 && saved.boxCount > 0)
            {
                boxItem.Value = (byte)box;
                boxCount.Value = (byte)System.Math.Min(saved.boxCount, ShopRules.BoxSize);
                boxUnitCost.Value = saved.boxUnitCost;
                savedBoxItem = saved.boxItem;
                savedBoxCount = saved.boxCount;
            }
        }

        /// <summary>Server: remembers who owns the shop (by account when there is one).</summary>
        private void SetOwner(ulong clientId)
        {
            owner.Value = clientId;
            bool hasAccount = PlayerAccounts.TryGet(clientId, out PlayerAccounts.Entry entry);
            ownerAccountId = clientId != NoClient && hasAccount ? entry.accountId : 0;
            string name = clientId == NoClient ? string.Empty : PlayerAccounts.DisplayName(clientId);
            ownerName.Value = new FixedString64Bytes(name);
            Persistence?.SaveOwner(shopId, ownerAccountId, name);
        }

        /// <summary>Server: the owner logged in again and gets their shop back.</summary>
        private void OnClientEntered(ulong clientId)
        {
            if (ownerAccountId != 0 && PlayerAccounts.TryGet(clientId, out PlayerAccounts.Entry entry) && entry.accountId == ownerAccountId)
            {
                owner.Value = clientId;
            }
        }

        private void MarkDirty()
        {
            saveDirty = true;
        }

        /// <summary>Server, end of every frame: hands what changed to the store, in the same frame as the money.</summary>
        private void LateUpdate()
        {
            if (!saveDirty || !IsSpawned || !IsServer)
            {
                return;
            }
            saveDirty = false;
            if (Persistence == null || savedSlots == null)
            {
                return;
            }
            for (int i = 0; i < slots.Count && i < savedSlots.Length; i++)
            {
                SlotState state = slots[i];
                SavedSlot now = state.item == ItemCatalog.None ? default : new SavedSlot
                {
                    // Items in unpaid baskets still belong to the shop: after a crash they are back on the shelf.
                    item = catalog.Get(state.item).Id, stock = state.count + state.reserved, price = state.price, unitCost = state.unitCost
                };
                if (!now.Same(savedSlots[i]))
                {
                    savedSlots[i] = now;
                    Persistence.SaveSlot(shopId, i, now);
                }
            }
            string box = boxItem.Value == ItemCatalog.None ? string.Empty : catalog.Get(boxItem.Value).Id;
            int count = box.Length == 0 ? 0 : boxCount.Value;
            if (box != savedBoxItem || count != savedBoxCount)
            {
                savedBoxItem = box;
                savedBoxCount = count;
                Persistence.SaveBox(shopId, box, count, box.Length == 0 ? 0 : boxUnitCost.Value);
            }
        }

        private void OnOwnerNameChanged(FixedString64Bytes previous, FixedString64Bytes current)
        {
            Bump();
        }
    }
}
