using CityGame.World;
using CityGame.World.EditorTools;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Shop.EditorTools
{
    /// <summary>Shared materials and small primitive helpers for the supermarket interior builder.</summary>
    internal static class InteriorKit
    {
        public static Material FloorLight;
        public static Material FloorDark;
        public static Material Wall;
        public static Material ShelfMetal;
        public static Material ShelfBase;
        public static Material Label;
        public static Material CounterBody;
        public static Material CounterTop;
        public static Material Belt;
        public static Material Dark;
        public static Material ScreenGlow;
        public static Material Rubber;
        public static Material Wood;
        public static Material Cardboard;
        public static Material Green;
        public static Material Red;
        public static Material DoorGrey;
        public static Material CeilingPanel;
        public static Material Trim;

        public static void LoadMaterials()
        {
            FloorLight = CityMaterials.Get("Shop_FloorLight", new Color(0.80f, 0.79f, 0.76f), 0.35f);
            FloorDark = CityMaterials.Get("Shop_FloorDark", new Color(0.60f, 0.60f, 0.58f), 0.35f);
            Wall = CityMaterials.GetCheap("Shop_Wall", new Color(0.88f, 0.87f, 0.84f));
            ShelfMetal = CityMaterials.Get("Shop_ShelfMetal", new Color(0.80f, 0.81f, 0.83f), 0.4f);
            ShelfBase = CityMaterials.GetCheap("Shop_ShelfBase", new Color(0.24f, 0.25f, 0.27f));
            Label = CityMaterials.GetCheap("Shop_Label", new Color(0.97f, 0.94f, 0.70f));
            CounterBody = CityMaterials.GetCheap("Shop_CounterBody", new Color(0.13f, 0.42f, 0.24f));
            CounterTop = CityMaterials.Get("Shop_CounterTop", new Color(0.86f, 0.86f, 0.84f), 0.3f);
            Belt = CityMaterials.GetCheap("Shop_Belt", new Color(0.06f, 0.06f, 0.06f));
            Dark = CityMaterials.Get("Shop_Dark", new Color(0.09f, 0.09f, 0.10f), 0.4f);
            ScreenGlow = CityMaterials.Get("Shop_Screen", new Color(0.16f, 0.42f, 0.32f), 0.8f);
            Rubber = CityMaterials.GetCheap("Shop_Rubber", new Color(0.16f, 0.16f, 0.17f));
            Wood = CityMaterials.GetCheap("Shop_PalletWood", new Color(0.56f, 0.43f, 0.28f));
            Cardboard = CityMaterials.GetCheap("Shop_Cardboard", new Color(0.63f, 0.49f, 0.32f));
            Green = CityMaterials.GetCheap("Shop_SignGreen", new Color(0.13f, 0.42f, 0.24f));
            Red = CityMaterials.GetCheap("Shop_BasketRed", new Color(0.72f, 0.12f, 0.12f));
            DoorGrey = CityMaterials.Get("Shop_DoorGrey", new Color(0.55f, 0.57f, 0.58f), 0.25f);
            Trim = CityMaterials.Trim;

            // Ceiling panels glow all the time (they are the shop's main light source).
            CeilingPanel = CityMaterials.GetEmissive("Shop_CeilingPanel", new Color(0.95f, 0.95f, 0.93f));
            CeilingPanel.SetColor("_EmissionColor", new Color(1.3f, 1.3f, 1.25f));
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collider)
        {
            return BuildingKit.Box(parent, name, center, size, material, collider);
        }

        /// <summary>Box between two corners (min, max) in the parent's space.</summary>
        public static GameObject BoxMinMax(Transform parent, string name, Vector3 min, Vector3 max, Material material, bool collider)
        {
            return BuildingKit.Box(parent, name, (min + max) * 0.5f, max - min, material, collider);
        }

        /// <summary>Invisible trigger box (used for interaction targets).</summary>
        public static GameObject Trigger(Transform parent, string name, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            return go;
        }

        public static GameObject Empty(Transform parent, string name, Vector3 position)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go;
        }

        /// <summary>World-space TextMeshPro. With yaw 0 the text is read from -Z (facing the shop entrance).</summary>
        public static TextMeshPro Text(Transform parent, string name, Vector3 position, float yaw, string content,
            Vector2 size, Color color, float maxFontSize)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            TextMeshPro text = go.AddComponent<TextMeshPro>();
            text.text = content;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.1f;
            text.fontSizeMax = maxFontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = size;
            MeshRenderer renderer = text.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return text;
        }

        /// <summary>A board with text on its front (-Z side, or rotated by yaw).</summary>
        public static TextMeshPro Sign(Transform parent, string name, Vector3 center, float yaw, Vector2 size, string content,
            Material board, Color textColor)
        {
            GameObject pivot = Empty(parent, name, center);
            pivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box(pivot.transform, "Board", Vector3.zero, new Vector3(size.x, size.y, 0.04f), board, false);
            return Text(pivot.transform, "Text", new Vector3(0f, 0f, -0.025f), 0f, content,
                new Vector2(size.x - 0.1f, size.y - 0.06f), textColor, 3f);
        }

        public static Transform Group(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>Interior props sit under a roof: they never need to cast sun shadows.</summary>
        public static void DisableShadows(GameObject root)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
