using CityGame.Core;
using CityGame.Network;
using CityGame.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.UI
{
    /// <summary>
    /// Admins only (F10): who is online, kick, ban, unban, the last log lines, car commands and the clock and weather.
    /// It only sends requests and shows answers; the server checks the admin flag for each one.
    /// </summary>
    public class AdminPanel : MonoBehaviour, IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float MinScale = 0.75f;
        private const float Width = 860f;
        private const float Height = 800f;
        private static readonly string[] Tabs = { "Players", "Logins", "Money", "Admin actions" };
        private static readonly AdminRequest[] TabRequests = { AdminRequest.Players, AdminRequest.LoginLog, AdminRequest.MoneyLog, AdminRequest.AdminLog };

        [SerializeField] private InputActionAsset controls;

        private InputAction toggleAction;
        private InputAction closeAction;
        private bool open;
        private int tab;
        private string[] lines = new string[0];
        private string result = string.Empty;
        private string target = string.Empty;
        private string duration = "1d";
        private string reason = string.Empty;
        private string newFirst = string.Empty;
        private string newLast = string.Empty;
        private string carCommand = string.Empty;
        private string worldTime = "21:00";
        private string deleteArmedFor;
        private float deleteArmedUntil;
        private Vector2 scroll;
        private PlayerAdmin relay;

        /// <summary>True when F10 belongs to this panel instead of the settings window.</summary>
        public static bool Available => PlayerIdentity.Local != null && PlayerIdentity.Local.IsAdmin;

        private void Awake()
        {
            if (controls != null)
            {
                toggleAction = controls.FindAction("System/ToggleAdmin", true);
                closeAction = controls.FindAction("System/ReleaseCursor", true);
            }
        }

        private void OnEnable()
        {
            toggleAction?.Enable();
        }

        private void OnDisable()
        {
            toggleAction?.Disable();
            SetOpen(false);
        }

        private void Update()
        {
            if (open && (!Available || closeAction.WasPressedThisFrame()))
            {
                SetOpen(false);
                return;
            }
            if (Available && toggleAction != null && toggleAction.WasPressedThisFrame() && (open || !UiFocus.IsOpen))
            {
                SetOpen(!open);
            }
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
                relay = PlayerAdmin.Local;
                if (relay != null)
                {
                    relay.Answered += OnAnswered;
                }
                result = string.Empty;
                Refresh();
                return;
            }
            UiFocus.Close();
            if (relay != null)
            {
                relay.Answered -= OnAnswered;
            }
            relay = null;
        }

        private void Refresh()
        {
            lines = new string[0];
            Ask(TabRequests[tab]);
        }

        private void Ask(AdminRequest request)
        {
            if (relay != null)
            {
                relay.Ask(request, target, duration, reason);
            }
        }

        /// <summary>Character tools use the duration and reason slots for their own values (new names, the confirm word).</summary>
        private void AskCharacter(AdminRequest request, string first, string second)
        {
            if (relay != null)
            {
                relay.Ask(request, target, first, second);
            }
        }

        private void OnAnswered(AdminRequest request, string[] answer)
        {
            if (request == TabRequests[tab])
            {
                lines = answer;
                return;
            }
            if (request == AdminRequest.Vehicle)
            {
                lines = answer;
                result = "Car command answered (shown in the list above).";
                return;
            }
            if (request == AdminRequest.CharacterInfo)
            {
                lines = answer;
                result = "Character info of " + target + " (shown in the list above).";
                return;
            }
            if (request >= AdminRequest.ForceRename)
            {
                result = string.Join(" ", answer);
                return;
            }
            if (request == AdminRequest.Kick || request == AdminRequest.Ban || request == AdminRequest.Unban)
            {
                result = string.Join(" ", answer);
                if (tab == 0)
                {
                    Refresh();
                }
            }
        }

        /// <summary>Unity's automatic layout costs memory every frame, also while nothing is drawn: only on while this is open.</summary>
        private void LateUpdate()
        {
            useGUILayout = open;
        }

        private void OnGUI()
        {
            if (!open || !useGUILayout)
            {
                return;
            }
            float scale = Mathf.Max(MinScale, Screen.height / ReferenceHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float height = Mathf.Min(Height, Screen.height / scale - 16f);
            GUILayout.BeginArea(new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - height) * 0.5f, Width, height), "Admin", GUI.skin.window);

            int next = GUILayout.Toolbar(tab, Tabs);
            if (next != tab)
            {
                tab = next;
                scroll = Vector2.zero;
                Refresh();
            }
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box, GUILayout.ExpandHeight(true));
            for (int i = 0; i < lines.Length; i++)
            {
                DrawLine(lines[i]);
            }
            if (lines.Length == 0)
            {
                GUILayout.Label("Nothing to show.");
            }
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            target = Field("Player (or IP for unban)", target, 45, 220f);
            duration = Field("Ban for (30m, 2d, perm)", duration, 6, 160f);
            reason = Field("Reason", reason, 200, 420f);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Kick"))
            {
                Ask(AdminRequest.Kick);
            }
            if (GUILayout.Button("Ban"))
            {
                if (reason.Trim().Length == 0)
                {
                    result = "Give a reason for the ban.";
                }
                else
                {
                    Ask(AdminRequest.Ban);
                }
            }
            if (GUILayout.Button("Unban"))
            {
                Ask(AdminRequest.Unban);
            }
            if (GUILayout.Button("Refresh"))
            {
                Refresh();
            }
            if (GUILayout.Button("Settings"))
            {
                SetOpen(false);
                SettingsWindow.Show();
            }
            if (GUILayout.Button("Close (F10)"))
            {
                SetOpen(false);
            }
            GUILayout.EndHorizontal();
            DrawCharacterTools();
            GUILayout.Label(result);
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void DrawCharacterTools()
        {
            GUILayout.BeginHorizontal();
            newFirst = Field("New first name", newFirst, 20, 170f);
            newLast = Field("New last name", newLast, 20, 170f);
            GUILayout.BeginVertical();
            GUILayout.Label("Character of the player above");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Info"))
            {
                AskCharacter(AdminRequest.CharacterInfo, string.Empty, string.Empty);
            }
            if (GUILayout.Button("Force rename"))
            {
                AskCharacter(AdminRequest.ForceRename, string.Empty, string.Empty);
            }
            if (GUILayout.Button("Set name"))
            {
                AskCharacter(AdminRequest.SetName, newFirst, newLast);
            }
            bool armed = deleteArmedFor == target && Time.unscaledTime < deleteArmedUntil;
            if (GUILayout.Button(armed ? "CONFIRM delete" : "Delete character"))
            {
                if (armed)
                {
                    deleteArmedFor = null;
                    AskCharacter(AdminRequest.DeleteCharacter, "confirm", string.Empty);
                }
                else
                {
                    // The server also asks first; this button sends both steps (the second one only when clicked again).
                    deleteArmedFor = target;
                    deleteArmedUntil = Time.unscaledTime + 30f;
                    AskCharacter(AdminRequest.DeleteCharacter, string.Empty, string.Empty);
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            DrawCarTools();
            DrawWorldTools();
        }

        /// <summary>Clock and weather: named times, a typed time, freeze and the three weathers. The server answers with the result.</summary>
        private void DrawWorldTools()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Time:", GUILayout.Width(60f));
            WorldButton("Morning", "settime morning");
            WorldButton("Noon", "settime noon");
            WorldButton("Evening", "settime evening");
            WorldButton("Night", "settime night");
            worldTime = GUILayout.TextField(TextPaste.Field("admin_time", worldTime, 5), 5, GUILayout.Width(60f));
            WorldButton("Set time", "settime " + worldTime.Trim());
            WorldButton("Freeze", "freezetime");
            WorldButton("Unfreeze", "unfreezetime");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Weather:", GUILayout.Width(60f));
            WorldButton("Clear", "setweather clear");
            WorldButton("Rain", "setweather rain");
            WorldButton("Storm", "setweather storm");
            GUILayout.Space(20f);
            GUILayout.Label("Player above:", GUILayout.Width(90f));
            WorldButton("Heal", "heal " + target.Trim());
            WorldButton("Kill", "kill " + target.Trim());
            WorldButton("Phone", "phone info " + target.Trim());
            GUILayout.EndHorizontal();
        }

        private void WorldButton(string label, string line)
        {
            if (GUILayout.Button(label, GUILayout.Width(78f)) && relay != null)
            {
                relay.Ask(AdminRequest.World, line, string.Empty, string.Empty);
            }
        }

        /// <summary>One line for the car commands (spawncar, removecar, ...); "help" or an empty line lists them.</summary>
        private void DrawCarTools()
        {
            GUILayout.BeginHorizontal();
            carCommand = Field("Car command (e.g. spawncar zeppa_uno 3 - here, listcars, repaircar XX-999-X)", carCommand, 200, 640f);
            GUILayout.BeginVertical();
            GUILayout.Label(" ");
            if (GUILayout.Button("Run car command", GUILayout.Width(170f)) && relay != null)
            {
                // The relay has three text fields of up to 220 characters; the server joins them again.
                string line = carCommand.Trim();
                relay.Ask(AdminRequest.Vehicle, line, string.Empty, string.Empty);
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawLine(string line)
        {
            if (tab != 0)
            {
                GUILayout.Label(line);
                return;
            }
            string[] parts = line.Split('\t');
            if (parts.Length < 4)
            {
                GUILayout.Label(line);
                return;
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Select", GUILayout.Width(70f)))
            {
                target = parts[0];
            }
            GUILayout.Label(parts[0], GUILayout.Width(200f));
            GUILayout.Label(parts[1], GUILayout.Width(260f));
            GUILayout.Label(parts[2] + " min", GUILayout.Width(90f));
            GUILayout.Label(parts[3]);
            GUILayout.EndHorizontal();
        }

        private static string Field(string label, string value, int maxLength, float width)
        {
            GUILayout.BeginVertical(GUILayout.Width(width));
            GUILayout.Label(label);
            string result = GUILayout.TextField(TextPaste.Field(label, value, maxLength), maxLength);
            GUILayout.EndVertical();
            return result;
        }
    }
}
