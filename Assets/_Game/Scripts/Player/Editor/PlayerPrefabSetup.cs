using CityGame.Economy;
using CityGame.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Player.EditorTools
{
    /// <summary>
    /// City/Setup Player Prefab: makes sure the Player prefab has every gameplay component and that their
    /// references are wired. Safe to run again; existing components are kept.
    /// </summary>
    public static class PlayerPrefabSetup
    {
        private const string PrefabPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";

        [MenuItem("City/Setup Player Prefab", priority = 21)]
        public static void Setup()
        {
            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Camera camera = contents.GetComponentInChildren<Camera>(true);
                PlayerView view = contents.GetComponent<PlayerView>();

                PlayerInteractor interactor = GetOrAdd<PlayerInteractor>(contents);
                SerializedObject so = new SerializedObject(interactor);
                so.FindProperty("controls").objectReferenceValue = controls;
                so.FindProperty("playerCamera").objectReferenceValue = camera;
                so.FindProperty("view").objectReferenceValue = view;
                so.ApplyModifiedPropertiesWithoutUndo();

                GetOrAdd<PlayerMessages>(contents);
                GetOrAdd<PlayerHud>(contents);
                GetOrAdd<PlayerWallet>(contents);
                GetOrAdd<PlayerIdentity>(contents);
                GetOrAdd<PlayerAdmin>(contents);
                PlayerViewReport report = GetOrAdd<PlayerViewReport>(contents);
                SerializedObject reportSo = new SerializedObject(report);
                reportSo.FindProperty("playerCamera").objectReferenceValue = camera;
                reportSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            Debug.Log("Player prefab set up.");
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }
    }
}
