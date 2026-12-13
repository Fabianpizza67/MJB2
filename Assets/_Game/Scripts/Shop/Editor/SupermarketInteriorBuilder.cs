using CityGame.World.EditorTools;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static CityGame.Shop.EditorTools.InteriorKit;

namespace CityGame.Shop.EditorTools
{
    /// <summary>
    /// City/Build Supermarket Interior: shelves, checkout, storage room, doors, lights and signs inside the
    /// existing "Supermarket" building (run City/Build Buildings first). Deletes and recreates the root
    /// "Supermarket_Interior", which sits exactly on the building, so all numbers below are in the building's
    /// local space: x = 0 is the middle of the facade, the front wall's outside face is z = 0, +Z goes inside.
    /// </summary>
    public static partial class SupermarketInteriorBuilder
    {
        public const string RootName = "Supermarket_Interior";
        public const string SupermarketPath = "City_Buildings/North/Supermarket";

        internal const float Floor = 0.15f;
        internal const float Ceiling = 4.3f;
        internal const float MinX = -7.7f;
        internal const float MaxX = 7.7f;
        internal const float MinZ = 0.3f;
        internal const float MaxZ = 13.7f;
        internal const float PartitionZ = 10.6f;
        internal const float StaffDoorMinX = 4.6f;
        internal const float StaffDoorMaxX = 5.8f;
        internal const float StaffDoorTop = 2.35f;

        internal static readonly float[] GondolaX = { -5.2f, -1.8f, 1.6f };
        internal const float GondolaMinZ = 5.2f;
        internal const float GondolaMaxZ = 9.6f;
        internal const float GondolaHalfDepth = 0.45f;
        internal static readonly float[] BoardTops = { 0.70f, 1.40f };
        internal const float TopBoard = 2.05f;
        internal const float SectionLength = 2.2f;

        internal const float CounterX = 3.6f;
        internal const float CounterMinZ = 1.6f;
        internal const float CounterMaxZ = 4.0f;
        internal const float CounterHeight = 0.9f;
        internal static readonly Vector3 CashierSpot = new Vector3(4.75f, Floor, 2.6f);
        internal static readonly Vector3 TerminalPosition = new Vector3(3.12f, Floor, 1.75f);
        internal static readonly Vector3 CratePosition = new Vector3(-4.5f, Floor, 12.3f);
        internal static readonly Vector3 ClaimSignPosition = new Vector3(-2.0f, Floor, 1.6f);

        [MenuItem("City/Build Supermarket Interior", priority = 3)]
        public static void BuildInterior()
        {
            GameObject market = GameObject.Find(SupermarketPath);
            if (market == null)
            {
                Debug.LogError("No '" + SupermarketPath + "' in the scene. Run City/Build Buildings first.");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == RootName)
                {
                    Undo.DestroyObjectImmediate(roots[i]);
                }
            }
            LoadMaterials();

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Supermarket Interior");
            root.transform.SetPositionAndRotation(market.transform.position, market.transform.rotation);
            root.AddComponent<NetworkObject>();

            Transform staticGroup = Group(root.transform, "Static");
            BuildFloor(staticGroup);
            BuildPartition(staticGroup);
            for (int g = 0; g < GondolaX.Length; g++)
            {
                BuildGondola(staticGroup, g);
            }
            BuildCounter(staticGroup);
            BuildStorage(staticGroup);
            BuildCeiling(staticGroup);
            BuildSigns(staticGroup);
            BuildLights(root.transform);

            Transform slots = Group(root.transform, "Slots");
            BuildSlots(slots);

            ShopDoors doors = BuildDoors(root.transform, market.transform);
            HideBuildingDoorLeaves(market.transform);
            WireShop(root, doors);

            DisableShadows(root);
            CityMaterials.MarkStatic(staticGroup.gameObject);
            CityMaterials.MarkStatic(slots.gameObject);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Supermarket interior built.");
        }

        private static void BuildFloor(Transform parent)
        {
            // Light base over the whole floor plus darker tiles in a 1 m checker pattern on top.
            BoxMinMax(parent, "FloorBase", new Vector3(MinX, Floor - 0.003f, MinZ), new Vector3(MaxX, Floor + 0.005f, MaxZ), FloorLight, false);
            Transform tiles = Group(parent, "FloorTiles");
            int i = 0;
            for (float x = MinX; x < MaxX - 0.01f; x += 1f, i++)
            {
                int j = 0;
                for (float z = MinZ; z < MaxZ - 0.01f; z += 1f, j++)
                {
                    if ((i + j) % 2 == 0)
                    {
                        continue;
                    }
                    BoxMinMax(tiles, "Tile", new Vector3(x, Floor + 0.003f, z),
                        new Vector3(Mathf.Min(x + 1f, MaxX), Floor + 0.007f, Mathf.Min(z + 1f, MaxZ)), FloorDark, false);
                }
            }
            BoxMinMax(parent, "EntranceMat", new Vector3(-1.3f, Floor + 0.005f, MinZ), new Vector3(1.3f, Floor + 0.012f, 1.6f), Rubber, false);
        }

