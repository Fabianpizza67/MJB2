using System;
using System.Collections.Generic;
using CityGame.Phones;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The linked phone: recent calls and recent texts. Read-only; texts are answered on the phone itself.</summary>
    public sealed class CarPhonePage : CarPage
    {
        public const int LatestMessages = 10;
        private const int MostRows = 20;

        private bool texts;
        private long chat;
        private float scroll;
        private string[] callNames = new string[0];
        private string[] callTimes = new string[0];
        private string[] chatNames = new string[0];
        private string[] chatLines = new string[0];
        private readonly List<string> messages = new List<string>(LatestMessages);

        public override string Title => "Phone";

        public override void Opened()
        {
            base.Opened();
            chat = 0;
            scroll = 0f;
            PhoneClient.Ask(PhoneOp.Open);
        }

        public override bool Back()
        {
            if (chat == 0)
            {
                return false;
            }
            chat = 0;
            scroll = 0f;
            return true;
        }

        public override void Draw(PhoneUi ui, Rect area)
        {
            if (!CarScreen.PhoneLinked)
            {
                ui.Label(area, "No phone is linked.", ui.Theme.centre);
                return;
            }
            if (PhoneClient.Me.needPin)
            {
                ui.Label(new Rect(area.x + 20f, area.y, area.width - 40f, area.height), "Your phone is linked. Enter your PIN on the phone to see calls and texts here.", ui.Theme.centre);
                return;
            }
            if (PhoneChanged())
            {
                Build();
            }
            float half = (area.width - 2f * Pad - 6f) * 0.5f;
            if (ui.Button(new Rect(area.x + Pad, area.y, half, 30f), "Calls", !texts) && texts)
            {
                texts = false;
                scroll = 0f;
            }
            if (ui.Button(new Rect(area.x + Pad + half + 6f, area.y, half, 30f), "Texts", texts))
            {
                texts = true;
                chat = 0;
                scroll = 0f;
            }
            Rect list = new Rect(area.x, area.y + 36f, area.width, area.height - 40f);
            if (texts && chat != 0)
            {
                DrawMessages(ui, list);
            }
            else if (texts)
            {
                DrawChats(ui, list);
            }
            else
            {
                DrawCalls(ui, list);
            }
        }

        private void DrawCalls(PhoneUi ui, Rect list)
        {
            if (callNames.Length == 0)
            {
                ui.Label(list, "No calls yet.", ui.Theme.centre);
                return;
            }
            scroll = ui.BeginList(list, scroll, callNames.Length * (Row + Gap));
            for (int i = 0; i < callNames.Length; i++)
            {
                float y = i * (Row + Gap);
                if (ui.Near(y, Row))
                {
                    ListRow(ui, new Rect(Pad, y, list.width - 2f * Pad, Row), callNames[i], callTimes[i], 150f);
                }
            }
            ui.EndList();
        }

        private void DrawChats(PhoneUi ui, Rect list)
        {
            if (chatNames.Length == 0)
            {
                ui.Label(list, "No texts yet.", ui.Theme.centre);
                return;
            }
            scroll = ui.BeginList(list, scroll, chatNames.Length * (Row + Gap));
            int picked = -1;
            for (int i = 0; i < chatNames.Length; i++)
            {
                float y = i * (Row + Gap);
                if (ui.Near(y, Row) && ListRow(ui, new Rect(Pad, y, list.width - 2f * Pad, Row), chatNames[i], chatLines[i], list.width * 0.5f))
                {
                    picked = i;
                }
            }
            ui.EndList();
            if (picked >= 0 && picked < PhoneClient.Chats.Length)
            {
                chat = PhoneClient.Chats[picked].id;
                scroll = 100000f;
                PhoneClient.Ask(PhoneOp.OpenChat, chat);
                Build();
            }
        }

        private void DrawMessages(PhoneUi ui, Rect list)
        {
            if (messages.Count == 0)
            {
                ui.Label(list, "Nothing to show.", ui.Theme.centre);
                return;
            }
            float width = list.width - 2f * Pad;
            float total = 0f;
            for (int i = 0; i < messages.Count; i++)
            {
                total += HeightOf(ui, messages[i], width) + Gap;
            }
            scroll = ui.BeginList(list, scroll, total);
            float y = 0f;
            for (int i = 0; i < messages.Count; i++)
            {
                float h = HeightOf(ui, messages[i], width);
                ui.Card(new Rect(Pad, y, width, h), ui.Theme.card, 7f);
                ui.Label(new Rect(Pad + 8f, y + 5f, width - 16f, h - 8f), messages[i], ui.Theme.wrap);
                y += h + Gap;
            }
            ui.EndList();
        }

        private readonly Dictionary<string, float> heights = new Dictionary<string, float>(StringComparer.Ordinal);

        private float HeightOf(PhoneUi ui, string text, float width)
        {
            if (!heights.TryGetValue(text, out float height))
            {
                height = ui.Theme.wrap.CalcHeight(new GUIContent(text), width - 16f) + 10f;
                heights[text] = height;
            }
            return height;
        }

        private void Build()
        {
            int calls = Mathf.Min(PhoneClient.Calls.Length, MostRows);
            callNames = new string[calls];
            callTimes = new string[calls];
            for (int i = 0; i < calls; i++)
            {
                PhoneCallView c = PhoneClient.Calls[i];
                callNames[i] = PhoneClient.NameOf(c.number);
                callTimes[i] = CallKind(c) + "  " + PhoneFormat.When(c.at);
            }
            int chats = Mathf.Min(PhoneClient.Chats.Length, MostRows);
            chatNames = new string[chats];
            chatLines = new string[chats];
            for (int i = 0; i < chats; i++)
            {
                PhoneChatView c = PhoneClient.Chats[i];
                chatNames[i] = (c.unread > 0 ? "* " : string.Empty) + NameOf(c);
                chatLines[i] = PhoneFormat.Line(c.lastText ?? string.Empty, 26);
            }
            messages.Clear();
            heights.Clear();
            if (chat != 0 && PhoneClient.Messages.TryGetValue(chat, out List<PhoneMessageView> all))
            {
                for (int i = Mathf.Max(0, all.Count - LatestMessages); i < all.Count; i++)
                {
                    PhoneMessageView m = all[i];
                    string who = string.IsNullOrEmpty(m.sender) ? "You" : PhoneClient.NameOf(m.sender);
                    messages.Add(who + ", " + PhoneFormat.When(m.at) + "\n" + (m.deleted ? "(deleted)" : m.text));
                }
            }
        }

        private static string CallKind(PhoneCallView c)
        {
            if (!c.incoming)
            {
                return "Called";
            }
            return c.outcome == (int)CallOutcome.Answered ? "Answered" : c.outcome == (int)CallOutcome.Declined ? "Declined" : "Missed";
        }

        private static string NameOf(PhoneChatView c)
        {
            if (c.group && !string.IsNullOrEmpty(c.title))
            {
                return c.title;
            }
            return c.members.Length > 0 ? PhoneClient.NameOf(c.members[0]) : "Chat";
        }
    }

    /// <summary>A call over the whole car screen: answer, decline or hang up. There is no voice.</summary>
    public sealed class CarCallView
    {
        private int shownSecond = -1;
        private string timer = string.Empty;
        private string number;
        private string name;

        public void Draw(PhoneUi ui, Rect area)
        {
            PhoneCallStateView call = PhoneClient.Call;
            if (number != call.number)
            {
                number = call.number;
                name = PhoneClient.NameOf(number);
            }
            PhoneTheme theme = ui.Theme;
            ui.Fill(area, theme.page, 0f);
            ui.Label(new Rect(area.x, area.y + 24f, area.width, 40f), name, theme.big);
            CallPhase phase = PhoneClient.Phase;
            ui.Label(new Rect(area.x, area.y + 68f, area.width, 24f), Line(phase, call.text), theme.centre);
            Color white = theme.contrast ? Color.black : Color.white;
            float y = area.yMax - 74f;
            if (phase == CallPhase.Incoming)
            {
                if (ui.Button(new Rect(area.center.x - 150f, y, 140f, 52f), "Decline", theme.bad, white))
                {
                    PhoneClient.Ask(PhoneOp.HangUp);
                }
                if (ui.Button(new Rect(area.center.x + 10f, y, 140f, 52f), "Answer", theme.good, white))
                {
                    PhoneClient.Ask(PhoneOp.Answer);
                }
            }
            else if (phase == CallPhase.Ended)
            {
                if (ui.Button(new Rect(area.center.x - 70f, y, 140f, 52f), "Close"))
                {
                    PhoneClient.DismissCall();
                }
            }
            else if (ui.Button(new Rect(area.center.x - 70f, y, 140f, 52f), "Hang up", theme.bad, white))
            {
                PhoneClient.Ask(PhoneOp.HangUp);
            }
        }

        private string Line(CallPhase phase, string text)
        {
            switch (phase)
            {
                case CallPhase.Outgoing: return "Ringing...";
                case CallPhase.Incoming: return "is calling you";
                case CallPhase.Connected:
                    int second = (int)(Time.unscaledTime - PhoneClient.CallSince);
                    if (second != shownSecond)
                    {
                        shownSecond = second;
                        timer = "Connected  " + PhoneFormat.Length(second);
                    }
                    return timer;
                default: return text;
            }
        }
    }
}
