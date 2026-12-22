using CityGame.Core;
using CityGame.Network;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// Online only: Esc opens Resume, Settings, Replay welcome, Log out and Quit. In development host mode Esc keeps doing what it
    /// always did (free the cursor).
    /// </summary>
    public class PauseMenu : MonoBehaviour, IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float MinScale = 0.75f;
        private const float Width = 300f;
        private const float Height = 274f;

        [SerializeField] private InputActionAsset controls;

        private InputAction menuAction;
        private bool open;
        private bool otherWindowOpen;

        private void Awake()
        {
            if (controls != null)
            {
                menuAction = controls.FindAction("System/ReleaseCursor", true);
            }
        }

        private void OnDisable()
        {
            SetOpen(false);
        }

        private void Update()
        {
            if (!OnlineClient.IsOnline)
            {
                SetOpen(false);
                return;
            }
            if (menuAction == null || !menuAction.WasPressedThisFrame())
            {
                return;
            }
            if (open)
            {
                if (!SettingsWindow.IsShown)
                {
                    SetOpen(false);
                }
            }
            else if (!otherWindowOpen && !UiFocus.IsOpen && !PhoneFocus.Active)
            {
                SetOpen(true);
            }
        }

        private void LateUpdate()
        {
            // Automatic layout costs memory every frame, also while nothing is drawn.
            useGUILayout = open;
            // Esc also closes shop menus; the same press must not open this one as well.
            otherWindowOpen = (UiFocus.IsOpen || PhoneFocus.Active) && !open;
        }

        private void SetOpen(bool value)
        {
            if (open == value)
            {
                return;
            }
            open = value;
            if (open)
            {
                UiFocus.Open();
            }
            else
            {
                UiFocus.Close();
            }
        }

        private void OnGUI()
        {
            if (!open || !useGUILayout || SettingsWindow.IsShown)
            {
                return;
            }
            float scale = Mathf.Max(MinScale, Screen.height / ReferenceHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Rect area = new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - Height) * 0.5f, Width, Height);
            GUILayout.BeginArea(area, "Menu", GUI.skin.window);
            if (GUILayout.Button("Resume", GUILayout.Height(40f)))
            {
                SetOpen(false);
            }
            if (GUILayout.Button("Settings", GUILayout.Height(40f)))
            {
                SettingsWindow.Show();
            }
            if (GUILayout.Button("Replay welcome", GUILayout.Height(40f)))
            {
                SetOpen(false);
                CityGame.Life.UI.ArrivalRide.Play(false);
            }
            if (GUILayout.Button("Log out", GUILayout.Height(40f)))
            {
                SetOpen(false);
                OnlineClient.Instance.Logout();
            }
            if (GUILayout.Button("Quit", GUILayout.Height(40f)))
            {
                OnlineClient.Instance.Logout();
                QuitGame();
            }
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
