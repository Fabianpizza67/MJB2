using CityGame.Characters;
using CityGame.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The local player's phone: opens and closes it (P, right stick press), gives it the mouse (left Alt, left shoulder), passes the
    /// controller on, and rings. With the phone closed this only waits for a key; nothing is drawn or asked from the server.
    /// Opening with a controller gives the phone the controls at once, because there is no mouse to switch to.
    /// </summary>
    public sealed class PhoneController : NetworkBehaviour, IVisualOnly
    {
        private const float StickOn = 0.55f;
        private const float RepeatFirst = 0.4f;
        private const float RepeatNext = 0.14f;
        private const float ScrollSpeed = 700f;
        private const float EndedSeconds = 4f;

        [SerializeField] private InputActionAsset controls;

        private InputActionMap map;
        private InputAction openAction;
        private InputAction mouseAction;
        private InputAction navigateAction;
        private InputAction confirmAction;
        private InputAction backAction;
        private InputAction scrollAction;
        private InputAction escapeAction;
        private PlayerCharacter character;
        private PhoneWindow window;
        private NavigationHud hint;
        private bool openedByCall;
        private bool focused;
        private bool byController;
        private Vector2 heldDirection;
        private float nextRepeat;
        private string openKey;
        private string mouseKey;
        private CallPhase lastPhase;

        public static PhoneController Local { get; private set; }

        public bool IsOpen => window != null && window.enabled;

        public bool IsFocused => focused;

        public PhoneWindow Window => window;

        public override void OnNetworkSpawn()
        {
            if (!IsOwner || HeadlessMode.Active)
            {
                enabled = false;
                return;
            }
            Local = this;
            character = GetComponent<PlayerCharacter>();
            map = controls.FindActionMap("Phone", true);
            openAction = map.FindAction("OpenPhone", true);
            mouseAction = map.FindAction("UseMouse", true);
            navigateAction = map.FindAction("Navigate", true);
            confirmAction = map.FindAction("Confirm", true);
            backAction = map.FindAction("Back", true);
            scrollAction = map.FindAction("Scroll", true);
            escapeAction = controls.FindAction("System/ReleaseCursor", true);
            map.Enable();
            window = gameObject.AddComponent<PhoneWindow>();
            window.enabled = false;
            hint = gameObject.AddComponent<NavigationHud>();
            PhoneClient.Received += OnReceived;
        }

        public override void OnNetworkDespawn()
        {
            if (Local != this)
            {
                return;
            }
            Local = null;
            PhoneClient.Received -= OnReceived;
            SetOpen(false);
            PhoneSounds.StopAll();
            PhoneRadio.Stop();
            map.Disable();
            PhoneNavigation.Stop();
            Destroy(hint);
            Destroy(window);
            window = null;
        }

        private bool Allowed => character != null && character.IsSpawned && character.Own.inWorld && !Health.PlayerHealth.LocalCollapsed;

        private void Update()
        {
            if (!IsSpawned || window == null)
            {
                return;
            }
            if (IsOpen && !Allowed)
            {
                SetOpen(false);
                return;
            }
            if (!TypesWith(openAction) && !CityGame.Housing.UI.BuildMode.Active && openAction.WasPressedThisFrame())
            {
                if (IsOpen)
                {
                    SetOpen(false);
                }
                else if (Allowed && !PhoneFocus.OtherWindowOpen)
                {
                    SetOpen(true);
                    byController = openAction.activeControl != null && openAction.activeControl.device is Gamepad;
                    SetFocus(byController);
                }
                return;
            }
            if (IsOpen)
            {
                UpdateOpen();
            }
        }

        private void UpdateOpen()
        {
            if (focused && PhoneFocus.OtherWindowOpen)
            {
                SetFocus(false);
            }
            if (!TypesWith(mouseAction) && mouseAction.WasPressedThisFrame() && !PhoneFocus.OtherWindowOpen)
            {
                byController = mouseAction.activeControl != null && mouseAction.activeControl.device is Gamepad;
                SetFocus(!focused);
            }
            if (PhoneClient.Phase == CallPhase.Ended && Time.unscaledTime - PhoneClient.CallSince > EndedSeconds)
            {
                PhoneClient.DismissCall();
                CloseAfterCall();
            }
            if (!focused || !IsOpen)
            {
                return;
            }
            if (window.Ui.UsesController != byController && (byController || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
            {
                byController = window.Ui.UsesController;
            }
            // Who drives with a controller (or an analog keyboard that acts as one) and uses the phone with the mouse keeps steering: the stick is for the car.
            if (byController || Vehicles.VehicleNet.LocalVehicle == null || !Vehicles.VehicleNet.LocalVehicle.IsLocalDriver)
            {
                UpdateController();
            }
            if (escapeAction.WasPressedThisFrame())
            {
                if (window.Ui.Typing)
                {
                    window.Ui.StopTyping();
                }
                else if (!window.Back())
                {
                    SetFocus(false);
                }
            }
            if (focused)
            {
                PhoneFocus.Set(true, window.Ui.Typing || window.Ui.Editing || byController);
            }
        }

        /// <summary>This key belongs to the text that is being typed. On the on-screen keyboard a controller keeps its own buttons.</summary>
        private bool TypesWith(InputAction action)
        {
            return window.Ui.Typing || window.Ui.Editing && action.activeControl != null && action.activeControl.device is Keyboard;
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
                window.Ui.Confirm();
            }
            if (backAction.WasPressedThisFrame() && !window.Back())
            {
                SetOpen(false);
                return;
            }
            float scroll = scrollAction.ReadValue<float>();
            if (Mathf.Abs(scroll) > 0.2f)
            {
                window.Ui.Scroll(-scroll * ScrollSpeed * Time.unscaledDeltaTime);
            }
        }

        private void Move(Vector2 direction)
        {
            if (direction != Vector2.zero)
            {
                byController = true;
                window.Ui.Navigate(direction);
            }
        }

        public void SetOpen(bool open)
        {
            if (window == null || IsOpen == open)
            {
                return;
            }
            if (open)
            {
                openKey = Keys(openAction);
                mouseKey = Keys(mouseAction);
                PhoneClient.Ask(PhoneOp.Open);
                window.enabled = true;
                SetHint();
                return;
            }
            openedByCall = false;
            SetFocus(false);
            window.enabled = false;
        }

        public void SetFocus(bool on)
        {
            focused = on && IsOpen;
            heldDirection = Vector2.zero;
            if (window != null)
            {
                window.Focused = focused;
                SetHint();
            }
            PhoneFocus.Set(focused, focused && byController);
        }

        private void SetHint()
        {
            window.Hint = focused ? mouseKey + ": back to the game     Esc: back" : mouseKey + ": use the phone     " + openKey + ": put it away";
        }

        private static string Keys(InputAction action)
        {
            return action.GetBindingDisplayString(0) + (Gamepad.current != null ? " / " + action.GetBindingDisplayString(1) : string.Empty);
        }

        // ---------------------------------------------------------------- what the server sends

        private void OnReceived(PhoneSection section, int unreadBefore)
        {
            switch (section)
            {
                case PhoneSection.Call:
                    OnCall();
                    break;
                case PhoneSection.Result:
                    window.Answered(PhoneClient.Result);
                    break;
                case PhoneSection.Card:
                    GameMessages.Show(PhoneClient.Card.name + " shares a phone number: " + PhoneClient.Card.number + ". Save it in Contacts on your phone.");
                    Ping();
                    break;
                case PhoneSection.Me:
                case PhoneSection.Chats:
                    if (PhoneClient.Unread > unreadBefore)
                    {
                        if (!IsOpen)
                        {
                            GameMessages.Show(PhoneClient.Unread == 1 ? "You have a new text message." : "You have " + PhoneClient.Unread + " new text messages.");
                        }
                        Ping();
                    }
                    break;
            }
        }

        private static void Ping()
        {
            if (PhoneClient.Me != null && !PhoneClient.Me.silent)
            {
                PhoneSounds.Ping();
            }
        }

        private void OnCall()
        {
            CallPhase phase = PhoneClient.Phase;
            bool silent = PhoneClient.Me != null && PhoneClient.Me.silent;
            PhoneSounds.Call(phase, silent);
            if (phase == CallPhase.Incoming && !IsOpen && Allowed && !Vehicles.Screens.CarScreenController.ShowsCalls)
            {
                SetOpen(true);
                openedByCall = true;
            }
            if (phase == CallPhase.Incoming)
            {
                GameMessages.Show(PhoneClient.NameOf(PhoneClient.Call.number) + " is calling you.");
            }
            lastPhase = phase;
        }

        /// <summary>A phone that only came out because it rang goes away again when the player did not use it.</summary>
        private void CloseAfterCall()
        {
            if (openedByCall && !focused && lastPhase == CallPhase.Ended)
            {
                SetOpen(false);
            }
        }
    }
}
