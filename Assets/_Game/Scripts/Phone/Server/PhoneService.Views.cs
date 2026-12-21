using System;
using System.Collections.Generic;

namespace CityGame.Phones
{
    /// <summary>What goes to a player's phone. Nothing private is sent before the phone was opened with the right PIN.</summary>
    public sealed partial class PhoneService
    {
        private const int MessagesPerPart = 25;

        public static long Unix(DateTime utc)
        {
            return new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();
        }

        private static bool Sees(PhoneEntry entry)
        {
            return entry != null && entry.watching && !entry.record.locked;
        }

        private void SendAll(PhoneEntry entry)
        {
            SendContacts(entry);
            SendBlocks(entry);
            SendApps(entry);
            SendNotes(entry);
            SendCalls(entry);
            SendChats(entry);
        }

        /// <summary>The basics: always allowed, also before the PIN (a real phone shows that there are messages too).</summary>
        public void SendMe(PhoneEntry entry)
        {
            int unread = 0;
            for (int i = 0; i < entry.data.conversations.Count && !entry.record.locked; i++)
            {
                unread += Unread(entry, entry.data.conversations[i]);
            }
            Send(entry.clientId, PhoneSection.Me, new PhoneMeView
            {
                number = entry.record.number, hasPin = entry.record.HasPin, needPin = !entry.unlocked, locked = entry.record.locked, silent = entry.record.silent,
                maxText = Config.max_text_length, maxNotes = Config.max_notes, maxNoteLength = Config.max_note_length, unread = unread
            });
        }

        private void SendContacts(PhoneEntry entry)
        {
            if (!Sees(entry))
            {
                return;
            }
            PhoneContactView[] items = new PhoneContactView[entry.data.contacts.Count];
            for (int i = 0; i < items.Length; i++)
            {
                PhoneContact c = entry.data.contacts[i];
                items[i] = new PhoneContactView { id = c.id, number = c.number, name = c.name };
            }
            Send(entry.clientId, PhoneSection.Contacts, new PhoneContactsView { items = items });
        }

        private void SendBlocks(PhoneEntry entry)
        {
            if (Sees(entry))
            {
                string[] numbers = new string[BlocksOf(entry.key).Count];
                BlocksOf(entry.key).CopyTo(numbers);
                Send(entry.clientId, PhoneSection.Blocks, new PhoneBlocksView { numbers = numbers });
            }
        }

        private void SendApps(PhoneEntry entry)
        {
            if (!Sees(entry))
            {
                return;
            }
            List<string> installed = new List<string>();
            HashSet<string> fitting = BrandAppsOf(entry);
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                if (PhoneApps.IsInstalled(PhoneApps.All[i], entry.data.apps, fitting))
                {
                    installed.Add(PhoneApps.All[i].id);
                }
            }
            Send(entry.clientId, PhoneSection.Apps, new PhoneAppsView { installed = installed.ToArray(), fitting = new List<string>(fitting).ToArray() });
        }

        private void SendNotes(PhoneEntry entry)
        {
            if (!Sees(entry))
            {
                return;
            }
            PhoneNoteView[] items = new PhoneNoteView[entry.data.notes.Count];
            for (int i = 0; i < items.Length; i++)
            {
                PhoneNote n = entry.data.notes[i];
                items[i] = new PhoneNoteView { id = n.id, text = n.text, at = Unix(n.changedAtUtc) };
            }
            Send(entry.clientId, PhoneSection.Notes, new PhoneNotesView { items = items });
        }

        private void SendCalls(PhoneEntry entry)
        {
            if (!Sees(entry))
            {
                return;
            }
            PhoneCallView[] items = new PhoneCallView[entry.data.calls.Count];
            for (int i = 0; i < items.Length; i++)
            {
                PhoneCall c = entry.data.calls[i];
                bool incoming = c.calleeId == entry.key;
                // To the person called, everything that was not answered or declined is simply a missed call.
                CallOutcome outcome = incoming && c.outcome != CallOutcome.Answered && c.outcome != CallOutcome.Declined ? CallOutcome.Missed : c.outcome;
                items[i] = new PhoneCallView
                {
                    number = NumberOf(incoming ? c.callerId : c.calleeId), incoming = incoming, outcome = (int)outcome, seconds = c.seconds, at = Unix(c.atUtc)
                };
            }
            Send(entry.clientId, PhoneSection.Calls, new PhoneCallsView { items = items });
        }