        private static void BuildPartition(Transform parent)
        {
            const float half = 0.075f;
            BoxMinMax(parent, "Partition_Left", new Vector3(MinX, Floor, PartitionZ - half), new Vector3(StaffDoorMinX, Ceiling, PartitionZ + half), Wall, true);
            BoxMinMax(parent, "Partition_Right", new Vector3(StaffDoorMaxX, Floor, PartitionZ - half), new Vector3(MaxX, Ceiling, PartitionZ + half), Wall, true);
            BoxMinMax(parent, "Partition_Top", new Vector3(StaffDoorMinX, StaffDoorTop, PartitionZ - half), new Vector3(StaffDoorMaxX, Ceiling, PartitionZ + half), Wall, true);
            BoxMinMax(parent, "StaffFrame_L", new Vector3(StaffDoorMinX - 0.06f, Floor, PartitionZ - 0.1f), new Vector3(StaffDoorMinX, StaffDoorTop, PartitionZ + 0.1f), Trim, false);
            BoxMinMax(parent, "StaffFrame_R", new Vector3(StaffDoorMaxX, Floor, PartitionZ - 0.1f), new Vector3(StaffDoorMaxX + 0.06f, StaffDoorTop, PartitionZ + 0.1f), Trim, false);
            BoxMinMax(parent, "StaffFrame_T", new Vector3(StaffDoorMinX - 0.06f, StaffDoorTop, PartitionZ - 0.1f), new Vector3(StaffDoorMaxX + 0.06f, StaffDoorTop + 0.06f, PartitionZ + 0.1f), Trim, false);
        }

        /// <summary>Double-sided shelf unit running front to back, 2 sections x 2 levels of slots per side.</summary>
        private static void BuildGondola(Transform parent, int index)
        {
            float x = GondolaX[index];
            float zc = (GondolaMinZ + GondolaMaxZ) * 0.5f;
            float length = GondolaMaxZ - GondolaMinZ;
            Transform g = Group(parent, "Gondola_" + (index + 1));

            Box(g, "Base", new Vector3(x, Floor + 0.06f, zc), new Vector3(GondolaHalfDepth * 2f, 0.12f, length), ShelfBase, false);
            Box(g, "BackPanel", new Vector3(x, (Floor + 0.12f + TopBoard) * 0.5f, zc), new Vector3(0.05f, TopBoard - Floor - 0.12f, length), ShelfMetal, false);
            for (int l = 0; l < BoardTops.Length; l++)
            {
                Box(g, "Board_" + l, new Vector3(x, BoardTops[l] - 0.02f, zc), new Vector3(GondolaHalfDepth * 2f, 0.04f, length), ShelfMetal, false);
            }
            Box(g, "TopBoard", new Vector3(x, TopBoard - 0.02f, zc), new Vector3(GondolaHalfDepth * 2f, 0.04f, length), ShelfMetal, false);
            Box(g, "EndFront", new Vector3(x, (Floor + TopBoard) * 0.5f, GondolaMinZ - 0.02f), new Vector3(GondolaHalfDepth * 2f + 0.02f, TopBoard - Floor, 0.04f), ShelfMetal, false);
            Box(g, "EndBack", new Vector3(x, (Floor + TopBoard) * 0.5f, GondolaMaxZ + 0.02f), new Vector3(GondolaHalfDepth * 2f + 0.02f, TopBoard - Floor, 0.04f), ShelfMetal, false);
            Box(g, "Divider", new Vector3(x, (Floor + 0.12f + TopBoard) * 0.5f, zc), new Vector3(GondolaHalfDepth * 2f - 0.04f, TopBoard - Floor - 0.12f, 0.03f), ShelfMetal, false);

            // One collider for the unit, inset a little so the slot targets in front of each face are hit first.
            BoxCollider blocker = g.gameObject.AddComponent<BoxCollider>();
            blocker.center = new Vector3(x, (Floor + TopBoard) * 0.5f, zc);
            blocker.size = new Vector3(0.84f, TopBoard - Floor, length + 0.08f);
        }

