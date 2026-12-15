using UnityEngine;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// A letter grid for typing a name with a game controller (or the mouse): the d-pad moves, A types, B deletes.
    /// Starts with a capital and capitalises again after a space or hyphen. Plain class, drawn by the creator.
    /// </summary>
    public sealed class OnScreenKeyboard
    {
        private const string Shift = "Shift";
        private const string Delete = "Delete";
        private const string Done = "Done";
        private const string Space = "Space";

        private static readonly string[][] Keys =
        {
            new[] { "a", "b", "c", "d", "e", "f", "g", "h", "i", "j" },
            new[] { "k", "l", "m", "n", "o", "p", "q", "r", "s", "t" },
            new[] { "u", "v", "w", "x", "y", "z", "'", "-", "é", "è" },
            new[] { "ë", "ï", "ö", "ü", "ç", "ñ", "ø", "å", "á", "ó" },
            new[] { Shift, Space, Delete, Done }
        };

        private int row;
        private int column;
        private bool upper = true;

        public string Text { get; private set; } = string.Empty;
        public int MaxLength { get; set; } = 20;

        public void Begin(string text)
        {
            Text = text ?? string.Empty;
            upper = Text.Length == 0 || IsBreak(Text[Text.Length - 1]);
            row = 0;
            column = 0;
        }

        public void Move(int dx, int dy)
        {
            row = (row + dy + Keys.Length) % Keys.Length;
            column = Mathf.Clamp(column, 0, Keys[row].Length - 1);
            column = (column + dx + Keys[row].Length) % Keys[row].Length;
        }

        /// <summary>Presses the selected key. Returns true when Done was pressed.</summary>
        public bool Press()
        {
            return PressKey(Keys[row][column]);
        }

        public void Backspace()
        {
            if (Text.Length > 0)
            {
                Text = Text.Substring(0, Text.Length - 1);
                upper = Text.Length == 0 || IsBreak(Text[Text.Length - 1]);
            }
        }

        private bool PressKey(string key)
        {
            switch (key)
            {
                case Done:
                    return true;
                case Shift:
                    upper = !upper;
                    return false;
                case Delete:
                    Backspace();
                    return false;
                case Space:
                    Type(" ");
                    return false;
                default:
                    Type(upper ? key.ToUpperInvariant() : key);
                    return false;
            }
        }

        private void Type(string letter)
        {
            if (Text.Length >= MaxLength)
            {
                return;
            }
            Text += letter;
            upper = IsBreak(letter[0]);
        }

        private static bool IsBreak(char c)
        {
            return c == ' ' || c == '-';
        }

        /// <summary>Draws the grid inside the area (reference pixels). Returns true when Done was clicked.</summary>
        public bool Draw(Rect area, GUIStyle keyStyle, GUIStyle focusStyle)
        {
            bool done = false;
            float gap = 4f;
            float rowHeight = (area.height - gap * (Keys.Length - 1)) / Keys.Length;
            for (int r = 0; r < Keys.Length; r++)
            {
                string[] keys = Keys[r];
                float keyWidth = (area.width - gap * (keys.Length - 1)) / keys.Length;
                for (int c = 0; c < keys.Length; c++)
                {
                    Rect rect = new Rect(area.x + c * (keyWidth + gap), area.y + r * (rowHeight + gap), keyWidth, rowHeight);
                    string label = keys[c];
                    if (label.Length == 1 && upper)
                    {
                        label = label.ToUpperInvariant();
                    }
                    if (GUI.Button(rect, label, r == row && c == column ? focusStyle : keyStyle))
                    {
                        row = r;
                        column = c;
                        done |= PressKey(keys[c]);
                    }
                }
            }
            return done;
        }
    }
}
