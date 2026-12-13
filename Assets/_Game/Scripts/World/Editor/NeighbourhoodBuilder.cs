using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Build Base: ground, canal, quays, water, streets and bridges, built from primitives.
    /// Layout in metres: X east, Z north, 160 x 100 centred on the origin. The canal runs along X.
    /// Deletes and recreates its root object, so running it again never duplicates anything.
    /// </summary>
    public static class NeighbourhoodBuilder
    {
        public const string RootName = "City_Base";
        private const string LegacyGroundName = "Ground";
        private const string SpawnPointName = "SpawnPoint";

        private const float HalfX = 80f;
        private const float HalfZ = 50f;
        private const float CanalHalf = 5f;      // water between the quay walls: 10 m
        private const float QuayEdge = 5.6f;      // outside of the 0.6 m quay walls
        private const float CanalBottom = -2f;
        private const float WaterLevel = -0.4f;
        private const float SidewalkTop = 0.15f;
        private const float RoadTop = 0.02f;
        private const float RoadBridgeHalf = 4f;  // 8 m wide road bridge at X = 0
        private const float BikeBridgeX = 40f;
        private const float BikeBridgeHalf = 2f;  // 4 m wide arched bridge
        private const float BikeBridgeRise = 1f;
        private const int BikeBridgeSegments = 12;

        private static Material grass;
        private static Material asphalt;
        private static Material bikeLane;
        private static Material sidewalk;
        private static Material quayStone;
        private static Material canalBed;
        private static Material water;
        private static Material railing;

        [MenuItem("City/Build Base", priority = 0)]
        public static void BuildBase()
        {
            Scene scene = SceneManager.GetActiveScene();
            RemoveRootObjects(scene, RootName);
            RemoveRootObjects(scene, LegacyGroundName);
            LoadMaterials();

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Base");

            BuildGround(Group(root, "Ground"));
            BuildCanal(Group(root, "Canal"));
            Transform streets = Group(root, "Streets");
            BuildStreet(streets, 1f);
            BuildStreet(streets, -1f);
            BuildRoadBridge(Group(root, "RoadBridge"));
            BuildBikeBridge(Group(root, "BikeBridge"));

            CityMaterials.MarkStatic(root);
            MoveSpawnPoint(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("City base built.");
        }

        private static void LoadMaterials()
        {
            grass = CityMaterials.Get("Ground_GreyGreen", new Color(0.33f, 0.38f, 0.30f), 0.05f);
            asphalt = CityMaterials.Get("Asphalt", new Color(0.30f, 0.30f, 0.31f), 0.15f);
            bikeLane = CityMaterials.Get("BikeLane_Red", new Color(0.55f, 0.19f, 0.16f), 0.15f);
            sidewalk = CityMaterials.Get("Sidewalk_LightGrey", new Color(0.68f, 0.67f, 0.64f), 0.1f);
            quayStone = CityMaterials.Get("Stone_Quay", new Color(0.45f, 0.43f, 0.40f), 0.1f);
            canalBed = CityMaterials.Get("CanalBed", new Color(0.14f, 0.15f, 0.13f), 0f);
            water = CityMaterials.GetCheap("Water_Canal", new Color(0.06f, 0.16f, 0.16f));
            railing = CityMaterials.Get("Railing_Metal", new Color(0.12f, 0.15f, 0.13f), 0.4f);
        }

        private static void BuildGround(Transform parent)
        {
            Block(parent, "GroundNorth", -HalfX, HalfX, -0.5f, 0f, QuayEdge, HalfZ, grass);
            Block(parent, "GroundSouth", -HalfX, HalfX, -0.5f, 0f, -HalfZ, -QuayEdge, grass);
        }

        private static void BuildCanal(Transform parent)
        {
            Block(parent, "CanalBed", -HalfX, HalfX, CanalBottom - 0.3f, CanalBottom, -CanalHalf, CanalHalf, canalBed);

            for (int side = -1; side <= 1; side += 2)
            {
                float z0 = side > 0 ? CanalHalf : -QuayEdge;
                float z1 = side > 0 ? QuayEdge : -CanalHalf;
                string label = side > 0 ? "North" : "South";
                Block(parent, "QuayWall" + label + "_W", -HalfX, -RoadBridgeHalf, CanalBottom, SidewalkTop, z0, z1, quayStone);
                Block(parent, "QuayWall" + label + "_E", RoadBridgeHalf, HalfX, CanalBottom, SidewalkTop, z0, z1, quayStone);
                Block(parent, "QuayWall" + label + "_UnderBridge", -RoadBridgeHalf, RoadBridgeHalf, CanalBottom, 0f, z0, z1, quayStone);
            }
            Block(parent, "CanalEndWest", -HalfX, -HalfX + 0.4f, CanalBottom, SidewalkTop, -CanalHalf, CanalHalf, quayStone);
            Block(parent, "CanalEndEast", HalfX - 0.4f, HalfX, CanalBottom, SidewalkTop, -CanalHalf, CanalHalf, quayStone);

            // Stone steps against the quay walls so anyone who falls in can climb out.
            BuildQuaySteps(parent, "QuayStepsNorth", -62f, CanalHalf - 1f, CanalHalf);
            BuildQuaySteps(parent, "QuayStepsSouth", 58f, -CanalHalf, -CanalHalf + 1f);

            GameObject waterPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterPlane.name = "Water";
            waterPlane.transform.SetParent(parent, false);
            waterPlane.transform.localPosition = new Vector3(0f, WaterLevel, 0f);
            waterPlane.transform.localScale = new Vector3(HalfX * 2f / 10f, 1f, CanalHalf * 2f / 10f);
            Object.DestroyImmediate(waterPlane.GetComponent<MeshCollider>());
            MeshRenderer waterRenderer = waterPlane.GetComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = water;
            waterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            waterRenderer.receiveShadows = false;
            BoxCollider trigger = waterPlane.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            float depthBelow = WaterLevel - CanalBottom;
            trigger.center = new Vector3(0f, -depthBelow * 0.5f, 0f);
            trigger.size = new Vector3(10f, depthBelow, 10f);
        }

        private static void BuildQuaySteps(Transform parent, string name, float xStart, float z0, float z1)
        {
            const int steps = 8;
            const float run = 0.45f;
            float rise = (SidewalkTop - CanalBottom) / steps;
            Transform group = Group(parent.gameObject, name);
            for (int i = 0; i < steps; i++)
            {
                float x = xStart + i * run;
                Block(group, "Step_" + i, x, x + run, CanalBottom, CanalBottom + (i + 1) * rise, z0, z1, quayStone);
            }
        }

        /// <summary>One side of the canal. <paramref name="side"/> is +1 for north, -1 for south.</summary>
        private static void BuildStreet(Transform parent, float side)
        {
            string label = side > 0 ? "North" : "South";
            Transform group = Group(parent.gameObject, label);

            StreetBand(group, "QuaySidewalk_W", -HalfX, -RoadBridgeHalf, SidewalkTop, side, QuayEdge, 8f, sidewalk);
            StreetBand(group, "QuaySidewalk_E", RoadBridgeHalf, HalfX, SidewalkTop, side, QuayEdge, 8f, sidewalk);
            StreetBand(group, "CrossingRoad", -RoadBridgeHalf, RoadBridgeHalf, RoadTop, side, QuayEdge, 8f, asphalt);
            StreetBand(group, "BikeLaneCanalSide", -HalfX, HalfX, RoadTop, side, 8f, 10f, bikeLane);
            StreetBand(group, "Road", -HalfX, HalfX, RoadTop, side, 10f, 16f, asphalt);
            StreetBand(group, "BikeLaneHouseSide", -HalfX, HalfX, RoadTop, side, 16f, 18f, bikeLane);
            StreetBand(group, "HouseSidewalk", -HalfX, HalfX, SidewalkTop, side, 18f, 21f, sidewalk);
        }

        private static void StreetBand(Transform parent, string name, float x0, float x1, float top, float side, float near, float far, Material material)
        {
            float z0 = Mathf.Min(side * near, side * far);
            float z1 = Mathf.Max(side * near, side * far);
            Block(parent, name, x0, x1, 0f, top, z0, z1, material);
        }

        private static void BuildRoadBridge(Transform parent)
        {
            const float kerb = 0.5f;
            Block(parent, "Deck", -RoadBridgeHalf, RoadBridgeHalf, -0.5f, 0f, -QuayEdge, QuayEdge, quayStone);
            Block(parent, "Carriageway", -RoadBridgeHalf + kerb, RoadBridgeHalf - kerb, 0f, RoadTop, -QuayEdge, QuayEdge, asphalt);
            Block(parent, "KerbWest", -RoadBridgeHalf, -RoadBridgeHalf + kerb, 0f, SidewalkTop, -QuayEdge, QuayEdge, sidewalk);
            Block(parent, "KerbEast", RoadBridgeHalf - kerb, RoadBridgeHalf, 0f, SidewalkTop, -QuayEdge, QuayEdge, sidewalk);

            float railX = RoadBridgeHalf - 0.25f;
            StraightRailing(parent, "RailingWest", -railX, -QuayEdge, QuayEdge, SidewalkTop);
            StraightRailing(parent, "RailingEast", railX, -QuayEdge, QuayEdge, SidewalkTop);
        }

        private static void StraightRailing(Transform parent, string name, float x, float z0, float z1, float baseY)
        {
            Transform group = Group(parent.gameObject, name);
            float length = z1 - z0;
            int spans = Mathf.CeilToInt(length / 1.5f);
            for (int i = 0; i <= spans; i++)
            {
                float z = z0 + length * i / spans;
                BuildingKit.Box(group, "Post", new Vector3(x, baseY + 0.5f, z), new Vector3(0.08f, 1f, 0.08f), railing, false);
            }
            float zMid = (z0 + z1) * 0.5f;
            BuildingKit.Box(group, "TopRail", new Vector3(x, baseY + 1f, zMid), new Vector3(0.07f, 0.07f, length), railing, false);
            BuildingKit.Box(group, "MidRail", new Vector3(x, baseY + 0.5f, zMid), new Vector3(0.04f, 0.04f, length), railing, false);
            BuildingKit.Blocker(group, "Blocker", new Vector3(x, baseY + 0.55f, zMid), new Vector3(0.12f, 1.1f, length), Quaternion.identity);
        }

        private static float ArchHeight(float z)
        {
            float t = z / QuayEdge;
            return SidewalkTop + BikeBridgeRise * (1f - t * t);
        }

        private static void BuildBikeBridge(Transform parent)
        {
            const float deckThickness = 0.3f;
            float segment = 2f * QuayEdge / BikeBridgeSegments;
            float railOffset = BikeBridgeHalf - 0.1f;

            for (int i = 0; i < BikeBridgeSegments; i++)
            {
                float za = -QuayEdge + i * segment;
                float zb = za + segment;
                float ya = ArchHeight(za);
                float yb = ArchHeight(zb);
                float length = Mathf.Sqrt(segment * segment + (yb - ya) * (yb - ya));
                Quaternion tilt = Quaternion.Euler(-Mathf.Atan2(yb - ya, segment) * Mathf.Rad2Deg, 0f, 0f);
                Vector3 mid = new Vector3(BikeBridgeX, (ya + yb) * 0.5f, (za + zb) * 0.5f);

                BuildingKit.Box(parent, "Deck_" + i, mid + tilt * Vector3.down * (deckThickness * 0.5f),
                    new Vector3(BikeBridgeHalf * 2f, deckThickness, length + 0.04f), tilt, bikeLane, true);

                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 railMid = mid + new Vector3(s * railOffset, 0f, 0f);
                    BuildingKit.Box(parent, "TopRail", railMid + Vector3.up, new Vector3(0.07f, 0.07f, length + 0.02f), tilt, railing, false);
                    BuildingKit.Box(parent, "MidRail", railMid + Vector3.up * 0.5f, new Vector3(0.04f, 0.04f, length + 0.02f), tilt, railing, false);
                    BuildingKit.Blocker(parent, "RailBlocker", railMid + Vector3.up * 0.55f, new Vector3(0.12f, 1.1f, length + 0.02f), tilt);
                    BuildingKit.Box(parent, "Post", new Vector3(BikeBridgeX + s * railOffset, ya + 0.5f, za),
                        new Vector3(0.08f, 1f, 0.08f), railing, false);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                BuildingKit.Box(parent, "Post", new Vector3(BikeBridgeX + s * railOffset, ArchHeight(QuayEdge) + 0.5f, QuayEdge),
                    new Vector3(0.08f, 1f, 0.08f), railing, false);
            }
        }

        private static void MoveSpawnPoint(Scene scene)
        {
            GameObject spawn = FindRootObject(scene, SpawnPointName);
            if (spawn == null)
            {
                spawn = new GameObject(SpawnPointName);
                Undo.RegisterCreatedObjectUndo(spawn, "Create SpawnPoint");
            }
            else
            {
                Undo.RecordObject(spawn.transform, "Move SpawnPoint");
            }
            // North quay sidewalk just west of the road bridge, facing east towards it.
            spawn.transform.SetPositionAndRotation(new Vector3(-7f, 1f, 7f), Quaternion.Euler(0f, 90f, 0f));
        }

        private static void Block(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material material)
        {
            BuildingKit.Box(parent, name,
                new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, y1 - y0, z1 - z0), material, true);
        }

        private static Transform Group(GameObject parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go.transform;
        }

        private static GameObject FindRootObject(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name)
                {
                    return roots[i];
                }
            }
            return null;
        }

        private static void RemoveRootObjects(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name)
                {
                    Undo.DestroyObjectImmediate(roots[i]);
                }
            }
        }
    }
}
