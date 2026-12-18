using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The on-screen keyboard for controllers, at the bottom of the phone. It fills in the field that was chosen.</summary>
    public sealed class PhoneKeyboard
    {
        private const int Columns = 10;
        private const float TallestKey = 42f;
        private const float TallestText = 92f;

        private static readonly string[] Small = Split("1234567890qwertyuiopasdfghjkl'zxcvbnm,.?");
        private static readonly string[] Large = Split("1234567890QWERTYUIOPASDFGHJKL\"ZXCVBNM-:/");

        private bool shift;

        private static string[] Split(string keys)
        {
            string[] result = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                result[i] = keys[i].ToString();
            }
            return result;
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
            ui.Label(shown, text.Length > 120 ? "..." + text.Substring(text.Length - 117) : text.Length == 0 ? "..." : text, theme.area);

            string[] keys = shift ? Large : Small;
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
            if (ui.Button(new Rect(6f, y, 62f, keyHeight - 4f), shift ? "abc" : "ABC"))
            {
                shift = !shift;
            }
            if (ui.Button(new Rect(72f, y, area.width - 72f - 148f, keyHeight - 4f), "space"))
            {
                ui.EditType(" ");
            }
            if (ui.IconButton(new Rect(area.width - 142f, y, 60f, keyHeight - 4f), "erase", theme.card, theme.text, 10f))
            {
                ui.EditErase();
            }
            if (ui.Button(new Rect(area.width - 78f, y, 72f, keyHeight - 4f), "Done", true))
            {
                ui.EditDone();
            }
        }
    }
}
