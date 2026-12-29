using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The Phone app: number pad, recent calls and your contacts to call.</summary>
    public sealed class CallsPage : PhonePage
    {
        private static readonly string[] Tabs = { "Keypad", "Recents", "Contacts" };

        private struct Line
        {
            public string number;
            public string title;
            public string under;
            public string at;
            public bool missed;
        }

        private readonly List<Line> recents = new List<Line>();
        private int tab;
        private string typed = string.Empty;
        private string known = string.Empty;
        private float recentScroll;
        private float contactScroll;

        public override string Title => "Phone";

        public override void Draw(Rect area)
        {
            if (Changed())
            {
                Build();
            }
            float width = (area.width - 2f * Pad) / Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (Ui.Button(new Rect(Pad + i * width + 2f, area.y, width - 4f, 36f), Tabs[i], i == tab))
                {
                    tab = i;
                }
            }
            Rect body = new Rect(area.x, area.y + 46f, area.width, area.height - 46f);
            if (tab == 0)
            {
                DrawPad(body);
            }
            else if (tab == 1)
            {
                DrawRecents(body);
            }
            else
            {
                DrawContacts(body);
            }
        }

        private void Build()
        {
            recents.Clear();
            for (int i = 0; i < PhoneClient.Calls.Length; i++)
            {
                PhoneCallView call = PhoneClient.Calls[i];
                CallOutcome outcome = (CallOutcome)call.outcome;
                recents.Add(new Line
                {
                    number = call.number, title = PhoneClient.NameOf(call.number), at = PhoneFormat.When(call.at), missed = call.incoming && outcome == CallOutcome.Missed,
                    under = Describe(call.incoming, outcome, call.seconds)
                });
            }
            SetTyped(typed);
        }

        private static string Describe(bool incoming, CallOutcome outcome, int seconds)
        {
            string way = incoming ? "In" : "Out";
            switch (outcome)
            {
                case CallOutcome.Answered:
                    return way + ", " + PhoneFormat.Length(seconds);
                case CallOutcome.Declined:
                    return way + ", declined";
                case CallOutcome.Busy:
                    return way + ", line busy";
                case CallOutcome.Offline:
                    return way + ", not online";
                case CallOutcome.Unreachable:
                    return way + ", not reachable";
                default:
                    return incoming ? "Missed call" : way + ", no answer";
            }
        }

        private void SetTyped(string value)
        {
            typed = value;
            string number = PhoneNumbers.Parse(value);
            known = number != null && PhoneClient.IsContact(number) ? PhoneClient.NameOf(number) : string.Empty;
        }

        private void DrawPad(Rect area)
        {
            string before = typed;
            if (Ui.Entered("phone.number"))
            {
                Dial();
            }
            string now = Ui.Field("phone.number", new Rect(Pad, area.y + 6f, area.width - 2f * Pad - 54f, 44f), typed, 14, "06-...");
            if (now != before)
            {
                SetTyped(now);
            }
            if (Ui.IconButton(new Rect(area.width - Pad - 46f, area.y + 6f, 46f, 44f), "erase", Theme.card, Theme.text, 10f) && typed.Length > 0)
            {
                SetTyped(typed.Substring(0, typed.Length - 1));
            }
            Ui.Label(new Rect(Pad, area.y + 54f, area.width - 2f * Pad, 24f), known, Theme.centre, Theme.faint);
            int key = PhonePinPage.Pad12(Ui, new Rect(area.center.x - 130f, area.y + 84f, 260f, 290f), false);
            if (key >= 0 && typed.Length < 14)
            {
                SetTyped(typed + key);
            }
            if (Ui.IconButton(new Rect(area.center.x - 34f, area.y + 392f, 68f, 68f), "phone", Theme.good, Theme.contrast ? Color.black : Color.white, 34f))
            {
                Dial();
            }
        }

        public static void Call(string number)
        {
            PhoneClient.AskNumber(PhoneOp.Call, number);
        }

        /// <summary>112 and 911 also open their page, where somebody without a dispatcher chooses who has to come.</summary>
        private void Dial()
        {
            Call(typed);
            if (EmergencyNumbers.Is(typed))
            {
                Phone.OpenAnyway(PhoneApps.Emergency);
            }
        }

        private void DrawRecents(Rect area)
        {
            if (recents.Count == 0)
            {
                Ui.Label(new Rect(Pad, area.y + 40f, area.width - 2f * Pad, 40f), "No calls yet.", Theme.centre);
                return;
            }
            string call = null;
            recentScroll = Ui.BeginList(area, recentScroll, recents.Count * (Row + Gap));
            for (int i = 0; i < recents.Count; i++)
            {
                float y = i * (Row + Gap);
                if (Ui.Near(y, Row) && ListRow(new Rect(Pad, y, area.width - 2f * Pad, Row), recents[i].title, recents[i].under, recents[i].at, recents[i].missed ? Theme.bad : Theme.text))
                {
                    call = recents[i].number;
                }
            }
            Ui.EndList();
            if (call != null)
            {
                tab = 0;
                SetTyped(call);
            }
        }

        private void DrawContacts(Rect area)
        {
            PhoneContactView[] contacts = PhoneClient.Contacts;
            if (contacts.Length == 0)
            {
                Ui.Label(new Rect(Pad, area.y + 40f, area.width - 2f * Pad, 60f), "No contacts yet. Add them in the Contacts app.", Theme.centre);
                return;
            }
            string call = null;
            contactScroll = Ui.BeginList(area, contactScroll, contacts.Length * (Row + Gap));
            for (int i = 0; i < contacts.Length; i++)
            {
                float y = i * (Row + Gap);
                if (Ui.Near(y, Row) && ListRow(new Rect(Pad, y, area.width - 2f * Pad, Row), contacts[i].name, contacts[i].number, "Call", Theme.text))
                {
                    call = contacts[i].number;
                }
            }
            Ui.EndList();
            if (call != null)
            {
                Call(call);
            }
        }
    }
}
