using CityGame.Characters;
using CityGame.Characters.UI;
using CityGame.Economy;
using CityGame.UI;
using Unity.Netcode.Components;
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

                // The player sends its own states (PlayerController.Moving), so NetworkTransform would only fight with it.
                NetworkTransform networkTransform = contents.GetComponent<NetworkTransform>();
                if (networkTransform != null)
                {
                    Object.DestroyImmediate(networkTransform);
                }
                PlayerController controller = contents.GetComponent<PlayerController>();
                SerializedObject viewSo = new SerializedObject(view);
                viewSo.FindProperty("controller").objectReferenceValue = controller;
                Renderer body = (Renderer)viewSo.FindProperty("bodyRenderers").GetArrayElementAtIndex(0).objectReferenceValue;
                viewSo.ApplyModifiedPropertiesWithoutUndo();
                SerializedObject controllerSo = new SerializedObject(controller);
                controllerSo.FindProperty("visual").objectReferenceValue = body.transform.parent;
                controllerSo.ApplyModifiedPropertiesWithoutUndo();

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
                GetOrAdd<PlayerCharacter>(contents);
                Wire(GetOrAdd<CharacterCreatorScreen>(contents), controls);
                Wire(GetOrAdd<CharacterHud>(contents), controls);
                Wire(GetOrAdd<TownHallWindow>(contents), controls);
                Wire(GetOrAdd<PlayerPose>(contents), controls);
                Wire(GetOrAdd<EmoteWheel>(contents), controls);
                Wire(GetOrAdd<CityGame.Phones.UI.PhoneController>(contents), controls);
                GetOrAdd<CityGame.Health.PlayerHealth>(contents);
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

        private static void Wire(Component component, InputActionAsset controls)
        {
            SerializedObject so = new SerializedObject(component);
            so.FindProperty("controls").objectReferenceValue = controls;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }
    }
}
