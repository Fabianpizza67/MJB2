using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>One chat: the messages as balloons, the line to type in, and deleting a message of your own (tap it first).</summary>
    public sealed class ChatView
    {
        private const float Side = 10f;
        private const float MostText = 226f;
        private const float InputHeight = 44f;

        private struct Balloon
        {
            public long id;
            public string number;
            public string text;
            public string foot;
            public string from;
            public bool mine;
            public bool deleted;
            public float y;
            public float width;
            public float height;
        }

        private readonly List<Balloon> balloons = new List<Balloon>();
        private readonly GUIContent content = new GUIContent();
        private PhoneWindow phone;
        private long chatId;
        private string number = string.Empty;
        private string draft = string.Empty;
        private string waiting;
        private long lastId;
        private float total;
        private float scroll;
        private int seen = -1;
        private bool contrast;
        private bool toBottom;

        /// <summary>The message that was tapped, and who sent it ("" = nobody else's).</summary>
        public long ChosenId { get; private set; }

        public string ChosenSender { get; private set; } = string.Empty;

        public void Attach(PhoneWindow window)
        {
            phone = window;
        }

        public void Show(long id, string newNumber)
        {
            if (chatId != id || number != newNumber)
            {
                if (id == 0 || chatId != 0)
                {
                    draft = string.Empty;
                }
                ChosenId = 0;
                ChosenSender = string.Empty;
                lastId = 0;
            }
            chatId = id;
            number = newNumber;
            seen = -1;
            toBottom = true;
        }

        /// <summary>The server took the text.</summary>
        public void Sent()
        {
            if (draft == waiting)
            {
                draft = string.Empty;
            }
            waiting = null;
            toBottom = true;
        }

        public void Draw(Rect area)
        {
            PhoneUi ui = phone.Ui;
            if (seen != PhoneClient.Version || contrast != ui.Theme.contrast)
            {
                seen = PhoneClient.Version;
                contrast = ui.Theme.contrast;
                Build(ui.Theme);
            }
            bool choice = ChosenId != 0;
            Rect list = new Rect(area.x, area.y, area.width, area.height - InputHeight - 12f - (choice ? 46f : 0f));
            if (toBottom && Event.current.type == EventType.Repaint)
            {
                toBottom = false;
                scroll = total;
            }
            scroll = ui.BeginList(list, scroll, total);
            for (int i = 0; i < balloons.Count; i++)
            {
                if (ui.Near(balloons[i].y, balloons[i].height))
                {
                    DrawBalloon(ui, balloons[i], area.width);
                }
            }
            ui.EndList();
            if (choice)
            {
                DrawChoice(ui, new Rect(Side, list.yMax + 4f, area.width - 2f * Side, 38f));
            }
            Rect input = new Rect(Side, area.yMax - InputHeight - 4f, area.width - 2f * Side - 72f, InputHeight);
            bool send = ui.Entered("chat.text");
            int most = PhoneClient.Me != null && PhoneClient.Me.maxText > 0 ? PhoneClient.Me.maxText : 300;
            draft = ui.Field("chat.text", input, draft, most, "Message");
            send |= ui.Button(new Rect(input.xMax + 6f, input.y, 66f, InputHeight), "Send", true);
            if (send && draft.Trim().Length > 0)
            {
                waiting = draft;
                PhoneClient.AskNumber(PhoneOp.SendText, number, draft, chatId);
            }
        }

        private void DrawBalloon(PhoneUi ui, Balloon b, float width)
        {
            PhoneTheme theme = ui.Theme;
            Rect box = new Rect(b.mine ? width - Side - b.width : Side, b.y, b.width, b.height);
            ui.Card(box, b.mine ? theme.mine : theme.card, 12f);
            if (b.id == ChosenId)
            {
                ui.Fill(box, new Color(1f, 1f, 1f, 0.18f), 12f);
            }
            float y = box.y + 6f;
            if (b.from != null)
            {
                ui.Label(new Rect(box.x + 10f, y, box.width - 20f, 16f), b.from, theme.small, theme.accent);
                y += 17f;
            }
            ui.Label(new Rect(box.x + 10f, y, box.width - 20f, box.yMax - y - 20f), b.text, theme.wrap, b.deleted ? theme.faint : theme.text);
            ui.Label(new Rect(box.x + 10f, box.yMax - 20f, box.width - 20f, 16f), b.foot, theme.smallRight);
            if (ui.Hit(box, 12f))
            {
                bool same = ChosenId == b.id;
                ChosenId = same ? 0 : b.id;
                ChosenSender = same ? string.Empty : b.number;
            }
        }

        private void DrawChoice(PhoneUi ui, Rect row)
        {
            if (ChosenSender.Length == 0)
            {
                if (ui.Button(new Rect(row.x, row.y, row.width * 0.6f, row.height), "Delete for everyone"))
                {
                    PhoneClient.Ask(PhoneOp.DeleteMessage, chatId, ChosenId);
                    ChosenId = 0;
                }
            }
            else
            {
                ui.Label(new Rect(row.x, row.y, row.width * 0.6f, row.height), "Block or report: see Options", ui.Theme.small);
            }
            if (ui.Button(new Rect(row.xMax - 90f, row.y, 90f, row.height), "Cancel"))
            {
                ChosenId = 0;
                ChosenSender = string.Empty;
            }
        }

        private void Build(PhoneTheme theme)
        {
            balloons.Clear();
            total = 0f;
            if (chatId == 0 || !PhoneClient.Messages.TryGetValue(chatId, out List<PhoneMessageView> messages))
            {
                return;
            }
            PhoneChatView chat = PhoneClient.Chat(chatId);
            bool group = chat != null && chat.group;
            for (int i = 0; i < messages.Count; i++)
            {
                PhoneMessageView m = messages[i];
                bool mine = string.IsNullOrEmpty(m.sender);
                string text = m.deleted ? "deleted message" : m.text;
                string from = group && !mine ? PhoneClient.NameOf(m.sender) : null;
                string foot = PhoneFormat.When(m.at) + (mine && !m.deleted ? m.state == 2 ? "  read" : m.state == 1 ? "  delivered" : "  sent" : string.Empty);
                content.text = text;
                float width = Mathf.Min(MostText, theme.wrap.CalcSize(content).x + 2f);
                content.text = foot;
                width = Mathf.Max(width, theme.smallRight.CalcSize(content).x + 4f);
                if (from != null)
                {
                    content.text = from;
                    width = Mathf.Min(MostText, Mathf.Max(width, theme.small.CalcSize(content).x + 4f));
                }
                content.text = text;
                float height = theme.wrap.CalcHeight(content, width) + 30f + (from != null ? 17f : 0f);
                balloons.Add(new Balloon
                {
                    id = m.id, number = mine ? string.Empty : m.sender, text = text, foot = foot, from = from, mine = mine, deleted = m.deleted, y = total, width = width + 20f, height = height
                });
                total += height + 6f;
            }
            if (messages.Count > 0 && messages[messages.Count - 1].id > lastId)
            {
                bool arrived = lastId != 0;
                lastId = messages[messages.Count - 1].id;
                toBottom = true;
                if (arrived && !string.IsNullOrEmpty(messages[messages.Count - 1].sender))
                {
                    // The chat is on the screen, so it is read (without asking for all messages again).
                    PhoneRunner.Ask(PhoneOp.OpenChat, new PhoneRequest { id = chatId, on = true });
                }
            }
        }
    }
}
