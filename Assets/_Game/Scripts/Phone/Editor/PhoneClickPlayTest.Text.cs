using System.Threading.Tasks;
using CityGame.Core;
using CityGame.Phones.UI;
using CityGame.Vehicles;
using CityGame.Vehicles.Screens;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CityGame.Phones.EditorTools
{
    /// <summary>
    /// The text part of the phone click play test: pasting, typing and copying in the radio's link field on the phone, with the on-screen
    /// keyboard of a controller, and on the screen of a car with the real keyboard. The player's clipboard is put back afterwards.
    /// </summary>
    public static partial class PhoneClickPlayTest
    {
        private const string Link = "https://radio.example.com:8000/a-b_c.mp3?x=1&y=%20~z+1#t@q";

        // The places of the controls on the car's radio page, in the order they are drawn, and of the keys under the letters.
        private const int CarLinkField = 7;
        private const int CarPlayLink = 8;
        private const int SignsKey = 41;
        private const int PasteKey = 44;
        private const int DoneKey = 45;

        private static async Task Type(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                await Send(new Event { type = EventType.KeyDown, character = text[i] });
            }
            await Frames(3);
        }

        private static async Task Chord(KeyCode key, EventModifiers with)
        {
            await Send(new Event { type = EventType.KeyDown, keyCode = key, modifiers = with });
            await Frames(1);
            await Send(new Event { type = EventType.KeyUp, keyCode = key, modifiers = with });
            await Frames(3);
        }

        private static string FocusedText()
        {
            return Ui.FocusedText;
        }

        private static async Task PhoneTexts(Keyboard keyboard)
        {
            string clipboard = GUIUtility.systemCopyBuffer;
            try
            {
                where = "text on the phone";
                await OpenWithKeys(keyboard);
                Phone.Window.Open(PhoneApps.Radio);
                await Frames(3);
                await Click(new Vector2(150f, 28f + 46f + 20f));
                Check(Ui.Typing, "a click in the link field puts the cursor there");
                GUIUtility.systemCopyBuffer = " \r\n" + Link + "\r\n";
                await Chord(KeyCode.V, EventModifiers.Control);
                Check(FocusedText() == Link, "Ctrl+V pastes the link, without the space and the line breaks (" + FocusedText() + ")");
                await Chord(KeyCode.A, EventModifiers.Control);
                await Chord(KeyCode.Insert, EventModifiers.Shift);
                Check(FocusedText() == Link, "Shift+Insert pastes over what was selected (" + FocusedText() + ")");
                GUIUtility.systemCopyBuffer = "nothing";
                await Chord(KeyCode.A, EventModifiers.Control);
                await Chord(KeyCode.C, EventModifiers.Control);
                Check(GUIUtility.systemCopyBuffer == Link, "Ctrl+C copies out of the field (" + GUIUtility.systemCopyBuffer + ")");
                await Chord(KeyCode.Delete, EventModifiers.FunctionKey);
                Check(FocusedText().Length == 0, "the field can be emptied");
                string all = Printable();
                await Type(all);
                Check(FocusedText() == all, "every character can be typed (" + FocusedText() + ")");
                await Chord(KeyCode.A, EventModifiers.Control);
                GUIUtility.systemCopyBuffer = new string('x', 3000);
                await Chord(KeyCode.V, EventModifiers.Control);
                Check(FocusedText().Length == PhoneRadio.MaxLink, "a very long text is cut off (" + FocusedText().Length + ")");
                await Chord(KeyCode.A, EventModifiers.Control);
                await Chord(KeyCode.Delete, EventModifiers.FunctionKey);
                await Click(HomeBar.center);
                await Press(keyboard, Key.LeftAlt);
                await Press(keyboard, Key.P);
                Check(!Phone.IsOpen, "the phone is away");
            }
            finally
            {
                GUIUtility.systemCopyBuffer = clipboard;
            }
        }

        private static string Printable()
        {
            string all = string.Empty;
            for (char c = '!'; c <= '~'; c++)
            {
                all += c;
            }
            return all;
        }

        /// <summary>With a controller the field opens the on-screen keyboard; the real one types in it too.</summary>
        private static async Task ControllerTexts(Gamepad pad, Keyboard keyboard)
        {
            string clipboard = GUIUtility.systemCopyBuffer;
            try
            {
                where += ", text";
                await Press(pad, GamepadButton.RightStick);
                Phone.Window.Open(PhoneApps.Radio);
                await Frames(3);
                await Choose(pad, 0);
                await Press(pad, GamepadButton.South);
                Check(Ui.Editing, "confirm on the link field opens the on-screen keyboard");
                if (Ui.Editing)
                {
                    GUIUtility.systemCopyBuffer = Link;
                    await Choose(pad, PasteKey);
                    await Press(pad, GamepadButton.South);
                    Check(Ui.EditText == Link, "the Paste key pastes (" + Ui.EditText + ")");
                    await Choose(pad, SignsKey);
                    await Press(pad, GamepadButton.South);
                    await Choose(pad, 1);
                    await Press(pad, GamepadButton.South);
                    Check(Ui.EditText == Link + "/", "the page with signs types a slash (" + Ui.EditText + ")");
                    await Press(keyboard, Key.P);
                    await Type("P");
                    Check(Phone.IsOpen && Ui.Editing && Ui.EditText == Link + "/P", "the real keyboard types too, and P does not put the phone away");
                    await Press(pad, GamepadButton.East);
                    Check(Phone.IsOpen && !Ui.Editing, "the back button closes the on-screen keyboard first");
                }
                Phone.SetOpen(false);
                await Frames(3);
            }
            finally
            {
                GUIUtility.systemCopyBuffer = clipboard;
            }
        }

        private static async Task CarScreenTexts(Keyboard keyboard)
        {
            string clipboard = GUIUtility.systemCopyBuffer;
            CarScreenController look = CarScreenController.Instance;
            PhoneUi ui = look.Displays.ScreenUi;
            try
            {
                where = "text on the car screen";
                Check(Cursor.lockState == CursorLockMode.Locked, "the game has the mouse");
                look.Screen.Show(CarTile.Radio);
                await Tap(look, CarLinkField);
                Check(ui.Editing && ui.EditText.Length == 0, "a click on the link field opens the keyboard");
                Check(look.Typing, "the keyboard types and does not drive the car");
                GUIUtility.systemCopyBuffer = "\n " + Link + " \n";
                await Chord(KeyCode.V, EventModifiers.Control);
                Check(ui.EditText == Link, "Ctrl+V pastes the link (" + ui.EditText + ")");
                await Erase(ui);
                await Chord(KeyCode.Insert, EventModifiers.Shift);
                Check(ui.EditText == Link, "Shift+Insert pastes the link (" + ui.EditText + ")");
                await Erase(ui);
                await Type(Link);
                Check(ui.EditText == Link, "the link can be typed (" + ui.EditText + ")");
                await Erase(ui);
                await Type(Printable());
                Check(ui.EditText == Printable(), "every character can be typed (" + ui.EditText + ")");
                await Erase(ui);
                await Tap(look, SignsKey);
                await Tap(look, 0);
                await Tap(look, 1);
                Check(ui.EditText == ":/", "the page with signs on the screen types : and / (" + ui.EditText + ")");
                await Erase(ui);
                await Tap(look, PasteKey);
                Check(ui.EditText == Link, "the Paste key on the screen pastes (" + ui.EditText + ")");
                GUIUtility.systemCopyBuffer = "nothing";
                await Chord(KeyCode.C, EventModifiers.Control);
                Check(GUIUtility.systemCopyBuffer == Link, "Ctrl+C copies the link");
                Check(!Phone.IsOpen && look.Typing, "the phone is away after all this typing");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.P));
                await Frames(3);
                Check(!keyboard.wKey.isPressed && !Phone.IsOpen, "W and P do not reach the game while typing (W " + keyboard.wKey.isPressed + ", phone " + Phone.IsOpen + ")");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                await Chord(KeyCode.Return, EventModifiers.None);
                Check(await Soon(() => !ui.Editing && !look.Typing), "Enter closes the keyboard and gives the car its keys back");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                await Frames(3);
                Check(keyboard.wKey.isPressed, "W drives again afterwards");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                await Tap(look, CarPlayLink);
                Check(PhoneRadio.Link == Link && PhoneRadio.State != RadioState.Off, "Play link takes the pasted link (" + PhoneRadio.Link + ")");
                PhoneRadio.Stop();
                await Tap(look, CarLinkField);
                Check(ui.Editing && ui.EditText == Link, "the field kept the link");
                await Chord(KeyCode.Escape, EventModifiers.None);
                Check(await Soon(() => !ui.Editing && !look.Typing) && Cursor.lockState == CursorLockMode.Locked, "Escape only closes the keyboard");
                await Tap(look, CarLinkField);
                await Tap(look, DoneKey);
                Check(await Soon(() => !ui.Editing && !look.Typing), "Done closes the keyboard");
                look.Screen.Home();
            }
            finally
            {
                PhoneRadio.Stop();
                GUIUtility.systemCopyBuffer = clipboard;
            }
        }

        private static async Task Erase(PhoneUi ui)
        {
            for (int i = 0; i < 500 && ui.EditText.Length > 0; i++)
            {
                await Send(new Event { type = EventType.KeyDown, keyCode = KeyCode.Backspace });
            }
            await Frames(2);
        }

        /// <summary>A click on a control of the car's screen, as if the player looked at it: between the game's own look and the drawing.</summary>
        private static async Task Tap(CarScreenController look, int index)
        {
            PhoneUi ui = look.Displays.ScreenUi;
            Vector2 at = new Vector2(2f, 2f);
            bool click = false;
            void Point()
            {
                look.Displays.Point(true, at, false, at, click, Vector2.zero, 0f);
                click = false;
            }
            Application.onBeforeRender += Point;
            try
            {
                // Controls only exist while somebody looks at the screen: first look, then click.
                await Painted(look);
                if (index >= ui.TargetCount)
                {
                    Check(false, "there is a control " + index + " on the screen (" + ui.TargetCount + ")");
                    return;
                }
                at = ui.TargetAt(index).center;
                await Painted(look);
                int uses = ui.Uses;
                click = true;
                Check(await Soon(() => ui.Uses > uses), "a click on control " + index + " of the screen does something");
                await Painted(look);
            }
            finally
            {
                Application.onBeforeRender -= Point;
            }
            await Frames(2);
        }

        /// <summary>Waits for two new pictures of the screen.</summary>
        private static async Task Painted(CarScreenController look)
        {
            for (int i = 0; i < 2; i++)
            {
                int paints = look.Displays.Paints;
                look.Displays.PaintNow();
                await Soon(() => look.Displays.Paints > paints);
            }
        }
    }
}
