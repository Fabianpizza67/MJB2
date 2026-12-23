using System.Collections.Generic;
using CityGame.Boats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// No prefab or scene of the project has a component without its script. Such a component does nothing in a build and says so only in the log,
    /// as the boats of build 10 did: nobody could get on board.
    /// </summary>
    public static class SelfTestsScripts
    {
        private static readonly string[] Folders = { "Assets" };

        public static void Run()
        {
            Prefabs();
            Scenes();
            GameObject boat = Resources.Load<GameObject>(BoatNet.PrefabResource);
            SelfTests.Check(boat != null && boat.GetComponent<BoatNet>() != null && boat.GetComponent<BoatInteractable>() != null, "scripts: a boat can be aimed at");
            GameObject bike = Resources.Load<GameObject>(Bikes.BikeNet.PrefabResource);
            SelfTests.Check(bike != null && bike.GetComponent<Bikes.BikeNet>() != null && bike.GetComponent<Bikes.BikeInteractable>() != null && bike.GetComponent<BoxCollider>().isTrigger, "scripts: a bike can be aimed at and stops nobody");
            GameObject bus = Resources.Load<GameObject>(Transit.BusNet.PrefabResource);
            SelfTests.Check(bus != null && bus.GetComponent<Transit.BusNet>() != null && bus.GetComponent<Transit.BusInteractable>() != null && !bus.GetComponent<BoxCollider>().isTrigger, "scripts: a bus can be aimed at and is solid");
        }

        private static void Prefabs()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", Folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                List<string> missing = new List<string>();
                if (prefab != null)
                {
                    Find(prefab.transform, missing);
                }
                SelfTests.Check(prefab != null && missing.Count == 0, "scripts: " + path + " misses scripts on " + string.Join(", ", missing));
                count++;
            }
            Debug.Log("Scripts: looked at " + count + " prefabs.");
        }

        private static void Scenes()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", Folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Scene scene = SceneManager.GetSceneByPath(path);
                bool open = scene.isLoaded;
                if (!open)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }
                List<string> missing = new List<string>();
                int roots = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    Find(root.transform, missing);
                    roots++;
                }
                SelfTests.Check(missing.Count == 0, "scripts: " + path + " misses scripts on " + string.Join(", ", missing));
                Debug.Log("Scripts: looked at scene " + path + " (" + roots + " roots).");
                if (!open)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void Find(Transform at, List<string> missing)
        {
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(at.gameObject) > 0)
            {
                missing.Add(at.name);
            }
            for (int i = 0; i < at.childCount; i++)
            {
                Find(at.GetChild(i), missing);
            }
        }
    }
}
