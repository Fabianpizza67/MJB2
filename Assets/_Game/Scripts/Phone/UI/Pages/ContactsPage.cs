using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Your own number, sharing it with the person next to you, and your contacts.</summary>
    public sealed class ContactsPage : PhonePage
    {
        private enum View
        {
            List,
            Edit,
            One
        }

        private View view;
        private string name = string.Empty;
        private string number = string.Empty;
        private string mine = string.Empty;
        private string card = string.Empty;
        private PhoneContactView chosen;
        private bool removeArmed;
        private float scroll;

        public override string Title => view == View.Edit ? "Add a contact" : view == View.One ? chosen.name : "Contacts";

        public override void Opened()
        {
            base.Opened();
            view = View.List;
        }

        public override bool Back()
        {
            if (view == View.List)
            {
                return false;
            }
            view = View.List;
            return true;
        }

        /// <summary>From another app: the add screen with the number filled in.</summary>
        public void Add(string withNumber, string withName)
        {
            number = withNumber;
            name = withName;
            view = View.Edit;
        }

        public override bool Answered(PhoneResultView result)
        {
            if (result.ok && result.op == (int)PhoneOp.AddContact)
            {
                name = string.Empty;
                number = string.Empty;
                view = View.List;
            }
            return false;
        }

        public override void Draw(Rect area)
        {
            if (Changed())
            {
                mine = "Your number: " + PhoneClient.Me.number;
                card = PhoneClient.Card != null ? PhoneClient.Card.name + " shared " + PhoneClient.Card.number : string.Empty;
            }
            switch (view)
            {
                case View.Edit:
                    DrawEdit(area);
                    break;
                case View.One:
                    DrawOne(area);
                    break;
                default:
                    DrawList(area);
                    break;
            }
        }

        private void DrawList(Rect area)
        {
            float y = area.y;
            float width = area.width - 2f * Pad;
            Ui.Card(new Rect(Pad, y, width, 46f), Theme.card);
            Ui.Label(new Rect(Pad, y, width, 46f), mine, Theme.centre);
            y += 46f + Gap;
            if (Ui.Button(new Rect(Pad, y, width * 0.6f - 4f, 40f), "Share my number", true))
            {
                PhoneClient.Ask(PhoneOp.ShareNumber);
            }
            if (Ui.Button(new Rect(Pad + width * 0.6f + 4f, y, width * 0.4f - 4f, 40f), "Add"))
            {
                Add(string.Empty, string.Empty);
            }
            y += 40f + Gap;
            if (PhoneClient.Card != null)
            {
                Ui.Card(new Rect(Pad, y, width, 84f), Theme.card);
                Ui.Label(new Rect(Pad + 10f, y + 4f, width - 20f, 36f), card, Theme.centre);
                if (Ui.Button(new Rect(Pad + 10f, y + 44f, width * 0.5f - 15f, 34f), "Save", true))
                {
                    Add(PhoneClient.Card.number, PhoneClient.Card.name);
                    PhoneClient.DismissCard();
                    return;
                }
                if (Ui.Button(new Rect(Pad + width * 0.5f + 5f, y + 44f, width * 0.5f - 15f, 34f), "No thanks"))
                {
                    PhoneClient.DismissCard();
                }
                y += 84f + Gap;
            }
            PhoneContactView[] contacts = PhoneClient.Contacts;
            Rect list = new Rect(area.x, y, area.width, area.yMax - y);
            if (contacts.Length == 0)
            {
                Ui.Label(new Rect(Pad, y + 30f, width, 60f), "No contacts yet. Add a number, or ask the person next to you to share theirs.", Theme.centre);
                return;
            }
            scroll = Ui.BeginList(list, scroll, contacts.Length * (Row + Gap));
            for (int i = 0; i < contacts.Length; i++)
            {
                float at = i * (Row + Gap);
                if (Ui.Near(at, Row) && ListRow(new Rect(Pad, at, width, Row), contacts[i].name, contacts[i].number, string.Empty, Theme.text))
                {
                    chosen = contacts[i];
                    removeArmed = false;
                    view = View.One;
                }
            }
            Ui.EndList();
        }

        private void DrawEdit(Rect area)
        {
            float width = area.width - 2f * Pad;
            Ui.Label(new Rect(Pad, area.y, width, 22f), "Name", Theme.small);
            name = Ui.Field("contact.name", new Rect(Pad, area.y + 22f, width, 40f), name, PhoneText.MaxName, "Name");
            Ui.Label(new Rect(Pad, area.y + 72f, width, 22f), "Number", Theme.small);
            bool entered = Ui.Entered("contact.number");
            number = Ui.Field("contact.number", new Rect(Pad, area.y + 94f, width, 40f), number, 14, "06-...");
            if (Ui.Button(new Rect(Pad, area.y + 150f, width, 44f), "Save", true) || entered)
            {
                PhoneClient.AskNumber(PhoneOp.AddContact, number, name);
            }
        }

        private void DrawOne(Rect area)
        {
            float width = area.width - 2f * Pad;
            float y = area.y;
            Ui.Label(new Rect(Pad, y, width, 34f), chosen.number, Theme.centre);
            y += 46f;
            if (Ui.Button(new Rect(Pad, y, width, 44f), "Call", true))
            {
                CallsPage.Call(chosen.number);
            }
            y += 44f + Gap;
            if (Ui.Button(new Rect(Pad, y, width, 44f), "Send a message"))
            {
                (Phone.Open(PhoneApps.Messages) as MessagesPage)?.WriteTo(chosen.number);
                return;
            }
            y += 44f + Gap;
            if (Ui.Button(new Rect(Pad, y, width, 44f), "Change the name"))
            {
                Add(chosen.number, chosen.name);
                return;
            }
            y += 44f + Gap;
            bool blocked = PhoneClient.Blocked.Contains(chosen.number);
            if (Ui.Button(new Rect(Pad, y, width, 44f), blocked ? "Unblock this number" : "Block this number"))
            {
                PhoneClient.AskNumber(blocked ? PhoneOp.Unblock : PhoneOp.Block, chosen.number);
            }
            y += 44f + Gap;
            if (Ui.Button(new Rect(Pad, y, width, 44f), removeArmed ? "Really remove?" : "Remove from contacts", removeArmed ? Theme.bad : Theme.card, Theme.text))
            {
                if (removeArmed)
                {
                    PhoneClient.Ask(PhoneOp.RemoveContact, chosen.id);
                    view = View.List;
                }
                removeArmed = !removeArmed;
            }
        }
    }
}
