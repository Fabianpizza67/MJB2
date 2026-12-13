using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using static CityGame.Shop.EditorTools.InteriorKit;

namespace CityGame.Shop.EditorTools
{
    /// <summary>Adds the shop logic to the built interior: controller, interaction targets and their references.</summary>
    public static partial class SupermarketInteriorBuilder
    {
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";

        private static void WireShop(GameObject root, ShopDoors doors)
        {
            ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(GoodsBuilder.CatalogPath);
            if (catalog == null)
            {
                catalog = GoodsBuilder.CreateGoods();
            }
            ShopController shop = root.AddComponent<ShopController>();
            List<ShopInteractable> targets = new List<ShopInteractable>();

            GameObject claim = BuildClaimSign(root.transform);
            AddTarget(targets, claim, shop, ShopTargetKind.ClaimSign, -1);

            Transform slotRoot = root.transform.Find("Slots");
            Transform[] anchors = new Transform[slotRoot.childCount];
            for (int i = 0; i < anchors.Length; i++)
            {
                anchors[i] = slotRoot.GetChild(i);
                AddTarget(targets, anchors[i].Find("Pick").gameObject, shop, ShopTargetKind.Slot, i);
            }
            for (int i = 0; i < anchors.Length; i++)
            {
                AddTarget(targets, anchors[i].Find("Label").gameObject, shop, ShopTargetKind.PriceLabel, i);
            }

            Transform checkout = root.transform.Find("Static/Checkout");
            AddTarget(targets, checkout.Find("Body").gameObject, shop, ShopTargetKind.Counter, -1);
            AddTarget(targets, checkout.Find("Terminal").gameObject, shop, ShopTargetKind.Terminal, -1);
            AddTarget(targets, checkout.Find("Register").gameObject, shop, ShopTargetKind.Register, -1);
            Transform points = Group(root.transform, "Points");
            GameObject cashierSpot = Empty(points, "CashierSpot", CashierSpot);
            GameObject belt = Empty(points, "CounterBelt", new Vector3(CounterX - 0.05f, Floor + CounterHeight + 0.01f, CounterMaxZ - 0.2f));
            GameObject bag = Empty(points, "CounterBag", new Vector3(CounterX - 0.25f, Floor + CounterHeight, CounterMinZ + 0.1f));

            GameObject crate = root.transform.Find("Static/Storage/Crate_1").gameObject;
            crate.AddComponent<BoxCollider>();
            AddTarget(targets, crate, shop, ShopTargetKind.Crate, -1);

            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            CityGame.UI.ShopMenus menus = root.AddComponent<CityGame.UI.ShopMenus>();
            SerializedObject menuSo = new SerializedObject(menus);
            menuSo.FindProperty("controls").objectReferenceValue = controls;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            ShopVisuals visuals = root.AddComponent<ShopVisuals>();
            SerializedObject visualSo = new SerializedObject(visuals);
            visualSo.FindProperty("shop").objectReferenceValue = shop;
            visualSo.FindProperty("boxMesh").objectReferenceValue = CityGame.World.BuildingKit.CubeMesh;
            visualSo.FindProperty("boxMaterial").objectReferenceValue = Cardboard;
            SerializedProperty labelList = visualSo.FindProperty("labels");
            labelList.arraySize = anchors.Length;
            for (int i = 0; i < anchors.Length; i++)
            {
                labelList.GetArrayElementAtIndex(i).objectReferenceValue = anchors[i].Find("LabelText").GetComponent<TMPro.TMP_Text>();
            }
            visualSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject so = new SerializedObject(shop);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            so.FindProperty("controls").objectReferenceValue = controls;
            so.FindProperty("doors").objectReferenceValue = doors;
            so.FindProperty("menus").objectReferenceValue = menus;
            so.FindProperty("cashierSpot").objectReferenceValue = cashierSpot.transform;
            so.FindProperty("counterBelt").objectReferenceValue = belt.transform;
            so.FindProperty("counterBag").objectReferenceValue = bag.transform;
            SerializedProperty anchorList = so.FindProperty("slotAnchors");
            anchorList.arraySize = anchors.Length;
            for (int i = 0; i < anchors.Length; i++)
            {
                anchorList.GetArrayElementAtIndex(i).objectReferenceValue = anchors[i];
            }
            SerializedProperty list = so.FindProperty("targets");
            list.arraySize = targets.Count;
            for (int i = 0; i < targets.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddTarget(List<ShopInteractable> targets, GameObject go, ShopController shop, ShopTargetKind kind, int slot)
        {
            ShopInteractable target = go.AddComponent<ShopInteractable>();
            target.Configure(shop, kind, slot, targets.Count);
            targets.Add(target);
        }

        /// <summary>Standing sign just inside the door. Returns the board, which is the interaction target.</summary>
        private static GameObject BuildClaimSign(Transform root)
        {
            Transform group = Group(root, "ClaimSign");
            group.localPosition = ClaimSignPosition;
            Box(group, "Post", new Vector3(0f, 0.6f, 0.03f), new Vector3(0.05f, 1.2f, 0.05f), Dark, false);
            GameObject board = Box(group, "Board", new Vector3(0f, 1.35f, 0f), new Vector3(0.8f, 0.5f, 0.04f), Green, true);
            Text(group, "Text", new Vector3(0f, 1.35f, -0.025f), 0f, "Claim shop\n<size=60%>test: press E</size>", new Vector2(0.7f, 0.42f), Color.white, 2f);
            return board;
        }
    }
}
