using System;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The on-screen keyboard for controllers and car screens, at the bottom of the screen. It fills in the field that was chosen. Three pages: small
    /// letters, capitals, and signs with everything a link can have. The real keyboard works at the same time (PhoneUi.EditKey).
    /// </summary>
    public sealed class PhoneKeyboard
    {
        private const int Columns = 10;
        private const float TallestKey = 42f;
        private const float TallestText = 92f;

        private static readonly string[] Small = Split("1234567890qwertyuiopasdfghjkl'zxcvbnm,.?");
        private static readonly string[] Large = Split("1234567890QWERTYUIOPASDFGHJKL\"ZXCVBNM-:/");
        private static readonly string[] Signs = Split(":/?&=%#@-_.~+*()[]{}!\"',;\\|<>^`$€£ëéïöü°");
        private static readonly string Empty = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor
            ? "Type, or paste with Cmd+V" : "Type, or paste with Ctrl+V";

        private string[] page = Small;

        private static string[] Split(string keys)
        {
            string[] result = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                result[i] = keys[i].ToString();
            }
            return result;
        }

        /// <summary>Whether a character is on one of the pages.</summary>
        public static bool Has(char c)
        {
            string key = c.ToString();
            return c == ' ' || Array.IndexOf(Small, key) >= 0 || Array.IndexOf(Large, key) >= 0 || Array.IndexOf(Signs, key) >= 0;
        }

        public void Draw(PhoneUi ui, Rect body)
        {
            PhoneTheme theme = ui.Theme;
            // On the low car screens the keys and the text shrink until everything fits.
            float top = Mathf.Min(TallestText, body.height * 0.22f);
            float keyHeight = Mathf.Min(TallestKey, (body.height - top - 8f) / 5f);
            Rect area = new Rect(0f, body.yMax - top - 5f * keyHeight - 8f, body.width, top + 5f * keyHeight + 8f);
            ui.Fill(area, theme.contrast ? Color.black : new Color(0.05f, 0.06f, 0.08f, 1f), 12f);
            Rect shown = new Rect(10f, area.y + 8f, area.width - 20f, top - 16f);
            ui.Card(shown, theme.card, 8f);
            // The end of the text stays in view.
            string text = ui.EditText;
            ui.Label(shown, text.Length > 120 ? "..." + text.Substring(text.Length - 117) : text.Length == 0 ? Empty : text, theme.area);

            string[] keys = page;
            float width = (area.width - 8f) / Columns;
            float y = area.y + top;
            for (int i = 0; i < keys.Length; i++)
            {
                if (ui.Button(new Rect(4f + i % Columns * width + 2f, y + i / Columns * keyHeight + 2f, width - 4f, keyHeight - 4f), keys[i]))
                {
                    ui.EditType(keys[i]);
                }
            }
            y += 4f * keyHeight + 2f;
            float height = keyHeight - 4f;
            if (ui.Button(new Rect(6f, y, 1.4f * width - 4f, height), page == Small ? "ABC" : "abc"))
            {
                page = page == Small ? Large : Small;
            }
            if (ui.Button(new Rect(6f + 1.4f * width, y, 1.4f * width - 4f, height), "#:/", page == Signs))
            {
                page = page == Signs ? Small : Signs;
            }
            if (ui.Button(new Rect(6f + 2.8f * width, y, 2.5f * width - 4f, height), "space"))
            {
                ui.EditType(" ");
            }
            if (ui.IconButton(new Rect(6f + 5.3f * width, y, 1.3f * width - 4f, height), "erase", theme.card, theme.text, 10f))
            {
                ui.EditErase();
            }
            if (ui.Button(new Rect(6f + 6.6f * width, y, 1.7f * width - 4f, height), "Paste"))
            {
                ui.EditPaste();
            }
            if (ui.Button(new Rect(6f + 8.3f * width, y, 1.7f * width - 4f, height), "Done", true))
            {
                ui.EditDone();
            }
        }
    }
}
