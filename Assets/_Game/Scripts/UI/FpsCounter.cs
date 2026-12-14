using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// FPS counter in the top-right corner, toggled with the ToggleFps action (F3).
    /// Averages over half a second and only builds its text then, so it does not allocate every frame.
    /// </summary>
    public class FpsCounter : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float SampleSeconds = 0.5f;

        [SerializeField] private InputActionAsset controls;

        private InputAction toggleAction;
        private bool visible;
        private int frames;
        private float elapsed;
        private string text = "-- FPS";
        private GUIStyle style;

        private void Awake()
        {
            if (controls != null)
            {
                toggleAction = controls.FindAction("System/ToggleFps", true);
            }
        }

        private void OnEnable()
        {
            if (toggleAction != null)
            {
                toggleAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (toggleAction != null)
            {
                toggleAction.Disable();
            }
        }

        private void Update()
        {
            if (toggleAction != null && toggleAction.WasPressedThisFrame())
            {
                visible = !visible;
                frames = 0;
                elapsed = 0f;
            }
            if (!visible)
            {
                return;
            }

            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= SampleSeconds)
            {
                float fps = frames / elapsed;
                text = Mathf.RoundToInt(fps) + " FPS  " + (1000f / fps).ToString("0.0") + " ms";
                frames = 0;
                elapsed = 0f;
            }
        }

        private void OnGUI()
        {
            if (!visible)
            {
                return;
            }
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            }

            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            // Anchored to the top-right corner of the actual screen width (works on ultrawide).
            float width = Screen.width / scale;
            GUI.Box(new Rect(width - 170f, 10f, 160f, 26f), text, style);
        }
    }
}
