using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Build Buildings: canal houses along both quays plus the supermarket, bank and police station.
    /// Fronts stand at the back edge of the house-side sidewalks (Z = +21 north, Z = -21 south) and face the road.
    /// Deletes and recreates its root object, so running it again never duplicates anything.
    /// </summary>
    public static class BuildingsBuilder
    {
        public const string RootName = "City_Buildings";
        private const float FrontLineZ = 21f;
        private const float RowStartX = -52f;
        private const float HouseDepth = 10f;
        private const float FloorHeight = 3f;

        private struct HouseSpec
        {
            public float width;
            public int floors;
            public Color brick;
            public GableType gable;
            public bool doorLeft;

            public HouseSpec(float width, int floors, Color brick, GableType gable, bool doorLeft)
            {
                this.width = width;
                this.floors = floors;
                this.brick = brick;
                this.gable = gable;
                this.doorLeft = doorLeft;
            }
        }

        private static readonly HouseSpec[] NorthHouses =
        {
            new HouseSpec(5.2f, 3, new Color(0.55f, 0.25f, 0.18f), GableType.Step, true),
            new HouseSpec(6.4f, 4, new Color(0.42f, 0.20f, 0.15f), GableType.Bell, false),
            new HouseSpec(4.8f, 3, new Color(0.60f, 0.33f, 0.22f), GableType.Neck, true),
            new HouseSpec(7.0f, 2, new Color(0.35f, 0.17f, 0.13f), GableType.Flat, false),
            new HouseSpec(5.6f, 4, new Color(0.50f, 0.28f, 0.20f), GableType.Step, false),
            new HouseSpec(6.0f, 3, new Color(0.47f, 0.22f, 0.16f), GableType.Neck, true),
        };

        private static readonly HouseSpec[] SouthHouses =
        {
            new HouseSpec(6.8f, 3, new Color(0.52f, 0.24f, 0.17f), GableType.Flat, true),
            new HouseSpec(5.0f, 4, new Color(0.40f, 0.22f, 0.17f), GableType.Step, false),
            new HouseSpec(5.8f, 2, new Color(0.62f, 0.36f, 0.25f), GableType.Bell, true),
            new HouseSpec(4.6f, 3, new Color(0.30f, 0.16f, 0.12f), GableType.Neck, false),
            new HouseSpec(6.2f, 4, new Color(0.56f, 0.30f, 0.21f), GableType.Bell, false),
            new HouseSpec(5.4f, 3, new Color(0.45f, 0.26f, 0.20f), GableType.Step, true),
        };

        [MenuItem("City/Build Buildings", priority = 1)]
        public static void BuildBuildings()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == RootName)
                {
                    Undo.DestroyObjectImmediate(roots[i]);
                }
            }

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Buildings");
            Transform north = CreateGroup(root.transform, "North");
            Transform south = CreateGroup(root.transform, "South");

            BuildRow(north, NorthHouses, true);
            BuildRow(south, SouthHouses, false);

            PublicBuilding supermarket = CreatePublic(north, "Supermarket", 14f, true);
            supermarket.Configure(16f, 14f, 1, 4.5f, new Color(0.62f, 0.60f, 0.56f),
                true, 0, 2f, "Supermarket", new Color(0.13f, 0.42f, 0.24f), Color.white);
            CityMaterials.RebuildBuilding(supermarket);

            PublicBuilding bank = CreatePublic(south, "Bank", 13f, false);
            bank.Configure(11f, 12f, 3, 3.3f, new Color(0.74f, 0.70f, 0.62f),
                false, 4, 1.6f, "Bank", new Color(0.22f, 0.24f, 0.27f), new Color(0.88f, 0.78f, 0.5f));
            CityMaterials.RebuildBuilding(bank);

            PublicBuilding police = CreatePublic(south, "Police", 23f, false);
            police.Configure(9f, 12f, 2, 3.2f, new Color(0.40f, 0.46f, 0.53f),
                false, 0, 1.6f, "Police", new Color(0.08f, 0.22f, 0.55f), Color.white);
            CityMaterials.RebuildBuilding(police);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("City buildings built.");
        }

        private static void BuildRow(Transform parent, HouseSpec[] specs, bool northSide)
        {
            float x = RowStartX;
            for (int i = 0; i < specs.Length; i++)
            {
                HouseSpec spec = specs[i];
                GameObject go = new GameObject("CanalHouse_" + (i + 1));
                go.transform.SetParent(parent, false);
                Place(go.transform, x + spec.width * 0.5f, northSide);

                CanalHouse house = go.AddComponent<CanalHouse>();
                house.Configure(spec.width, HouseDepth, spec.floors, FloorHeight, spec.brick, spec.gable, spec.doorLeft);
                CityMaterials.RebuildBuilding(house);
                x += spec.width;
            }
        }

        private static PublicBuilding CreatePublic(Transform parent, string name, float centerX, bool northSide)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Place(go.transform, centerX, northSide);
            return go.AddComponent<PublicBuilding>();
        }

        /// <summary>North fronts face south (-Z), south fronts face north (+Z).</summary>
        private static void Place(Transform building, float centerX, bool northSide)
        {
            if (northSide)
            {
                building.SetLocalPositionAndRotation(new Vector3(centerX, 0f, FrontLineZ), Quaternion.identity);
            }
            else
            {
                building.SetLocalPositionAndRotation(new Vector3(centerX, 0f, -FrontLineZ), Quaternion.Euler(0f, 180f, 0f));
            }
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
