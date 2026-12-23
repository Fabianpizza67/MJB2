using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The raw wheel view on top of the game (F2): everything of <see cref="WheelReport"/> plus bars of what the car gets. F12 or the button
    /// copies the text. It takes no input away, so it can stay open while driving. Costs nothing while it is closed.
    /// </summary>
    public sealed class WheelDebugView : MonoBehaviour
    {
        private const float Refresh = 0.1f;
        private const float Width = 620f;
        private const float CopiedSeconds = 1.5f;
        private const float MinScale = 0.7f;
        private const float ReferenceHeight = 1080f;

        private readonly GUIContent content = new GUIContent(string.Empty);
        private InputAction toggle;
        private InputAction copy;
        private bool shown;
        private float nextText;
        private float copiedAt = -10f;

        public void Init(InputActionAsset controls)
        {
            toggle = controls.FindAction("Vehicle/WheelDebug", true);
            copy = controls.FindAction("Vehicle/CopyWheelReport", true);
            toggle.Enable();
            copy.Enable();
            useGUILayout = false;
        }

        private void Update()
        {
            if (toggle == null)
            {
                return;
            }
            if (toggle.WasPressedThisFrame())
            {
                shown = !shown;
                nextText = 0f;
            }
            if (!shown)
            {
                return;
            }
            if (Time.unscaledTime >= nextText)
            {
                nextText = Time.unscaledTime + Refresh;
                content.text = WheelReport.Build();
            }
            if (copy.WasPressedThisFrame())
            {
                Copy();
            }
        }

        private void Copy()
        {
            GUIUtility.systemCopyBuffer = WheelReport.Build();
            copiedAt = Time.unscaledTime;
        }

        private void OnGUI()
        {
            if (!shown)
            {
                return;
            }
            CityGame.Core.UiTheme.Begin();
            float scale = Mathf.Max(MinScale, Screen.height / ReferenceHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = GUI.skin.label.CalcHeight(content, Width - 20f);
            float x = Screen.width / scale - Width - 10f;
            GUI.Box(new Rect(x, 10f, Width, height + 110f), "Wheel input (F2 closes, F12 copies)");
            DrivingInput last = VehicleInputProcessing.Last;
            VehicleControlsWindow.Bar(new Rect(x + 10f, 34f, Width - 20f, 12f), last.steer * 0.5f + 0.5f, true);
            VehicleControlsWindow.Bar(new Rect(x + 10f, 50f, Width - 20f, 12f), last.throttle, false);
            VehicleControlsWindow.Bar(new Rect(x + 10f, 66f, Width - 20f, 12f), last.brake, false);
            GUI.Label(new Rect(x + 10f, 82f, Width - 20f, height), content);
            string label = Time.unscaledTime - copiedAt < CopiedSeconds ? "Copied" : "Copy as text";
            if (GUI.Button(new Rect(x + 10f, height + 86f, 160f, 26f), label))
            {
                Copy();
            }
            GUI.matrix = previous;
        }
    }
}
