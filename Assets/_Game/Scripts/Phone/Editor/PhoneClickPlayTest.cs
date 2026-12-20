using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Core;
using CityGame.Phones.UI;
using CityGame.Player;
using CityGame.Settings;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CityGame.Phones.EditorTools
{
    /// <summary>
    /// City/Run Phone Click Play Test: uses the phone like a player does, with key presses and mouse events that go through the game view. On
    /// foot and in a car, with the speed readout and the car keys panel on and off, on High, Medium and Low: opens the phone with P, takes the
    /// mouse with left Alt, clicks every app icon, a control in every app, back and home. Then list rows, text fields and the controller, and
    /// pasting and typing links (PhoneClickPlayTest.Text.cs). The last console line is "PHONE CLICK PLAYTEST PASS/FAIL".
    /// </summary>
    [InitializeOnLoad]
    public static partial class PhoneClickPlayTest
    {
        private const string RunningKey = "CityGame.PhoneClickPlayTest.Running";

        private static readonly List<string> Failures = new List<string>();
        private static int checks;
        private static string where = string.Empty;
        private static VehicleEntry car;
        private static string lastClick = string.Empty;

        static PhoneClickPlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Run Phone Click Play Test", priority = 106)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the phone click play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;
        private static PlayerController Player => PlayerRegistry.Get(Me).GetComponent<PlayerController>();
        private static PhoneController Phone => PhoneController.Local;
        private static PhoneUi Ui => Phone.Window.Ui;

        private static async void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            Failures.Clear();
            checks = 0;
            Application.runInBackground = true;
            int quality = QualitySettings.GetQualityLevel();
            bool readout = VehicleClientSettings.SpeedReadout;
            bool panel = VehicleClientSettings.KeysPanel;
            InputSettings input = InputSystem.settings;
            InputSettings.BackgroundBehavior background = input.backgroundBehavior;
            InputSettings.EditorInputBehaviorInPlayMode editorInput = input.editorInputBehaviorInPlayMode;
            Keyboard keyboard = null;
            Gamepad pad = null;
            try
            {
                // Nobody has to look at the editor: pretend keys count while its window is in the background.
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>("Test keyboard");
                await Until(() => Net != null, "network");
                await Task.Delay(1000);
                Net.StartHost();
                await Until(() => PlayerRegistry.Get(Me) != null && PhoneClient.Me != null && Phone != null && VehicleService.Exists && VehicleWorldNet.Instance != null, "host with a phone");
                await Until(() => CharacterService.Current.Find(Me) != null && CharacterService.Current.Find(Me).inWorld, "own character in the world");
                VehicleNet.TestThrottle = 0f;
                PhoneClient.Ask(PhoneOp.Open);
                await Task.Delay(500);
                PhoneClient.AskNumber(PhoneOp.AddContact, "06-11112222", "Click Test");
                await Until(() => PhoneClient.Contacts.Length > 0, "a contact to click on");

                GraphicsPreset[] presets = { GraphicsPreset.High, GraphicsPreset.Medium, GraphicsPreset.Low };
                for (int i = 0; i < presets.Length; i++)
                {
                    QualitySettings.SetQualityLevel(LevelOf(presets[i], quality), true);
                    where = "on foot, " + presets[i];
                    await Frames(5);
                    await UsePhone(keyboard);
                }
                await Details(keyboard);
                await PhoneTexts(keyboard);
                await SitDown();
                for (int i = 0; i < presets.Length; i++)
                {
                    QualitySettings.SetQualityLevel(LevelOf(presets[i], quality), true);
                    for (int huds = 0; huds < 4; huds++)
                    {
                        VehicleClientSettings.SpeedReadout = (huds & 1) != 0;
                        bool wanted = (huds & 2) != 0;
                        if (VehicleClientSettings.KeysPanel != wanted)
                        {
                            await Press(keyboard, Key.Tab);
                        }
                        where = "in a car, " + presets[i] + ", readout " + ((huds & 1) != 0 ? "on" : "off") + ", keys panel " + (wanted ? "open" : "closed");
                        Check(VehicleClientSettings.KeysPanel == wanted, "Tab opens and closes the keys panel");
                        await Frames(5);
                        await UsePhone(keyboard);
                    }
                }
                await Details(keyboard);
                await CarScreenTexts(keyboard);
                pad = InputSystem.AddDevice<Gamepad>("Test controller");
                where = "controller, in a car";
                await UseController(pad);
                car.net.ServerSetSeats(VehicleSeats.None);
                await Until(() => Player.Mount == null, "out of the car");
                where = "controller, on foot";
                await UseController(pad);
                await ControllerTexts(pad, keyboard);
            }
            catch (Exception e)
            {
                Failures.Add(where + ": threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
            }
            finally
            {
                if (keyboard != null)
                {
                    InputSystem.RemoveDevice(keyboard);
                }
                if (pad != null)
                {
                    InputSystem.RemoveDevice(pad);
                }
                input.backgroundBehavior = background;
                input.editorInputBehaviorInPlayMode = editorInput;
                VehicleNet.TestThrottle = float.NaN;
                VehicleClientSettings.SpeedReadout = readout;
                VehicleClientSettings.KeysPanel = panel;
                QualitySettings.SetQualityLevel(quality, true);
                car = null;
            }
            string text = (Failures.Count == 0 ? "PHONE CLICK PLAYTEST PASS (" : "PHONE CLICK PLAYTEST FAIL (") + checks + " checks, " + Failures.Count + " failed)";
            if (Failures.Count == 0)
            {
                Debug.Log(text);
            }
            else
            {
                Debug.LogError(text + "\n - " + string.Join("\n - ", Failures));
            }
            EditorApplication.isPlaying = false;
        }

        private static void Check(bool good, string what)
        {
            checks++;
            if (!good)
            {
                Failures.Add(where + ": " + what + "   [" + lastClick + "]");
            }
        }

        private static async Task Until(Func<bool> condition, string what, float seconds = 30f)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (!condition())
            {
                if (EditorApplication.timeSinceStartup > end)
                {
                    throw new TimeoutException("waited too long for: " + what);
                }
                await Task.Delay(15);
            }
        }

        /// <summary>Like Until, but without giving up the whole test.</summary>
        private static async Task<bool> Soon(Func<bool> condition, float seconds = 2f)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (!condition() && EditorApplication.timeSinceStartup < end)
            {
                await Task.Delay(15);
            }
            return condition();
        }

        private static async Task Frames(int count)
        {
            int end = Time.frameCount + count;
            await Until(() => Time.frameCount >= end, "frames go on");
        }

        private static int LevelOf(GraphicsPreset preset, int otherwise)
        {
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                if (QualityTier.ForLevel(i) == preset)
                {
                    return i;
                }
            }
            return otherwise;
        }

        // ---------------------------------------------------------------- hands

        private static async Task Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            await Frames(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await Frames(2);
        }

        private static async Task Press(Gamepad pad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
            await Frames(2);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            await Frames(3);
        }

        /// <summary>
        /// Hands an event to the game window. Only from the editor's own update: events queued inside a game frame (where the awaits of this
        /// test go on) never arrive.
        /// </summary>
        private static Task Send(Event e)
        {
            TaskCompletionSource<bool> sent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Once()
            {
                EditorApplication.update -= Once;
                EditorGUIUtility.QueueGameViewInputEvent(e);
                sent.SetResult(true);
            }
            EditorApplication.update += Once;
            return sent.Task;
        }

        /// <summary>A mouse button down and up at a place on the phone's screen, with Alt held like a player may do.</summary>
        private static async Task Click(Vector2 at)
        {
            Vector2 pixel = Phone.Window.ToPixels(at);
            string before = State();
            await Send(new Event { type = EventType.MouseDown, button = 0, clickCount = 1, mousePosition = pixel, modifiers = EventModifiers.Alt });
            await Frames(2);
            string held = State();
            await Send(new Event { type = EventType.MouseUp, button = 0, clickCount = 1, mousePosition = pixel, modifiers = EventModifiers.Alt });
            await Frames(3);
            lastClick = "click at " + pixel + "; before " + before + "; held " + held + "; after " + State();
        }

        /// <summary>What can get in the way of a click, for the line of a failed check: frame time, focus, the real mouse and what the phone saw.</summary>
        private static string State()
        {
            System.Reflection.FieldInfo pressed = typeof(PhoneUi).GetField("pressed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            System.Reflection.FieldInfo dragging = typeof(PhoneUi).GetField("dragging", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            string mice = string.Empty;
            foreach (InputDevice device in InputSystem.devices)
            {
                if (device is Mouse m)
                {
                    mice += m.position.ReadValue() + (m.leftButton.isPressed ? "L" : "-") + (m.rightButton.isPressed ? "R" : "-");
                }
            }
            return "f" + Time.frameCount + " dt" + (Time.unscaledDeltaTime * 1000f).ToString("0") + " focus " + Phone.IsFocused + " active " + UnityEditorInternal.InternalEditorUtility.isApplicationActive
                + " win " + (EditorWindow.focusedWindow != null ? EditorWindow.focusedWindow.GetType().Name : "none") + " pressed " + pressed.GetValue(Ui) + " drag " + dragging.GetValue(Ui)
                + " size " + Screen.width + "x" + Screen.height + " mouse " + mice;
        }

        private static Rect HomeBar => new Rect((PhoneWindow.Width - 2f * PhoneWindow.Bezel) * 0.5f - 60f, PhoneWindow.Height - 2f * PhoneWindow.Bezel - 36f, 120f, 30f);

        private static Rect BackArrow => new Rect(14f, PhoneWindow.Height - 2f * PhoneWindow.Bezel - 38f, 44f, 34f);

        /// <summary>Clicks a control of the open page (0 = the first one) and tells whether exactly that did something.</summary>
        private static async Task<bool> ClickTarget(int index)
        {
            if (index >= Ui.TargetCount)
            {
                return false;
            }
            int before = Ui.Uses;
            await Click(Ui.TargetAt(index).center);
            return Ui.Uses == before + 1;
        }

        // ---------------------------------------------------------------- the phone

        private static async Task OpenWithKeys(Keyboard keyboard)
        {
            if (!Phone.IsOpen)
            {
                await Press(keyboard, Key.P);
            }
            Check(Phone.IsOpen && !Phone.IsFocused, "P takes the phone out");
            await Press(keyboard, Key.LeftAlt);
            Check(Phone.IsFocused && PhoneFocus.Active, "left Alt gives the phone the mouse");
            Check(Cursor.lockState == CursorLockMode.None, "the cursor is free");
            Phone.Window.Home();
            await Frames(3);
        }

        /// <summary>The icons on the home screen, in the order they are drawn.</summary>
        private static List<string> Icons()
        {
            List<string> icons = new List<string>();
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                if (PhoneClient.Installed.Contains(PhoneApps.All[i].id))
                {
                    icons.Add(PhoneApps.All[i].id);
                }
            }
            return icons;
        }

        private static async Task UsePhone(Keyboard keyboard)
        {
            await OpenWithKeys(keyboard);
            List<string> icons = Icons();
            Check(icons.Count >= 9 && (car == null || icons.Count > 9), "all apps are on the home screen (" + icons.Count + ")");
            for (int i = 0; i < icons.Count; i++)
            {
                string app = icons[i];
                await ClickTarget(i);
                Check(Phone.Window.OpenApp == app, "a click on the icon opens " + app);
                // The test goes on inside the app even when the icon did not work.
                Phone.Window.Open(app);
                await Frames(4);
                await Inside(app);
                if (i % 2 == 0)
                {
                    await Click(HomeBar.center);
                }
                else
                {
                    for (int step = 0; step < 3 && Phone.Window.OpenApp != null; step++)
                    {
                        await Click(BackArrow.center);
                    }
                }
                Check(Phone.Window.OpenApp == null, (i % 2 == 0 ? "the home bar" : "the back arrow") + " leaves " + app);
                Phone.Window.Home();
                await Frames(2);
            }
            await Press(keyboard, Key.LeftAlt);
            Check(!Phone.IsFocused, "left Alt gives the mouse back");
            await Press(keyboard, Key.P);
            Check(!Phone.IsOpen, "P puts the phone away");
        }

        /// <summary>One control in every app, with what it has to do.</summary>
        private static async Task Inside(string app)
        {
            switch (app)
            {
                case PhoneApps.Bank:
                    // Only to look at: it has no controls of its own.
                    await Soon(() => PhoneClient.Bank != null);
                    break;
                case PhoneApps.Store:
                    // The first app that can be removed, and back again.
                    int had = PhoneClient.Installed.Count;
                    Check(await ClickTarget(0) && await Soon(() => PhoneClient.Installed.Count == had - 1), "store: Remove takes an app off");
                    await Frames(3);
                    Check(await ClickTarget(0) && await Soon(() => PhoneClient.Installed.Count == had), "store: Get puts it back");
                    break;
                case PhoneApps.Settings:
                    bool silent = PhoneClient.Me.silent;
                    Check(await ClickTarget(0) && await Soon(() => PhoneClient.Me.silent != silent), "settings: the silent switch works");
                    Check(await ClickTarget(0) && await Soon(() => PhoneClient.Me.silent == silent), "settings: and switches back");
                    break;
                case PhoneApps.Radio:
                    Check(await ClickTarget(0) && (PhoneRadio.State == RadioState.Failed || PhoneRadio.State == RadioState.Loading), "radio: Play answers");
                    Check(await ClickTarget(1) && PhoneRadio.State == RadioState.Off, "radio: Stop answers");
                    break;
                default:
                    await Soon(() => Ui.TargetCount > 2);
                    Check(await ClickTarget(0), app + ": a click on its first button does something");
                    break;
            }
        }

        /// <summary>List rows, text fields and what comes after them.</summary>
        private static async Task Details(Keyboard keyboard)
        {
            where += ", details";
            await OpenWithKeys(keyboard);
            Phone.Window.Open(PhoneApps.Contacts);
            await Frames(4);
            int before = Ui.TargetCount;
            // Share, Add, then the rows; a chosen contact has five buttons.
            Check(await ClickTarget(2) && await Soon(() => Ui.TargetCount != before), "contacts: a click on a row opens it");
            await Click(BackArrow.center);
            Check(Ui.TargetCount == before && Phone.Window.OpenApp == PhoneApps.Contacts, "contacts: back goes to the list");
            Check(await ClickTarget(1), "contacts: Add opens the form");
            await Click(new Vector2(150f, 28f + 46f + 42f));
            Check(Ui.Typing, "contacts: a click in the name field puts the cursor there");
            await Type("Joe");
            Check(UiFocus.IsOpen && !PhoneFocus.CanMove, "typing keeps the legs (and the car) still");
            Check(FocusedText() == "Joe", "contacts: typed letters arrive (" + FocusedText() + ")");
            await Click(HomeBar.center);
            await Press(keyboard, Key.LeftAlt);
            await Press(keyboard, Key.P);
            Check(!Phone.IsOpen && !UiFocus.IsOpen, "the phone is away and nothing keeps the controls");
        }

        private static async Task UseController(Gamepad pad)
        {
            await Press(pad, GamepadButton.RightStick);
            Check(Phone.IsOpen && Phone.IsFocused, "the stick press takes the phone out with the controls on it");
            List<string> icons = Icons();
            for (int i = 0; i < icons.Count; i++)
            {
                Phone.Window.Home();
                await Frames(3);
                await Choose(pad, i);
                await Press(pad, GamepadButton.South);
                Check(Phone.Window.OpenApp == icons[i], "confirm opens " + icons[i]);
                if (icons[i] == PhoneApps.Bank)
                {
                    continue;
                }
                Phone.Window.Open(icons[i]);
                await Frames(4);
                await Soon(() => Ui.TargetCount > 2);
                // A button that changes nothing for the next round; the store and the settings have their own order.
                int uses = Ui.Uses;
                await Choose(pad, icons[i] == PhoneApps.Store ? Ui.TargetCount - 1 : 0);
                await Press(pad, GamepadButton.South);
                Check(Ui.Uses == uses + 1, "confirm works inside " + icons[i]);
                if (icons[i] == PhoneApps.Settings)
                {
                    await Press(pad, GamepadButton.South);
                }
                if (Ui.Editing)
                {
                    Phone.Window.Back();
                }
            }
            PhoneRadio.Stop();
            Phone.Window.Home();
            await Press(pad, GamepadButton.East);
            Check(!Phone.IsOpen && !UiFocus.IsOpen, "the back button puts the phone away");
        }

        /// <summary>Walks to a control with the d-pad, as far as the pad can bring it.</summary>
        private static async Task Choose(Gamepad pad, int index)
        {
            await Press(pad, GamepadButton.DpadUp);
            for (int i = 0; i < 40 && index < Ui.TargetCount && (Ui.Pointer - Ui.TargetAt(index).center).sqrMagnitude > 1f; i++)
            {
                Vector2 to = Ui.TargetAt(index).center - Ui.Pointer;
                GamepadButton way = Mathf.Abs(to.y) > 20f ? to.y > 0f ? GamepadButton.DpadDown : GamepadButton.DpadUp
                    : to.x > 0f ? GamepadButton.DpadRight : GamepadButton.DpadLeft;
                await Press(pad, way);
            }
        }

        /// <summary>The local player behind the wheel of an own car with a brand app and a screen.</summary>
        private static async Task SitDown()
        {
            Vector3 place = VehicleTestAreaLayout.World(VehicleTestAreaLayout.ArrivalLocal) + new Vector3(0f, 0.1f, 14f);
            Player.ServerTeleport(place + new Vector3(0f, 0f, -8f), 0f);
            int model = VehicleConfigStore.Current.ModelIndex("corvane_halden");
            car = VehicleService.Current.Create(VehicleService.OwnerIdOf(Me), CharacterService.Current.Find(Me).record.citizenNumber, model, 3, place, 0f, false);
            await Until(() => car.net != null && car.net.IsSpawned, "a car");
            VehicleSeats seats = VehicleSeats.None;
            seats[0] = Me;
            car.net.ServerSetSeats(seats);
            await Until(() => Player.Mount != null && VehicleNet.LocalVehicle == car.net, "seated");
            await Task.Delay(1300);
            // A brand's app does not come by itself: the owner gets it in the App store.
            PhoneClient.AskText(PhoneOp.InstallApp, "car_corvane");
            await Soon(() => Icons().Count > 9, 10f);
            Check(Icons().Count > 9, "the brand's app is there (server: " + string.Join(", ", PhoneCars.AppsOf(PhoneService.Current.Find(Me))) + "; phone: " + string.Join(", ", Icons()) + ")");
        }
    }
}
