using CityGame.Vehicles.EditorTools;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.Health.EditorTools
{
    /// <summary>City/Build Health Assets: the network prefab for dropped cash, from primitives and materials the city already has.</summary>
    public static class HealthAssetsSetup
    {
        private const string Folder = "Assets/_Game/Resources/Health";
        private const string NotesMaterial = "Assets/_Game/Materials/Awning_Green.mat";
        private const string BandMaterial = "Assets/_Game/Materials/Awning_Cream.mat";

        [MenuItem("City/Build Health Assets", priority = 41)]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Resources", "Health");
            }
            GameObject root = new GameObject("CashPickup");
            try
            {
                root.AddComponent<NetworkObject>();
                BoxCollider reach = root.AddComponent<BoxCollider>();
                reach.isTrigger = true;
                reach.center = new Vector3(0f, 0.25f, 0f);
                reach.size = new Vector3(0.9f, 0.5f, 0.9f);
                root.AddComponent<CashPickup>();
                root.AddComponent<CashPickupUse>();
                Part(root, NotesMaterial, new Vector3(0f, 0.05f, 0f), new Vector3(0.36f, 0.1f, 0.18f), 12f);
                Part(root, BandMaterial, new Vector3(0f, 0.05f, 0f), new Vector3(0.06f, 0.11f, 0.19f), 12f);
                Part(root, NotesMaterial, new Vector3(0.1f, 0.03f, 0.22f), new Vector3(0.36f, 0.06f, 0.18f), -35f);
                VehicleAssetsSetup.Register(PrefabUtility.SaveAsPrefabAsset(root, Folder + "/CashPickup.prefab"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            Debug.Log("Health assets built: Resources/Health/CashPickup.");
        }

        private static void Part(GameObject root, string material, Vector3 position, Vector3 size, float yaw)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            part.transform.localScale = size;
            part.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(material);
        }
    }
}
