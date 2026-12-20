using System;
using System.IO;
using CityGame.Characters;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>Pasting and typing in text fields, without a running game: what is cleaned, which keys exist, and that every field takes part.</summary>
    public static class SelfTestsText
    {
        private const string Link = "https://radio.example.com:8000/a-b_c.mp3?x=1&y=%20~z+1#t@q";

        public static void Run()
        {
            Cleaning();
            Keys();
            LinkFields();
            Names();
            EveryField();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "text: " + what);
        }

        private static void Cleaning()
        {
            Check(TextPaste.Clean(Link, PhoneRadio.MaxLink, false) == Link, "a link is pasted as it is");
            Check(TextPaste.Clean(" \t\r\n" + Link + "\r\n ", PhoneRadio.MaxLink, false) == Link, "spaces and line breaks around it are gone");
            Check(TextPaste.Clean("https://radio.exa\r\nmple.com/a\nb", 400, false) == "https://radio.example.com/ab", "a link that was broken over lines is whole again");
            Check(TextPaste.Clean("one\r\ntwo\nthree\rfour", 100, false) == "one two three four", "in one line a line break is a space");
            Check(TextPaste.Clean("one\r\ntwo\rthree", 100, true) == "one\ntwo\nthree", "a note keeps its lines");
            Check(TextPaste.Clean("a\0b\u0007c\u001b[31m\u200B\u202Ed", 100, false) == "abc[31md", "control and invisible characters are gone");
            Check(TextPaste.Clean(new string('x', 5000), 400, false).Length == 400 && TextPaste.Clean("abc", 0, false).Length == 0 && TextPaste.Clean("abc", -3, false).Length == 0,
                "never longer than the room there is");
            Check(TextPaste.Clean("ab\U0001F600", 3, false) == "ab" && TextPaste.Clean("ab\U0001F600", 4, false) == "ab\U0001F600", "a character of two halves is never cut through");
            Check(TextPaste.Clean(null, 10, false).Length == 0 && TextPaste.Clean(" \n ", 10, false).Length == 0, "nothing gives nothing");
            const string script = "<b>x</b>'; DROP TABLE accounts; -- ${x}";
            Check(TextPaste.Clean(script, 100, false) == script, "a text that looks like a command stays only a text");
        }

        private static void Keys()
        {
            string missing = string.Empty;
            for (char c = ' '; c <= '~'; c++)
            {
                missing += PhoneKeyboard.Has(c) ? string.Empty : c.ToString();
            }
            Check(missing.Length == 0, "the on-screen keyboard has every character of a normal keyboard (missing: " + missing + ")");
            Check(TextPaste.IsPaste(Key(KeyCode.V, EventModifiers.Control)) && TextPaste.IsPaste(Key(KeyCode.V, EventModifiers.Command))
                && TextPaste.IsPaste(Key(KeyCode.Insert, EventModifiers.Shift)), "Ctrl+V, Cmd+V and Shift+Insert paste");
            Check(!TextPaste.IsPaste(Key(KeyCode.V, EventModifiers.None)) && !TextPaste.IsPaste(Key(KeyCode.V, EventModifiers.Control | EventModifiers.Alt))
                && !TextPaste.IsPaste(Key(KeyCode.Insert, EventModifiers.None)), "V, AltGr+V and Insert do not");
        }

        private static Event Key(KeyCode key, EventModifiers with)
        {
            return new Event { type = EventType.KeyDown, keyCode = key, modifiers = with };
        }

        private static void LinkFields()
        {
            Check(PhoneRadio.Check(Link, out _) != null, "the radio takes a link with : / ? & = % # @ - _ . ~ +");
            Check(PhoneRadio.Check("file:///C:/x.mp3", out _) == null && PhoneRadio.Check("javascript:alert(1)", out _) == null && PhoneRadio.Check("x", out _) == null,
                "the radio still refuses everything that is not a web link");
        }

        /// <summary>A field with a letters-only rule takes a pasted text in, but the rule still refuses what is not a name.</summary>
        private static void Names()
        {
            NameFilter filter = NameFilter.FromResources();
            string[] bad = { "Jan://", "J4n", "Jan@home", "Jan_Piet", "Jan#", "Jan?x=1", "<b>Jan</b>", "Jan.", "Jan/Piet", "Jan&Co" };
            for (int i = 0; i < bad.Length; i++)
            {
                string pasted = TextPaste.Clean(bad[i], NameRules.MaxLength, false);
                Check(pasted == bad[i] && NameRules.Check(NameRules.Tidy(pasted), "First name", filter) != null, "a pasted name '" + bad[i] + "' is refused");
            }
            Check(NameRules.Check(NameRules.Tidy(TextPaste.Clean("  Jan-Willem \r\n", NameRules.MaxLength, false)), "First name", filter) == null, "a normal pasted name is allowed");
            Check(TextPaste.Clean(new string('a', 60), NameRules.MaxLength, false).Length == NameRules.MaxLength, "a pasted name is cut to the longest one");
        }

        /// <summary>Reads the scripts: a text field that does not go through TextPaste.Field would not have the same pasting.</summary>
        private static void EveryField()
        {
            string[] kinds = { "GUI.TextField(", "GUI.TextArea(", "GUI.PasswordField(", "GUILayout.TextField(", "GUILayout.TextArea(", "GUILayout.PasswordField(" };
            string wrong = string.Empty;
            int found = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "_Game/Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (path.Contains("/Editor/") || path.EndsWith("/TextPaste.cs", StringComparison.Ordinal))
                {
                    continue;
                }
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (Array.Exists(kinds, kind => lines[i].Contains(kind)))
                    {
                        found++;
                        wrong += lines[i].Contains("TextPaste.Field(") ? string.Empty : " " + Path.GetFileName(file) + ":" + (i + 1);
                    }
                }
            }
            Check(found >= 9 && wrong.Length == 0, "every text field of the game can be pasted in (" + found + " found, without it:" + (wrong.Length == 0 ? " none" : wrong) + ")");
        }
    }
}
