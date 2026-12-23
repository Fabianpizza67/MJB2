using CityGame.Core;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// Everything inside a car that the local player uses by looking at it: the centre screen and the buttons on the dashboard, the doors and
    /// the steering wheel. A small dot shows that there is something to press; the click action (left mouse, controller west) presses it, and
    /// holding it while looking around drags a list or the map. The view is never taken away. Outside a car this does nothing at all.
    /// </summary>
    public sealed class CarScreenController : MonoBehaviour
    {
        private const float NavigationSeconds = 0.25f;
        private const float DragUnits = 12f;
        private const float WheelUnits = 40f;
        private const float RadioSeconds = 0.5f;

        private readonly CarDisplays displays = new CarDisplays();
        private readonly CarScreenTyping typing = new CarScreenTyping();
        private const float ArrivedSeconds = 15f;
        private float arrivedSince = -1f;
        private InputAction clickAction;
        private InputAction scrollAction;
        private VehicleNet car;
        private GraphicsPreset shownQuality;
        private int shownConfig;
        private float nextNavigation;
        private float nextRadio;
        private float controlSince;
        private bool held;
        private bool heldOnScreen;
        private bool dragging;
        private Vector2 downAt;
        private Vector2 last;
        private int themeVersion;
        private GUIStyle labelStyle;

        public static CarScreenController Instance { get; private set; }

        public CarScreen Screen { get; private set; }

        public CarDisplays Displays => displays;

        /// <summary>The real keyboard types on the screen now.</summary>
        public bool Typing => typing.Active;

        /// <summary>The look hits the centre screen of this car.</summary>
        public bool OnScreen { get; private set; }

        /// <summary>Where on the screen, in its own units.</summary>
        public Vector2 ScreenPoint { get; private set; }

        /// <summary>The button the look hits, or None.</summary>
        public CabinControl Target { get; private set; } = CabinControl.None;

        public int Seat => car != null && car.IsSpawned ? car.Seats.SeatOf(car.NetworkManager.LocalClientId) : -1;

        /// <summary>Only the two people in front can reach the screen; people in the back just see it.</summary>
        public bool CanUse => car != null && Screen.Kind != VehicleScreen.None && CanUseScreen(Seat);

        /// <summary>The screens are lit: the engine runs, accessory mode is on, or the grace time is not over.</summary>
        public bool HasPower => car != null && car.IsSpawned && car.Cabin.Powered;

        /// <summary>The player sits in front in a car that can navigate: the phone can send its destination there.</summary>
        public static bool CanSendRoute => Instance != null && Instance.CanUse && Instance.Screen.HasNavigation;

        /// <summary>The phone sends a destination to the car's own navigation. It also works while the screen is dark.</summary>
        public static bool SendRoute(Vector2 to, string name)
        {
            if (!CanSendRoute)
            {
                return false;
            }
            Instance.Screen.Go(to, name);
            return Instance.Screen.Navigator.Active;
        }

        /// <summary>The screen of the car guides to this point, so the phone does not have to.</summary>
        public static bool GuidesTo(Vector2 goal)
        {
            return Instance != null && Instance.car != null && Instance.HasPower && Instance.Screen.HasNavigation && Instance.Screen.Navigator.Active && Instance.Screen.Navigator.Goal == goal;
        }

        public static bool CanUseScreen(int seat)
        {
            return seat == 0 || seat == 1;
        }

        /// <summary>A ringing phone does not have to come out: the car screen in front of the player shows the call.</summary>
        public static bool ShowsCalls => Instance != null && Instance.CanUse && Instance.HasPower && Instance.Screen.Kind != VehicleScreen.Small && CarScreen.PhoneLinked;

        public void Init(InputActionAsset controls)
        {
            Instance = this;
            useGUILayout = false;
            Screen = new CarScreen();
            clickAction = controls.FindAction("Vehicle/CabinClick", true);
            scrollAction = controls.FindAction("Vehicle/CabinScroll", true);
        }

        private void OnDisable()
        {
            typing.GiveBack();
        }

        private void OnDestroy()
        {
            displays.Release();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            VehicleNet now = VehicleNet.LocalVehicle;
            outside.Tick(now);
            if (now != car || now != null && (shownQuality != QualityTier.Current || shownConfig != VehicleConfigStore.Generation || displays.Car == null))
            {
                Use(now);
            }
            typing.Update(car != null && displays.ScreenUi.Editing && CanUse && HasPower && HasControl);
            if (car == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextNavigation)
            {
                nextNavigation = Time.unscaledTime + NavigationSeconds;
                Screen.Tick();
                if (Screen.HasNavigation)
                {
                    Navigate();
                }
            }
            bool power = HasPower;
            if (hadPower && !power)
            {
                PhoneRadio.Stop();
            }
            hadPower = power;
            Screen.Sync.Tick(CanUse && power);
            TellRadio();
            Look();
        }

        /// <summary>A route ends here by itself only a while after the arrival.</summary>
        private void Navigate()
        {
            Vector3 at = car.Shown.position;
            Screen.Navigator.Update(new Vector2(at.x, at.z), Time.unscaledTimeAsDouble);
            if (!Screen.Navigator.Active || !Screen.Navigator.Arrived)
            {
                arrivedSince = -1f;
            }
            else if (arrivedSince < 0f)
            {
                arrivedSince = Time.unscaledTime;
            }
            else if (Time.unscaledTime - arrivedSince > ArrivedSeconds && CarScreenSync.InCharge(car))
            {
                Screen.StopRoute();
            }
        }

        private void Use(VehicleNet now)
        {
            bool sameCar = now == car && now != null;
            shownQuality = QualityTier.Current;
            shownConfig = VehicleConfigStore.Generation;
            if (!sameCar)
            {
                car = now;
                displays.ScreenUi.EditDone();
                Screen.Use(now);
                if (now != null)
                {
                    clickAction.Enable();
                    scrollAction.Enable();
                    if (PhoneClient.Me != null)
                    {
                        // The phone links by itself: ask for its calls and texts once.
                        PhoneClient.Ask(PhoneOp.Open);
                    }
                }
                else
                {
                    clickAction.Disable();
                    scrollAction.Disable();
                }
            }
            OnScreen = false;
            Target = CabinControl.None;
            held = false;
            displays.Show(now);
            if (!sameCar)
            {
                Screen.Sync.Begin(now, Screen);
            }
        }

        /// <summary>Others near the car hear that a radio plays. Only how loud goes over the network, never the link.</summary>
        private void TellRadio()
        {
            if (Time.unscaledTime < nextRadio || !CanUseScreen(Seat))
            {
                return;
            }
            nextRadio = Time.unscaledTime + RadioSeconds;
            bool mine = Seat == 0 || car.Driver == VehicleSeats.Empty || PhoneRadio.State == RadioState.Playing;
            int loud = HasPower && PhoneRadio.State == RadioState.Playing ? Mathf.RoundToInt(PhoneRadio.Volume * 20f) * 5 : 0;
            if (mine && loud != car.Cabin.radio && (loud > 0 || toldRadio))
            {
                toldRadio = loud > 0;
                car.RequestCabin(CabinAction.Radio, loud);
            }
        }

        private bool toldRadio;
        private bool hadPower;
        private readonly CarRadioOutside outside = new CarRadioOutside();

        // ---------------------------------------------------------------- looking and clicking

        private static bool HasControl => Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen && !PhoneFocus.Active;

        private void Look()
        {
            Camera cam = Camera.main;
            VehicleVisual visual = car.Visual;
            if (cam == null || visual == null || visual.Cabin == null || !HasControl)
            {
                OnScreen = false;
                Target = CabinControl.None;
                held = false;
                controlSince = Time.unscaledTime;
                displays.Point(false, default, false, default, false, default, 0f);
                return;
            }
            Transform space = car.VisualRoot;
            Vector3 from = space.InverseTransformPoint(cam.transform.position);
            Vector3 way = space.InverseTransformDirection(cam.transform.forward);
            Aim(visual, from, way);
            // The click that gives the game the mouse back must not press a button as well.
            bool pressed = clickAction.WasPressedThisFrame() && Time.unscaledTime - controlSince > 0.15f;
            bool down = clickAction.IsPressed();
            Act(pressed, down, scrollAction.ReadValue<float>());
        }

        /// <summary>Finds what a look hits: the screen or a button, whichever is nearer.</summary>
        public void Aim(VehicleVisual visual, Vector3 from, Vector3 way)
        {
            CabinLayout cabin = visual.Cabin;
            Target = CabinControls.Find(cabin, from, way, Seat, visual.WheelTurn, car.MissingParts, out float nearest);
            OnScreen = false;
            if (CanUse && CabinControls.Hit(cabin.screen, from, way, 0f, out Vector2 point, out float distance) && distance < CabinControls.Reach && distance < nearest)
            {
                OnScreen = true;
                Target = CabinControl.None;
                Vector2 size = CarScreen.SizeOf(Screen.Kind);
                ScreenPoint = new Vector2(point.x * size.x, point.y * size.y);
            }
        }

        /// <summary>What the click button does with what is looked at. A click counts when it is let go without having dragged.</summary>
        public void Act(bool pressed, bool down, float wheel)
        {
            bool click = false;
            Vector2 drag = Vector2.zero;
            if (pressed && OnScreen && !HasPower)
            {
                // A dark screen: the first touch only wakes it.
                car.RequestCabin(CabinAction.Wake);
                held = false;
                return;
            }
            if (pressed)
            {
                held = true;
                dragging = false;
                heldOnScreen = OnScreen;
                downAt = last = ScreenPoint;
                if (!OnScreen && Target != CabinControl.None)
                {
                    CabinButtons.Press(car, Target);
                }
            }
            if (held && heldOnScreen && OnScreen)
            {
                dragging |= (ScreenPoint - downAt).sqrMagnitude > DragUnits * DragUnits;
                if (dragging)
                {
                    drag = ScreenPoint - last;
                }
                last = ScreenPoint;
            }
            if (held && !down)
            {
                click = heldOnScreen && OnScreen && !dragging;
                held = false;
            }
            displays.Point(OnScreen, ScreenPoint, held && heldOnScreen, downAt, click, drag, Mathf.Abs(wheel) > 0.01f ? -Mathf.Sign(wheel) * WheelUnits : 0f);
        }

        // ---------------------------------------------------------------- drawing

        private void OnGUI()
        {
            if (car == null || !car.IsSpawned)
            {
                return;
            }
            if (Event.current.type != EventType.Repaint)
            {
                typing.OnKey(Event.current, displays.ScreenUi);
                return;
            }
            displays.Paint(Screen);
            if (!HasControl || !OnScreen && Target == CabinControl.None)
            {
                return;
            }
            float unit = UnityEngine.Screen.height / 1080f * UiPrefs.Scale;
            Vector2 middle = new Vector2(UnityEngine.Screen.width * 0.5f, UnityEngine.Screen.height * 0.5f);
            float size = (held ? 5f : 7f) * unit;
            Dot(middle, size + 2f * unit, new Color(0f, 0f, 0f, 0.55f));
            Dot(middle, size, held ? new Color(1f, 0.8f, 0.3f) : Color.white);
            if (OnScreen && HasPower)
            {
                return;
            }
            Core.UiTheme.Begin();
            if (labelStyle == null || themeVersion != Core.UiTheme.Version)
            {
                themeVersion = Core.UiTheme.Version;
                labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            labelStyle.fontSize = Mathf.RoundToInt(17f * unit);
            Rect box = new Rect(middle.x - 150f * unit, middle.y + 22f * unit, 300f * unit, 28f * unit);
            Core.UiTheme.Panel(box, 8f * unit);
            GUI.Label(box, OnScreen ? "Switch the screen on" : CabinLabels.Text(car, Target), labelStyle);
        }

        private static void Dot(Vector2 at, float radius, Color colour)
        {
            GUI.DrawTexture(new Rect(at.x - radius, at.y - radius, 2f * radius, 2f * radius), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, 0f, radius);
        }
    }

    /// <summary>The short text under the dot, with the state of the thing where that helps. Fixed texts only, so drawing makes no garbage.</summary>
    public static class CabinLabels
    {
        private static readonly string[] Wipers = { "Wipers: off", "Wipers: slow", "Wipers: fast" };

        public static string Text(VehicleNet car, CabinControl control)
        {
            VehicleCabin cabin = car.Cabin;
            ushort lamps = car.Lamps;
            int window = CabinControls.WindowOf(control);
            if (window >= 0)
            {
                return CabinControls.Label(control);
            }
            switch (control)
            {
                case CabinControl.Engine: return cabin.EngineOn ? "Stop the engine" : "Start the engine";
                case CabinControl.Hazards: return (lamps & VehicleLamps.Hazards) != 0 ? "Hazard lights: on" : "Hazard lights: off";
                case CabinControl.LightDial: return (lamps & VehicleLamps.Auto) != 0 ? "Headlights: automatic" : (lamps & VehicleLamps.HighBeam) != 0 ? "Headlights: high beam" : (lamps & VehicleLamps.Headlights) != 0 ? "Headlights: on" : "Headlights: off";
                case CabinControl.WiperStalk: return Wipers[Mathf.Min(cabin.wipers, Wipers.Length - 1)];
                case CabinControl.DoorLock: return car.Locked ? "Unlock the doors" : "Lock the doors";
                case CabinControl.Belt:
                case CabinControl.PassengerBelt:
                case CabinControl.RearBelt2:
                case CabinControl.RearBelt3:
                case CabinControl.RearBelt4: return cabin.Belted(CabinControls.SeatOfBelt(control)) ? "Seatbelt: take it off" : "Seatbelt: put it on";
                default: return CabinControls.Label(control);
            }
        }
    }
}
