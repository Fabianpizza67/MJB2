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

            SerializedObject so = new SerializedObject(shop);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            so.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            so.FindProperty("doors").objectReferenceValue = doors;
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