        private void SendCall(PhoneEntry entry, CallPhase phase, string number, string text)
        {
            Send(entry.clientId, PhoneSection.Call, new PhoneCallStateView
            {
                phase = (int)phase, number = number, text = text, speaker = entry.callSpeaker, micOff = entry.callMicOff, max = Voice.VoiceService.GroupCallMax
            });
        }

        /// <summary>Everybody who is connected gets the state of the call again (who is in it, ringing).</summary>
        private void SendCallStates(CallSession call)
        {
            for (int i = 0; i < call.members.Count; i++)
            {
                if (call.members[i].connected)
                {
                    SendCallState(call, call.members[i]);
                }
            }
        }

        private void SendCallState(CallSession call, CallMember me)
        {
            List<string> others = new List<string>();
            int ringing = 0;
            for (int i = 0; i < call.members.Count; i++)
            {
                if (call.members[i] == me)
                {
                    continue;
                }
                if (call.members[i].connected)
                {
                    others.Add(call.members[i].entry.record.number);
                }
                else
                {
                    ringing++;
                }
            }
            string first = others.Count > 0 ? others[0] : call.members.Count > 1 ? call.members[1].entry.record.number : string.Empty;
            if (others.Count > 0)
            {
                others.RemoveAt(0);
            }
            Send(me.entry.clientId, PhoneSection.Call, new PhoneCallStateView
            {
                phase = (int)CallPhase.Connected, number = first, text = string.Empty, others = others.ToArray(), ringing = ringing, speaker = me.entry.callSpeaker,
                micOff = me.entry.callMicOff, max = Voice.VoiceService.GroupCallMax
            });
        }

        private void SendBank(PhoneEntry entry)
        {
            PhoneBankRow[] rows = new PhoneBankRow[entry.data.bank.Count];
            for (int i = 0; i < rows.Length; i++)
            {
                BankTransaction t = entry.data.bank[i];
                rows[i] = new PhoneBankRow { at = Unix(t.atUtc), text = t.description, cents = t.amountCents };
            }
            Send(entry.clientId, PhoneSection.Bank, new PhoneBankView { balance = wallet != null ? wallet.GetBank(entry.wallet) : 0, rows = rows });
        }

        // ---------------------------------------------------------------- chats

        private void SendChatsToMembers(PhoneConversation chat)
        {
            for (int i = 0; i < chat.members.Count; i++)
            {
                SendChats(Online(chat.members[i].accountId));
            }
        }

        /// <summary>The chat list, or only the number of unread texts while the phone was not opened yet.</summary>
        private void SendChats(PhoneEntry entry)
        {
            if (entry == null)
            {
                return;
            }
            if (!Sees(entry))
            {
                SendMe(entry);
                return;
            }
            List<PhoneConversation> mine = entry.data.conversations;
            PhoneChatView[] items = new PhoneChatView[mine.Count];
            for (int i = 0; i < items.Length; i++)
            {
                items[i] = ViewOf(entry, mine[i]);
            }
            Array.Sort(items, (a, b) => b.lastAt.CompareTo(a.lastAt));
            Send(entry.clientId, PhoneSection.Chats, new PhoneChatsView { items = items });
        }

        private PhoneChatView ViewOf(PhoneEntry entry, PhoneConversation chat)
        {
            PhoneMember me = chat.Member(entry.key);
            PhoneMessage last = null;
            for (int i = chat.messages.Count - 1; i >= 0 && last == null; i--)
            {
                last = IsHidden(entry, chat, me, chat.messages[i]) ? null : chat.messages[i];
            }
            List<string> others = new List<string>();
            for (int i = 0; i < chat.members.Count; i++)
            {
                if (chat.members[i].accountId != entry.key)
                {
                    others.Add(NumberOf(chat.members[i].accountId));
                }
            }
            string text = last == null ? string.Empty : last.deleted ? string.Empty : last.text;
            return new PhoneChatView
            {
                id = chat.id, group = chat.isGroup, title = chat.title, members = others.ToArray(), unread = Unread(entry, chat),
                lastText = text.Length > 40 ? text.Substring(0, char.IsHighSurrogate(text[39]) ? 39 : 40) : text,
                lastAt = Unix(last != null ? last.atUtc : chat.createdAtUtc)
            };
        }