        private static void BuildCounter(Transform parent)
        {
            Transform c = Group(parent, "Checkout");
            float zc = (CounterMinZ + CounterMaxZ) * 0.5f;
            float length = CounterMaxZ - CounterMinZ;
            Box(c, "Body", new Vector3(CounterX, Floor + (CounterHeight - 0.04f) * 0.5f, zc), new Vector3(0.7f, CounterHeight - 0.04f, length), CounterBody, true);
            Box(c, "Top", new Vector3(CounterX, Floor + CounterHeight - 0.02f, zc), new Vector3(0.76f, 0.04f, length + 0.06f), CounterTop, false);
            Box(c, "Belt", new Vector3(CounterX - 0.05f, Floor + CounterHeight + 0.004f, zc + 0.35f), new Vector3(0.5f, 0.01f, length - 0.9f), Belt, false);
            Box(c, "Scanner", new Vector3(CounterX, Floor + CounterHeight + 0.012f, CounterMinZ + 0.45f), new Vector3(0.36f, 0.025f, 0.3f), Dark, false);
            Box(c, "RegisterStand", new Vector3(CounterX + 0.3f, Floor + CounterHeight + 0.15f, CounterMinZ + 0.75f), new Vector3(0.05f, 0.3f, 0.05f), Dark, false);
            Box(c, "Register", new Vector3(CounterX + 0.3f, Floor + CounterHeight + 0.4f, CounterMinZ + 0.75f), new Vector3(0.06f, 0.24f, 0.34f), Dark, true);
            Box(c, "RegisterScreen", new Vector3(CounterX + 0.335f, Floor + CounterHeight + 0.4f, CounterMinZ + 0.75f), new Vector3(0.01f, 0.19f, 0.29f), ScreenGlow, false);
            Box(c, "CashierMat", new Vector3(CashierSpot.x, Floor + 0.012f, CashierSpot.z), new Vector3(0.9f, 0.012f, 1.0f), Rubber, false);
            Box(c, "Stool", new Vector3(CashierSpot.x + 0.55f, Floor + 0.35f, CashierSpot.z + 0.6f), new Vector3(0.35f, 0.7f, 0.35f), Dark, true);

            // Card terminal on a post at the customer side, next to the scanner end of the counter.
            Box(c, "TerminalPost", TerminalPosition + new Vector3(0f, 0.5f, 0f), new Vector3(0.06f, 1.0f, 0.06f), Dark, false);
            Box(c, "Terminal", TerminalPosition + new Vector3(0f, 1.08f, 0f), new Vector3(0.12f, 0.18f, 0.2f), Dark, true);
            Box(c, "TerminalScreen", TerminalPosition + new Vector3(-0.065f, 1.11f, 0f), new Vector3(0.01f, 0.08f, 0.13f), ScreenGlow, false);

            Box(c, "BasketStack", new Vector3(-3.2f, Floor + 0.25f, 0.75f), new Vector3(0.5f, 0.5f, 0.35f), Red, true);
        }

        private static void BuildStorage(Transform parent)
        {
            Transform s = Group(parent, "Storage");
            Box(s, "Pallet", CratePosition + new Vector3(0f, 0.07f, 0f), new Vector3(1.2f, 0.14f, 1.0f), Wood, false);
            Box(s, "Crate_1", CratePosition + new Vector3(-0.25f, 0.36f, 0f), new Vector3(0.6f, 0.44f, 0.8f), Cardboard, false);
            Box(s, "Crate_2", CratePosition + new Vector3(0.32f, 0.33f, -0.1f), new Vector3(0.5f, 0.38f, 0.6f), Cardboard, false);
            Box(s, "Crate_3", CratePosition + new Vector3(-0.2f, 0.78f, 0.05f), new Vector3(0.45f, 0.4f, 0.55f), Cardboard, false);

            // Back-wall rack with spare boxes.
            const float rackZ = 13.25f;
            Transform rack = Group(s, "Rack");
            for (int i = 0; i < 3; i++)
            {
                float x = -1.5f + i * 2f;
                Box(rack, "Post", new Vector3(x, Floor + 1.0f, rackZ), new Vector3(0.06f, 2.0f, 0.6f), ShelfBase, false);
            }
            float[] levels = { 0.5f, 1.2f, 1.9f };
            for (int l = 0; l < levels.Length; l++)
            {
                Box(rack, "Board", new Vector3(0.5f, Floor + levels[l], rackZ), new Vector3(4.1f, 0.04f, 0.6f), ShelfMetal, false);
                for (int b = 0; b < 4; b++)
                {
                    if ((b + l) % 3 == 2)
                    {
                        continue;
                    }
                    Box(rack, "Box", new Vector3(-1.0f + b * 1.0f, Floor + levels[l] + 0.18f, rackZ), new Vector3(0.6f, 0.34f, 0.45f), Cardboard, false);
                }
            }
            BoxCollider rackBlocker = rack.gameObject.AddComponent<BoxCollider>();
            rackBlocker.center = new Vector3(0.5f, Floor + 1.0f, rackZ);
            rackBlocker.size = new Vector3(4.2f, 2.0f, 0.6f);
        }

