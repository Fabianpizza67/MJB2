using System.Text;
using CityGame.UI;
using UnityEngine;

namespace CityGame.Shop
{
    /// <summary>
    /// Where the topic files (stocking, prices, checkout) plug into the controller's lifecycle,
    /// requests, HUD and prompts.
    /// </summary>
    public partial class ShopController
    {
        [Header("Client")]
        [SerializeField] private ShopMenus menus;

        public ShopMenus Menus => menus;

        private void CreateParts()
        {
            CreateStockingState();
        }

        private void SpawnParts()
        {
            SpawnStocking();
        }

        private void DespawnParts()
        {
            DespawnStocking();
            if (menus != null)
            {
                menus.Close();
            }
        }

        private void UpdateServer(float deltaTime)
        {
        }

        private void ResetOwnerParts()
        {
            ClearBox();
        }

        private void ClientLeftParts(ulong clientId)
        {
        }

        /// <summary>Client: opens a local menu instead of asking the server. True when a menu handled the press.</summary>
        private bool OpenLocalMenu(ShopInteractable target)
        {
            if (target.Kind == ShopTargetKind.Crate && LocalIsOwner && boxItem.Value == ItemCatalog.None)
            {
                menus.OpenOrder(this);
                return true;
            }
            if (target.Kind == ShopTargetKind.PriceLabel)
            {
                // Customers only read the label; the owner gets the price menu. Nothing to ask the server.
                if (LocalIsOwner && GetSlot(target.Slot).item != ItemCatalog.None)
                {
                    menus.OpenPrice(this, target.Slot);
                }
                return true;
            }
            return false;
        }

        private void ServerInteractParts(ulong sender, ShopInteractable target, bool repeat)
        {
            switch (target.Kind)
            {
                case ShopTargetKind.Slot:
                    if (IsStaff(sender) && boxItem.Value != ItemCatalog.None)
                    {
                        ServerStock(sender, target.Slot, repeat);
                    }
                    break;
                case ShopTargetKind.Crate:
                    if (!IsStaff(sender))
                    {
                        Tell(sender, "Staff only: deliveries are for the shop owner.");
                    }
                    else if (!repeat)
                    {
                        ServerReturnBox(sender);
                    }
                    break;
            }
        }

        /// <summary>Client: true when holding E should repeat on this target.</summary>
        public bool Repeats(ShopInteractable target)
        {
            return target.Kind == ShopTargetKind.Slot && LocalCarriesBox;
        }

        private void AppendOwnerHud(StringBuilder text)
        {
            AppendStockingHud(text);
        }

        private void AppendCustomerHud(StringBuilder text)
        {
        }

        /// <summary>Client: adds the items lying on the checkout counter to the instanced drawing.</summary>
        public void AddCounterVisuals(ShopVisuals visuals)
        {
        }

        private string BuildPartPrompt(ShopInteractable target)
        {
            switch (target.Kind)
            {
                case ShopTargetKind.Slot:
                    SlotState state = GetSlot(target.Slot);
                    if (LocalCarriesBox)
                    {
                        return StockPrompt(state);
                    }
                    return state.count > 0 ? ItemName(state.item) + "  " + CityGame.Economy.Money.Format(state.price) : "Empty shelf";
                case ShopTargetKind.Crate:
                    return CratePrompt();
                case ShopTargetKind.PriceLabel:
                    return LabelPrompt(target.Slot);
                default:
                    return null;
            }
        }
    }
}
