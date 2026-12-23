using CityGame.Vehicles.EditorTools;
using CityGame.World;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Transit.EditorTools
{
    /// <summary>Makes the network prefab of the bus. Can be run again.</summary>
    public static class BusAssetsSetup
    {
        private const string PrefabPath = "Assets/_Game/Resources/" + BusNet.PrefabResource + ".prefab";

        [MenuItem("City/Build Bus Assets")]
        public static void Run()
        {
            GameObject root = new GameObject("Bus") { layer = CityLayers.Props };
            try
            {
                root.AddComponent<NetworkObject>().AutoObjectParentSync = false;
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.57f, 0.1f);
                box.size = new Vector3(2.4f, 2.6f, 9f);
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                BusNet net = root.AddComponent<BusNet>();
                root.AddComponent<BusInteractable>();
                SerializedObject so = new SerializedObject(net);
                so.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Settings/Controls.inputactions");
                so.ApplyModifiedPropertiesWithoutUndo();
                VehicleAssetsSetup.Register(PrefabUtility.SaveAsPrefabAsset(root, PrefabPath));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            Debug.Log("[Transit] The prefab is ready.");
        }
    }
}
