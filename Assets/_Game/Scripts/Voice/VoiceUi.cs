using CityGame.Core;
using CityGame.Player;
using CityGame.Settings;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>
    /// The voice screens: the first-start screen (mode, microphone, a test with "hear myself"), the voice page of the settings, the small menu
    /// for the player you look at (mute, unmute, block, report) and a small mark while the microphone is sent. They are only drawn while open.
    /// </summary>
    public sealed class VoiceUi : MonoBehaviour
    {
        private const float ReferenceHeight = 1080f;
        private const float Reach = 25f;
        private const float AimDegrees = 9f;
        private const float Width = 440f;
        private static readonly string[] ModeNames = { "Push to talk", "Open mic", "Voice activation" };

        private static VoiceUi instance;

        private bool settingsOpen;
        private bool setupOpen;
        private bool menuOpen;
        private bool holdsFocus;
        private Vector2 scroll;
        private ulong menuClient;
        private string menuName = string.Empty;
        private string[] devices = new string[0];
        private float nextDeviceScan;
        private GUIStyle markStyle;

        public static bool SetupOpen => instance != null && instance.setupOpen;
        public static bool IsOpen => instance != null && (instance.settingsOpen || instance.setupOpen || instance.menuOpen);

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            SetFocus(false);
            if (instance == this)
            {
                instance = null;
            }
        }

        public static void ShowSettings()
        {
            if (instance != null)
            {
                instance.OpenSettings();
            }
        }

        private void OpenSettings()
        {
            settingsOpen = true;
            RefreshDevices();
            VoiceClient.Instance?.Ask(VoiceAsk.List, 0L);
            SetFocus(true);
        }

        private void SetFocus(bool on)
        {
            if (on == holdsFocus)
            {
                return;
            }
            holdsFocus = on;
            if (on)
            {
                UiFocus.Open();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                UiFocus.Close();
                PlayerPrefs.Save();
            }
        }

        private void RefreshDevices()
        {
            devices = MicSource.Devices();
            nextDeviceScan = Time.unscaledTime + 2f;
        }

        private void Update()
        {
            VoiceClient client = VoiceClient.Instance;
            if (client == null)
            {
                return;
            }
            bool inWorld = client.Connected && NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null;
            if (inWorld && !VoiceSettings.SetupDone && !setupOpen && VoiceSettings.VoiceOn && !UiFocus.IsOpen && !IsCommandLineTest())
            {
                setupOpen = true;
                RefreshDevices();
                SetFocus(true);
            }
            if (inWorld && !IsOpen && client.MenuPressed && Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen)
            {
                OpenMenu();
            }
            if ((menuOpen || settingsOpen || setupOpen) && !inWorld)
            {
                CloseAll();
            }
            if ((menuOpen) && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseAll();
            }
            if (settingsOpen && Time.unscaledTime >= nextDeviceScan)
            {
                RefreshDevices();
            }
        }

        private static bool IsCommandLineTest()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-voicetone" || args[i] == "-autoclient" || args[i] == "-novoiceui")
                {
                    return true;
                }
            }
            return false;
        }

        private void CloseAll()
        {
            if (setupOpen)
            {
                VoiceSettings.SetupDone = true;
            }
            if (VoiceClient.Instance != null)
            {
                VoiceClient.Instance.HearMyself = false;
            }
            setupOpen = settingsOpen = menuOpen = false;
            SetFocus(false);
        }

        private void LateUpdate()
        {
            useGUILayout = IsOpen;
        }

        // ---------------------------------------------------------------- the player you look at

        private void OpenMenu()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }
            float best = AimDegrees;
            bool found = false;
            ulong who = 0;
            foreach (System.Collections.Generic.KeyValuePair<ulong, NetworkObject> pair in PlayerRegistry.All)
            {
                if (pair.Value == null || pair.Key == NetworkManager.Singleton.LocalClientId)
                {
                    continue;
                }
                Vector3 to = pair.Value.transform.position + Vector3.up * 1.2f - cam.transform.position;
                if (to.magnitude > Reach)
                {
                    continue;
                }
                float angle = Vector3.Angle(cam.transform.forward, to);
                if (angle < best)
                {
                    best = angle;
                    who = pair.Key;
                    found = true;
                }
            }
            if (!found)
            {
                GameMessages.Show("Look at a player first.");
                return;
            }
            menuClient = who;
            PlayerIdentity identity = PlayerRegistry.Get(who).GetComponent<PlayerIdentity>();
            menuName = identity != null && identity.DisplayName.Length > 0 ? identity.DisplayName : "this player";
            menuOpen = true;
            VoiceClient.Instance.Ask(VoiceAsk.List, 0L);
            SetFocus(true);
        }

        private bool IsMuted(ulong client)
        {
            VoiceMuteView[] mutes = VoiceClient.Instance.Info.mutes;
            for (int i = 0; i < mutes.Length; i++)
            {
                if (mutes[i].client == (long)client)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- drawing

        private void OnGUI()
        {
            VoiceClient client = VoiceClient.Instance;
            if (client == null)
            {
                return;
            }
            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight) * UiPrefs.Scale;
            if (Event.current.type == EventType.Repaint || IsOpen)
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            }
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            if (VoiceDiag.Overlay && VoiceDiag.OverlayText.Length > 0)
            {
                GUI.Label(new Rect(10f, 10f, Mathf.Min(width - 20f, 1400f), 400f), VoiceDiag.OverlayText);
            }
            if (client.Transmitting && !IsOpen && Event.current.type == EventType.Repaint)
            {
                DrawMark(width, height);
            }
            if (!IsOpen || !useGUILayout)
            {
                return;
            }
            if (menuOpen)
            {
                GUI.Window(7101, new Rect((width - 300f) * 0.5f, (height - 250f) * 0.5f, 300f, 250f), DrawMenu, "Player");
            }
            else if (setupOpen)
            {
                float tall = Mathf.Min(560f, height - 16f);
                GUI.Window(7102, new Rect((width - Width) * 0.5f, (height - tall) * 0.5f, Width, tall), DrawSetup, "Voice chat");
            }
            else if (settingsOpen)
            {
                float tall = Mathf.Min(720f, height - 16f);
                GUI.Window(7103, new Rect((width - Width) * 0.5f, (height - tall) * 0.5f, Width, tall), DrawSettings, "Voice chat settings");
            }
        }

        private void DrawMark(float width, float height)
        {
            if (markStyle == null)
            {
                markStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                markStyle.normal.textColor = Color.white;
            }
            Rect box = new Rect(width * 0.5f - 60f, height - 56f, 120f, 26f);
            GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0.1f, 0.5f, 0.2f, 0.75f), 0f, 8f);
            GUI.Label(box, "Talking", markStyle);
        }

        private void DrawMenu(int id)
        {
            GUILayout.Label(menuName);
            bool muted = IsMuted(menuClient);
            if (GUILayout.Button(muted ? "Unmute voice" : "Mute voice", GUILayout.Height(34f)))
            {
                VoiceClient.Instance.Ask(muted ? VoiceAsk.Unmute : VoiceAsk.Mute, (long)menuClient);
                CloseAll();
            }
            if (GUILayout.Button("Block (voice, calls and texts)", GUILayout.Height(34f)))
            {
                VoiceClient.Instance.Ask(VoiceAsk.Block, (long)menuClient);
                CloseAll();
            }
            if (GUILayout.Button("Report", GUILayout.Height(34f)))
            {
                VoiceClient.Instance.Ask(VoiceAsk.Report, (long)menuClient);
                CloseAll();
            }
            if (GUILayout.Button("Close", GUILayout.Height(30f)))
            {
                CloseAll();
            }
        }

        private void DrawSetup(int id)
        {
            VoiceClient client = VoiceClient.Instance;
            GUILayout.Label("Talk to the people around you. Pick how your microphone is used and test it. All of this is in the settings later too.");
            GUILayout.Space(6f);
            DrawModeAndDevice(client);
            GUILayout.Space(6f);
            DrawTest(client);
            GUILayout.FlexibleSpace();
            if (client.Problem.Length > 0)
            {
                GUILayout.Label(client.Problem);
            }
            if (GUILayout.Button("Done", GUILayout.Height(34f)))
            {
                CloseAll();
            }
            if (GUILayout.Button("No voice for now (listen only)"))
            {
                VoiceSettings.VoiceOn = false;
                CloseAll();
            }
        }

        private void DrawSettings(int id)
        {
            VoiceClient client = VoiceClient.Instance;
            scroll = GUILayout.BeginScrollView(scroll);
            bool on = VoiceSettings.VoiceOn;
            bool newOn = GUILayout.Toggle(on, " Voice chat on (off = listen only, the microphone is never opened)");
            if (newOn != on)
            {
                VoiceSettings.VoiceOn = newOn;
            }
            GUILayout.Space(6f);
            DrawModeAndDevice(client);
            GUILayout.Space(6f);
            VoiceSettings.InputVolume = Slider("Microphone volume", VoiceSettings.InputVolume, 0f, 3f);
            VoiceSettings.OutputVolume = Slider("Voices of others (the same slider as in the Sound tab)", VoiceSettings.OutputVolume, 0f, CityGame.Audio.GameAudio.MaxVoice);
            DrawTest(client);
            GUILayout.Space(10f);
            GUILayout.Label("People you muted");
            VoiceMuteView[] mutes = client.Info.mutes;
            if (mutes.Length == 0)
            {
                GUILayout.Label("Nobody.");
            }
            for (int i = 0; i < mutes.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(mutes[i].name);
                if (GUILayout.Button("Unmute", GUILayout.Width(90f)))
                {
                    client.Ask(VoiceAsk.UnmuteAccount, mutes[i].account);
                }
                GUILayout.EndHorizontal();
            }
            if (client.Info.serverMuted)
            {
                GUILayout.Label("A moderator has switched your voice off for now.");
            }
            GUILayout.EndScrollView();
            if (client.Problem.Length > 0)
            {
                GUILayout.Label(client.Problem);
            }
            if (GUILayout.Button("Close"))
            {
                CloseAll();
            }
        }

        private void DrawModeAndDevice(VoiceClient client)
        {
            int mode = (int)VoiceSettings.Mode;
            int newMode = GUILayout.Toolbar(mode, ModeNames);
            if (newMode != mode)
            {
                VoiceSettings.Mode = (MicMode)newMode;
            }
            if (newMode == 0)
            {
                GUILayout.Label("Hold " + InputLabels.Key("Player/PushToTalk") + " to talk (change it on the Controls page). The key also works while driving.");
            }
            else if (newMode == 2)
            {
                float threshold = Slider("Voice activation level", VoiceSettings.Threshold, 0f, 1f);
                VoiceSettings.Threshold = threshold;
            }
            bool gate = VoiceSettings.NoiseGate;
            if (GUILayout.Toggle(gate, " Noise gate (cuts the sound between words)") != gate)
            {
                VoiceSettings.NoiseGate = !gate;
            }
            GUILayout.Label("Microphone");
            string current = VoiceSettings.Device;
            if (devices.Length == 0)
            {
                GUILayout.Label("No microphone found.");
            }
            if (GUILayout.Toggle(current.Length == 0 && devices.Length > 0, " System default") && current.Length != 0)
            {
                VoiceSettings.Device = string.Empty;
                client.RestartMic();
            }
            for (int i = 0; i < devices.Length; i++)
            {
                if (GUILayout.Toggle(current == devices[i], " " + devices[i]) && current != devices[i])
                {
                    VoiceSettings.Device = devices[i];
                    client.RestartMic();
                }
            }
        }

        private void DrawTest(VoiceClient client)
        {
            GUILayout.Label("Microphone level");
            GUILayout.Label(client.MicInfo + (client.Problem.Length > 0 ? " - " + client.Problem : string.Empty));
            Rect bar = GUILayoutUtility.GetRect(10f, 16f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.5f), 0f, 0f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * client.Level, bar.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                client.Level >= VoiceSettings.Threshold ? new Color(0.3f, 0.8f, 0.3f) : new Color(0.7f, 0.7f, 0.3f), 0f, 0f);
            if (VoiceSettings.Mode == MicMode.VoiceActivation)
            {
                float x = bar.x + bar.width * VoiceSettings.Threshold;
                GUI.DrawTexture(new Rect(x - 1f, bar.y - 2f, 2f, bar.height + 4f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Color.white, 0f, 0f);
            }
            bool hear = client.HearMyself;
            bool wantHear = GUILayout.Toggle(hear, " Hear myself (a short delay; use headphones)");
            if (wantHear != hear)
            {
                client.HearMyself = wantHear;
            }
        }

        private static float Slider(string label, float value, float min, float max)
        {
            GUILayout.Label(label + ": " + Mathf.RoundToInt(value * 100f) + " %");
            return GUILayout.HorizontalSlider(value, min, max);
        }
    }
}
