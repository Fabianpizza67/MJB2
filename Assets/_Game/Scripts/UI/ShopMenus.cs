using CityGame.Core;
using CityGame.Economy;
using CityGame.Shop;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// The shop's small menus (temporary IMGUI, centred so they work on any aspect ratio):
    /// ordering a box at the delivery pallet, setting a slot's price and paying at the terminal. Menus only send requests; the server decides.
    /// While a menu is open the cursor is free and the player does not move (UiFocus).
    /// </summary>
    public class ShopMenus : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const float Tall = 580f;
        private const float Width = 520f;

        private enum Menu
        {
            None,
            Order,
            Price,
            Pay
        }

        private static readonly long[] PriceSteps = { -100, -10, -1, 1, 10, 100 };
        private static readonly string[] PriceStepLabels = { "-1,00", "-0,10", "-0,01", "+0,01", "+0,10", "+1,00" };

        [SerializeField] private InputActionAsset controls;

        private Menu open;
        private ShopController shop;
        private InputAction closeAction;
        private string[] orderLabels;
        private string bankLabel;
        private int themeVersion;
        private GUIStyle titleStyle;

        private int priceSlot;
        private long pendingCents;
        private string typedPrice;
        private int priceVersion = -1;
        private string priceTitle;
        private string pricePaid;
        private string priceNow;
        private string pendingText;
        private int unitCost;

        public bool IsOpen => open != Menu.None;

        private void Awake()
        {
            if (controls != null)
            {
                closeAction = controls.FindAction("System/ReleaseCursor", false);
            }
        }

        private void OnDisable()
        {
            Close();
        }

        public void OpenOrder(ShopController shopController)
        {
            shop = shopController;
            ItemCatalog catalog = shop.Catalog;
            orderLabels = new string[catalog.Count];
            for (int i = 0; i < catalog.Count; i++)
            {
                ItemDefinition item = catalog.Get(i);
                orderLabels[i] = item.DisplayName + "   " + ShopRules.BoxSize + " x " + Money.Format(item.ImportCostCents)
                                 + " = " + Money.Format(ShopRules.BoxCost(item.ImportCostCents));
            }
            PlayerWallet wallet = LocalWallet();
            bankLabel = wallet != null ? "Your bank: " + Money.Format(wallet.Bank) : string.Empty;
            Show(Menu.Order);
        }

        public void OpenPrice(ShopController shopController, int slot)
        {
            shop = shopController;
            priceSlot = slot;
            priceVersion = -1;
            SetPending(shop.GetSlot(slot).price);
            Show(Menu.Price);
        }

        private string payTitle;
        private string payBalances;

        public void OpenPay(ShopController shopController, long totalCents)
        {
            shop = shopController;
            payTitle = "Pay " + Money.Format(totalCents);
            PlayerWallet wallet = LocalWallet();
            payBalances = wallet != null ? "Cash " + Money.Format(wallet.Cash) + "     Bank " + Money.Format(wallet.Bank) : string.Empty;
            Show(Menu.Pay);
        }

        public void Close()
        {
            if (open == Menu.None)
            {
                return;
            }
            open = Menu.None;
            UiFocus.Close();
        }

        private void Show(Menu menu)
        {
            if (open == Menu.None)
            {
                UiFocus.Open();
                closeAction?.Enable();
            }
            open = menu;
        }

        private void Update()
        {
            if (open == Menu.None)
            {
                return;
            }
            if (shop == null || !shop.IsSpawned || (closeAction != null && closeAction.WasPressedThisFrame()))
            {
                Close();
            }
        }

        /// <summary>Unity's automatic layout costs memory every frame, also while nothing is drawn: only on while this is open.</summary>
        private void LateUpdate()
        {
            useGUILayout = open != Menu.None;
        }

        private void OnGUI()
        {
            if (open == Menu.None || !useGUILayout)
            {
                return;
            }
            UiTheme.Begin();
            if (titleStyle == null || themeVersion != UiTheme.Version)
            {
                themeVersion = UiTheme.Version;
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true };
            }

            float scale = UiTheme.Scale(Width, Tall);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            Rect area = new Rect((screenWidth - Width) * 0.5f, (Screen.height / scale - Tall) * 0.5f, Width, Tall);

            GUILayout.BeginArea(area, "Shop", GUI.skin.window);
            if (open == Menu.Order)
            {
                DrawOrder();
            }
            else if (open == Menu.Price)
            {
                DrawPrice();
            }
            else if (open == Menu.Pay)
            {
                DrawPay();
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (Esc)", GUILayout.Height(32f)))
            {
                Close();
            }
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void DrawOrder()
        {
            GUILayout.Label("Order a box (paid from your bank)", titleStyle);
            GUILayout.Label(bankLabel);
            GUILayout.Space(8f);
            for (int i = 0; i < orderLabels.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(orderLabels[i], GUILayout.Width(380f));
                if (GUILayout.Button("Order", GUILayout.Height(28f)))
                {
                    shop.RequestOrderBox(i);
                    Close();
                }
                GUILayout.EndHorizontal();
            }
        }

        private void DrawPrice()
        {
            if (priceVersion != shop.Version)
            {
                SlotState state = shop.GetSlot(priceSlot);
                if (state.item == ItemCatalog.None)
                {
                    Close();
                    return;
                }
                priceVersion = shop.Version;
                unitCost = state.unitCost;
                priceTitle = "Price of " + shop.ItemName(state.item);
                pricePaid = "You paid per item:  " + Money.Format(state.unitCost);
                priceNow = "Selling price now:  " + Money.Format(state.price);
                SetPending(pendingCents);
            }

            GUILayout.Label(priceTitle, titleStyle);
            GUILayout.Label(pricePaid);
            GUILayout.Label(priceNow);
            GUILayout.Space(10f);
            GUILayout.Label(pendingText);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < PriceSteps.Length; i++)
            {
                if (GUILayout.Button(PriceStepLabels[i], GUILayout.Height(30f)))
                {
                    SetPending(pendingCents + PriceSteps[i]);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Type a price (euro):", GUILayout.Width(170f));
            string typed = GUILayout.TextField(TextPaste.Field("shop_price", typedPrice, 10), 10, GUILayout.Width(120f));
            if (typed != typedPrice)
            {
                typedPrice = typed;
                if (Money.TryParseEuros(typed, out long cents) && ShopRules.IsValidPrice(cents))
                {
                    pendingCents = cents;
                    pendingText = PendingText(cents);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            if (GUILayout.Button("Set price", GUILayout.Height(34f)))
            {
                shop.RequestSetPrice(priceSlot, pendingCents);
                Close();
            }
        }

        private void DrawPay()
        {
            GUILayout.Label(payTitle, titleStyle);
            GUILayout.Label(payBalances);
            GUILayout.Space(10f);
            if (GUILayout.Button("Pay by card (from your bank)", GUILayout.Height(40f)))
            {
                shop.RequestPay(MoneyKind.Bank);
                Close();
            }
            if (GUILayout.Button("Pay in cash", GUILayout.Height(40f)))
            {
                shop.RequestPay(MoneyKind.Cash);
                Close();
            }
        }

        private void SetPending(long cents)
        {
            pendingCents = cents < ShopRules.MinPriceCents ? ShopRules.MinPriceCents
                : cents > ShopRules.MaxPriceCents ? ShopRules.MaxPriceCents : cents;
            typedPrice = (pendingCents / 100) + "," + (pendingCents % 100).ToString("00");
            pendingText = PendingText(pendingCents);
        }

        private string PendingText(long cents)
        {
            return "New price:  " + Money.Format(cents) + "     margin per item:  " + Money.Format(cents - unitCost);
        }

        private static PlayerWallet LocalWallet()
        {
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.LocalClient != null ? manager.LocalClient.PlayerObject : null;
            return player != null ? player.GetComponent<PlayerWallet>() : null;
        }
    }
}
