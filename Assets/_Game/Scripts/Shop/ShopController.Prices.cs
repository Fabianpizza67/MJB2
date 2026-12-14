using CityGame.Economy;
using CityGame.Network;
using Unity.Netcode;

namespace CityGame.Shop
{
    /// <summary>Prices: every slot has its own selling price, set by the owner at the slot's price label.</summary>
    public partial class ShopController
    {
        /// <summary>Client: ask the server to change a slot's selling price.</summary>
        public void RequestSetPrice(int slot, long cents)
        {
            if (slot < 0 || slot >= SlotCount || !ShopRules.IsValidPrice(cents))
            {
                return;
            }
            SetPriceRpc((byte)slot, (int)cents);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SetPriceRpc(byte slot, int cents, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            ShopInteractable label = FindTarget(ShopTargetKind.PriceLabel, slot);
            if (label == null || !ServerChecks.CanReach(sender, label.Collider, MenuReach))
            {
                return;
            }
            ServerSetPrice(sender, slot, cents);
        }

        /// <summary>Server: the owner sets a slot's price. Items already in baskets keep the price they were taken at.</summary>
        public bool ServerSetPrice(ulong sender, int slot, long cents)
        {
            if (!IsStaff(sender))
            {
                Tell(sender, "Only the shop owner can change prices.");
                return false;
            }
            if (slot < 0 || slot >= slots.Count || !ShopRules.IsValidPrice(cents))
            {
                Tell(sender, "Prices must be between " + Money.Format(ShopRules.MinPriceCents) + " and " + Money.Format(ShopRules.MaxPriceCents) + ".");
                return false;
            }
            SlotState state = slots[slot];
            if (state.item == ItemCatalog.None)
            {
                Tell(sender, "This slot is empty; stock it first.");
                return false;
            }
            state.price = (int)cents;
            slots[slot] = state;
            Tell(sender, ItemName(state.item) + " now costs " + Money.Format(cents) + ".");
            return true;
        }

        private string LabelPrompt(int slot)
        {
            SlotState state = GetSlot(slot);
            if (state.item == ItemCatalog.None)
            {
                return LocalIsOwner ? "Empty slot (stock it first)" : null;
            }
            string price = ItemName(state.item) + "  " + Money.Format(state.price);
            return LocalIsOwner ? "[E] Set price   " + price : price;
        }

        /// <summary>Text for a slot's shelf label.</summary>
        public string LabelText(SlotState state)
        {
            return state.item == ItemCatalog.None ? "-" : ItemName(state.item) + "   " + Money.Format(state.price);
        }
    }
}
