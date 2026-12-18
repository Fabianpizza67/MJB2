using System;
using System.Collections.Generic;

namespace CityGame.Phones
{
    /// <summary>Texts: 1-to-1 and group chats, delivery and read markers, deleting.</summary>
    public sealed partial class PhoneService
    {
        private const string Unreachable = "This number cannot be reached.";

        /// <summary>At login: the stored chats, but what is in memory already wins. Everything waiting counts as delivered now.</summary>
        private void TakeChats(PhoneEntry entry)
        {
            List<PhoneConversation> mine = new List<PhoneConversation>();
            for (int i = 0; i < entry.data.conversations.Count; i++)
            {
                PhoneConversation stored = entry.data.conversations[i];
                if (!chats.ContainsKey(stored.id))
                {
                    chats.Add(stored.id, stored);
                }
            }
            foreach (PhoneConversation chat in chats.Values)
            {
                if (chat.Member(entry.key) != null)
                {
                    mine.Add(chat);
                }
            }
            entry.data.conversations = mine;
            if (!entry.record.locked)
            {
                DeliverAll(entry);
            }
        }

        private void DeliverAll(PhoneEntry entry)
        {
            for (int i = 0; i < entry.data.conversations.Count; i++)
            {
                PhoneConversation chat = entry.data.conversations[i];
                PhoneMember me = chat.Member(entry.key);
                long before = me.lastDelivered;
                if (chat.LastMessageId > before)
                {
                    me.lastDelivered = chat.LastMessageId;
                    MarkerChanged(chat, me);
                    SendStates(chat, entry.key, before);
                }
            }
        }

        private static PhoneConversation ChatOf(PhoneEntry entry, long id)
        {
            for (int i = 0; i < entry.data.conversations.Count; i++)
            {
                if (entry.data.conversations[i].id == id)
                {
                    return entry.data.conversations[i];
                }
            }
            return null;
        }

        private static PhoneConversation PairChat(PhoneEntry entry, long other)
        {
            for (int i = 0; i < entry.data.conversations.Count; i++)
            {
                PhoneConversation chat = entry.data.conversations[i];
                if (!chat.isGroup && chat.Member(other) != null)
                {
                    return chat;
                }
            }
            return null;
        }

        private static long OtherOf(PhoneConversation chat, long key)
        {
            for (int i = 0; i < chat.members.Count; i++)
            {
                if (chat.members[i].accountId != key)
                {
                    return chat.members[i].accountId;
                }
            }
            return 0;
        }

        /// <summary>Null when the player may text now, otherwise the reason. Counts the text against the limit.</summary>
        private string TextProblem(PhoneEntry entry)
        {
            DateTime now = UtcNow();
            if (entry.record.textingOffUntil.HasValue && entry.record.textingOffUntil.Value > now)
            {
                int minutes = (int)Math.Ceiling((entry.record.textingOffUntil.Value - now).TotalMinutes);
                return "Texting is switched off for " + minutes + " more min because of reports.";
            }
            while (entry.texts.Count > 0 && (now - entry.texts.Peek()).TotalSeconds >= Config.text_rate_seconds)
            {
                entry.texts.Dequeue();
            }
            if (entry.texts.Count >= Config.text_rate_count)
            {
                return "You are texting too fast. Wait a moment.";
            }
            entry.texts.Enqueue(now);
            return null;
        }

