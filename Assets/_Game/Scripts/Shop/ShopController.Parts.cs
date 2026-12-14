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
            CreateCheckoutState();
        }

        private void SpawnParts()
        {
            SpawnStocking();
            SpawnCheckout();
            SpawnSaving();
        }

        private void DespawnParts()
        {
            DespawnStocking();
            DespawnCheckout();
            DespawnSaving();
            if (menus != null)
            {
                menus.Close();
            }
        }

        private void UpdateServer(float deltaTime)
        {
            WatchCheckout(deltaTime);
        }

        private void ResetOwnerParts()
        {
            ClearBox();
            ClockOut("Shop ownership was reset: clocked out.");
        }

        private void ClientLeftParts(ulong clientId)
        {
            CheckoutClientLeft(clientId);
        }

        /// <summary>Client: opens a local menu instead of asking the server. True when a menu handled the press.</summary>
        private bool OpenLocalMenu(ShopInteractable target)
        {
            switch (target.Kind)
            {
                case ShopTargetKind.Crate:
                    if (LocalIsOwner && boxItem.Value == ItemCatalog.None)
                    {
                        menus.OpenOrder(this);
                        return true;
                    }
                    return false;
                case ShopTargetKind.PriceLabel:
                    // Customers only read the label; the owner gets the price menu. Nothing to ask the server.
                    if (LocalIsOwner && GetSlot(target.Slot).item != ItemCatalog.None)
                    {
                        menus.OpenPrice(this, target.Slot);
                    }
                    return true;
                case ShopTargetKind.Terminal:
                    OpenPayMenu();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Server: a player who is close enough pressed E on a target.</summary>
        private void ServerInteractParts(ulong sender, ShopInteractable target, bool repeat)
        {
            switch (target.Kind)
            {
                case ShopTargetKind.Slot:
                    if (IsStaff(sender) && boxItem.Value != ItemCatalog.None)
                    {
                        ServerStock(sender, target.Slot, repeat);
                    }
                    else if (!repeat)
                    {
                        ServerTakeItem(sender, target.Slot);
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
                case ShopTargetKind.Counter:
                    if (repeat)
                    {
                        break;
                    }
                    if (sender == cashier.Value && counterCustomer.Value != NoClient
                        && CountItems(counterCustomer.Value, BasketState.OnCounter) > 0)
                    {
                        ServerScan(sender);
                    }
                    else if (sender == cashier.Value && counterCustomer.Value != NoClient && counterCustomer.Value != sender
                             && CountItems(sender, BasketState.InBasket) == 0)
                    {
                        Tell(sender, "Everything is scanned. Waiting for the customer to pay.");
                    }
                    else
                    {
                        ServerPlaceOnCounter(sender);
                    }
                    break;
                case ShopTargetKind.Register:
                    if (!repeat)
                    {
                        ServerToggleCashier(sender);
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
            AppendCheckoutOwnerHud(text);
        }

        private void AppendCustomerHud(StringBuilder text)
        {
            AppendBasketHud(text);
        }

        private string BuildPartPrompt(ShopInteractable target)
        {
            switch (target.Kind)
            {
                case ShopTargetKind.Slot:
                    SlotState state = GetSlot(target.Slot);
                    return LocalCarriesBox ? StockPrompt(state) : CustomerSlotPrompt(state);
                case ShopTargetKind.Crate:
                    return CratePrompt();
                case ShopTargetKind.PriceLabel:
                    return LabelPrompt(target.Slot);
                case ShopTargetKind.Counter:
                    return CounterPrompt();
                case ShopTargetKind.Terminal:
                    return TerminalPrompt();
                case ShopTargetKind.Register:
                    return RegisterPrompt();
                default:
                    return null;
            }
        }
    }
}
