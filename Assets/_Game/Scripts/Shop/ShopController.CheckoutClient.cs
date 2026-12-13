using System.Text;
using CityGame.Core;
using CityGame.Economy;
using UnityEngine;

namespace CityGame.Shop
{
    /// <summary>Client side of the checkout: prompts, the basket on the HUD, the pay menu and the items on the counter.</summary>
    public partial class ShopController
    {
        private const float BeltSpacing = 0.16f;
        private const int BeltRow = 10;
        private const float BagSpacing = 0.14f;
        private const int BagRow = 4;

        private ulong LocalId => NetworkManager.LocalClientId;

        private bool LocalIsCashier => IsSpawned && cashier.Value == LocalId;

        private void AppendCheckoutOwnerHud(StringBuilder text)
        {
            if (LocalIsCashier)
            {
                text.Append("\nCashier: clocked in");
                if (counterCustomer.Value != NoClient)
                {
                    int left = CountItems(counterCustomer.Value, BasketState.OnCounter);
                    text.Append(left > 0 ? "\nCustomer waiting: " + left + " item(s) to scan" : "\nWaiting for payment");
                }
            }
            else if (cashier.Value == NoClient)
            {
                text.Append("\nCashier: nobody clocked in");
            }
        }

        private void AppendBasketHud(StringBuilder text)
        {
            ulong me = LocalId;
            int count = CountItems(me);
            if (count == 0)
            {
                return;
            }
            if (text.Length > 0)
            {
                text.Append("\n\n");
            }
            text.Append("Basket (").Append(count).Append(')');
            long total = 0;
            for (int i = 0; i < baskets.Count; i++)
            {
                BasketEntry entry = baskets[i];
                if (entry.customer != me)
                {
                    continue;
                }
                total += entry.price;
                text.Append("\n  ").Append(ItemName(entry.item)).Append("  ").Append(Money.Format(entry.price));
                if (entry.state == BasketState.Scanned)
                {
                    text.Append("  (scanned)");
                }
                else if (entry.state == BasketState.OnCounter)
                {
                    text.Append("  (on counter)");
                }
            }
            text.Append("\nTotal  ").Append(Money.Format(total));

            if (counterCustomer.Value == me)
            {
                if (cashier.Value == NoClient)
                {
                    text.Append("\nNo cashier clocked in: nobody can pay.");
                }
                else if (ReadyToPay(me))
                {
                    text.Append("\nPay ").Append(Money.Format(Total(me, BasketState.Scanned))).Append(" at the terminal.");
                }
                else
                {
                    text.Append("\nWaiting for the cashier to scan.");
                }
            }
            else if (CountItems(me, BasketState.InBasket) > 0)
            {
                text.Append("\nPut your basket on the counter to pay.");
            }
        }

        private string CustomerSlotPrompt(SlotState state)
        {
            if (state.count == 0 || state.item == ItemCatalog.None)
            {
                return "Empty shelf";
            }
            return "[E] Take " + ItemName(state.item) + "   " + Money.Format(state.price);
        }

        private string CounterPrompt()
        {
            ulong me = LocalId;
            ulong atCounter = counterCustomer.Value;
            if (LocalIsCashier && atCounter != NoClient && CountItems(atCounter, BasketState.OnCounter) > 0)
            {
                return "[E] Scan next item (" + CountItems(atCounter, BasketState.OnCounter) + " left)";
            }
            int inBasket = CountItems(me, BasketState.InBasket);
            if (inBasket > 0)
            {
                if (atCounter != NoClient && atCounter != me)
                {
                    return "Checkout busy, please wait";
                }
                return "[E] Put your basket on the counter (" + inBasket + " item" + (inBasket == 1 ? ")" : "s)");
            }
            if (atCounter == me)
            {
                return ReadyToPay(me) ? "Pay at the terminal" : "Waiting for the cashier";
            }
            return "Checkout";
        }

        private string TerminalPrompt()
        {
            ulong me = LocalId;
            if (ReadyToPay(me))
            {
                return "[E] Pay " + Money.Format(Total(me, BasketState.Scanned));
            }
            return "Card terminal";
        }

        private string RegisterPrompt()
        {
            if (LocalIsCashier)
            {
                return "[E] Clock out";
            }
            if (!LocalIsOwner)
            {
                return "Cash register (staff only)";
            }
            return cashier.Value == NoClient ? "[E] Clock in as cashier (stand on the mat)" : "Someone else is the cashier";
        }

        /// <summary>Client: E on the terminal opens the pay menu when there is something to pay.</summary>
        private void OpenPayMenu()
        {
            ulong me = LocalId;
            if (ReadyToPay(me))
            {
                if (cashier.Value == NoClient)
                {
                    GameMessages.Show("No cashier is clocked in, so nobody can pay right now.");
                    return;
                }
                menus.OpenPay(this, Total(me, BasketState.Scanned));
                return;
            }
            if (counterCustomer.Value == me)
            {
                GameMessages.Show("Wait until the cashier has scanned all your items.");
            }
            else
            {
                GameMessages.Show("Put your basket on the counter first.");
            }
        }

        /// <summary>Client: adds the items lying on the checkout counter to the instanced drawing.</summary>
        public void AddCounterVisuals(ShopVisuals visuals)
        {
            ulong customer = counterCustomer.Value;
            if (customer == NoClient || baskets == null)
            {
                return;
            }
            int onBelt = 0;
            int bagged = 0;
            for (int i = 0; i < baskets.Count; i++)
            {
                BasketEntry entry = baskets[i];
                if (entry.customer != customer || entry.state == BasketState.InBasket)
                {
                    continue;
                }
                ItemDefinition definition = catalog.Get(entry.item);
                if (definition == null)
                {
                    continue;
                }
                Vector3 local;
                Transform anchor;
                if (entry.state == BasketState.OnCounter)
                {
                    anchor = counterBelt;
                    local = new Vector3((onBelt / BeltRow) * 0.18f, 0f, -(onBelt % BeltRow) * BeltSpacing);
                    onBelt++;
                }
                else
                {
                    anchor = counterBag;
                    local = new Vector3((bagged % BagRow) * BagSpacing, 0f, (bagged / BagRow) * BagSpacing);
                    bagged++;
                }
                local.y = definition.Size.y * 0.5f + 0.002f;
                visuals.Add(entry.item, anchor.localToWorldMatrix * Matrix4x4.TRS(local, Quaternion.identity, definition.MeshScale));
            }
        }
    }
}