        private PhoneResultView SendText(PhoneEntry entry, PhoneRequest request)
        {
            string text = PhoneText.Clean(request.text, Config.max_text_length, true);
            if (text.Length == 0)
            {
                return No("Type a message first.");
            }
            PhoneConversation chat = null;
            long other = 0;
            if (request.id != 0)
            {
                chat = ChatOf(entry, request.id);
                if (chat == null)
                {
                    return No("This chat is gone.");
                }
                other = chat.isGroup ? 0 : OtherOf(chat, entry.key);
            }
            else
            {
                string problem = FindOther(entry, request.number, out PhoneRecord record);
                if (problem != null)
                {
                    return No(problem);
                }
                other = record.accountId;
                chat = PairChat(entry, other);
            }
            if (other != 0)
            {
                PhoneRecord record = RecordOf(other);
                if (record == null || IsBlocked(other, entry.record.number))
                {
                    return No(Unreachable);
                }
                if (IsBlocked(entry.key, record.number))
                {
                    return No("You blocked this number. Unblock it first.");
                }
            }
            string refused = TextProblem(entry);
            if (refused != null)
            {
                return No(refused);
            }
            if (chat == null)
            {
                chat = NewChat(false, string.Empty, entry.key, other);
            }
            PhoneMessage message = new PhoneMessage { id = NextId(), conversationId = chat.id, senderId = entry.key, atUtc = UtcNow(), text = text };
            chat.messages.Add(message);
            if (chat.messages.Count > PhoneConversation.KeepMessages)
            {
                chat.messages.RemoveAt(0);
            }
            Store(new MessageSaved { message = message.Copy() });
            for (int i = 0; i < chat.members.Count; i++)
            {
                PhoneMember member = chat.members[i];
                PhoneEntry receiver = Online(member.accountId);
                if (receiver == null || receiver.record.locked)
                {
                    continue;
                }
                member.lastDelivered = message.id;
                if (receiver == entry)
                {
                    member.lastRead = message.id;
                }
                MarkerChanged(chat, member);
            }
            SendMessage(chat, message);
            return Yes(string.Empty, chat.id);
        }

        private PhoneConversation NewChat(bool group, string title, params long[] members)
        {
            PhoneConversation chat = new PhoneConversation { id = NextId(), isGroup = group, title = title, createdAtUtc = UtcNow() };
            for (int i = 0; i < members.Length; i++)
            {
                chat.members.Add(new PhoneMember { accountId = members[i] });
                Online(members[i])?.data.conversations.Add(chat);
            }
            chats.Add(chat.id, chat);
            Store(new ConversationSaved { conversation = chat.Copy() });
            return chat;
        }

        private PhoneResultView CreateGroup(PhoneEntry entry, PhoneRequest request)
        {
            string title = PhoneText.Clean(request.text, PhoneText.MaxName, false);
            if (title.Length == 0)
            {
                return No("Give the group a name.");
            }
            string[] numbers = request.numbers ?? new string[0];
            if (numbers.Length > PhoneRequest.MaxNumbers)
            {
                return No("Start with at most " + PhoneRequest.MaxNumbers + " people; you can add more later.");
            }
            List<long> members = new List<long> { entry.key };
            int left = 0;
            for (int i = 0; i < numbers.Length; i++)
            {
                if (FindOther(entry, numbers[i], out PhoneRecord record) != null || IsBlocked(record.accountId, entry.record.number))
                {
                    left++;
                }
                else if (!members.Contains(record.accountId))
                {
                    members.Add(record.accountId);
                }
            }
            if (members.Count < 2)
            {
                return No("Add at least one number that works.");
            }
            string refused = TextProblem(entry);
            if (refused != null)
            {
                return No(refused);
            }
            PhoneConversation chat = NewChat(true, title, members.ToArray());
            for (int i = 0; i < members.Count; i++)
            {
                SendChats(Online(members[i]));
            }
            return Yes(left == 0 ? "The group is made." : "The group is made. " + left + " number(s) could not be added.", chat.id);
        }

        private PhoneResultView AddMember(PhoneEntry entry, PhoneRequest request)
        {
            PhoneConversation chat = ChatOf(entry, request.id);
            if (chat == null || !chat.isGroup)
            {
                return No("This group is gone.");
            }
            string problem = FindOther(entry, request.number, out PhoneRecord record);
            if (problem != null)
            {
                return No(problem);
            }
            if (chat.Member(record.accountId) != null)
            {
                return No("This number is already in the group.");
            }
            if (IsBlocked(record.accountId, entry.record.number))
            {
                return No(Unreachable);
            }
            string refused = TextProblem(entry);
            if (refused != null)
            {
                return No(refused);
            }
            long last = chat.LastMessageId;
            PhoneMember member = new PhoneMember { accountId = record.accountId, lastDelivered = last, lastRead = last, joinedAfter = last };
            chat.members.Add(member);
            Online(record.accountId)?.data.conversations.Add(chat);
            Store(new MemberSaved { conversationId = chat.id, member = member.Copy() });
            SendChatsToMembers(chat);
            return Yes("Added to the group.", chat.id);
        }

