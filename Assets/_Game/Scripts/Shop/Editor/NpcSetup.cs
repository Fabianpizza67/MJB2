using CityGame.World.EditorTools;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CityGame.Shop.EditorTools
{
    /// <summary>
    /// City/Setup NPC Customer creates the NPC prefab and registers it as a network prefab.
    /// City/Bake NavMesh sets the walking agent size and bakes one NavMesh for the streets and the shop.
    /// </summary>
    public static class NpcSetup
    {
        public const string PrefabPath = "Assets/_Game/Prefabs/NpcCustomer.prefab";
        public const string NavMeshRootName = "NavMesh";
        public const string NavMeshDataPath = "Assets/_Game/Scenes/Neighbourhood_NavMesh.asset";
        private const string NetworkPrefabsPath = "Assets/_Game/Settings/DefaultNetworkPrefabs.asset";

        public const float AgentRadius = 0.3f;
        public const float AgentHeight = 1.8f;
        public const float AgentClimb = 0.3f;

        [MenuItem("City/Setup NPC Customer", priority = 23)]
        public static GameObject SetupPrefab()
        {
            GameObject root = new GameObject("NpcCustomer");
            try
            {
                root.AddComponent<NetworkObject>();
                NetworkTransform networkTransform = root.AddComponent<NetworkTransform>();
                networkTransform.SyncRotAngleX = false;
                networkTransform.SyncRotAngleZ = false;
                networkTransform.SyncScaleX = false;
                networkTransform.SyncScaleY = false;
                networkTransform.SyncScaleZ = false;

                NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
                agent.radius = AgentRadius;
                agent.height = AgentHeight;
                agent.speed = 1.4f;
                agent.angularSpeed = 360f;
                agent.acceleration = 8f;
                agent.stoppingDistance = 0.1f;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

                CapsuleCollider body = root.AddComponent<CapsuleCollider>();
                body.radius = AgentRadius;
                body.height = AgentHeight;
                body.center = new Vector3(0f, AgentHeight * 0.5f, 0f);
                root.AddComponent<Rigidbody>().isKinematic = true;
                root.AddComponent<NpcCustomer>();

                Transform visuals = new GameObject("Visuals").transform;
                visuals.SetParent(root.transform, false);
                Visual(visuals, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.75f, 0.45f),
                    CityMaterials.Get("Npc_Coat", new Color(0.50f, 0.30f, 0.20f), 0.2f));
                Visual(visuals, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.62f, 0f), new Vector3(0.26f, 0.3f, 0.26f),
                    CityMaterials.Get("Npc_Skin", new Color(0.82f, 0.64f, 0.52f), 0.3f));
                Visual(visuals, PrimitiveType.Cube, "Bag", new Vector3(0.32f, 0.85f, 0.05f), new Vector3(0.08f, 0.3f, 0.32f),
                    CityMaterials.Get("Npc_Bag", new Color(0.15f, 0.35f, 0.25f), 0.2f));

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                RegisterNetworkPrefab(prefab);
                Debug.Log("NPC customer prefab saved and registered.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void Visual(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void RegisterNetworkPrefab(GameObject prefab)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list == null)
            {
                Debug.LogError("No network prefab list at " + NetworkPrefabsPath);
                return;
            }
            if (!list.Contains(prefab))
            {
                list.Add(new NetworkPrefab { Prefab = prefab });
            }
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("City/Bake NavMesh", priority = 24)]
        public static void Bake()
        {
            ConfigureAgent();

            Scene scene = SceneManager.GetActiveScene();
            NavMeshSurface surface = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == NavMeshRootName)
                {
                    surface = root.GetComponent<NavMeshSurface>();
                }
            }
            if (surface == null)
            {
                GameObject go = new GameObject(NavMeshRootName);
                surface = go.AddComponent<NavMeshSurface>();
            }
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;

            // The map expansion is an unsaved editor preview: make sure it exists, or the bake would miss it.
            foreach (CityGame.World.Expansion.CityExpansion expansion in
                     Object.FindObjectsByType<CityGame.World.Expansion.CityExpansion>(FindObjectsSortMode.None))
            {
                if (expansion.Generated == null)
                {
                    expansion.Build(true);
                }
            }
            Physics.SyncTransforms();

            surface.navMeshData = null;
            surface.BuildNavMesh();
            NavMeshData data = surface.navMeshData;
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshDataPath) != null)
            {
                AssetDatabase.DeleteAsset(NavMeshDataPath);
            }
            AssetDatabase.CreateAsset(data, NavMeshDataPath);
            surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshDataPath);
            surface.RemoveData();
            surface.AddData();

            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("NavMesh baked.");
        }

        /// <summary>The default (Humanoid) agent is sized like a person, so aisles and the door work.</summary>
        private static void ConfigureAgent()
        {
            Object settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0];
            SerializedObject so = new SerializedObject(settings);
            SerializedProperty agent = so.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = AgentRadius;
            agent.FindPropertyRelative("agentHeight").floatValue = AgentHeight;
            agent.FindPropertyRelative("agentClimb").floatValue = AgentClimb;
            agent.FindPropertyRelative("agentSlope").floatValue = 40f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
