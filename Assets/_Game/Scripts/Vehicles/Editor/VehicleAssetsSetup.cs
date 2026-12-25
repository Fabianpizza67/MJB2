using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// City/Vehicles/Build Vehicle Assets: the shared car materials (made in code, no textures except a small generated smoke puff),
    /// the VehicleMaterials list in Resources and the networked Vehicle prefab, registered in the network prefab list.
    /// Safe to run again: everything is updated in place.
    /// </summary>
    public static class VehicleAssetsSetup
    {
        public const string MaterialFolder = "Assets/_Game/Materials/Vehicles";
        public const string ResourceFolder = "Assets/_Game/Resources/Vehicles";
        public const string PrefabPath = ResourceFolder + "/Vehicle.prefab";
        public const string WorldPrefabPath = ResourceFolder + "/VehicleWorld.prefab";
        private const string NetworkPrefabsPath = "Assets/_Game/Settings/DefaultNetworkPrefabs.asset";
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";

        [MenuItem("City/Vehicles/Build Vehicle Assets", priority = 40)]
        public static void Build()
        {
            Directory.CreateDirectory(MaterialFolder);
            Directory.CreateDirectory(ResourceFolder);
            AssetDatabase.Refresh();

            VehicleMaterials list = AssetDatabase.LoadAssetAtPath<VehicleMaterials>(ResourceFolder + "/VehicleMaterials.asset");
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<VehicleMaterials>();
                AssetDatabase.CreateAsset(list, ResourceFolder + "/VehicleMaterials.asset");
            }
            Shader vehicle = Shader.Find("CityGame/Vehicle");
            Shader glass = Shader.Find("CityGame/VehicleGlass");
            list.body = Lit("Vehicle_Body", vehicle, Color.white, Color.black);
            list.interior = Load("Vehicle_Interior", Shader.Find("CityGame/VehicleInterior"));
            list.lampDead = Lit("Vehicle_LampDead", vehicle, new Color(0.18f, 0.18f, 0.18f), Color.black);
            list.headOn = Lit("Vehicle_HeadOn", vehicle, Color.white, new Color(2.4f, 2.3f, 2.0f));
            list.tailOn = Lit("Vehicle_TailOn", vehicle, new Color(0.5f, 0.05f, 0.05f), new Color(1.1f, 0.05f, 0.03f));
            list.brakeOn = Lit("Vehicle_BrakeOn", vehicle, new Color(0.6f, 0.05f, 0.05f), new Color(3.2f, 0.12f, 0.08f));
            list.indicatorOn = Lit("Vehicle_IndicatorOn", vehicle, new Color(0.9f, 0.5f, 0.1f), new Color(2.6f, 1.1f, 0.1f));
            list.reverseOn = Lit("Vehicle_ReverseOn", vehicle, Color.white, new Color(1.8f, 1.8f, 1.8f));
            list.beaconOn = Lit("Vehicle_BeaconOn", vehicle, new Color(0.1f, 0.2f, 0.9f), new Color(0.3f, 0.6f, 4f));
            list.glow = Load("Vehicle_Glow", Shader.Find("CityGame/VehicleGlow"));
            list.glow.enableInstancing = true;
            list.glass = Glass("Vehicle_Glass", glass, 0f);
            list.glassBroken = Glass("Vehicle_GlassBroken", glass, 1f);
            list.mirror = Mirror();
            list.smoke = Smoke();
            list.rain = Load("Vehicle_Rain", Shader.Find("CityGame/VehicleRain"));
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();

            BuildPrefab();
            BuildWorldPrefab();
            Debug.Log("Vehicle assets built: materials, Resources/Vehicles/VehicleMaterials and the Vehicle network prefab.");
        }

        private static Material Lit(string name, Shader shader, Color tint, Color emission)
        {
            Material m = Load(name, shader);
            m.SetColor("_Tint", tint);
            m.SetColor("_Emission", emission);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Glass(string name, Shader shader, float crack)
        {
            Material m = Load(name, shader);
            m.SetColor("_Tint", new Color(0.1f, 0.13f, 0.15f, 0.42f));
            m.SetFloat("_Crack", crack);
            if (crack > 0f)
            {
                m.EnableKeyword("_BROKEN");
            }
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Mirror()
        {
            Material m = Load("Vehicle_Mirror", Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", new Color(0.85f, 0.87f, 0.9f));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Smoke()
        {
            string texturePath = MaterialFolder + "/Vehicle_SmokePuff.png";
            if (!File.Exists(texturePath))
            {
                Texture2D t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                for (int y = 0; y < 32; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        float dx = (x - 15.5f) / 15.5f;
                        float dy = (y - 15.5f) / 15.5f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                    }
                }
                File.WriteAllBytes(texturePath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texturePath);
            }
            Texture2D puff = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            Material m = Load("Vehicle_Smoke", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetTexture("_BaseMap", puff);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Load(string name, Shader shader)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            return m;
        }

        private static void BuildPrefab()
        {
            GameObject root = new GameObject("Vehicle");
            try
            {
                NetworkObject no = root.AddComponent<NetworkObject>();
                no.AutoObjectParentSync = false;
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.size = new Vector3(1.8f, 1.3f, 4.5f);
                box.center = new Vector3(0f, 0.85f, 0f);
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                VehicleNet net = root.AddComponent<VehicleNet>();
                root.AddComponent<VehicleInteractable>();
                InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
                SerializedObject so = new SerializedObject(net);
                so.FindProperty("controls").objectReferenceValue = controls;
                so.ApplyModifiedPropertiesWithoutUndo();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Register(prefab);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>The one object that carries the test lot, station, garage and travel requests.</summary>
        private static void BuildWorldPrefab()
        {
            GameObject root = new GameObject("VehicleWorld");
            try
            {
                root.AddComponent<NetworkObject>();
                root.AddComponent<VehicleWorldNet>();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, WorldPrefabPath);
                Register(prefab);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        public static void Register(GameObject prefab)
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
    }
}
