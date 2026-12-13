using CityGame.Core.EditorTools;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Shop.EditorTools
{
    /// <summary>Checks the generated supermarket interior: lights, doors, slots and render settings.</summary>
    public static class SelfTestsShopInterior
    {
        public static void Run()
        {
            GameObject root = GameObject.Find(SupermarketInteriorBuilder.RootName);
            SelfTests.Check(root != null, "Supermarket_Interior exists (City/Build Supermarket Interior)");
            if (root == null)
            {
                return;
            }

            SelfTests.Check(root.GetComponent<NetworkObject>() != null, "interior root is an in-scene NetworkObject");
            SelfTests.Check(root.GetComponent<ShopDoors>() != null, "interior has ShopDoors");

            Light[] lights = root.GetComponentsInChildren<Light>(true);
            bool allPointNoShadow = true;
            for (int i = 0; i < lights.Length; i++)
            {
                allPointNoShadow &= lights[i].type == LightType.Point && lights[i].shadows == LightShadows.None;
            }
            SelfTests.Check(lights.Length <= 2 && lights.Length > 0, "at most 2 realtime lights in the shop (found " + lights.Length + ")");
            SelfTests.Check(allPointNoShadow, "shop lights are shadowless point lights");

            Transform slots = root.transform.Find("Slots");
            SelfTests.Check(slots != null && slots.childCount == 24, "24 shelf slots (3 aisles x 2 sides x 2 sections x 2 levels)");

            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            bool noShadows = true;
            bool instanced = true;
            for (int i = 0; i < renderers.Length; i++)
            {
                noShadows &= renderers[i].shadowCastingMode == ShadowCastingMode.Off;
                Material material = renderers[i].sharedMaterial;
                instanced &= material == null || material.enableInstancing || material.shader.name.Contains("TextMeshPro");
            }
            SelfTests.Check(noShadows, "interior renderers cast no shadows");
            SelfTests.Check(instanced, "interior materials have GPU instancing on");

            GameObject market = GameObject.Find(SupermarketInteriorBuilder.SupermarketPath);
            Transform oldLeaf = market != null ? market.transform.Find("Generated/ShopDoorLeft") : null;
            SelfTests.Check(oldLeaf != null && !oldLeaf.gameObject.activeSelf, "building's fixed glass door leaves are replaced by the sliding door");

            Transform panel = root.transform.Find("Doors/StaffDoor/Panel");
            SelfTests.Check(panel != null && panel.GetComponent<StaffDoorInteractable>() != null && panel.GetComponent<Collider>() != null,
                "staff door has a collider and an interaction target");
        }
    }
}
