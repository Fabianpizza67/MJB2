using CityGame.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CityGame.UI.EditorTools
{
    /// <summary>
    /// City/Server/Setup Online UI: puts the "Online" object (login connection, login screen, pause menu, admin panel)
    /// in the open scene. Safe to run again.
    /// </summary>
    public static class OnlineSetup
    {
        public const string ObjectName = "Online";
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";

        [MenuItem("City/Server/Setup Online UI", priority = 221)]
        public static void Setup()
        {
            InputActionAsset controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            GameObject online = GameObject.Find(ObjectName);
            if (online == null)
            {
                online = new GameObject(ObjectName);
            }
            GetOrAdd<OnlineClient>(online);
            GetOrAdd<LoginScreen>(online);
            Wire(GetOrAdd<PauseMenu>(online), controls);
            Wire(GetOrAdd<AdminPanel>(online), controls);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("Online UI set up. Save the scene to keep it.");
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
