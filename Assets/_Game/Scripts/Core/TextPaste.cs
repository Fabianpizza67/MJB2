using System.Text;
using UnityEngine;

namespace CityGame.Core
{
    /// <summary>
    /// Pasting into text fields. Every field in the game gets its text through <see cref="Field"/> just before it is drawn, so Ctrl+V, Shift+Insert
    /// and Cmd+V work the same everywhere and what comes in is always cleaned. A pasted text is only ever text: nothing here looks at what it says.
    /// </summary>
    public static class TextPaste
    {
        /// <summary>
        /// Names the next text field and pastes into it when it has the keyboard. Give the result to the field as its text:
        /// <c>GUI.TextField(rect, TextPaste.Field("name", value, max), max)</c>. Copying out of a secret field does nothing.
        /// </summary>
        public static string Field(string control, string value, int max, bool lines = false, bool secret = false)
        {
            GUI.SetNextControlName(control);
            value = value ?? string.Empty;
            Event e = Event.current;
            bool paste = IsPaste(e);
            if (!paste && !(secret && IsCopy(e)) || GUIUtility.keyboardControl == 0 || GUI.GetNameOfFocusedControl() != control)
            {
                return value;
            }
            if (paste && e.type != EventType.ValidateCommand)
            {
                TextEditor editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                editor.text = value;
                int room = max - (value.Length - editor.SelectedText.Length);
                string clean = Clean(GUIUtility.systemCopyBuffer, room, lines);
                if (clean.Length > 0)
                {
                    editor.ReplaceSelection(clean);
                    value = editor.text;
                    GUI.changed = true;
                }
            }
            e.Use();
            return value;
        }

        /// <summary>Ctrl+V, Cmd+V or Shift+Insert. Not with Alt: AltGr is Ctrl+Alt and types characters.</summary>
        public static bool IsPaste(Event e)
        {
            if (e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand)
            {
                return e.commandName == "Paste";
            }
            return e.type == EventType.KeyDown && !e.alt
                && (e.keyCode == KeyCode.V && (e.control || e.command) || e.keyCode == KeyCode.Insert && e.shift && !e.control);
        }

        /// <summary>Ctrl+C, Cmd+C, Ctrl+Insert, and the same for cutting.</summary>
        public static bool IsCopy(Event e)
        {
            if (e.type == EventType.ValidateCommand || e.type == EventType.ExecuteCommand)
            {
                return e.commandName == "Copy" || e.commandName == "Cut";
            }
            return e.type == EventType.KeyDown && !e.alt && ((e.control || e.command) && (e.keyCode == KeyCode.C || e.keyCode == KeyCode.X || e.keyCode == KeyCode.Insert)
                || e.shift && e.keyCode == KeyCode.Delete);
        }

        /// <summary>
        /// A text from the clipboard, made fit for a field: no spaces around it, no control or invisible characters and at most <paramref name="max"/>
        /// characters. In a field of one line a line break becomes a space, or nothing at all in a link (those break when they are long).
        /// </summary>
        public static string Clean(string text, int max, bool lines)
        {
            if (string.IsNullOrEmpty(text) || max <= 0)
            {
                return string.Empty;
            }
            int first = 0;
            while (first < text.Length && (char.IsWhiteSpace(text[first]) || IsHidden(text[first])))
            {
                first++;
            }
            bool link = string.CompareOrdinal(text, first, "http://", 0, 7) == 0 || string.CompareOrdinal(text, first, "https://", 0, 8) == 0;
            StringBuilder clean = new StringBuilder(Mathf.Min(text.Length - first, max));
            for (int i = first; i < text.Length && clean.Length < max; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\u2028' || c == '\u2029')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                    if (lines)
                    {
                        clean.Append('\n');
                    }
                    else if (!link)
                    {
                        clean.Append(' ');
                    }
                }
                else if (c == '\t')
                {
                    clean.Append(' ');
                }
                else if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) && clean.Length + 2 <= max)
                    {
                        clean.Append(c).Append(text[++i]);
                    }
                }
                else if (!char.IsControl(c) && !char.IsLowSurrogate(c) && !IsHidden(c))
                {
                    clean.Append(c);
                }
            }
            return clean.ToString().TrimEnd();
        }

        /// <summary>Characters that cannot be seen and change how the rest is shown (zero width spaces, text direction).</summary>
        private static bool IsHidden(char c)
        {
            return c == '\u200B' || c == '\uFEFF' || c == '\u200E' || c == '\u200F' || c >= '\u202A' && c <= '\u202E' || c >= '\u2066' && c <= '\u2069';
        }
    }
}
