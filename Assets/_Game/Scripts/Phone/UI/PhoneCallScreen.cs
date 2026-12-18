using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The screen over everything while the phone rings, is connected or a call just ended. There is no voice yet.</summary>
    public sealed class PhoneCallScreen
    {
        private int shownSecond = -1;
        private string timer = "0:00";
        private string number;
        private string name;

        public void Draw(PhoneWindow phone, Rect area)
        {
            PhoneUi ui = phone.Ui;
            PhoneTheme theme = ui.Theme;
            PhoneCallStateView call = PhoneClient.Call;
            if (number != call.number)
            {
                number = call.number;
                name = PhoneClient.NameOf(number);
            }
            ui.Fill(area, theme.page, 20f);
            ui.Fill(new Rect(area.center.x - 46f, area.y + 80f, 92f, 92f), theme.accent, 46f);
            ui.Picture(new Rect(area.center.x - 34f, area.y + 92f, 68f, 68f), PhoneIcons.Get("contacts"), theme.onAccent);
            ui.Label(new Rect(16f, area.y + 190f, area.width - 32f, 40f), name, theme.big);
            if (name != number)
            {
                ui.Label(new Rect(16f, area.y + 232f, area.width - 32f, 22f), number, theme.centre, theme.faint);
            }
            CallPhase phase = PhoneClient.Phase;
            ui.Label(new Rect(16f, area.y + 268f, area.width - 32f, 44f), Line(phase, call.text), theme.centre);

            float y = area.yMax - 130f;
            if (phase == CallPhase.Incoming)
            {
                if (!ui.Interactive)
                {
                    ui.Label(new Rect(20f, y - 60f, area.width - 40f, 44f), phone.Hint, theme.smallCentre);
                }
                if (RoundButton(ui, area.center.x - 84f, y, "hangup", theme.bad, "Decline"))
                {
                    PhoneClient.Ask(PhoneOp.HangUp);
                }
                if (RoundButton(ui, area.center.x + 84f, y, "phone", theme.good, "Accept"))
                {
                    PhoneClient.Ask(PhoneOp.Answer);
                }
            }
            else if (phase == CallPhase.Ended)
            {
                if (ui.Button(new Rect(area.center.x - 70f, y + 8f, 140f, 46f), "Close"))
                {
                    PhoneClient.DismissCall();
                }
            }
            else if (RoundButton(ui, area.center.x, y, "hangup", theme.bad, "Hang up"))
            {
                PhoneClient.Ask(PhoneOp.HangUp);
            }
        }

        private string Line(CallPhase phase, string text)
        {
            switch (phase)
            {
                case CallPhase.Outgoing:
                    return "Ringing...";
                case CallPhase.Incoming:
                    return "is calling you";
                case CallPhase.Connected:
                    int second = (int)(Time.unscaledTime - PhoneClient.CallSince);
                    if (second != shownSecond)
                    {
                        shownSecond = second;
                        timer = "Connected  " + PhoneFormat.Length(second);
                    }
                    return timer;
                default:
                    return text;
            }
        }

        private static bool RoundButton(PhoneUi ui, float x, float y, string icon, Color colour, string label)
        {
            Rect rect = new Rect(x - 33f, y, 66f, 66f);
            ui.Label(new Rect(x - 60f, rect.yMax + 4f, 120f, 20f), label, ui.Theme.smallCentre, ui.Theme.text);
            return ui.IconButton(rect, icon, colour, ui.Theme.contrast ? Color.black : Color.white, 33f);
        }
    }
}
