using CityGame.Core;
using CityGame.Health;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Medical.UI
{
    /// <summary>
    /// The screen of somebody who lies on the ground, badly hurt: what is happening, how long it takes, and the key to stop waiting. Also the short
    /// darkness on the way to the hospital, and the line for people in a hospital bed.
    /// </summary>
    public sealed class DownScreen : MonoBehaviour, IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float HoldSeconds = 1.2f;
        private const float DarkSeconds = 1.8f;

        private InputAction interact;
        private GUIStyle title;
        private GUIStyle line;
        private float held;
        private float shade;
        private float dark;
        private bool wasDown;
        private bool wasBed;
        private bool rides;
        private int second = -1;
        private string clock = string.Empty;
        private string hint = string.Empty;

        private void Awake()
        {
            useGUILayout = false;
        }

        private void Start()
        {
            interact = VehicleControlsWindow.Controls.FindAction("Player/Interact", true);
            interact.Enable();
        }

        public static bool Down => LifeClient.Body.down && PlayerHealth.LocalCollapsed;

        private void Update()
        {
            bool down = Down;
            bool bed = PlayerLife.Local != null && PlayerLife.Local.Status.bed != 0;
            rides = down && PlayerLife.Local != null && PlayerLife.Local.Status.rideSeat != Town.RideSeat.None;
            // In the ambulance there is something to see.
            shade = Mathf.MoveTowards(shade, down ? rides ? 0.35f : 1f : 0f, Time.unscaledDeltaTime / 0.8f);
            if (wasDown && !down && bed || bed && !wasBed && dark <= 0f && wasDown)
            {
                // Out like a light, and awake in a bed.
                dark = 1f;
            }
            wasDown = down || wasDown && !bed && PlayerHealth.LocalCollapsed;
            wasBed = bed;
            dark = Mathf.MoveTowards(dark, 0f, Time.unscaledDeltaTime / DarkSeconds);
            LifeNet net = LifeNet.Instance;
            if (net == null || UiFocus.IsOpen || PhoneFocus.Active)
            {
                held = 0f;
                return;
            }
            if (bed && !down)
            {
                held = 0f;
                if (interact.WasPressedThisFrame())
                {
                    net.OpenPage("hospitalbed");
                }
                return;
            }
            if (!down || rides || GiveUpIn() > 0f)
            {
                held = 0f;
                return;
            }
            float before = held;
            held = interact.IsPressed() ? held + Time.unscaledDeltaTime : 0f;
            if (before < HoldSeconds && held >= HoldSeconds)
            {
                net.Ask(LifeAsk.GiveUp);
            }
        }

        private static float Ago => Time.unscaledTime - LifeClient.Body.came;

        private static float GiveUpIn()
        {
            return Mathf.Max(0f, LifeClient.Body.giveUpIn - Ago);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || shade <= 0f && dark <= 0f && !wasBed)
            {
                return;
            }
            GUI.depth = dark > 0f ? -100 : 20;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 46, fontStyle = FontStyle.Bold };
                line = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
                title.normal.textColor = Color.white;
                line.normal.textColor = Color.white;
            }
            if (dark > 0f)
            {
                SoftShapes.Fill(Texture2D.whiteTexture, new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, dark * 1.6f)));
            }
            Matrix4x4 matrix = GUI.matrix;
            Color colour = GUI.color;
            float scale = Screen.height / ReferenceHeight;
            if (shade > 0f)
            {
                SoftShapes.Fill(Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.38f * shade));
                SoftShapes.Fill(SoftShapes.Frame, new Color(0.1f, 0f, 0f, 0.95f * shade));
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                GUI.color = new Color(1f, 1f, 1f, shade);
                float width = Screen.width / scale;
                if (rides)
                {
                    GUI.color = Color.white;
                    GUI.Label(new Rect(0f, ReferenceHeight - 130f, width, 34f), GuiText.Of(LifeClient.Body.note), line);
                }
                else
                {
                    Texts(width);
                }
                float part = held / HoldSeconds;
                if (part > 0f)
                {
                    UiTheme.Bar(new Rect(width * 0.5f - 150f, ReferenceHeight - 196f, 300f, 14f), Mathf.Clamp01(part), UiTheme.Colours.accent);
                }
            }
            else if (wasBed && !UiFocus.IsOpen && dark <= 0.3f)
            {
                scale *= UiPrefs.Scale;
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                float width = Screen.width / scale;
                Rect place = new Rect(width * 0.5f - 260f, Screen.height / scale - 74f, 520f, 40f);
                UiTheme.Panel(place);
                GUI.Label(place, GuiText.Of(LifeClient.Body.note.Length > 0 ? LifeClient.Body.note : InputLabels.Key("Player/Interact") + ": get up, or ask for the doctor"), LifeUiText());
            }
            GUI.matrix = matrix;
            GUI.color = colour;
        }

        private GUIStyle small;

        private GUIStyle LifeUiText()
        {
            if (small == null)
            {
                small = new GUIStyle(line) { fontSize = 17 };
            }
            small.normal.textColor = UiTheme.Colours.text;
            return small;
        }

        private void Texts(float width)
        {
            BodyView body = LifeClient.Body;
            int now = Mathf.CeilToInt(Mathf.Max(0f, body.downLeft - Ago));
            int wait = Mathf.CeilToInt(GiveUpIn());
            if (now * 1000 + wait != second)
            {
                second = now * 1000 + wait;
                clock = "At the latest the hospital finds you in " + now / 60 + ":" + (now % 60).ToString("00");
                hint = wait > 0 ? string.Empty : "Hold " + InputLabels.Key("Player/Interact") + " to stop waiting and go to the hospital";
            }
            GUI.Label(new Rect(0f, ReferenceHeight * 0.5f - 190f, width, 70f), "You are badly hurt", title);
            GUI.Label(new Rect(0f, ReferenceHeight * 0.5f - 120f, width, 34f), GuiText.Of(body.note), line);
            GUI.Label(new Rect(0f, ReferenceHeight * 0.5f - 86f, width, 34f), GuiText.Of(clock), line);
            GUI.Label(new Rect(0f, ReferenceHeight - 172f, width, 34f), GuiText.Of(hint), line);
        }
    }
}