        private static void BuildCeiling(Transform parent)
        {
            Transform c = Group(parent, "CeilingPanels");
            float[] xs = { -5.2f, -1.8f, 1.6f, 5.0f };
            float[] zs = { 2.0f, 5.4f, 8.6f };
            for (int i = 0; i < xs.Length; i++)
            {
                for (int j = 0; j < zs.Length; j++)
                {
                    Box(c, "Panel", new Vector3(xs[i], Ceiling - 0.02f, zs[j]), new Vector3(1.2f, 0.04f, 0.6f), CeilingPanel, false);
                }
            }
            Box(c, "Panel", new Vector3(-3.5f, Ceiling - 0.02f, 12.2f), new Vector3(1.2f, 0.04f, 0.6f), CeilingPanel, false);
            Box(c, "Panel", new Vector3(3.0f, Ceiling - 0.02f, 12.2f), new Vector3(1.2f, 0.04f, 0.6f), CeilingPanel, false);
        }

        private static void BuildSigns(Transform parent)
        {
            Transform s = Group(parent, "Signs");
            Color white = Color.white;
            for (int g = 0; g < GondolaX.Length; g++)
            {
                float x = GondolaX[g];
                Box(s, "Hanger", new Vector3(x, (Ceiling + 2.95f) * 0.5f, GondolaMinZ + 0.3f), new Vector3(0.02f, Ceiling - 2.95f, 0.02f), Dark, false);
                Sign(s, "AisleSign_" + (g + 1), new Vector3(x, 2.8f, GondolaMinZ + 0.3f), 0f, new Vector2(1.4f, 0.35f), "Aisle " + (g + 1), Green, white);
            }
            Sign(s, "CheckoutSign", new Vector3(CounterX, 2.7f, (CounterMinZ + CounterMaxZ) * 0.5f), 0f, new Vector2(1.6f, 0.4f), "Checkout", Green, white);
            Box(s, "CheckoutHanger", new Vector3(CounterX, (Ceiling + 2.9f) * 0.5f, (CounterMinZ + CounterMaxZ) * 0.5f), new Vector3(0.02f, Ceiling - 2.9f, 0.02f), Dark, false);
            Sign(s, "WelcomeSign", new Vector3(0f, 3.05f, MinZ + 0.05f), 180f, new Vector2(3f, 0.45f), "Welcome", Green, white);
            Sign(s, "DeliveriesSign", new Vector3(CratePosition.x, 2.4f, PartitionZ + 0.1f), 180f, new Vector2(1.6f, 0.4f), "Deliveries", Green, white);
            Sign(s, "StorageSign", new Vector3((StaffDoorMinX + StaffDoorMaxX) * 0.5f, StaffDoorTop + 0.35f, PartitionZ - 0.1f), 0f, new Vector2(1.2f, 0.3f), "Storage", Green, white);
        }

        private static void BuildLights(Transform root)
        {
            // The whole shop uses exactly two realtime lights, both shadowless point lights.
            CreatePointLight(root, "ShopLight_Front", new Vector3(-1.5f, 3.7f, 3.2f));
            CreatePointLight(root, "ShopLight_Back", new Vector3(0.5f, 3.7f, 7.6f));
        }

        private static void CreatePointLight(Transform root, string name, Vector3 position)
        {
            GameObject go = Empty(root, name, position);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 9.5f;
            light.intensity = 2.2f;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
        }

