using System.Text;
using CityGame.Economy;
using CityGame.Health;
using CityGame.Life;
using CityGame.Player;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.Shop.EditorTools
{
    /// <summary>
    /// City/Run Shop Play Test: enters Play mode, starts a host and plays the whole shop as one player
    /// through the real requests (claim, order, stock, price, take, counter, clock in, scan, pay by card and
    /// in cash, leave with a basket, sliding door), checking wallet and shelf numbers after every step.
    /// Prints "SHOP PLAYTEST PASS/FAIL" and leaves Play mode. Survives the domain reload of entering Play mode
    /// by keeping its progress in SessionState.
    /// </summary>
    [InitializeOnLoad]
    public static class ShopPlayTest
    {
        private const string RunningKey = "CityGame.ShopPlayTest.Running";
        private const string StepKey = "CityGame.ShopPlayTest.Step";
        private const string TimeKey = "CityGame.ShopPlayTest.Time";
        private const string ChecksKey = "CityGame.ShopPlayTest.Checks";
        private const string FailuresKey = "CityGame.ShopPlayTest.Failures";
        private const float StepTimeout = 30f;
        private const int MilkIndex = 1;
        private const int TestSlot = 0;

        static ShopPlayTest()
        {
            if (SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("City/Run Shop Play Test", priority = 101)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the shop play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            SessionState.SetInt(StepKey, 0);
            SessionState.SetInt(ChecksKey, 0);
            SessionState.SetString(FailuresKey, string.Empty);
            MarkTime();
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                return;
            }
            if (!EditorApplication.isPlaying)
            {
                return;
            }
            float waited = (float)(EditorApplication.timeSinceStartup - SessionState.GetFloat(TimeKey, 0f));
            try
            {
                switch (SessionState.GetInt(StepKey, 0))
                {
                    case 0:
                        if (NetworkManager.Singleton != null && waited > 1f)
                        {
                            NetworkManager.Singleton.StartHost();
                            Next();
                        }
                        break;
                    case 1:
                        if (Ready())
                        {
                            RunShopFlow();
                            Next();
                        }
                        else if (waited > StepTimeout)
                        {
                            Fail("host, player and shop spawn within " + StepTimeout + " s");
                            Finish();
                        }
                        break;
                    case 2:
                        // The customer left the shop with a basket: after 10 s the items must be back.
                        if (waited > ShopRules.AbandonSeconds + 2f)
                        {
                            CheckAbandoned();
                            Next();
                        }
                        break;
                    case 3:
                        if (waited > 0.5f)
                        {
                            Check(ShopController.Instance.Doors.FrontOpen, "sliding door is open while a player stands in front of it");
                            Finish();
                        }
                        break;
                }
            }
            catch (System.Exception e)
            {
                Fail("test threw " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Finish();
            }
        }

        private static bool Ready()
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsHost && manager.LocalClient != null && manager.LocalClient.PlayerObject != null
                   && ShopController.Instance != null && ShopController.Instance.IsSpawned
                   && LifeWorld.Current != null && LifeWorld.Current.Player(manager.LocalClientId) != null;
        }

        private static void RunShopFlow()
        {
            NetworkManager manager = NetworkManager.Singleton;
            ulong me = manager.LocalClientId;
            NetworkObject player = manager.LocalClient.PlayerObject;
            PlayerWallet wallet = player.GetComponent<PlayerWallet>();
            ShopController shop = ShopController.Instance;
            Transform root = shop.transform;
            long startCash = wallet.Cash;
            long startBank = wallet.Bank;
            Check(startCash == Wallets.StartCashCents && startBank == Wallets.StartBankCents, "player starts with 500,00 cash and 500,00 bank");

            // Claim.
            MoveTo(root.TransformPoint(new Vector3(-2f, 0.2f, 0.8f)));
            shop.FindTarget(ShopTargetKind.ClaimSign).Interact(false);
            Check(shop.OwnerId == me && shop.LocalIsOwner, "claim: first player becomes the owner");

            // Order a box of milk at the pallet.
            MoveTo(root.TransformPoint(new Vector3(-3f, 0.2f, 12f)));
            shop.RequestOrderBox(MilkIndex);
            long boxCost = ShopRules.BoxCost(shop.Catalog.Get(MilkIndex).ImportCostCents);
            Check(shop.BoxItem == MilkIndex && shop.BoxCount == ShopRules.BoxSize, "order: carrying a box of 12 milk");
            Check(wallet.Bank == startBank - boxCost, "order: owner's bank paid 12 x import cost (" + boxCost + " cents)");
            shop.RequestOrderBox(0);
            Check(shop.BoxItem == MilkIndex && wallet.Bank == startBank - boxCost, "order: a second box is refused while carrying one");

            // Stock a slot by holding E.
            ShopInteractable slot = shop.FindTarget(ShopTargetKind.Slot, TestSlot);
            MoveTo(slot.transform.position + slot.transform.forward * 0.9f + Vector3.down * 0.6f);
            for (int i = 0; i < 12; i++)
            {
                slot.Interact(i > 0);
            }
            SlotState state = shop.GetSlot(TestSlot);
            Check(state.item == MilkIndex && state.count == ShopRules.SlotCapacity, "stock: holding E fills the slot to 10");
            Check(shop.BoxCount == ShopRules.BoxSize - ShopRules.SlotCapacity, "stock: 2 items left in the box");
            Check(state.price == shop.Catalog.Get(MilkIndex).DefaultPriceCents && state.unitCost == shop.Catalog.Get(MilkIndex).ImportCostCents,
                "stock: default price and paid-per-item are set");

            // Set a price at the label.
            shop.RequestSetPrice(TestSlot, 150);
            Check(shop.GetSlot(TestSlot).price == 150, "price: owner sets 1,50");
            shop.RequestSetPrice(TestSlot, 0);
            Check(shop.GetSlot(TestSlot).price == 150, "price: 0,00 is refused");

            // Return the rest of the box (refund) so the owner can shop with empty hands.
            MoveTo(root.TransformPoint(new Vector3(-3f, 0.2f, 12f)));
            shop.FindTarget(ShopTargetKind.Crate).Interact(false);
            long refund = 2L * shop.Catalog.Get(MilkIndex).ImportCostCents;
            Check(shop.BoxItem == ItemCatalog.None && wallet.Bank == startBank - boxCost + refund, "box returned with refund of the 2 unused items");
            long bankAfterStock = wallet.Bank;

            // Take three items.
            MoveTo(slot.transform.position + slot.transform.forward * 0.9f + Vector3.down * 0.6f);
            slot.Interact(false);
            slot.Interact(false);
            slot.Interact(false);
            state = shop.GetSlot(TestSlot);
            Check(state.count == 7 && state.reserved == 3, "take: 3 items move from the shelf into the basket (reserved)");
            Check(shop.CountItems(me) == 3 && shop.Total(me, BasketState.InBasket) == 450, "take: basket has 3 items, total 4,50");

            // Counter, no cashier yet: paying is refused.
            MoveTo(root.TransformPoint(new Vector3(2.6f, 0.2f, 3.0f)));
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            Check(shop.CounterCustomer == me && shop.CountItems(me, BasketState.OnCounter) == 3, "counter: basket is on the counter");
            long fundsBefore = shop.Funds;
            shop.RequestPay(MoneyKind.Bank);
            Check(wallet.Bank == bankAfterStock && shop.Funds == fundsBefore, "pay: refused while no cashier is clocked in");

            // Clock in on the mat and scan.
            MoveTo(shop.CashierSpot.position + Vector3.up * 0.05f);
            shop.FindTarget(ShopTargetKind.Register).Interact(false);
            Check(shop.CashierId == me, "cashier: owner clocks in on the mat");
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            Check(shop.CountItems(me, BasketState.Scanned) == 1 && !shop.ReadyToPay(me), "scan: one item per press");
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            Check(shop.ReadyToPay(me), "scan: all 3 scanned, ready to pay");

            // Pay by card at the terminal.
            long fee = Money.CardFee(450);
            shop.RequestPay(MoneyKind.Bank);
            Check(wallet.Bank == bankAfterStock - 450 && wallet.Cash == startCash, "card: 4,50 left the customer's bank");
            Check(shop.Funds == fundsBefore + 450 - fee && fee == 5, "card: shop funds got 4,50 minus the 0,05 fee");
            state = shop.GetSlot(TestSlot);
            Check(state.count == 7 && state.reserved == 0 && shop.CountItems(me) == 0 && shop.CounterCustomer == ShopController.NoClient,
                "card: sold items are gone from shelf and basket, counter is free");

            // One more, paid in cash (no fee).
            long fundsBeforeCash = shop.Funds;
            MoveTo(slot.transform.position + slot.transform.forward * 0.9f + Vector3.down * 0.6f);
            slot.Interact(false);
            MoveTo(shop.CashierSpot.position + Vector3.up * 0.05f);
            shop.FindTarget(ShopTargetKind.Register).Interact(false);
            Check(shop.CashierId == ShopController.NoClient, "cashier: pressing again clocks out");
            shop.FindTarget(ShopTargetKind.Register).Interact(false);
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            shop.RequestPay(MoneyKind.Cash);
            Check(wallet.Cash == startCash - 150 && shop.Funds == fundsBeforeCash + 150, "cash: 1,50 paid in cash, no fee");
            Check(shop.GetSlot(TestSlot).count == 6 && shop.GetSlot(TestSlot).reserved == 0, "cash: shelf shows 6 left");

            StolenNotes(shop, slot, wallet, me);

            // Take two and walk out of the shop: they must come back after 10 s (checked in the next step).
            MoveTo(slot.transform.position + slot.transform.forward * 0.9f + Vector3.down * 0.6f);
            slot.Interact(false);
            slot.Interact(false);
            Check(shop.CountItems(me) == 2 && shop.GetSlot(TestSlot).count == 3, "take 2 before leaving");
            MoveTo(root.TransformPoint(new Vector3(0f, 0.2f, -8f)));
        }

        /// <summary>One more, paid with stolen notes: they stay in the drawer, and the sign of the shop shows the books.</summary>
        private static void StolenNotes(ShopController shop, ShopInteractable slot, PlayerWallet wallet, ulong me)
        {
            LifeWorld life = LifeWorld.Current;
            LifePlayer player = life.Player(me);
            Wallets.Service.TryTransfer(Wallets.PlayerAccount(me), MoneyKind.Cash, Wallets.External, MoneyKind.Cash, wallet.Cash, "test");
            LifeChange change = new LifeChange();
            Check(life.Crime.StolenCash(Wallets.External, MoneyKind.Cash, player, 1000, "test", change) && wallet.Cash == 1000, "stolen: the customer has only stolen cash");
            life.Store(change);
            long funds = shop.Funds;
            MoveTo(slot.transform.position + slot.transform.forward * 0.9f + Vector3.down * 0.6f);
            slot.Interact(false);
            MoveTo(shop.CashierSpot.position + Vector3.up * 0.05f);
            if (shop.CashierId != me)
            {
                shop.FindTarget(ShopTargetKind.Register).Interact(false);
            }
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            shop.FindTarget(ShopTargetKind.Counter).Interact(false);
            shop.RequestPay(MoneyKind.Cash);
            Check(wallet.Cash == 850 && shop.CountItems(me) == 0 && shop.GetSlot(TestSlot).count == 5, "stolen: the sale goes on");
            Check(shop.Funds == funds && life.Crime.DrawerOf(CityGame.Crime.Till.CashierShop) == 150, "stolen: the notes are in the drawer and not in the funds");
            MenuPage page = null;
            System.Action<bool, MenuPage> came = (phone, shown) => page = shown;
            LifeClient.PageCame += came;
            MoveTo(shop.transform.TransformPoint(new Vector3(-2f, 0.2f, 0.8f)));
            shop.FindTarget(ShopTargetKind.ClaimSign).Interact(false);
            LifeClient.PageCame -= came;
            Check(page != null && page.rows.Exists(r => r.act == "wash"), "stolen: the sign shows the owner the books, and the notes can be cleaned (" + (page != null ? page.title + ", " + page.rows.Count + " rows" : "no page") + ")");

            // On the ground and up again: it is still stolen.
            Check(CashPickup.Drop(Wallets.PlayerAccount(me), 850, NetworkManager.Singleton.LocalClient.PlayerObject.transform.position) && wallet.Cash == 0 && life.Crime.DirtyOf(player.owner) == 0, "stolen: dropped");
            CashPickup heap = Object.FindFirstObjectByType<CashPickup>();
            Physics.SyncTransforms();
            Check(heap != null && heap.ServerTake(me) && wallet.Cash == 850 && life.Crime.DirtyOf(player.owner) == 850, "stolen: picked up it is still stolen (" + life.Crime.DirtyOf(player.owner) + ")");
        }

        private static void CheckAbandoned()
        {
            ShopController shop = ShopController.Instance;
            ulong me = NetworkManager.Singleton.LocalClientId;
            Check(shop.CountItems(me) == 0, "leaving the shop for more than 10 s empties the basket");
            Check(shop.GetSlot(TestSlot).count == 5 && shop.GetSlot(TestSlot).reserved == 0, "the 2 items went back to their slot");
            Check(shop.CashierId == ShopController.NoClient, "the cashier was clocked out after leaving the mat");
            MoveTo(shop.transform.TransformPoint(new Vector3(0f, 0.2f, -1.5f)));
        }

        private static void MoveTo(Vector3 position)
        {
            NetworkObject player = NetworkManager.Singleton.LocalClient.PlayerObject;
            player.GetComponent<PlayerController>().ServerTeleport(position, 0f);
            Physics.SyncTransforms();
        }

        private static void Check(bool condition, string description)
        {
            SessionState.SetInt(ChecksKey, SessionState.GetInt(ChecksKey, 0) + 1);
            if (!condition)
            {
                Fail(description);
            }
        }

        private static void Fail(string description)
        {
            SessionState.SetString(FailuresKey, SessionState.GetString(FailuresKey, string.Empty) + "\n - " + description);
        }

        private static void Next()
        {
            SessionState.SetInt(StepKey, SessionState.GetInt(StepKey, 0) + 1);
            MarkTime();
        }

        private static void MarkTime()
        {
            SessionState.SetFloat(TimeKey, (float)EditorApplication.timeSinceStartup);
        }

        private static void Finish()
        {
            string failures = SessionState.GetString(FailuresKey, string.Empty);
            int checks = SessionState.GetInt(ChecksKey, 0);
            StringBuilder report = new StringBuilder();
            report.Append(failures.Length == 0 ? "SHOP PLAYTEST PASS" : "SHOP PLAYTEST FAIL").Append(" (").Append(checks).Append(" checks)").Append(failures);
            if (failures.Length == 0)
            {
                Debug.Log(report.ToString());
            }
            else
            {
                Debug.LogError(report.ToString());
            }
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }
    }
}
