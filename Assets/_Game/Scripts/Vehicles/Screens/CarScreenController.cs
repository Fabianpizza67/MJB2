using CityGame.Core;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// The local player's car screens: lights them when they sit down, keeps the navigation going and lets the two people in front use the
    /// centre screen. The same key that gives the phone the mouse (left Alt, left shoulder) does it here while the phone is away; the screen
    /// then also appears large in front of the player. Outside a car this does nothing at all.
    /// </summary>
    public sealed class CarScreenController : MonoBehaviour
    {
        private const float NavigationSeconds = 0.25f;
        private const float StickOn = 0.55f;
        private const float RepeatFirst = 0.4f;
        private const float RepeatNext = 0.14f;
        private const float ScrollSpeed = 500f;
        private const float PanelHeight = 0.46f;

        private readonly PhoneUi ui = new PhoneUi();
        private readonly CarDisplays displays = new CarDisplays();
        private InputAction mouseAction;
        private InputAction navigateAction;
        private InputAction confirmAction;
        private InputAction backAction;
        private InputAction scrollAction;
        private InputAction escapeAction;
        private VehicleNet car;
        private GraphicsPreset shownQuality;
        private int shownConfig;
        private bool focused;
        private bool byController;
        private Vector2 heldDirection;
        private float nextRepeat;
        private float nextNavigation;
        private string hint = string.Empty;

        public static CarScreenController Instance { get; private set; }

        public CarScreen Screen { get; private set; }

        public CarDisplays Displays => displays;

        public bool IsFocused => focused;

        /// <summary>Only the two people in front can reach the screen; people in the back just see it.</summary>
        public bool CanUse => car != null && Screen.Kind != VehicleScreen.None && car.IsSpawned && car.Seats.SeatOf(car.NetworkManager.LocalClientId) <= 1;

        /// <summary>A ringing phone does not have to come out: the car screen in front of the player shows the call.</summary>
        public static bool ShowsCalls => Instance != null && Instance.CanUse && Instance.Screen.Kind != VehicleScreen.Small && CarScreen.PhoneLinked;

        public string Hint => CanUse ? hint : null;

        public void Init(InputActionAsset controls)
        {
            Instance = this;
            useGUILayout = false;
            Screen = new CarScreen();
            InputActionMap map = controls.FindActionMap("Phone", true);
            mouseAction = map.FindAction("UseMouse", true);
            navigateAction = map.FindAction("Navigate", true);
            confirmAction = map.FindAction("Confirm", true);
            backAction = map.FindAction("Back", true);
            scrollAction = map.FindAction("Scroll", true);
            escapeAction = controls.FindAction("System/ReleaseCursor", true);
        }

        private void OnDestroy()
        {
            SetFocus(false);
            displays.Release();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            VehicleNet now = VehicleNet.LocalVehicle;
            if (now != car || now != null && (shownQuality != QualityTier.Current || shownConfig != VehicleConfigStore.Generation || displays.Car == null))
            {
                Use(now);
            }
            if (car == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextNavigation)
            {
                nextNavigation = Time.unscaledTime + NavigationSeconds;
                Screen.Tick();
                if (NeedsMap)
                {
                    Screen.Map.Prepare(car.Shown.position);
                }
                if (Screen.Kind >= VehicleScreen.Centre)
                {
                    Vector3 at = car.Shown.position;
                    Screen.Navigator.Update(new Vector2(at.x, at.z), Time.unscaledTimeAsDouble);
                }
            }
            UpdateFocus();
        }

        /// <summary>The map picture is only made once something on the screens shows a map.</summary>
        private bool NeedsMap => car.Model.driver_map || Screen.Kind == VehicleScreen.Big && Screen.Open == null || Screen.Open == CarTile.Navigation;

        private void Use(VehicleNet now)
        {
            bool sameCar = now == car && now != null;
            shownQuality = QualityTier.Current;
            shownConfig = VehicleConfigStore.Generation;
            if (!sameCar)
            {
                SetFocus(false);
                car = now;
                Screen.Use(now);
                Screen.Map.Forget();
                if (now != null && PhoneClient.Me != null)
                {
                    // The phone links by itself: ask for its calls and texts once.
                    PhoneClient.Ask(PhoneOp.Open);
                }
                hint = "Car screen: " + Keys(mouseAction);
            }
            displays.Show(now);
        }

        // ---------------------------------------------------------------- mouse and controller

        private static bool PhoneOpen => PhoneController.Local != null && PhoneController.Local.IsOpen;

        private void UpdateFocus()
        {
            if (focused && (PhoneOpen || PhoneFocus.OtherWindowOpen || !CanUse))
            {
                SetFocus(false);
            }
            if (!PhoneOpen && CanUse && !ui.Typing && mouseAction.WasPressedThisFrame() && !PhoneFocus.OtherWindowOpen)
            {
                byController = mouseAction.activeControl != null && mouseAction.activeControl.device is Gamepad;
                SetFocus(!focused);
            }
            if (!focused)
            {
                return;
            }
            if (ui.UsesController != byController && (byController || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
            {
                byController = ui.UsesController;
            }
            UpdateController();
            if (focused && escapeAction.WasPressedThisFrame())
            {
                if (ui.Typing)
                {
                    ui.StopTyping();
                }
                else if (!Screen.Back(ui))
                {
                    SetFocus(false);
                }
            }
            if (focused)
            {
                PhoneFocus.Set(true, ui.Typing || byController);
            }
        }

        private void UpdateController()
        {
            Vector2 stick = navigateAction.ReadValue<Vector2>();
            Vector2 direction = Vector2.zero;
            if (stick.magnitude > StickOn)
            {
                direction = Mathf.Abs(stick.x) > Mathf.Abs(stick.y) ? new Vector2(Mathf.Sign(stick.x), 0f) : new Vector2(0f, Mathf.Sign(stick.y));
            }
            if (direction != heldDirection)
            {
                heldDirection = direction;
                nextRepeat = Time.unscaledTime + RepeatFirst;
                Move(direction);
            }
            else if (direction != Vector2.zero && Time.unscaledTime >= nextRepeat)
            {
                nextRepeat = Time.unscaledTime + RepeatNext;
                Move(direction);
            }
            if (confirmAction.WasPressedThisFrame())
            {
                byController = true;
                ui.Confirm();
            }
            if (backAction.WasPressedThisFrame() && !Screen.Back(ui))
            {
                SetFocus(false);
                return;
            }
            float scroll = scrollAction.ReadValue<float>();
            if (Mathf.Abs(scroll) > 0.2f)
            {
                ui.Scroll(-scroll * ScrollSpeed * Time.unscaledDeltaTime);
            }
        }

        private void Move(Vector2 direction)
        {
            if (direction != Vector2.zero)
            {
                byController = true;
                ui.Navigate(direction);
            }
        }

        public void SetFocus(bool on)
        {
            bool wanted = on && CanUse;
            if (wanted == focused)
            {
                return;
            }
            focused = wanted;
            heldDirection = Vector2.zero;
            // When the phone came out it has taken the mouse already, or left it alone on purpose.
            if (focused || !PhoneOpen)
            {
                PhoneFocus.Set(focused, focused && byController);
            }
        }

        private static string Keys(InputAction action)
        {
            return action.GetBindingDisplayString(0) + (Gamepad.current != null ? " / " + action.GetBindingDisplayString(1) : string.Empty);
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>Where the large copy is while the player uses the screen: low in the middle, over the dashboard.</summary>
        public static Rect Panel(VehicleScreen kind, float screenWidth, float screenHeight, float uiScale, out float unit)
        {
            Vector2 size = CarScreen.SizeOf(kind);
            unit = Mathf.Min(screenHeight * PanelHeight * uiScale / size.y, screenHeight * 0.9f / size.y, screenWidth * 0.9f / size.x);
            return new Rect((screenWidth - size.x * unit) * 0.5f, screenHeight - (size.y + 14f) * unit, size.x * unit, size.y * unit);
        }

        private void OnGUI()
        {
            if (car == null || !car.IsSpawned)
            {
                return;
            }
            displays.Paint(Screen);
            if (!focused)
            {
                return;
            }
            Rect place = Panel(Screen.Kind, UnityEngine.Screen.width, UnityEngine.Screen.height, UiPrefs.Scale, out float unit);
            Vector2 size = CarScreen.SizeOf(Screen.Kind);
            Matrix4x4 previous = GUI.matrix;
            GUI.depth = -9;
            GUI.matrix = Matrix4x4.TRS(new Vector3(place.x, place.y, 0f), Quaternion.identity, new Vector3(unit, unit, 1f));
            ui.Begin(new Rect(0f, 0f, size.x, size.y), true);
            ui.Fill(new Rect(-7f, -7f, size.x + 14f, size.y + 14f), new Color(0.02f, 0.02f, 0.03f), 8f);
            Screen.Draw(ui);
            ui.End();
            GUI.matrix = previous;
        }
    }
}
