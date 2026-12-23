using CityGame.Vehicles.EditorTools;
using CityGame.World;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Bikes.EditorTools
{
    /// <summary>Makes the network prefab of a bike. Can be run again.</summary>
    public static class BikeAssetsSetup
    {
        private const string PrefabPath = "Assets/_Game/Resources/" + BikeNet.PrefabResource + ".prefab";

        [MenuItem("City/Build Bike Assets")]
        public static void Run()
        {
            GameObject root = new GameObject("Bike") { layer = CityLayers.Props };
            try
            {
                root.AddComponent<NetworkObject>().AutoObjectParentSync = false;
                // Only to aim at: a bike never stops a person or a car.
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = new Vector3(0f, 0.58f, 0f);
                box.size = new Vector3(0.5f, 1.12f, 1.75f);
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                BikeNet net = root.AddComponent<BikeNet>();
                root.AddComponent<BikeInteractable>();
                SerializedObject so = new SerializedObject(net);
                so.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Settings/Controls.inputactions");
                so.ApplyModifiedPropertiesWithoutUndo();
                VehicleAssetsSetup.Register(PrefabUtility.SaveAsPrefabAsset(root, PrefabPath));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            System.IO.File.WriteAllText("server/life.config.example.json", JsonUtility.ToJson(new CityGame.Life.LifeConfig(), true).Replace("\r\n", "\n") + "\n");
            Debug.Log("[Bikes] The prefab is ready.");
        }
    }
}
