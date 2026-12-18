using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The PIN screen, only the first time the phone is opened after logging in. Also draws the number pad others use.</summary>
    public sealed class PhonePinPage : PhonePage
    {
        private static readonly string[] Keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "*", "0", "#" };

        private string typed = string.Empty;
        private string dots = string.Empty;
        private string message = string.Empty;

        public override string Title => "PIN";

        public override void Draw(Rect area)
        {
            Ui.Label(new Rect(20f, area.y + 60f, area.width - 40f, 30f), "Enter your PIN", Theme.centre);
            Ui.Label(new Rect(20f, area.y + 96f, area.width - 40f, 44f), dots, Theme.big);
            Ui.Label(new Rect(20f, area.y + 146f, area.width - 40f, 40f), message, Theme.centre, Theme.bad);
            int key = Pad12(Ui, new Rect(area.center.x - 120f, area.y + 200f, 240f, 280f), false);
            if (key >= 0 && typed.Length < 4)
            {
                Set(typed + key);
                message = string.Empty;
                if (typed.Length == 4)
                {
                    PhoneClient.AskText(PhoneOp.EnterPin, typed);
                }
            }
            if (Ui.IconButton(new Rect(area.center.x - 30f, area.y + 500f, 60f, 44f), "erase", Theme.card, Theme.text, 10f) && typed.Length > 0)
            {
                Set(typed.Substring(0, typed.Length - 1));
            }
        }

        public override bool Answered(PhoneResultView result)
        {
            Set(string.Empty);
            message = result.ok ? string.Empty : result.text;
            return true;
        }

        private void Set(string value)
        {
            typed = value;
            dots = new string('\u2022', value.Length);
        }

        /// <summary>A number pad. Returns the digit that was pressed, 10 for *, 11 for #, or -1.</summary>
        public static int Pad12(PhoneUi ui, Rect area, bool signs)
        {
            int result = -1;
            float width = area.width / 3f;
            float height = area.height / 4f;
            for (int i = 0; i < Keys.Length; i++)
            {
                if (!signs && (i == 9 || i == 11))
                {
                    continue;
                }
                Rect key = new Rect(area.x + i % 3 * width + 4f, area.y + i / 3 * height + 4f, width - 8f, height - 8f);
                ui.Card(key, ui.Theme.card, 18f);
                ui.Label(key, Keys[i], ui.Theme.big);
                if (ui.Hit(key, 18f))
                {
                    result = i == 9 ? 10 : i == 10 ? 0 : i == 11 ? 11 : i + 1;
                }
            }
            return result;
        }
    }
}
