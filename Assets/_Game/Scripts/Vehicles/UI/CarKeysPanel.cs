using CityGame.Core;
using CityGame.Vehicles.Screens;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The small list with the car's keys at the left of the screen, opened and hidden with a key while seated, and the short hint the first
    /// time somebody sits in a car. Draws nothing on foot.
    /// </summary>
    public sealed class CarKeysPanel : MonoBehaviour
    {
        private const float HintSeconds = 14f;
        private const float LineHeight = 21f;
        private const float PanelWidth = 330f;

        private InputAction toggle;
        private VehicleNet seatedIn;
        private float hintUntil;
        private string hint;
        private string footer;
        private int textsFor = -1;
        private GUIStyle left;
        private GUIStyle right;
        private GUIStyle centre;

        public bool HintShown => seatedIn != null && Time.unscaledTime < hintUntil;

        public void Init(InputActionAsset controls)
        {
            toggle = controls.FindAction("Vehicle/ControlsPanel", true);
            toggle.Enable();
            useGUILayout = false;
        }

        private void Update()
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car != seatedIn)
            {
                seatedIn = car;
                if (car != null && !VehicleClientSettings.CabinHintSeen)
                {
                    VehicleClientSettings.CabinHintSeen = true;
                    hintUntil = Time.unscaledTime + HintSeconds;
                }
            }
            if (car != null && toggle.WasPressedThisFrame() && !UiFocus.IsOpen && !PhoneFocus.Active)
            {
                VehicleClientSettings.KeysPanel = !VehicleClientSettings.KeysPanel;
                shown = VehicleClientSettings.KeysPanel;
            }
        }

        private bool shown;

        private void Start()
        {
            shown = VehicleClientSettings.KeysPanel;
        }

        private void OnGUI()
        {
            if (seatedIn == null || Event.current.type != EventType.Repaint || UiFocus.IsOpen || !shown && !HintShown && Message() == null)
            {
                return;
            }
            MakeTexts();
            Matrix4x4 previous = GUI.matrix;
            float scale = Screen.height / 1080f * UiPrefs.Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            if (shown)
            {
                float tall = (CarKeyList.Count + 1) * LineHeight + 16f;
                Rect box = new Rect(16f, (height - tall) * 0.5f, PanelWidth, tall);
                Back(box);
                for (int i = 0; i < CarKeyList.Count; i++)
                {
                    Rect line = new Rect(box.x + 12f, box.y + 8f + i * LineHeight, box.width - 24f, LineHeight);
                    GUI.Label(line, CarKeyList.Names[i], left);
                    GUI.Label(line, CarKeyList.Key(i), right);
                }
                GUI.Label(new Rect(box.x, box.yMax - LineHeight - 6f, box.width, LineHeight), footer, centre);
            }
            string message = Message();
            if (message != null || HintShown)
            {
                Rect box = new Rect(width * 0.5f - 420f, height * 0.16f, 840f, 62f);
                Back(box);
                GUI.Label(box, message ?? hint, centre);
            }
            GUI.matrix = previous;
        }

        /// <summary>Why the gears did nothing, for the driver.</summary>
        private string Message()
        {
            return seatedIn.IsLocalDriver ? seatedIn.GearMessage : null;
        }

        private static void Back(Rect box)
        {
            GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.05f, 0.08f, UiPrefs.HighContrast ? 0.96f : 0.78f), 0f, 8f);
        }

        private void MakeTexts()
        {
            if (left == null)
            {
                left = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
                right = new GUIStyle(left) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
                centre = new GUIStyle(left) { alignment = TextAnchor.MiddleCenter };
                left.normal.textColor = centre.normal.textColor = Color.white;
                right.normal.textColor = new Color(1f, 0.85f, 0.45f);
            }
            if (textsFor == InputLabels.Version)
            {
                return;
            }
            textsFor = InputLabels.Version;
            footer = InputLabels.Key("Vehicle/ControlsPanel") + " hides this list";
            hint = VehicleNet.GearHint("Start the engine with " + InputLabels.Key("Vehicle/EngineStart") + ". ") + " The brake only brakes.\nGet out with " + InputLabels.Key("Player/EnterExit")
                + ". Look at a button or the screen and click to use it. " + InputLabels.Key("Vehicle/ControlsPanel") + " shows all keys.";
        }
    }
}