        /// <summary>Per slot: an anchor on the board (local +Z faces the aisle), a pick target, a label and its text.</summary>
        private static void BuildSlots(Transform parent)
        {
            int index = 0;
            for (int g = 0; g < GondolaX.Length; g++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int section = 0; section < 2; section++)
                    {
                        for (int level = 0; level < BoardTops.Length; level++)
                        {
                            float zc = GondolaMinZ + (section + 0.5f) * SectionLength;
                            Vector3 anchor = new Vector3(GondolaX[g] + side * 0.225f, BoardTops[level], zc);
                            BuildSlot(parent, index, anchor, side * 90f);
                            index++;
                        }
                    }
                }
            }
        }

        private static void BuildSlot(Transform parent, int index, Vector3 anchor, float yaw)
        {
            GameObject slot = Empty(parent, "Slot_" + index.ToString("00"), anchor);
            slot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Trigger(slot.transform, "Pick", new Vector3(0f, 0.22f, 0.235f), new Vector3(2.1f, 0.44f, 0.12f));

            GameObject label = Box(slot.transform, "Label", new Vector3(0f, -0.055f, 0.235f), new Vector3(0.5f, 0.07f, 0.02f), Label, false);
            BoxCollider labelTrigger = label.AddComponent<BoxCollider>();
            labelTrigger.isTrigger = true;
            labelTrigger.size = new Vector3(1.1f, 2f, 3f);
            TextMeshPro text = Text(slot.transform, "LabelText", new Vector3(0f, -0.055f, 0.247f), 180f, "-",
                new Vector2(0.48f, 0.065f), new Color(0.1f, 0.1f, 0.1f), 1f);
            text.fontStyle = FontStyles.Normal;
        }

        private static ShopDoors BuildDoors(Transform root, Transform market)
        {
            Transform dynamic = Group(root, "Doors");
            Material glass = market.GetComponent<CityGame.World.PublicBuilding>().Materials.ShopGlass;

            Transform left = SlidingLeaf(dynamic, "SlidingDoor_Left", -0.5f, glass);
            Transform right = SlidingLeaf(dynamic, "SlidingDoor_Right", 0.5f, glass);
            GameObject sensor = Empty(dynamic, "DoorSensor", new Vector3(0f, Floor, 0.15f));

            GameObject pivot = Empty(dynamic, "StaffDoor", new Vector3(StaffDoorMinX + 0.01f, Floor, PartitionZ));
            pivot.AddComponent<Rigidbody>().isKinematic = true;
            float width = StaffDoorMaxX - StaffDoorMinX - 0.02f;
            float height = StaffDoorTop - Floor - 0.02f;
            GameObject panel = Box(pivot.transform, "Panel", new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(width, height, 0.05f), DoorGrey, true);
            Box(pivot.transform, "Handle", new Vector3(width - 0.12f, 1.0f, -0.05f), new Vector3(0.14f, 0.03f, 0.04f), Dark, false);
            Box(pivot.transform, "SignPlate", new Vector3(width * 0.5f, 1.55f, -0.03f), new Vector3(0.7f, 0.2f, 0.01f), CityMaterials.GetCheap("Shop_SignRed", new Color(0.7f, 0.1f, 0.1f)), false);
            Text(pivot.transform, "SignText", new Vector3(width * 0.5f, 1.55f, -0.037f), 0f, "Staff only", new Vector2(0.62f, 0.15f), Color.white, 2f);

            ShopDoors doors = root.gameObject.AddComponent<ShopDoors>();
            StaffDoorInteractable interactable = panel.AddComponent<StaffDoorInteractable>();
            SerializedObject doorSo = new SerializedObject(interactable);
            doorSo.FindProperty("doors").objectReferenceValue = doors;
            doorSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject so = new SerializedObject(doors);
            so.FindProperty("frontLeft").objectReferenceValue = left;
            so.FindProperty("frontRight").objectReferenceValue = right;
            so.FindProperty("frontSensor").objectReferenceValue = sensor.transform;
            so.FindProperty("staffPivot").objectReferenceValue = pivot.transform;
            so.FindProperty("staffPanel").objectReferenceValue = panel.GetComponent<BoxCollider>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return doors;
        }

        /// <summary>Glass leaf of the sliding door: kinematic body (it moves) with a glass box and a trim edge.</summary>
        private static Transform SlidingLeaf(Transform parent, string name, float x, Material glass)
        {
            const float doorTop = Floor + 2.4f;
            GameObject leaf = Empty(parent, name, new Vector3(x, Floor, 0.12f));
            leaf.AddComponent<Rigidbody>().isKinematic = true;
            Box(leaf.transform, "Glass", new Vector3(0f, (doorTop - Floor) * 0.5f, 0f), new Vector3(0.98f, doorTop - Floor - 0.01f, 0.04f), glass, true);
            Box(leaf.transform, "Edge", new Vector3(0f, (doorTop - Floor) * 0.5f, -0.03f), new Vector3(0.98f, 0.06f, 0.02f), Trim, false);
            return leaf.transform;
        }

        /// <summary>The building's own glass door leaves are replaced by the sliding door.</summary>
        private static void HideBuildingDoorLeaves(Transform market)
        {
            string[] names = { "Generated/ShopDoorLeft", "Generated/ShopDoorRight" };
            for (int i = 0; i < names.Length; i++)
            {
                Transform leaf = market.Find(names[i]);
                if (leaf != null)
                {
                    leaf.gameObject.SetActive(false);
                }
            }
        }
    }
}
