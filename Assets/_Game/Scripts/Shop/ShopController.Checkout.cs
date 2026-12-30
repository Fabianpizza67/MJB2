using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Shop
{
    /// <summary>
    /// Customers: take items into a basket, put the basket on the counter, the cashier scans item by item,
    /// the customer pays at the terminal (card or cash). Server side only; texts are in CheckoutClient.
    /// </summary>
    public partial class ShopController
    {
        private const float CashierSpotRadius = 0.9f;
        private const float CashierLeaveRadius = 1.3f;
        private const float WatchInterval = 0.25f;

        [Header("Checkout")]
        [SerializeField] private Transform cashierSpot;
        [SerializeField] private Transform counterBelt;
        [SerializeField] private Transform counterBag;

        private NetworkList<BasketEntry> baskets;
        private readonly NetworkVariable<ulong> cashier = new NetworkVariable<ulong>(NoClient);
        private readonly NetworkVariable<ulong> counterCustomer = new NetworkVariable<ulong>(NoClient);

        private readonly Dictionary<ulong, float> outsideSeconds = new Dictionary<ulong, float>();
        private readonly List<ulong> customerScratch = new List<ulong>();
        private float watchTimer;

        public ulong CashierId => cashier.Value;
        public ulong CounterCustomer => counterCustomer.Value;
        public int BasketEntryCount => baskets != null ? baskets.Count : 0;
        public BasketEntry GetBasketEntry(int index) => baskets[index];
        public Transform CashierSpot => cashierSpot;

        private void CreateCheckoutState()
        {
            baskets = new NetworkList<BasketEntry>();
        }

        private void SpawnCheckout()
        {
            baskets.OnListChanged += OnBasketsChanged;
            cashier.OnValueChanged += OnClientIdChanged;
            counterCustomer.OnValueChanged += OnClientIdChanged;
        }

        private void DespawnCheckout()
        {
            baskets.OnListChanged -= OnBasketsChanged;
            cashier.OnValueChanged -= OnClientIdChanged;
            counterCustomer.OnValueChanged -= OnClientIdChanged;
        }

        // ---------------------------------------------------------------- queries (any peer)

        public int CountItems(ulong customer, BasketState state)
        {
            int count = 0;
            for (int i = 0; i < baskets.Count; i++)
            {
                if (baskets[i].customer == customer && baskets[i].state == state)
                {
                    count++;
                }
            }
            return count;
        }

        public int CountItems(ulong customer)
        {
            int count = 0;
            for (int i = 0; i < baskets.Count; i++)
            {
                if (baskets[i].customer == customer)
                {
                    count++;
                }
            }
            return count;
        }

        public long Total(ulong customer, BasketState state)
        {
            long total = 0;
            for (int i = 0; i < baskets.Count; i++)
            {
                if (baskets[i].customer == customer && baskets[i].state == state)
                {
                    total += baskets[i].price;
                }
            }
            return total;
        }

        /// <summary>True when this customer's basket lies on the counter and every item on it has been scanned.</summary>
        public bool ReadyToPay(ulong customer)
        {
            return counterCustomer.Value == customer && customer != NoClient
                   && CountItems(customer, BasketState.OnCounter) == 0 && CountItems(customer, BasketState.Scanned) > 0;
        }

        public bool CashierOnDuty => cashier.Value != NoClient;

        // ---------------------------------------------------------------- customer actions (server)

        /// <summary>Server: one item from a shelf slot into the customer's basket (reserved, price fixed now).</summary>
        public bool ServerTakeItem(ulong customer, int slot)
        {
            if (slot < 0 || slot >= slots.Count)
            {
                return false;
            }
            SlotState state = slots[slot];
            if (state.count == 0 || state.item == ItemCatalog.None)
            {
                Tell(customer, "This shelf is empty.");
                return false;
            }
            if (CountItems(customer) >= ShopRules.MaxBasketItems)
            {
                Tell(customer, "Your basket is full (" + ShopRules.MaxBasketItems + " items).");
                return false;
            }
            state.count--;
            state.reserved++;
            slots[slot] = state;
            baskets.Add(new BasketEntry { customer = customer, item = state.item, slot = (byte)slot, price = state.price, state = BasketState.InBasket });
            return true;
        }

        /// <summary>Server: the customer puts everything in their basket on the counter (one customer at a time).</summary>
        public bool ServerPlaceOnCounter(ulong customer)
        {
            if (counterCustomer.Value != NoClient && counterCustomer.Value != customer)
            {
                Tell(customer, "Someone else is at the checkout. Please wait.");
                return false;
            }
            int placed = 0;
            for (int i = 0; i < baskets.Count; i++)
            {
                BasketEntry entry = baskets[i];
                if (entry.customer == customer && entry.state == BasketState.InBasket)
                {
                    entry.state = BasketState.OnCounter;
                    baskets[i] = entry;
                    placed++;
                }
            }
            if (placed == 0)
            {
                Tell(customer, "Your basket is empty. Take items from the shelves first.");
                return false;
            }
            counterCustomer.Value = customer;
            Tell(customer, CashierOnDuty ? "Your items are on the counter. The cashier will scan them."
                : "Your items are on the counter, but no cashier is clocked in.");
            if (CashierOnDuty)
            {
                Tell(cashier.Value, "A customer is waiting at the checkout.");
            }
            return true;
        }

        /// <summary>Server: the cashier scans the next item on the counter.</summary>
        public bool ServerScan(ulong sender)
        {
            if (sender != cashier.Value)
            {
                return false;
            }
            ulong customer = counterCustomer.Value;
            for (int i = 0; i < baskets.Count; i++)
            {
                BasketEntry entry = baskets[i];
                if (entry.customer != customer || entry.state != BasketState.OnCounter)
                {
                    continue;
                }
                entry.state = BasketState.Scanned;
                baskets[i] = entry;
                Tell(sender, "Scanned " + ItemName(entry.item) + "  " + Money.Format(entry.price));
                if (CountItems(customer, BasketState.OnCounter) == 0)
                {
                    string total = Money.Format(Total(customer, BasketState.Scanned));
                    Tell(sender, "All scanned. Total " + total + ".");
                    Tell(customer, "Total " + total + ". Pay at the terminal (card or cash).");
                }
                return true;
            }
            Tell(sender, "Nothing to scan.");
            return false;
        }

        /// <summary>Client: pay for the scanned items at the terminal.</summary>
        public void RequestPay(MoneyKind kind)
        {
            PayRpc(kind);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void PayRpc(MoneyKind kind, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            if (kind != MoneyKind.Cash && kind != MoneyKind.Bank)
            {
                RpcGuard.Invalid(sender, "payment");
                return;
            }
            ShopInteractable terminal = FindTarget(ShopTargetKind.Terminal);
            if (terminal == null || !ServerChecks.CanReach(sender, terminal.Collider, MenuReach))
            {
                return;
            }
            ServerPay(sender, Wallets.PlayerAccount(sender), kind);
        }

        /// <summary>
        /// Server: the customer pays the scanned total from payerAccount (cash or card). Everything goes into the shop
        /// funds; a card payment then costs the shop 1 % (max 0,50). Stolen notes stay in the drawer and are not in the funds. Only possible while a
        /// cashier is clocked in.
        /// </summary>
        public bool ServerPay(ulong customer, string payerAccount, MoneyKind kind)
        {
            if (!CashierOnDuty)
            {
                Tell(customer, "No cashier is clocked in, so nobody can pay right now.");
                return false;
            }
            if (!ReadyToPay(customer))
            {
                Tell(customer, "Nothing to pay yet: the cashier has to scan your items first.");
                return false;
            }
            long total = Total(customer, BasketState.Scanned);
            long stolen = kind == MoneyKind.Cash ? DirtyCash.PayCashier(payerAccount, account, total, "sale")
                : Wallets.Service.TryTransfer(payerAccount, kind, account, MoneyKind.Bank, total, "sale") ? 0 : -1;
            if (stolen < 0)
            {
                Tell(customer, kind == MoneyKind.Cash ? "Not enough cash." : "Card declined: not enough money in your bank.");
                return false;
            }
            long fee = kind == MoneyKind.Bank ? Money.CardFee(total) : 0;
            if (fee > 0)
            {
                Wallets.Service.TryTransfer(account, MoneyKind.Bank, Wallets.External, MoneyKind.Bank, fee, "card fee");
            }

            for (int i = baskets.Count - 1; i >= 0; i--)
            {
                BasketEntry entry = baskets[i];
                if (entry.customer == customer && entry.state == BasketState.Scanned)
                {
                    ReleaseReservation(entry.slot, false);
                    baskets.RemoveAt(i);
                }
            }
            counterCustomer.Value = NoClient;

            string paid = Money.Format(total) + (kind == MoneyKind.Bank ? " by card" : " in cash");
            Tell(customer, "Paid " + paid + ". Thank you!");
            Tell(cashier.Value, "Sale: " + paid + (fee > 0 ? " (card fee " + Money.Format(fee) + ")" : string.Empty) + ".");
            if (stolen > 0)
            {
                Tell(cashier.Value, Money.Format(stolen) + " of that is stolen notes. They stay in the drawer: the bank does not take them. See the books at the sign of the shop.");
            }
            Sold?.Invoke(customer, total, fee);
            return true;
        }

        /// <summary>Server: raised after a successful payment (customer, total, card fee).</summary>
        public event System.Action<ulong, long, long> Sold;

        /// <summary>Server: every unpaid item of this customer goes back to its shelf slot.</summary>
        public int ServerReturnAll(ulong customer)
        {
            int returned = 0;
            for (int i = baskets.Count - 1; i >= 0; i--)
            {
                BasketEntry entry = baskets[i];
                if (entry.customer == customer)
                {
                    ReleaseReservation(entry.slot, true);
                    baskets.RemoveAt(i);
                    returned++;
                }
            }
            if (counterCustomer.Value == customer)
            {
                counterCustomer.Value = NoClient;
            }
            outsideSeconds.Remove(customer);
            return returned;
        }

        private void ReleaseReservation(byte slot, bool backOnShelf)
        {
            SlotState state = slots[slot];
            if (state.reserved > 0)
            {
                state.reserved--;
            }
            if (backOnShelf)
            {
                state.count++;
            }
            if (state.IsFree)
            {
                state = SlotState.Empty;
            }
            slots[slot] = state;
        }

        // ---------------------------------------------------------------- cashier (server)

        /// <summary>Server: the owner standing on the cashier mat clocks in; pressing again clocks out.</summary>
        public bool ServerToggleCashier(ulong sender)
        {
            if (cashier.Value == sender)
            {
                cashier.Value = NoClient;
                Tell(sender, "Clocked out.");
                return true;
            }
            if (!IsStaff(sender))
            {
                Tell(sender, "Staff only.");
                return false;
            }
            if (cashier.Value != NoClient)
            {
                Tell(sender, "Someone else is already the cashier.");
                return false;
            }
            if (!ServerChecks.IsNearFlat(sender, cashierSpot.position, CashierSpotRadius))
            {
                Tell(sender, "Stand on the cashier mat behind the counter to clock in.");
                return false;
            }
            cashier.Value = sender;
            Tell(sender, "Clocked in as cashier. Press E on the counter to scan.");
            return true;
        }

        private void ClockOut(string reason)
        {
            if (cashier.Value == NoClient)
            {
                return;
            }
            ulong previous = cashier.Value;
            cashier.Value = NoClient;
            Tell(previous, reason);
        }

        // ---------------------------------------------------------------- watching (server)

        /// <summary>Server, a few times per second: cashier still at the mat, customers still in the shop.</summary>
        private void WatchCheckout(float deltaTime)
        {
            watchTimer -= deltaTime;
            if (watchTimer > 0f)
            {
                return;
            }
            float elapsed = WatchInterval - watchTimer;
            watchTimer = WatchInterval;

            if (cashier.Value != NoClient && (!IsStaff(cashier.Value)
                || !ServerChecks.IsNearFlat(cashier.Value, cashierSpot.position, CashierLeaveRadius)))
            {
                ClockOut("You left the cashier spot: clocked out.");
            }

            customerScratch.Clear();
            for (int i = 0; i < baskets.Count; i++)
            {
                ulong customer = baskets[i].customer;
                if (!ShopRules.IsNpc(customer) && !customerScratch.Contains(customer))
                {
                    customerScratch.Add(customer);
                }
            }
            for (int i = 0; i < customerScratch.Count; i++)
            {
                WatchCustomer(customerScratch[i], elapsed);
            }
        }

        private void WatchCustomer(ulong customer, float elapsed)
        {
            NetworkObject player = PlayerRegistry.Get(customer);
            if (player == null)
            {
                ServerReturnAll(customer);
                return;
            }
            if (IsInsideShop(player.transform.position))
            {
                outsideSeconds.Remove(customer);
                return;
            }
            outsideSeconds.TryGetValue(customer, out float seconds);
            seconds += elapsed;
            if (seconds > ShopRules.AbandonSeconds)
            {
                int returned = ServerReturnAll(customer);
                Tell(customer, "You left the shop with unpaid items: " + returned + " item(s) went back to the shelves.");
                return;
            }
            if (seconds <= elapsed + 0.001f)
            {
                Tell(customer, "Unpaid items! Go back into the shop within " + (int)ShopRules.AbandonSeconds + " seconds.");
            }
            outsideSeconds[customer] = seconds;
        }

        private void CheckoutClientLeft(ulong clientId)
        {
            ServerReturnAll(clientId);
            if (cashier.Value == clientId)
            {
                cashier.Value = NoClient;
            }
        }

        private void OnBasketsChanged(NetworkListEvent<BasketEntry> change)
        {
            Bump();
        }

        private void OnClientIdChanged(ulong previous, ulong current)
        {
            Bump();
        }
    }
}
