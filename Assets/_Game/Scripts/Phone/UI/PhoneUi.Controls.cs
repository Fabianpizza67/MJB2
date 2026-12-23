using CityGame.Core;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Buttons, switches, text fields, texts and shapes.</summary>
    public sealed partial class PhoneUi
    {
        private string editKey;
        private string editText;
        private int editMax;
        private bool editLines;
        private bool editClosing;

        /// <summary>A field is being filled in with the on-screen keyboard (controller).</summary>
        public bool Editing => editKey != null;

        public string EditText => editText;

        /// <summary>What is in the field that has (or last had) the keyboard. For the tests.</summary>
        public string FocusedText { get; private set; } = string.Empty;

        /// <summary>How many times a control was used. For the tests.</summary>
        public int Uses { get; private set; }

        /// <summary>Makes a rectangle clickable and selectable. True in the moment it is used.</summary>
        public bool Hit(Rect rect, float radius = 10f)
        {
            bool used = Used(rect, radius);
            Uses += used ? 1 : 0;
            return used;
        }

        /// <summary>The same for a large area such as a map: it does not light up under the mouse. Ask after the buttons that are on it.</summary>
        public bool Tap(Rect rect)
        {
            bool used = Used(rect, 8f, true);
            Uses += used ? 1 : 0;
            return used;
        }

        private bool Used(Rect rect, float radius, bool quiet = false)
        {
            if (!Interactive || (modalOpen && !drawingModal))
            {
                return false;
            }
            Rect at = new Rect(rect.position + origin, rect.size);
            if (Event.current.type != EventType.Repaint)
            {
                if (clicked && clip.Contains(mouse) && clip.Contains(pressedAt) && at.Contains(mouse) && at.Contains(pressedAt))
                {
                    clicked = false;
                    return true;
                }
                return false;
            }
            if (targetCount < MaxTargets)
            {
                targets[targetCount++] = new Target { rect = at, scrolls = inScroll };
            }
            if (controller)
            {
                if ((at.center - selected.center).sqrMagnitude < SamePlace)
                {
                    Outline(rect, radius);
                    if (confirm)
                    {
                        confirm = false;
                        return true;
                    }
                }
            }
            else if (clip.Contains(mouse) && at.Contains(mouse) && !dragging)
            {
                if (!quiet)
                {
                    Fill(rect, pressed ? Theme.pressed : Theme.over, radius);
                }
                if (pointerClick && clip.Contains(pressedAt) && at.Contains(pressedAt))
                {
                    pointerClick = false;
                    return true;
                }
            }
            return false;
        }

        public bool Button(Rect rect, string text, bool strong = false)
        {
            return Button(rect, text, strong ? Theme.accent : Theme.card, strong ? Theme.onAccent : Theme.text);
        }

        public bool Button(Rect rect, string text, Color back, Color colour)
        {
            Card(rect, back);
            Label(rect, text, Theme.centre, colour);
            return Hit(rect);
        }

        /// <summary>A button with a picture instead of a text.</summary>
        public bool IconButton(Rect rect, string icon, Color back, Color colour, float radius)
        {
            Card(rect, back, radius);
            float size = Mathf.Min(rect.width, rect.height) * 0.62f;
            Picture(new Rect(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, size), PhoneIcons.Get(icon), colour);
            return Hit(rect, radius);
        }

        public bool Toggle(Rect rect, string text, bool on)
        {
            Card(rect, Theme.card);
            Label(new Rect(rect.x + 12f, rect.y, rect.width - 80f, rect.height), text, Theme.label);
            Rect track = new Rect(rect.xMax - 58f, rect.center.y - 12f, 46f, 24f);
            Fill(track, on ? Theme.good : Theme.off, 12f);
            Fill(new Rect(on ? track.xMax - 22f : track.x + 2f, track.y + 2f, 20f, 20f), on && Theme.contrast ? Color.black : Color.white, 10f);
            return Hit(rect);
        }

        public void Label(Rect rect, string text, GUIStyle style)
        {
            if (Event.current.type == EventType.Repaint && !string.IsNullOrEmpty(text))
            {
                GUI.Label(rect, Core.GuiText.Of(text), style);
            }
        }

        public void Label(Rect rect, string text, GUIStyle style, Color colour)
        {
            Color previous = style.normal.textColor;
            style.normal.textColor = colour;
            Label(rect, text, style);
            style.normal.textColor = previous;
        }

        /// <summary>A card: with a thin edge in the warm looks and a clear one in high contrast.</summary>
        public void Card(Rect rect, Color colour, float radius = 10f)
        {
            Fill(rect, colour, radius);
            if (Theme.line.a > 0f && (Theme.contrast || colour == Theme.card) && Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Theme.line, Theme.contrast ? 1.5f : 1f, radius);
            }
        }

        public void Fill(Rect rect, Color colour, float radius)
        {
            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, 0f, radius);
            }
        }

        public void Picture(Rect rect, Texture texture, Color colour)
        {
            if (Event.current.type == EventType.Repaint && texture != null)
            {
                GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, true, 0f, colour, 0f, 0f);
            }
        }

        /// <summary>A piece of a larger picture: with hard edges, so that pieces fit together.</summary>
        public void Tile(Rect rect, Texture texture, Color colour)
        {
            Color before = GUI.color;
            GUI.color = before * colour;
            GUI.DrawTextureWithTexCoords(rect, texture, new Rect(0f, 0f, 1f, 1f), false);
            GUI.color = before;
        }

        private void Outline(Rect rect, float radius)
        {
            GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                Theme.chosen, 3f, radius);
        }

        // ---------------------------------------------------------------- text fields

        /// <summary>
        /// A text field. With the mouse it is a normal field; a controller (or looking at a car screen) opens the on-screen keyboard. <paramref name="key"/> must be
        /// different for every field that can be on the screen together.
        /// </summary>
        public string Field(string key, Rect rect, string value, int max, string hint, bool lines = false)
        {
            Card(rect, Theme.card, 8f);
            if (editKey == key)
            {
                value = editText;
                if (editClosing)
                {
                    EditDone();
                }
            }
            GUIStyle style = lines ? Theme.area : Theme.field;
            if (value.Length == 0 && !Typing)
            {
                Label(rect, hint, style, Theme.faint);
            }
            if (Interactive && !controller && !pointing && !modalOpen)
            {
                string typed = lines ? GUI.TextArea(rect, TextPaste.Field(key, value, max, true), max, style)
                    : GUI.TextField(rect, TextPaste.Field(key, value, max), max, style);
                if (GUIUtility.keyboardControl != 0 && GUI.GetNameOfFocusedControl() == key)
                {
                    fieldFocused = true;
                    FocusedText = typed;
                }
                return typed;
            }
            Label(rect, value, style);
            if (Hit(rect, 8f))
            {
                editKey = key;
                editText = value;
                editMax = max;
                editLines = lines;
                editClosing = false;
            }
            return value;
        }

        /// <summary>True when Enter was pressed in the field; ask before the field is drawn.</summary>
        public bool Entered(string key)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter && e.character != '\n')
                || GUI.GetNameOfFocusedControl() != key)
            {
                return false;
            }
            // One press gives two events: the key itself and its character.
            bool first = e.character != '\n';
            e.Use();
            return first;
        }

        public void EditType(string typed)
        {
            if (editText.Length + typed.Length <= editMax)
            {
                editText += typed;
            }
        }

        public void EditErase()
        {
            if (editText.Length > 0)
            {
                int last = editText.Length > 1 && char.IsLowSurrogate(editText[editText.Length - 1]) ? 2 : 1;
                editText = editText.Substring(0, editText.Length - last);
            }
        }

        /// <summary>Closes the on-screen keyboard. The field's page has the text already.</summary>
        public void EditDone()
        {
            editKey = null;
            editClosing = false;
        }

        public void EditPaste()
        {
            editText += TextPaste.Clean(GUIUtility.systemCopyBuffer, editMax - editText.Length, editLines);
        }

        /// <summary>
        /// A key of the real keyboard while the on-screen keyboard is open: types, erases, pastes and copies (the whole text). True when it
        /// was Enter: the field then takes the text and closes with the next picture.
        /// </summary>
        public bool EditKey(Event e)
        {
            if (editKey == null || editClosing || e.type != EventType.KeyDown)
            {
                return false;
            }
            bool chord = (e.control || e.command) && !e.alt;
            bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
            if (TextPaste.IsPaste(e))
            {
                EditPaste();
            }
            else if (chord)
            {
                if (TextPaste.IsCopy(e) && editText.Length > 0)
                {
                    GUIUtility.systemCopyBuffer = editText;
                }
            }
            else if (e.keyCode == KeyCode.Backspace)
            {
                EditErase();
            }
            else if (enter && editLines)
            {
                EditType("\n");
            }
            else if (enter)
            {
                editClosing = true;
            }
            else if (e.character >= ' ' && e.character != (char)127)
            {
                EditType(e.character.ToString());
            }
            else
            {
                return false;
            }
            e.Use();
            return enter && editClosing;
        }
    }
}
