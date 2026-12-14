using System.Text;
using CityGame.Economy;
using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Shop
{
    /// <summary>Stocking: ordering a box of 12 at the delivery pallet, carrying it and filling shelf slots.</summary>
    public partial class ShopController
    {
        /// <summary>Menus stay usable a few steps away from the pallet or label they were opened at.</summary>
        private const float MenuReach = 6f;

        [Header("Stocking")]
        [SerializeField, Tooltip("One anchor per shelf slot (local +Z faces the aisle, X runs along the shelf).")]
        private Transform[] slotAnchors = new Transform[0];

        private NetworkList<SlotState> slots;
        private readonly NetworkVariable<byte> boxItem = new NetworkVariable<byte>(ItemCatalog.None);
        private readonly NetworkVariable<byte> boxCount = new NetworkVariable<byte>();
        private readonly NetworkVariable<int> boxUnitCost = new NetworkVariable<int>();

        public int SlotCount => slotAnchors.Length;
        public Transform SlotAnchor(int slot) => slotAnchors[slot];
        public SlotState GetSlot(int slot) => slots != null && slot >= 0 && slot < slots.Count ? slots[slot] : SlotState.Empty;
        public byte BoxItem => boxItem.Value;
        public int BoxCount => boxCount.Value;
        public bool LocalCarriesBox => LocalIsOwner && boxItem.Value != ItemCatalog.None;

        private void CreateStockingState()
        {
            slots = new NetworkList<SlotState>();
        }

        private void SpawnStocking()
        {
            slots.OnListChanged += OnSlotsChanged;
            boxItem.OnValueChanged += OnByteChanged;
            boxCount.OnValueChanged += OnByteChanged;
            if (IsServer && slots.Count != slotAnchors.Length)
            {
                slots.Clear();
                for (int i = 0; i < slotAnchors.Length; i++)
                {
                    slots.Add(SlotState.Empty);
                }
            }
        }

        private void DespawnStocking()
        {
            slots.OnListChanged -= OnSlotsChanged;
            boxItem.OnValueChanged -= OnByteChanged;
            boxCount.OnValueChanged -= OnByteChanged;
        }

        // ---------------------------------------------------------------- ordering

        /// <summary>Client: ask the server for a box of the given good (paid from the owner's bank).</summary>
        public void RequestOrderBox(int item)
        {
            OrderBoxRpc((byte)item);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void OrderBoxRpc(byte item, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            if (!catalog.IsValid(item))
            {
                RpcGuard.Invalid(sender, "item");
                return;
            }
            ShopInteractable crate = FindTarget(ShopTargetKind.Crate);
            if (crate == null || !ServerChecks.CanReach(sender, crate.Collider, MenuReach))
            {
                return;
            }
            ServerOrderBox(sender, item);
        }

        /// <summary>Server: the owner buys a box of 12 at import cost from their own bank account.</summary>
        public bool ServerOrderBox(ulong sender, byte item)
        {
            if (!IsStaff(sender))
            {
                Tell(sender, "Staff only: only the shop owner can order goods.");
                return false;
            }
            if (!catalog.IsValid(item))
            {
                return false;
            }
            if (boxItem.Value != ItemCatalog.None)
            {
                Tell(sender, "You are already carrying a box. Stock it or bring it back first.");
                return false;
            }

            ItemDefinition definition = catalog.Get(item);
            long cost = ShopRules.BoxCost(definition.ImportCostCents);
            if (!Wallets.Service.TryTransfer(Wallets.PlayerAccount(sender), MoneyKind.Bank, Wallets.External, MoneyKind.Bank, cost, "import " + definition.Id))
            {
                Tell(sender, "Not enough money in your bank for this box (" + Money.Format(cost) + ").");
                return false;
            }
            boxItem.Value = item;
            boxCount.Value = ShopRules.BoxSize;
            boxUnitCost.Value = definition.ImportCostCents;
            Tell(sender, "Bought a box of " + ShopRules.BoxSize + " " + definition.DisplayName + " for " + Money.Format(cost) + ".");
            return true;
        }

        /// <summary>Server: the owner hands the box back at the pallet and gets the unused items refunded.</summary>
        private void ServerReturnBox(ulong sender)
        {
            if (!IsStaff(sender) || boxItem.Value == ItemCatalog.None)
            {
                return;
            }
            long refund = (long)boxCount.Value * boxUnitCost.Value;
            if (refund > 0)
            {
                Wallets.Service.TryTransfer(Wallets.External, MoneyKind.Bank, Wallets.PlayerAccount(sender), MoneyKind.Bank, refund, "import refund");
            }
            ClearBox();
            Tell(sender, "Box returned. Refund " + Money.Format(refund) + ".");
        }

        private void ClearBox()
        {
            boxItem.Value = ItemCatalog.None;
            boxCount.Value = 0;
            boxUnitCost.Value = 0;
        }

        // ---------------------------------------------------------------- shelves

        /// <summary>Server: the owner puts one item from the carried box into a shelf slot.</summary>
        public bool ServerStock(ulong sender, int slot, bool repeat)
        {
            if (!IsStaff(sender) || boxItem.Value == ItemCatalog.None || slot < 0 || slot >= slots.Count)
            {
                return false;
            }
            SlotState state = slots[slot];
            byte item = boxItem.Value;
            if (!ShopRules.CanStock(state.item, state.count, state.reserved, item))
            {
                if (!repeat)
                {
                    bool full = state.count + state.reserved >= ShopRules.SlotCapacity;
                    Tell(sender, full ? "This slot is full (" + ShopRules.SlotCapacity + ")." : "This slot already holds " + ItemName(state.item) + ".");
                }
                return false;
            }

            if (state.IsFree)
            {
                state.item = item;
                state.price = catalog.Get(item).DefaultPriceCents;
                state.unitCost = boxUnitCost.Value;
            }
            else
            {
                state.unitCost = ShopRules.AverageCost(state.unitCost, state.count + state.reserved, boxUnitCost.Value);
            }
            state.count++;
            slots[slot] = state;

            boxCount.Value--;
            if (boxCount.Value == 0)
            {
                ClearBox();
                Tell(sender, "The box is empty.");
            }
            return true;
        }

        public string ItemName(byte item)
        {
            ItemDefinition definition = catalog.Get(item);
            return definition != null ? definition.DisplayName : "nothing";
        }

        // ---------------------------------------------------------------- client texts

        private void AppendStockingHud(StringBuilder text)
        {
            if (boxItem.Value != ItemCatalog.None)
            {
                text.Append("\nCarrying: box of ").Append(ItemName(boxItem.Value)).Append(" (").Append(boxCount.Value)
                    .Append('/').Append(ShopRules.BoxSize).Append(')');
            }
        }

        private string StockPrompt(SlotState state)
        {
            byte item = boxItem.Value;
            if (ShopRules.CanStock(state.item, state.count, state.reserved, item))
            {
                return "[E] Place " + ItemName(item) + " (" + (state.count + state.reserved) + "/" + ShopRules.SlotCapacity + ")  hold E to fill";
            }
            return state.count + state.reserved >= ShopRules.SlotCapacity ? "Slot full" : "Slot holds " + ItemName(state.item);
        }

        private string CratePrompt()
        {
            if (!LocalIsOwner)
            {
                return "Deliveries (staff only)";
            }
            return boxItem.Value == ItemCatalog.None ? "[E] Order goods" : "[E] Return box (unused items refunded)";
        }

        private void OnSlotsChanged(NetworkListEvent<SlotState> change)
        {
            Bump();
            MarkDirty();
            SlotsChanged?.Invoke();
        }

        private void OnByteChanged(byte previous, byte current)
        {
            Bump();
            MarkDirty();
        }

        /// <summary>Raised on every peer when any shelf slot changes (visuals and labels listen).</summary>
        public event System.Action SlotsChanged;
    }
}
