using CityGame.Characters.Animation;
using CityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// The own player's emote menu: hold T (or d-pad right) and six emotes appear in a ring. Point at one with the mouse or
    /// the right stick and let go (or click it) to play it. The cooldown is shown; the server checks it again. Walking
    /// cancels a playing emote.
    /// </summary>
    public sealed class EmoteWheel : MonoBehaviour, IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float Radius = 190f;
        private const float SlotSize = 150f;
        private const float DeadZone = 45f;

        [SerializeField] private InputActionAsset controls;

        private InputAction emoteAction;
        private InputAction lookAction;
        private PlayerPose pose;
        private bool open;
        private int hovered = -1;
        private Vector2 stick;
        private int themeVersion;
        private GUIStyle overStyle;
        private GUIStyle slotStyle;
        private GUIStyle hintStyle;

        /// <summary>True while the ring is shown (for tests and other menus).</summary>
        public bool IsOpen => open;

        private void Awake()
        {
            useGUILayout = false;
            if (controls != null)
            {
                emoteAction = controls.FindAction("Player/Emote", true);
                lookAction = controls.FindAction("Player/Look", true);
            }
            pose = GetComponent<PlayerPose>();
        }

        private void Start()
        {
            if (pose == null || !pose.IsOwner || emoteAction == null)
            {
                enabled = false;
                return;
            }
            emoteAction.Enable();
        }

        private void OnDisable()
        {
            Close();
        }

        private void Update()
        {
            if (pose == null || !pose.IsSpawned)
            {
                return;
            }
            if (!open)
            {
                // Another menu owns the mouse: no emotes from there.
                if (emoteAction.WasPressedThisFrame() && !UiFocus.IsOpen && !Housing.UI.BuildMode.Active && Cursor.lockState == CursorLockMode.Locked)
                {
                    Open();
                }
                return;
            }
            Vector2 look = lookAction.ReadValue<Vector2>();
            if (lookAction.activeControl != null && lookAction.activeControl.device is Gamepad)
            {
                stick = look;
            }
            hovered = Pick();
            if (emoteAction.WasReleasedThisFrame())
            {
                Play(hovered);
            }
        }

        private void Open()
        {
            open = true;
            hovered = -1;
            stick = Vector2.zero;
            UiFocus.Open();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Mouse.current != null)
            {
                Mouse.current.WarpCursorPosition(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            }
        }

        private void Close()
        {
            if (!open)
            {
                return;
            }
            open = false;
            UiFocus.Close();
        }

        private void Play(int slot)
        {
            if (slot >= 0)
            {
                pose.RequestEmote((byte)(slot + 1));
            }
            Close();
        }

        /// <summary>The slot pointed at by the stick or by the mouse's direction from the middle, or -1.</summary>
        private int Pick()
        {
            Vector2 direction;
            if (stick.sqrMagnitude > 0.25f)
            {
                direction = stick;
            }
            else if (Mouse.current != null)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();
                direction = mouse - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                if (direction.magnitude < DeadZone * Screen.height / ReferenceHeight)
                {
                    return -1;
                }
            }
            else
            {
                return -1;
            }
            // Slot 0 at the top, going clockwise.
            float angle = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
            return Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / (360f / Emotes.Count)) % Emotes.Count;
        }

        private void OnGUI()
        {
            if (!open)
            {
                return;
            }
            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            UiTheme.Begin();
            if (slotStyle == null || themeVersion != UiTheme.Version)
            {
                themeVersion = UiTheme.Version;
                slotStyle = new GUIStyle(UiTheme.Choice) { fontSize = 20, wordWrap = true };
                overStyle = new GUIStyle(UiTheme.Focus) { fontSize = 20, wordWrap = true };
                hintStyle = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            }
            Vector2 center = new Vector2(Screen.width / scale * 0.5f, ReferenceHeight * 0.5f);
            for (int i = 0; i < Emotes.Count; i++)
            {
                float angle = i * (360f / Emotes.Count) * Mathf.Deg2Rad;
                Vector2 at = center + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * Radius;
                Rect rect = new Rect(at.x - SlotSize * 0.5f, at.y - SlotSize * 0.25f, SlotSize, SlotSize * 0.5f);
                if (GUI.Button(rect, Emotes.Names[i + 1], i == hovered ? overStyle : slotStyle))
                {
                    Play(i);
                }
            }
            float wait = pose.EmoteCooldownLeft;
            string hint = wait > 0f ? "Wait " + wait.ToString("0.0") + " s" : "Let go of T to play";
            GUI.Label(new Rect(center.x - 150f, center.y - 20f, 300f, 40f), hint, hintStyle);
            GUI.matrix = old;
        }
    }
}
