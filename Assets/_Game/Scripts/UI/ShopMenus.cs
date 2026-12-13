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
    /// ordering a box at the delivery pallet. Menus only send requests; the server decides.
    /// While a menu is open the cursor is free and the player does not move (UiFocus).
    /// </summary>
    public class ShopMenus : MonoBehaviour
    {
        private const float ReferenceHeight = 1080f;
        private const float Width = 520f;

        private enum Menu
        {
            None,
            Order
        }

        [SerializeField] private InputActionAsset controls;

        private Menu open;
        private ShopController shop;
        private InputAction closeAction;
        private string[] orderLabels;
        private string bankLabel;
        private GUIStyle titleStyle;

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

        private void OnGUI()
        {
            if (open == Menu.None)
            {
                return;
            }
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true };
            }

            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            Rect area = new Rect((screenWidth - Width) * 0.5f, 220f, Width, 560f);

            GUILayout.BeginArea(area, GUI.skin.box);
            if (open == Menu.Order)
            {
                DrawOrder();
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

        private static PlayerWallet LocalWallet()
        {
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.LocalClient != null ? manager.LocalClient.PlayerObject : null;
            return player != null ? player.GetComponent<PlayerWallet>() : null;
        }
    }
}
