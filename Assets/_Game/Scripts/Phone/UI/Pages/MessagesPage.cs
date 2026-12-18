using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// Texts: the chat list, starting a chat or a group, and everything around one chat (people, block, report). The chat itself is drawn
    /// by <see cref="ChatView"/>.
    /// </summary>
    public sealed class MessagesPage : PhonePage
    {
        private enum View
        {
            List,
            New,
            Group,
            Chat,
            Options
        }

        private struct Line
        {
            public long id;
            public string title;
            public string under;
            public string at;
            public bool unread;
        }

        private readonly List<Line> lines = new List<Line>();
        private readonly HashSet<string> picked = new HashSet<string>();
        private readonly StringBuilder names = new StringBuilder();
        private readonly ChatView chat = new ChatView();
        private View view;
        private long chatId;
        private string newNumber = string.Empty;
        private string title = string.Empty;
        private string number = string.Empty;
        private string groupName = string.Empty;
        private string members = string.Empty;
        private string optionMessage = string.Empty;
        private float scroll;
        private float pickScroll;
        private float memberScroll;

        public override string Title
        {
            get
            {
                switch (view)
                {
                    case View.New: return "New message";
                    case View.Group: return "New group";
                    case View.Chat: return title;
                    case View.Options: return title;
                    default: return "Messages";
                }
            }
        }

        public override void Opened()
        {
            base.Opened();
            chat.Attach(Phone);
            if (view == View.Chat && chatId != 0)
            {
                OpenChat(chatId);
            }
            else
            {
                view = View.List;
            }
        }

        public override bool Back()
        {
            if (view == View.List)
            {
                return false;
            }
            view = view == View.Options ? View.Chat : View.List;
            Refresh();
            return true;
        }

        /// <summary>Opens the chat with a number, or an empty new one.</summary>
        public void WriteTo(string to)
        {
            for (int i = 0; i < PhoneClient.Chats.Length; i++)
            {
                if (!PhoneClient.Chats[i].group && PhoneClient.Chats[i].members.Length > 0 && PhoneClient.Chats[i].members[0] == to)
                {
                    OpenChat(PhoneClient.Chats[i].id);
                    return;
                }
            }
            chatId = 0;
            newNumber = to;
            view = View.Chat;
            chat.Show(0, to);
            Refresh();
        }

        private void OpenChat(long id)
        {
            chatId = id;
            newNumber = string.Empty;
            view = View.Chat;
            chat.Show(id, string.Empty);
            PhoneClient.Ask(PhoneOp.OpenChat, id);
            Refresh();
        }

        public override bool Answered(PhoneResultView result)
        {
            PhoneOp op = (PhoneOp)result.op;
            if (!result.ok)
            {
                return false;
            }
            if (op == PhoneOp.SendText)
            {
                chat.Sent();
                if (chatId == 0 && view == View.Chat)
                {
                    OpenChat(result.id);
                }
                return true;
            }
            if (op == PhoneOp.CreateGroup)
            {
                picked.Clear();
                groupName = string.Empty;
                OpenChat(result.id);
            }
            else if (op == PhoneOp.LeaveGroup)
            {
                view = View.List;
            }
            return false;
        }

        public override void Draw(Rect area)
        {
            if (Changed())
            {
                Build();
            }
            switch (view)
            {
                case View.New:
                    DrawNew(area);
                    break;
                case View.Group:
                    DrawGroup(area);
                    break;
                case View.Chat:
                    if (Ui.Button(new Rect(area.xMax - 92f, area.y - 42f, 80f, 34f), "Options"))
                    {
                        optionMessage = chat.ChosenSender;
                        view = View.Options;
                    }
                    chat.Draw(area);
                    break;
                case View.Options:
                    DrawOptions(area);
                    break;
                default:
                    DrawList(area);
                    break;
            }
        }

        private void Build()
        {
            lines.Clear();
            for (int i = 0; i < PhoneClient.Chats.Length; i++)
            {
                PhoneChatView c = PhoneClient.Chats[i];
                lines.Add(new Line
                {
                    id = c.id, title = (c.unread > 0 ? "(" + c.unread + ") " : string.Empty) + NameOf(c), under = PhoneFormat.Line(c.lastText, 36), at = PhoneFormat.When(c.lastAt),
                    unread = c.unread > 0
                });
            }
            PhoneChatView open = PhoneClient.Chat(chatId);
            title = open != null ? PhoneFormat.Line(NameOf(open), 24) : newNumber.Length > 0 ? PhoneClient.NameOf(newNumber) : "Chat";
            names.Length = 0;
            if (open != null && open.group)
            {
                names.Append("You");
                for (int i = 0; i < open.members.Length; i++)
                {
                    names.Append(", ").Append(PhoneClient.NameOf(open.members[i]));
                }
            }
            members = names.ToString();
        }

        private static string NameOf(PhoneChatView c)
        {
            return c.group ? c.title : c.members.Length > 0 ? PhoneClient.NameOf(c.members[0]) : "Chat";
        }

        private void DrawList(Rect area)
        {
            float width = area.width - 2f * Pad;
            if (Ui.Button(new Rect(Pad, area.y, width * 0.5f - 4f, 40f), "New message", true))
            {
                number = string.Empty;
                view = View.New;
            }
            if (Ui.Button(new Rect(Pad + width * 0.5f + 4f, area.y, width * 0.5f - 4f, 40f), "New group"))
            {
                view = View.Group;
            }
            Rect list = new Rect(area.x, area.y + 48f, area.width, area.height - 48f);
            if (lines.Count == 0)
            {
                Ui.Label(new Rect(Pad, list.y + 40f, width, 40f), "No messages yet.", Theme.centre);
                return;
            }
            long open = 0;
            scroll = Ui.BeginList(list, scroll, lines.Count * (Row + Gap));
            for (int i = 0; i < lines.Count; i++)
            {
                float y = i * (Row + Gap);
                if (Ui.Near(y, Row) && ListRow(new Rect(Pad, y, width, Row), lines[i].title, lines[i].under, lines[i].at, lines[i].unread ? Theme.accent : Theme.text))
                {
                    open = lines[i].id;
                }
            }
            Ui.EndList();
            if (open != 0)
            {
                OpenChat(open);
            }
        }

        private void DrawNew(Rect area)
        {
            float width = area.width - 2f * Pad;
            bool entered = Ui.Entered("new.number");
            number = Ui.Field("new.number", new Rect(Pad, area.y, width - 88f, 40f), number, 14, "06-...");
            if (Ui.Button(new Rect(Pad + width - 80f, area.y, 80f, 40f), "Next", true) || entered)
            {
                string good = PhoneNumbers.Parse(number);
                if (good == null)
                {
                    Phone.Toast("That is not a phone number (06 and 8 digits).");
                }
                else
                {
                    WriteTo(good);
                    return;
                }
            }
            string to = DrawContacts(new Rect(area.x, area.y + 52f, area.width, area.height - 52f), false);
            if (to != null)
            {
                WriteTo(to);
            }
        }

        private void DrawGroup(Rect area)
        {
            float width = area.width - 2f * Pad;
            groupName = Ui.Field("group.name", new Rect(Pad, area.y, width, 40f), groupName, PhoneText.MaxName, "Name of the group");
            number = Ui.Field("group.number", new Rect(Pad, area.y + 48f, width - 88f, 40f), number, 14, "Add a number: 06-...");
            if (Ui.Button(new Rect(Pad + width - 80f, area.y + 48f, 80f, 40f), "Add"))
            {
                string good = PhoneNumbers.Parse(number);
                if (good == null)
                {
                    Phone.Toast("That is not a phone number (06 and 8 digits).");
                }
                else
                {
                    picked.Add(good);
                    Phone.Toast(good + " will be in the group.");
                    number = string.Empty;
                }
            }
            string toggled = DrawContacts(new Rect(area.x, area.y + 98f, area.width, area.height - 98f - 56f), true);
            if (toggled != null && !picked.Remove(toggled))
            {
                picked.Add(toggled);
            }
            if (Ui.Button(new Rect(Pad, area.yMax - 48f, width, 42f), "Make the group", true))
            {
                string[] numbers = new string[Mathf.Min(picked.Count, PhoneRequest.MaxNumbers)];
                picked.CopyTo(numbers, 0, numbers.Length);
                PhoneRunner.Ask(PhoneOp.CreateGroup, new PhoneRequest { text = groupName, numbers = numbers });
            }
        }

        private string DrawContacts(Rect list, bool picking)
        {
            PhoneContactView[] contacts = PhoneClient.Contacts;
            string chosen = null;
            pickScroll = Ui.BeginList(list, pickScroll, contacts.Length * (Row + Gap));
            for (int i = 0; i < contacts.Length; i++)
            {
                float y = i * (Row + Gap);
                string mark = picking ? picked.Contains(contacts[i].number) ? "added" : "tap to add" : string.Empty;
                if (Ui.Near(y, Row) && ListRow(new Rect(Pad, y, list.width - 2f * Pad, Row), contacts[i].name, contacts[i].number, mark, Theme.text))
                {
                    chosen = contacts[i].number;
                }
            }
            Ui.EndList();
            return chosen;
        }

        // ---------------------------------------------------------------- one chat's options

        private void DrawOptions(Rect area)
        {
            PhoneChatView open = PhoneClient.Chat(chatId);
            float width = area.width - 2f * Pad;
            float y = area.y;
            if (open == null)
            {
                Ui.Label(new Rect(Pad, y, width, 60f), "Send a message first.", Theme.centre);
                return;
            }
            if (open.group)
            {
                Ui.Label(new Rect(Pad, y, width, 20f), "In this group", Theme.small);
                float height = Theme.wrap.CalcHeight(Content(members), width - 12f);
                memberScroll = Ui.BeginList(new Rect(Pad, y + 22f, width, 110f), memberScroll, height);
                Ui.Label(new Rect(0f, 0f, width - 12f, height), members, Theme.wrap);
                Ui.EndList();
                y += 142f;
                number = Ui.Field("add.number", new Rect(Pad, y, width - 88f, 40f), number, 14, "Add a number: 06-...");
                if (Ui.Button(new Rect(Pad + width - 80f, y, 80f, 40f), "Add", true))
                {
                    PhoneClient.AskNumber(PhoneOp.AddMember, number, string.Empty, chatId);
                    number = string.Empty;
                }
                y += 40f + Gap;
            }
            string other = open.group ? optionMessage : open.members.Length > 0 ? open.members[0] : string.Empty;
            if (other.Length == 0)
            {
                Ui.Label(new Rect(Pad, y, width, 60f), "To block or report somebody: tap one of their messages first, then come back here.", Theme.centre);
                y += 60f + Gap;
            }
            else
            {
                y = DrawPerson(open, other, y, width);
            }
            if (open.group && Ui.Button(new Rect(Pad, y, width, 42f), "Leave the group", Theme.bad, Theme.contrast ? Color.black : Color.white))
            {
                PhoneClient.Ask(PhoneOp.LeaveGroup, chatId);
            }
        }

        private float DrawPerson(PhoneChatView open, string other, float y, float width)
        {
            Ui.Label(new Rect(Pad, y, width, 22f), other, Theme.centre, Theme.faint);
            y += 26f;
            if (Ui.Button(new Rect(Pad, y, width, 42f), "Call"))
            {
                CallsPage.Call(other);
            }
            y += 42f + Gap;
            if (!PhoneClient.IsContact(other))
            {
                if (Ui.Button(new Rect(Pad, y, width, 42f), "Add to contacts"))
                {
                    (Phone.Open(PhoneApps.Contacts) as ContactsPage)?.Add(other, string.Empty);
                }
                y += 42f + Gap;
            }
            bool blocked = PhoneClient.Blocked.Contains(other);
            if (Ui.Button(new Rect(Pad, y, width, 42f), blocked ? "Unblock this number" : "Block this number"))
            {
                PhoneClient.AskNumber(blocked ? PhoneOp.Unblock : PhoneOp.Block, other);
            }
            y += 42f + Gap;
            if (Ui.Button(new Rect(Pad, y, width, 42f), "Report this person"))
            {
                PhoneClient.Ask(PhoneOp.Report, chatId, open.group ? chat.ChosenId : 0);
            }
            y += 42f;
            Ui.Label(new Rect(Pad, y, width, 34f), "A report sends the last messages of this chat to a moderator.", Theme.smallCentre);
            return y + 34f + Gap;
        }

        private static readonly GUIContent Shared = new GUIContent();

        private static GUIContent Content(string text)
        {
            Shared.text = text;
            return Shared;
        }
    }
}
