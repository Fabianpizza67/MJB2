using CityGame.Core;
using CityGame.Net;
using CityGame.Network;
using CityGame.Updates;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.UI
{
    /// <summary>
    /// Shown before entering the world (same IMGUI style as the other menus): log in, register, and accepting the
    /// rules again when they changed. Enter submits, Tab moves between the fields. Centred, so it fits every screen.
    /// </summary>
    public class LoginScreen : MonoBehaviour, Core.IVisualOnly
    {
        private enum Page
        {
            Login,
            Register,
            Rules
        }

        private const string LastNameKey = "login.username";
        private const string RulesResource = "Rules";
        private const float LeastHeight = 560f;
        private const float Width = 480f;
        private static readonly string[] LoginFields = { "username", "password" };
        private static readonly string[] RegisterFields = { "invite", "username", "password", "repeat", "email" };

        private Page page;
        private string username = string.Empty;
        private string password = string.Empty;
        private string repeat = string.Empty;
        private string email = string.Empty;
        private string inviteCode = string.Empty;
        private bool rulesTicked;
        private string problem = string.Empty;
        private string rulesText;
        private Vector2 rulesScroll;
        private string focusNext;
        private int themeVersion;
        private GUIStyle titleStyle;
        private GUIStyle messageStyle;
        private GUIStyle rulesStyle;
        private GUIStyle windowStyle;
        private readonly UpdatePanel updatePanel = new UpdatePanel();

        private void Awake()
        {
            username = PlayerPrefs.GetString(LastNameKey, string.Empty);
            TextAsset rules = Resources.Load<TextAsset>(RulesResource);
            rulesText = rules != null ? rules.text : "The rules text is missing.";
            focusNext = username.Length == 0 ? "username" : "password";
        }

        private static bool Busy => UpdateService.Busy || LoggingIn;

        private static bool LoggingIn => OnlineClient.Instance != null && OnlineClient.Instance.State != OnlineClient.Phase.Idle;

        private static bool InGame
        {
            get
            {
                NetworkManager manager = NetworkManager.Singleton;
                bool connecting = OnlineClient.Instance != null && OnlineClient.Instance.State == OnlineClient.Phase.Connecting;
                return manager == null || (!connecting && (manager.IsServer || manager.IsClient));
            }
        }

        /// <summary>Unity's automatic layout costs memory every frame, also while nothing is drawn: only on while this is open.</summary>
        private void LateUpdate()
        {
            useGUILayout = !InGame && !OnlineClient.IsOnline;
        }

        private void OnGUI()
        {
            if (!useGUILayout || InGame || OnlineClient.Instance == null || OnlineClient.IsOnline || SettingsWindow.IsShown)
            {
                return;
            }
            UiTheme.Begin();
            CreateStyles();
            float scale = UiTheme.Scale(Width, LeastHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            float screenHeight = Screen.height / scale;
            string[] fields = page == Page.Register ? RegisterFields : LoginFields;
            bool submit = ReadKeys(fields);

            float height = Mathf.Min(page == Page.Login ? 380f : page == Page.Register ? 780f : 660f, screenHeight - 16f);
            GUILayout.BeginArea(new Rect((screenWidth - Width) * 0.5f, (screenHeight - height) * 0.5f, Width, height), windowStyle);
            GUI.enabled = !Busy;
            switch (page)
            {
                case Page.Login:
                    DrawLogin(submit);
                    break;
                case Page.Register:
                    DrawRegister(submit);
                    break;
                default:
                    DrawRules();
                    break;
            }
            GUI.enabled = true;
            GUILayout.EndArea();
            GUI.enabled = !LoggingIn;
            updatePanel.Draw(screenWidth, screenHeight, Width);
            GUI.enabled = true;
            GUI.matrix = previous;

            if (focusNext != null && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl(focusNext);
                focusNext = null;
            }
        }

        /// <summary>Tab and Enter, before the text fields can swallow them. Returns true for Enter.</summary>
        private bool ReadKeys(string[] fields)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || Busy || page == Page.Rules)
            {
                return false;
            }
            if (e.keyCode == KeyCode.Tab || e.character == '\t')
            {
                // A Tab press arrives twice (key and character); only the key moves the focus.
                if (e.keyCode == KeyCode.Tab)
                {
                    int current = System.Array.IndexOf(fields, GUI.GetNameOfFocusedControl());
                    int step = e.shift ? fields.Length - 1 : 1;
                    focusNext = fields[current < 0 ? 0 : (current + step) % fields.Length];
                }
                e.Use();
                return false;
            }
            bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
            if (enter || e.character == '\n')
            {
                e.Use();
            }
            return enter;
        }

        private void DrawLogin(bool submit)
        {
            GUILayout.Label("Log in", titleStyle);
            username = Field("Username", "username", username, AccountRules.MaxUsername, false);
            password = Field("Password", "password", password, AccountRules.MaxPassword, true);
            GUILayout.Space(10f);
            if (GUILayout.Button("Log in", GUILayout.Height(32f)) || submit)
            {
                SubmitLogin(false);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Create an account"))
            {
                Open(Page.Register);
            }
            if (GUILayout.Button("Settings"))
            {
                SettingsWindow.Show();
            }
            if (GUILayout.Button("Quit"))
            {
                PauseMenu.QuitGame();
            }
            GUILayout.EndHorizontal();
            DrawMessage();
        }

        private void DrawRegister(bool submit)
        {
            GUILayout.Label("Create an account", titleStyle);
            GUILayout.Label("You need an invite from the server owner to create an account.", rulesStyle);
            DrawInviteField();
            username = Field("Username (3 to 16 letters, digits or _)", "username", username, AccountRules.MaxUsername, false);
            password = Field("Password (at least 8 characters)", "password", password, AccountRules.MaxPassword, true);
            repeat = Field("Repeat password", "repeat", repeat, AccountRules.MaxPassword, true);
            email = Field("Email", "email", email, AccountRules.MaxEmail, false);
            DrawRulesText();
            rulesTicked = GUILayout.Toggle(rulesTicked, " I have read and accept the rules");
            GUILayout.Space(4f);
            if (GUILayout.Button("Create account", GUILayout.Height(32f)) || submit)
            {
                SubmitRegister();
            }
            if (GUILayout.Button("Back to log in"))
            {
                Open(Page.Login);
            }
            DrawMessage();
        }

        /// <summary>Typed or pasted in any way, it is shown as XXXX-XXXX-XXXX. The room is larger than a code, for spaces that were copied along.</summary>
        private void DrawInviteField()
        {
            const string control = "invite";
            const int room = 40;
            GUILayout.Label("Invite code");
            string typed = GUILayout.TextField(TextPaste.Field(control, inviteCode, room), room);
            string code = InviteCodes.Format(typed);
            if (code != typed && GUIUtility.keyboardControl != 0 && GUI.GetNameOfFocusedControl() == control)
            {
                // A dash that was added moves the text cursor along.
                TextEditor editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                int cursor = InviteCodes.FormattedCursor(typed, editor.cursorIndex);
                editor.text = code;
                editor.cursorIndex = cursor;
                editor.selectIndex = cursor;
            }
            inviteCode = code;
        }

        private void DrawRules()
        {
            GUILayout.Label("The rules have changed", titleStyle);
            DrawRulesText();
            rulesTicked = GUILayout.Toggle(rulesTicked, " I have read and accept the rules");
            GUILayout.Space(4f);
            GUI.enabled = !Busy && rulesTicked;
            if (GUILayout.Button("Accept and log in", GUILayout.Height(32f)))
            {
                SubmitLogin(true);
            }
            GUI.enabled = !Busy;
            if (GUILayout.Button("Back"))
            {
                Open(Page.Login);
            }
            DrawMessage();
        }

        private void DrawRulesText()
        {
            GUILayout.Space(6f);
            rulesScroll = GUILayout.BeginScrollView(rulesScroll, GUI.skin.box, GUILayout.MinHeight(230f), GUILayout.ExpandHeight(true));
            GUILayout.Label(rulesText, rulesStyle);
            GUILayout.EndScrollView();
        }

        private void DrawMessage()
        {
            string text = problem;
            if (text.Length == 0)
            {
                switch (OnlineClient.Instance.State)
                {
                    case OnlineClient.Phase.Asking:
                        text = "One moment...";
                        break;
                    case OnlineClient.Phase.Connecting:
                        text = "Entering the city...";
                        break;
                    default:
                        text = OnlineClient.Instance.Message;
                        break;
                }
            }
            bool update = text == AuthTexts.UpdateGame && UpdateService.Instance != null && !UpdateService.Instance.PanelOpen;
            GUILayout.Label(text, messageStyle, GUILayout.MinHeight(update ? 20f : 48f));
            if (update && GUILayout.Button("Update"))
            {
                UpdateService.Instance.Open();
            }
        }

        private string Field(string label, string control, string value, int maxLength, bool secret)
        {
            GUILayout.Label(label);
            if (secret)
            {
                return GUILayout.PasswordField(TextPaste.Field(control, value, maxLength, secret: true), '*', maxLength);
            }
            return GUILayout.TextField(TextPaste.Field(control, value, maxLength), maxLength);
        }

        private void Open(Page next)
        {
            page = next;
            problem = string.Empty;
            rulesTicked = false;
            rulesScroll = Vector2.zero;
            OnlineClient.Instance.ClearMessage();
            focusNext = next == Page.Register ? "invite" : username.Length == 0 ? "username" : "password";
        }

        private async void SubmitLogin(bool acceptRules)
        {
            problem = string.Empty;
            username = username.Trim();
            if (username.Length == 0 || password.Length == 0)
            {
                problem = "Enter your username and password.";
                return;
            }
            PlayerPrefs.SetString(LastNameKey, username);
            bool connecting = await OnlineClient.Instance.Login(username, password, acceptRules);
            if (this == null)
            {
                return;
            }
            if (connecting)
            {
                password = string.Empty;
                repeat = string.Empty;
                page = Page.Login;
            }
            else if (OnlineClient.Instance.LastCode == AuthCodes.RulesRequired && page != Page.Rules)
            {
                page = Page.Rules;
                rulesTicked = false;
            }
        }

        private async void SubmitRegister()
        {
            username = username.Trim();
            email = email.Trim();
            problem = AccountRules.CheckInviteCode(inviteCode) ?? AccountRules.CheckUsername(username) ?? AccountRules.CheckPassword(password) ?? string.Empty;
            if (problem.Length == 0 && password != repeat)
            {
                problem = "The two passwords are not the same.";
            }
            if (problem.Length == 0)
            {
                problem = AccountRules.CheckEmail(email) ?? string.Empty;
            }
            if (problem.Length == 0 && !rulesTicked)
            {
                problem = "Please read the rules and tick the box.";
            }
            if (problem.Length > 0)
            {
                return;
            }
            bool created = await OnlineClient.Instance.Register(inviteCode, username, password, email, true);
            if (this == null)
            {
                return;
            }
            if (!created)
            {
                string code = OnlineClient.Instance.LastCode;
                focusNext = code == AuthCodes.BadInvite ? "invite" : code == AuthCodes.NameTaken ? "username" : null;
                return;
            }
            inviteCode = string.Empty;
            PlayerPrefs.SetString(LastNameKey, username);
            page = Page.Login;
            password = string.Empty;
            repeat = string.Empty;
            email = string.Empty;
            focusNext = "password";
        }

        private void CreateStyles()
        {
            if (titleStyle != null && themeVersion == UiTheme.Version)
            {
                return;
            }
            themeVersion = UiTheme.Version;
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
            messageStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 14, wordWrap = true };
            messageStyle.normal.textColor = UiTheme.Colours.warn;
            rulesStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            windowStyle = new GUIStyle(GUI.skin.window) { padding = new RectOffset(18, 18, 14, 12) };
        }
    }
}
