using CityGame.Life;
using CityGame.Vehicles.EditorTools;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Boats.EditorTools
{
    /// <summary>Makes the network prefab of a boat and writes the example config. Can be run again.</summary>
    public static class BoatAssetsSetup
    {
        private const string PrefabPath = "Assets/_Game/Resources/" + BoatNet.PrefabResource + ".prefab";

        [MenuItem("City/Build Boat Assets")]
        public static void Run()
        {
            GameObject root = new GameObject("Boat");
            try
            {
                root.AddComponent<NetworkObject>().AutoObjectParentSync = false;
                root.AddComponent<BoxCollider>().size = new Vector3(1.4f, 1f, 3.6f);
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                BoatNet net = root.AddComponent<BoatNet>();
                root.AddComponent<BoatInteractable>();
                SerializedObject so = new SerializedObject(net);
                so.FindProperty("controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Game/Settings/Controls.inputactions");
                so.ApplyModifiedPropertiesWithoutUndo();
                VehicleAssetsSetup.Register(PrefabUtility.SaveAsPrefabAsset(root, PrefabPath));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            System.IO.File.WriteAllText("server/life.config.example.json", JsonUtility.ToJson(new LifeConfig(), true).Replace("\r\n", "\n") + "\n");
            Debug.Log("[Boats] The prefab is ready.");
        }
    }
}
