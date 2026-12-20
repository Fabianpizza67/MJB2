using CityGame.Phones.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// The real keyboard on the car's screen. As long as a text field is open there, the keyboard is taken away from the game (otherwise typing
    /// would steer, honk and open the phone) and its keys go into the field. Looking around, a controller and a wheel keep working.
    /// </summary>
    public sealed class CarScreenTyping
    {
        private const float KeySeconds = 1f;
        private const float AfterKeySeconds = 0.05f;

        private KeyCode closedWith = KeyCode.None;
        private bool waiting;
        private float giveBackAt;

        /// <summary>The game does not get the keyboard now.</summary>
        public bool Active { get; private set; }

        /// <summary>Every frame: whether a field is open and this player can type in it.</summary>
        public void Update(bool editing)
        {
            if (editing)
            {
                waiting = false;
                if (!Active)
                {
                    Take();
                }
                return;
            }
            if (!Active)
            {
                return;
            }
            if (!waiting)
            {
                // The Enter or Escape that closed the field must be let go first, or the game would see it as well.
                waiting = true;
                giveBackAt = Time.unscaledTime + (closedWith == KeyCode.None ? 0f : KeySeconds);
            }
            if (Time.unscaledTime >= giveBackAt)
            {
                GiveBack();
            }
        }

        public void OnKey(Event e, PhoneUi ui)
        {
            if (!Active)
            {
                return;
            }
            if (e.type == EventType.KeyUp && e.keyCode == closedWith && closedWith != KeyCode.None)
            {
                closedWith = KeyCode.None;
                waiting = true;
                giveBackAt = Time.unscaledTime + AfterKeySeconds;
                return;
            }
            if (!ui.Editing)
            {
                return;
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                ui.EditDone();
                closedWith = KeyCode.Escape;
                e.Use();
                return;
            }
            KeyCode key = e.keyCode;
            if (ui.EditKey(e))
            {
                closedWith = key;
            }
        }

        private void Take()
        {
            closedWith = KeyCode.None;
            Active = true;
            LetGo();
            InputSystem.onEvent += Swallow;
        }

        public void GiveBack()
        {
            if (!Active)
            {
                return;
            }
            Active = false;
            waiting = false;
            closedWith = KeyCode.None;
            InputSystem.onEvent -= Swallow;
            LetGo();
        }

        /// <summary>Only the Input System does not get these; the key events of the window, which are what is typed, still come.</summary>
        private static void Swallow(InputEventPtr input, InputDevice device)
        {
            if (device is Keyboard && (input.IsA<StateEvent>() || input.IsA<DeltaStateEvent>()))
            {
                input.handled = true;
            }
        }

        /// <summary>No key counts as held: whatever was pressed before or while typing is forgotten.</summary>
        private static void LetGo()
        {
            for (int i = 0; i < InputSystem.devices.Count; i++)
            {
                if (InputSystem.devices[i] is Keyboard keyboard)
                {
                    InputSystem.ResetDevice(keyboard);
                }
            }
        }
    }
}
