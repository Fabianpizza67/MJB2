using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>What this player's phone knows: the last sections the server sent. The windows only read it and ask for changes.</summary>
    public static class PhoneClient
    {
        private static readonly PhoneContactView[] NoContacts = new PhoneContactView[0];

        public static PhoneMeView Me { get; private set; }
        public static PhoneContactView[] Contacts { get; private set; } = NoContacts;
        public static readonly HashSet<string> Blocked = new HashSet<string>(StringComparer.Ordinal);
        public static PhoneChatView[] Chats { get; private set; } = new PhoneChatView[0];
        public static readonly Dictionary<long, List<PhoneMessageView>> Messages = new Dictionary<long, List<PhoneMessageView>>();
        public static PhoneCallView[] Calls { get; private set; } = new PhoneCallView[0];
        public static PhoneNoteView[] Notes { get; private set; } = new PhoneNoteView[0];
        public static readonly HashSet<string> Installed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The car brand apps that fit this player's cars.</summary>
        public static readonly HashSet<string> Fitting = new HashSet<string>(StringComparer.Ordinal);
        public static PhoneBrandCarsView BrandCars { get; private set; }
        public static PhoneBankView Bank { get; private set; }
        public static PhoneCarsView Cars { get; private set; }
        public static PhoneCallStateView Call { get; private set; } = new PhoneCallStateView();

        /// <summary>When the call got its current phase (unscaled time), for the timer on the screen.</summary>
        public static float CallSince { get; private set; }

        /// <summary>A number somebody next to you shared. Null when there is none.</summary>
        public static PhoneCardView Card { get; private set; }
        public static PhoneResultView Result { get; private set; }
        public static int Unread { get; private set; }

        /// <summary>Raised after a section arrived, with the unread count before it.</summary>
        public static event Action<PhoneSection, int> Received;

        /// <summary>Goes up with every section, so windows know when their texts are old.</summary>
        public static int Version { get; private set; }

        public static CallPhase Phase => (CallPhase)Call.phase;

        public static void Clear()
        {
            Me = null;
            Contacts = NoContacts;
            Blocked.Clear();
            Chats = new PhoneChatView[0];
            Messages.Clear();
            Calls = new PhoneCallView[0];
            Notes = new PhoneNoteView[0];
            Installed.Clear();
            Fitting.Clear();
            BrandCars = null;
            Bank = null;
            Cars = null;
            Call = new PhoneCallStateView();
            Card = null;
            Result = null;
            Unread = 0;
            Version++;
        }

        public static void Receive(PhoneSection section, string json)
        {
            int unread = Unread;
            try
            {
                Take(section, json);
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning("[Phones] The server sent a broken phone section: " + e.Message);
                return;
            }
            Version++;
            Received?.Invoke(section, unread);
        }

        private static void Take(PhoneSection section, string json)
        {
            switch (section)
            {
                case PhoneSection.Me:
                    Me = JsonUtility.FromJson<PhoneMeView>(json);
                    Unread = Me.unread;
                    break;
                case PhoneSection.Contacts:
                    Contacts = JsonUtility.FromJson<PhoneContactsView>(json).items;
                    Array.Sort(Contacts, (a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
                    break;
                case PhoneSection.Blocks:
                    Blocked.Clear();
                    Blocked.UnionWith(JsonUtility.FromJson<PhoneBlocksView>(json).numbers);
                    break;
                case PhoneSection.Chats:
                    Chats = JsonUtility.FromJson<PhoneChatsView>(json).items;
                    Unread = 0;
                    for (int i = 0; i < Chats.Length; i++)
                    {
                        Unread += Chats[i].unread;
                    }
                    break;
                case PhoneSection.Messages:
                    TakeMessages(JsonUtility.FromJson<PhoneMessagesView>(json));
                    break;
                case PhoneSection.Calls:
                    Calls = JsonUtility.FromJson<PhoneCallsView>(json).items;
                    break;
                case PhoneSection.Notes:
                    Notes = JsonUtility.FromJson<PhoneNotesView>(json).items;
                    break;
                case PhoneSection.Apps:
                    Installed.Clear();
                    Fitting.Clear();
                    PhoneAppsView apps = JsonUtility.FromJson<PhoneAppsView>(json);
                    Installed.UnionWith(apps.installed);
                    Fitting.UnionWith(apps.fitting);
                    break;
                case PhoneSection.Bank:
                    Bank = JsonUtility.FromJson<PhoneBankView>(json);
                    break;
                case PhoneSection.Cars:
                    Cars = JsonUtility.FromJson<PhoneCarsView>(json);
                    break;
                case PhoneSection.BrandCars:
                    BrandCars = JsonUtility.FromJson<PhoneBrandCarsView>(json);
                    break;
                case PhoneSection.Call:
                    Call = JsonUtility.FromJson<PhoneCallStateView>(json);
                    CallSince = Time.unscaledTime;
                    break;
                case PhoneSection.Card:
                    Card = JsonUtility.FromJson<PhoneCardView>(json);
                    break;
                case PhoneSection.Result:
                    Result = JsonUtility.FromJson<PhoneResultView>(json);
                    break;
            }
        }

        private static void TakeMessages(PhoneMessagesView view)
        {
            if (!Messages.TryGetValue(view.chat, out List<PhoneMessageView> list))
            {
                if (!view.fresh)
                {
                    // A chat that was not opened yet: its messages come when it is.
                    return;
                }
                list = new List<PhoneMessageView>();
                Messages.Add(view.chat, list);
            }
            if (view.fresh)
            {
                list.Clear();
            }
            for (int i = 0; i < view.items.Length; i++)
            {
                int known = list.FindIndex(m => m.id == view.items[i].id);
                if (known >= 0)
                {
                    list[known] = view.items[i];
                }
                else
                {
                    list.Add(view.items[i]);
                    if (list.Count > PhoneConversation.KeepMessages)
                    {
                        list.RemoveAt(0);
                    }
                }
            }
        }

        /// <summary>The name in the contacts, or the number itself.</summary>
        public static string NameOf(string number)
        {
            for (int i = 0; i < Contacts.Length; i++)
            {
                if (Contacts[i].number == number)
                {
                    return Contacts[i].name;
                }
            }
            return number;
        }

        public static bool IsContact(string number)
        {
            for (int i = 0; i < Contacts.Length; i++)
            {
                if (Contacts[i].number == number)
                {
                    return true;
                }
            }
            return false;
        }

        public static PhoneChatView Chat(long id)
        {
            for (int i = 0; i < Chats.Length; i++)
            {
                if (Chats[i].id == id)
                {
                    return Chats[i];
                }
            }
            return null;
        }

        public static void DismissCard()
        {
            Card = null;
        }

        /// <summary>The "call ended" screen was closed.</summary>
        public static void DismissCall()
        {
            if (Phase == CallPhase.Ended)
            {
                Call = new PhoneCallStateView();
            }
        }

        // ---------------------------------------------------------------- requests

        public static bool Ask(PhoneOp op)
        {
            return PhoneRunner.Ask(op, new PhoneRequest());
        }

        public static bool Ask(PhoneOp op, long id, long id2 = 0)
        {
            return PhoneRunner.Ask(op, new PhoneRequest { id = id, id2 = id2 });
        }

        /// <summary>Speaker on or off, microphone off or on (the "on" field says which way).</summary>
        public static bool AskOption(PhoneOp op, bool on)
        {
            return PhoneRunner.Ask(op, new PhoneRequest { on = on });
        }

        public static bool AskNumber(PhoneOp op, string number, string text = "", long id = 0)
        {
            return PhoneRunner.Ask(op, new PhoneRequest { number = number, text = text, id = id });
        }

        /// <summary>A brand app does something with one of the player's cars.</summary>
        public static bool Command(string app, long car, string command, bool on)
        {
            return PhoneRunner.Ask(PhoneOp.CarCommand, new PhoneRequest { text = app, id = car, text2 = command, on = on });
        }

        public static bool AskText(PhoneOp op, string text, long id = 0, string text2 = "")
        {
            return PhoneRunner.Ask(op, new PhoneRequest { text = text, id = id, text2 = text2 });
        }
    }
}