        private PhoneMessageView ViewOf(PhoneEntry entry, PhoneConversation chat, PhoneMessage message)
        {
            bool mine = message.senderId == entry.key;
            int state = 0;
            if (mine)
            {
                bool delivered = true;
                bool read = true;
                for (int i = 0; i < chat.members.Count; i++)
                {
                    PhoneMember member = chat.members[i];
                    if (member.accountId != entry.key && member.joinedAfter < message.id)
                    {
                        delivered &= member.lastDelivered >= message.id;
                        read &= member.lastRead >= message.id;
                    }
                }
                state = read ? 2 : delivered ? 1 : 0;
            }
            return new PhoneMessageView
            {
                id = message.id, sender = mine ? string.Empty : NumberOf(message.senderId), text = message.deleted ? string.Empty : message.text, deleted = message.deleted,
                at = Unix(message.atUtc), state = state
            };
        }

        /// <summary>One new or changed message to everybody in the chat who may see it, with the updated chat list.</summary>
        private void SendMessage(PhoneConversation chat, PhoneMessage message)
        {
            for (int i = 0; i < chat.members.Count; i++)
            {
                PhoneEntry entry = Online(chat.members[i].accountId);
                if (Sees(entry) && !IsHidden(entry, chat, chat.members[i], message))
                {
                    Send(entry.clientId, PhoneSection.Messages, new PhoneMessagesView { chat = chat.id, items = new[] { ViewOf(entry, chat, message) } });
                }
            }
            SendChatsToMembers(chat);
        }

        /// <summary>All loaded messages of a chat, in parts.</summary>
        private void SendMessages(PhoneEntry entry, PhoneConversation chat)
        {
            PhoneMember me = chat.Member(entry.key);
            List<PhoneMessageView> part = new List<PhoneMessageView>(MessagesPerPart);
            bool fresh = true;
            for (int i = 0; i < chat.messages.Count; i++)
            {
                if (!IsHidden(entry, chat, me, chat.messages[i]))
                {
                    part.Add(ViewOf(entry, chat, chat.messages[i]));
                }
                if (part.Count == MessagesPerPart)
                {
                    Send(entry.clientId, PhoneSection.Messages, new PhoneMessagesView { chat = chat.id, fresh = fresh, items = part.ToArray() });
                    fresh = false;
                    part.Clear();
                }
            }
            if (part.Count > 0 || fresh)
            {
                Send(entry.clientId, PhoneSection.Messages, new PhoneMessagesView { chat = chat.id, fresh = fresh, items = part.ToArray() });
            }
        }

        /// <summary>Somebody received or read messages after <paramref name="before"/>: their senders see the new delivery state.</summary>
        private void SendStates(PhoneConversation chat, long reader, long before)
        {
            for (int m = 0; m < chat.members.Count; m++)
            {
                PhoneEntry sender = chat.members[m].accountId != reader ? Online(chat.members[m].accountId) : null;
                if (!Sees(sender))
                {
                    continue;
                }
                List<PhoneMessageView> changed = null;
                for (int i = chat.messages.Count - 1; i >= 0 && chat.messages[i].id > before; i--)
                {
                    if (chat.messages[i].senderId == sender.key)
                    {
                        changed = changed ?? new List<PhoneMessageView>();
                        changed.Add(ViewOf(sender, chat, chat.messages[i]));
                    }
                }
                if (changed != null)
                {
                    changed.Reverse();
                    Send(sender.clientId, PhoneSection.Messages, new PhoneMessagesView { chat = chat.id, items = changed.ToArray() });
                }
            }
        }
    }
}
