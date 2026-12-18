using CityGame.Core;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The phone's settings: silent mode, the PIN, size and contrast, and the blocked numbers.</summary>
    public sealed class SettingsPage : PhonePage
    {
        private const float ScaleStep = 0.05f;

        private string pin = string.Empty;
        private string oldPin = string.Empty;
        private string size = string.Empty;
        private int shownSize = -1;
        private string number = string.Empty;
        private string[] blocked = new string[0];
        private float scroll;

        public override string Title => "Settings";

        public override bool Answered(PhoneResultView result)
        {
            if (result.ok && (result.op == (int)PhoneOp.SetPin || result.op == (int)PhoneOp.ClearPin))
            {
                pin = string.Empty;
                oldPin = string.Empty;
            }
            return false;
        }

        public override void Draw(Rect area)
        {
            PhoneMeView me = PhoneClient.Me;
            if (Changed())
            {
                number = "Your number: " + me.number;
                blocked = new string[PhoneClient.Blocked.Count];
                PhoneClient.Blocked.CopyTo(blocked);
            }
            int percent = Mathf.RoundToInt(UiPrefs.Scale * 100f);
            if (percent != shownSize)
            {
                shownSize = percent;
                size = "Size " + percent + " %";
            }
            float width = area.width - 2f * Pad;
            scroll = Ui.BeginList(area, scroll, 452f + (me.hasPin ? 48f : 0f) + Mathf.Max(1, blocked.Length) * 48f);
            float y = 0f;
            Ui.Label(new Rect(Pad, y, width, 30f), number, Theme.centre);
            y += 36f;
            if (Ui.Toggle(new Rect(Pad, y, width, 46f), "Silent mode", me.silent))
            {
                PhoneRunner.Ask(PhoneOp.SetSilent, new PhoneRequest { on = !me.silent });
            }
            y += 62f;
            y = DrawDisplay(y, width);
            y = DrawPin(me, y, width);
            Ui.Label(new Rect(Pad, y, width, 22f), "Blocked numbers", Theme.small);
            y += 26f;
            if (blocked.Length == 0)
            {
                Ui.Label(new Rect(Pad, y, width, 30f), "Nobody is blocked.", Theme.centre, Theme.faint);
            }
            for (int i = 0; i < blocked.Length; i++)
            {
                if (ListRow(new Rect(Pad, y, width, 42f), PhoneClient.NameOf(blocked[i]), string.Empty, "unblock", Theme.text))
                {
                    PhoneClient.AskNumber(PhoneOp.Unblock, blocked[i]);
                }
                y += 48f;
            }
            Ui.EndList();
        }

        private float DrawDisplay(float y, float width)
        {
            Ui.Label(new Rect(Pad, y, width, 22f), "Display (phone and health bar, only on this computer)", Theme.small);
            y += 26f;
            if (Ui.Button(new Rect(Pad, y, 60f, 42f), "-"))
            {
                UiPrefs.Scale -= ScaleStep;
            }
            Ui.Label(new Rect(Pad + 60f, y, width - 120f, 42f), size, Theme.centre);
            if (Ui.Button(new Rect(Pad + width - 60f, y, 60f, 42f), "+"))
            {
                UiPrefs.Scale += ScaleStep;
            }
            y += 50f;
            if (Ui.Toggle(new Rect(Pad, y, width, 46f), "High contrast", UiPrefs.HighContrast))
            {
                UiPrefs.HighContrast = !UiPrefs.HighContrast;
            }
            return y + 62f;
        }

        private float DrawPin(PhoneMeView me, float y, float width)
        {
            Ui.Label(new Rect(Pad, y, width, 22f), me.hasPin ? "PIN is on: asked once after logging in" : "PIN is off", Theme.small);
            y += 26f;
            if (me.hasPin)
            {
                oldPin = Ui.Field("pin.old", new Rect(Pad, y, width, 40f), oldPin, 4, "Current PIN");
                y += 48f;
            }
            pin = Ui.Field("pin.new", new Rect(Pad, y, width, 40f), pin, 4, me.hasPin ? "New PIN (4 digits)" : "PIN (4 digits)");
            y += 48f;
            float half = width * 0.5f - 4f;
            if (Ui.Button(new Rect(Pad, y, me.hasPin ? half : width, 42f), me.hasPin ? "Change PIN" : "Set PIN", true))
            {
                PhoneClient.AskText(PhoneOp.SetPin, pin, 0, oldPin);
            }
            if (me.hasPin && Ui.Button(new Rect(Pad + width - half, y, half, 42f), "Turn PIN off"))
            {
                PhoneClient.AskText(PhoneOp.ClearPin, string.Empty, 0, oldPin);
            }
            return y + 58f;
        }
    }
}
