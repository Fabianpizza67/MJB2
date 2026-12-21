using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The screen over everything while the phone rings, is connected or a call just ended. While connected: microphone, speaker and adding people.</summary>
    public sealed class PhoneCallScreen
    {
        private int shownSecond = -1;
        private string timer = "0:00";
        private string number;
        private string name;
        private bool adding;
        private float scroll;
        private string others = string.Empty;
        private string[] othersFor;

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
            else
            {
                if (phase == CallPhase.Connected)
                {
                    DrawVoiceButtons(ui, area, call, y);
                }
                else
                {
                    adding = false;
                }
                if (RoundButton(ui, area.center.x, y, "hangup", theme.bad, "Hang up"))
                {
                    PhoneClient.Ask(PhoneOp.HangUp);
                }
            }
        }

        /// <summary>The voice of a call: who else is in it, the microphone, the speaker, and adding somebody from the contacts.</summary>
        private void DrawVoiceButtons(PhoneUi ui, Rect area, PhoneCallStateView call, float hangUpY)
        {
            PhoneTheme theme = ui.Theme;
            if (call.others != null && call.others.Length > 0 || call.ringing > 0)
            {
                if (othersFor != call.others)
                {
                    othersFor = call.others;
                    others = "With " + string.Join(", ", System.Array.ConvertAll(call.others ?? new string[0], PhoneClient.NameOf));
                }
                ui.Label(new Rect(16f, area.y + 300f, area.width - 32f, 40f), call.ringing > 0 ? others + " (+" + call.ringing + " ringing)" : others, theme.smallCentre, theme.faint);
            }
            float width = (area.width - 48f) / 3f;
            float y = hangUpY - 70f;
            if (ui.Button(new Rect(16f, y, width, 44f), call.micOff ? "Mic off" : "Mic on", call.micOff))
            {
                PhoneClient.AskOption(PhoneOp.CallMic, !call.micOff);
            }
            if (ui.Button(new Rect(24f + width, y, width, 44f), call.speaker ? "Speaker on" : "Speaker", call.speaker))
            {
                PhoneClient.AskOption(PhoneOp.CallSpeaker, !call.speaker);
            }
            bool room = call.max <= 0 || (call.others != null ? call.others.Length : 0) + call.ringing + 1 < call.max;
            if (ui.Button(new Rect(32f + 2f * width, y, width, 44f), adding ? "Close" : "Add", adding) && (room || adding))
            {
                adding = !adding;
            }
            if (adding)
            {
                DrawContacts(ui, new Rect(16f, area.y + 340f, area.width - 32f, y - area.y - 350f));
            }
        }

        private void DrawContacts(PhoneUi ui, Rect view)
        {
            PhoneContactView[] contacts = PhoneClient.Contacts;
            if (contacts.Length == 0)
            {
                ui.Label(view, "No contacts to add.", ui.Theme.smallCentre);
                return;
            }
            scroll = ui.BeginList(view, scroll, contacts.Length * 40f);
            for (int i = 0; i < contacts.Length; i++)
            {
                if (ui.Near(i * 40f, 36f) && ui.Button(new Rect(0f, i * 40f, view.width - 6f, 36f), contacts[i].name))
                {
                    PhoneClient.AskNumber(PhoneOp.AddToCall, contacts[i].number);
                    adding = false;
                }
            }
            ui.EndList();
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