        private PhoneResultView LeaveGroup(PhoneEntry entry, PhoneRequest request)
        {
            PhoneConversation chat = ChatOf(entry, request.id);
            if (chat == null || !chat.isGroup)
            {
                return No("This group is gone.");
            }
            PhoneMember me = chat.Member(entry.key);
            chat.members.Remove(me);
            entry.data.conversations.Remove(chat);
            Store(new MemberSaved { conversationId = chat.id, member = me.Copy(), delete = true });
            SendChats(entry);
            SendChatsToMembers(chat);
            return Yes("You left the group.");
        }

        private PhoneResultView OpenChat(PhoneEntry entry, PhoneRequest request)
        {
            PhoneConversation chat = ChatOf(entry, request.id);
            if (chat == null)
            {
                return No("This chat is gone.");
            }
            PhoneMember me = chat.Member(entry.key);
            long before = me.lastRead;
            if (chat.LastMessageId > before)
            {
                me.lastRead = chat.LastMessageId;
                me.lastDelivered = Math.Max(me.lastDelivered, me.lastRead);
                MarkerChanged(chat, me);
                SendStates(chat, entry.key, before);
                SendChats(entry);
            }
            if (!request.on)
            {
                SendMessages(entry, chat);
            }
            return null;
        }

        private PhoneResultView DeleteMessage(PhoneEntry entry, PhoneRequest request)
        {
            PhoneConversation chat = ChatOf(entry, request.id);
            PhoneMessage message = null;
            for (int i = 0; chat != null && i < chat.messages.Count; i++)
            {
                if (chat.messages[i].id == request.id2)
                {
                    message = chat.messages[i];
                }
            }
            if (message == null || message.senderId != entry.key)
            {
                return No("You can only delete your own messages.");
            }
            if (!message.deleted)
            {
                message.deleted = true;
                Store(new MessageSaved { message = message.Copy() });
                SendMessage(chat, message);
            }
            return Yes("Message deleted.");
        }

        /// <summary>Reads a typed number and finds the phone of somebody else. Returns the problem, or null.</summary>
        private string FindOther(PhoneEntry entry, string typed, out PhoneRecord record)
        {
            record = null;
            string number = PhoneNumbers.Parse(typed);
            if (number == null)
            {
                return "That is not a phone number (06 and 8 digits).";
            }
            if (number == entry.record.number)
            {
                return "That is your own number.";
            }
            return byNumber.TryGetValue(number, out record) ? null : "This number is not in use.";
        }

        /// <summary>Messages of a blocked number are not shown in groups.</summary>
        private bool IsHidden(PhoneEntry entry, PhoneConversation chat, PhoneMember me, PhoneMessage message)
        {
            if (message.id <= me.joinedAfter)
            {
                return true;
            }
            return chat.isGroup && message.senderId != entry.key && IsBlocked(entry.key, NumberOf(message.senderId));
        }

        private string NumberOf(long key)
        {
            return phones.TryGetValue(key, out PhoneRecord record) ? record.number : string.Empty;
        }

        private int Unread(PhoneEntry entry, PhoneConversation chat)
        {
            PhoneMember me = chat.Member(entry.key);
            int count = 0;
            for (int i = chat.messages.Count - 1; i >= 0 && chat.messages[i].id > me.lastRead; i--)
            {
                PhoneMessage message = chat.messages[i];
                if (message.senderId != entry.key && !message.deleted && !IsHidden(entry, chat, me, message))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
