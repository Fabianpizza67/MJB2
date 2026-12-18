using System;
using System.Collections.Generic;

namespace CityGame.Phones
{
    /// <summary>One phone, owned by an account's character. The number never changes.</summary>
    public sealed class PhoneRecord
    {
        public long accountId;
        public string number = string.Empty;

        /// <summary>Nothing on the phone works while this is set (an admin now, the owner's account page later).</summary>
        public bool locked;

        /// <summary>Salted hash of the PIN, made like a password hash. Null = no PIN.</summary>
        public byte[] pinHash;
        public byte[] pinSalt;
        public int pinIterations;
        public bool silent;

        /// <summary>Texting is switched off until then after several reports. Null = texting works.</summary>
        public DateTime? textingOffUntil;

        /// <summary>The owner's account name, only for the admin console (read with the directory, never stored with the phone).</summary>
        public string owner = string.Empty;

        public bool HasPin => pinHash != null && pinHash.Length > 0;

        public PhoneRecord Copy()
        {
            return (PhoneRecord)MemberwiseClone();
        }
    }

    public sealed class PhoneContact
    {
        public long id;
        public long accountId;
        public string number;
        public string name;
    }

    /// <summary>Someone in a chat. Messages up to the two ids were delivered to and read by this member.</summary>
    public sealed class PhoneMember
    {
        public long accountId;
        public long lastDelivered;
        public long lastRead;

        /// <summary>Messages up to here were sent before this member joined the group and stay hidden.</summary>
        public long joinedAfter;

        public PhoneMember Copy()
        {
            return (PhoneMember)MemberwiseClone();
        }
    }

    public sealed class PhoneMessage
    {
        public long id;
        public long conversationId;
        public long senderId;
        public DateTime atUtc;
        public string text = string.Empty;

        /// <summary>Shown as "deleted message" for ever. The row stays; the old text is only kept for moderators.</summary>
        public bool deleted;

        public PhoneMessage Copy()
        {
            return (PhoneMessage)MemberwiseClone();
        }
    }

    /// <summary>A chat between two people or a group, with its newest messages (oldest first).</summary>
    public sealed class PhoneConversation
    {
        /// <summary>How many messages of a chat are loaded and shown.</summary>
        public const int KeepMessages = 100;

        public long id;
        public bool isGroup;
        public string title = string.Empty;
        public DateTime createdAtUtc;
        public List<PhoneMember> members = new List<PhoneMember>();
        public List<PhoneMessage> messages = new List<PhoneMessage>();

        public PhoneMember Member(long accountId)
        {
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].accountId == accountId)
                {
                    return members[i];
                }
            }
            return null;
        }

        public long LastMessageId => messages.Count > 0 ? messages[messages.Count - 1].id : 0;

        public PhoneConversation Copy()
        {
            PhoneConversation copy = new PhoneConversation { id = id, isGroup = isGroup, title = title, createdAtUtc = createdAtUtc };
            for (int i = 0; i < members.Count; i++)
            {
                copy.members.Add(members[i].Copy());
            }
            for (int i = Math.Max(0, messages.Count - KeepMessages); i < messages.Count; i++)
            {
                copy.messages.Add(messages[i].Copy());
            }
            return copy;
        }
    }

    /// <summary>How a call ended. Stored as a number, so only add at the end.</summary>
    public enum CallOutcome : byte
    {
        Answered = 0,
        Missed = 1,
        Declined = 2,
        Busy = 3,
        Offline = 4,
        /// <summary>The caller is blocked (or the phone is locked): the person called never sees this call.</summary>
        Unreachable = 5
    }

    public sealed class PhoneCall
    {
        public long id;
        public long callerId;
        public long calleeId;
        public DateTime atUtc;
        public CallOutcome outcome;
        public int seconds;
    }

    public sealed class PhoneNote
    {
        public long id;
        public long accountId;
        public string text = string.Empty;
        public DateTime changedAtUtc;
    }

    /// <summary>A reported chat with its last messages as plain text for the moderators.</summary>
    public sealed class PhoneReport
    {
        public long id;
        public long reporterId;
        public long reportedId;
        public long conversationId;
        public DateTime atUtc;
        public string context = string.Empty;

        /// <summary>Already led to a texting pause: does not count towards the next one.</summary>
        public bool used;

        /// <summary>A moderator has dealt with it.</summary>
        public bool cleared;

        public PhoneReport Copy()
        {
            return (PhoneReport)MemberwiseClone();
        }
    }

    /// <summary>One change of a bank balance.</summary>
    public sealed class BankTransaction
    {
        public DateTime atUtc;
        public string description = string.Empty;

        /// <summary>Positive = money in, negative = money out.</summary>
        public long amountCents;
    }

    /// <summary>What the server needs of everybody's phone, also of players who are offline.</summary>
    public sealed class PhoneDirectory
    {
        public List<PhoneRecord> phones = new List<PhoneRecord>();

        /// <summary>Who blocked which number.</summary>
        public List<KeyValuePair<long, string>> blocks = new List<KeyValuePair<long, string>>();

        /// <summary>Reports that are not cleared yet, oldest first.</summary>
        public List<PhoneReport> reports = new List<PhoneReport>();

        /// <summary>The highest id ever used for any phone row, so new ids are always free.</summary>
        public long lastId;
    }

    /// <summary>Everything on one phone, read when its owner logs in.</summary>
    public sealed class StoredPhone
    {
        public const int KeepCalls = 50;
        public const int KeepTransactions = 100;

        public List<PhoneContact> contacts = new List<PhoneContact>();
        public List<PhoneConversation> conversations = new List<PhoneConversation>();

        /// <summary>Newest first.</summary>
        public List<PhoneCall> calls = new List<PhoneCall>();

        /// <summary>Only apps where the owner chose something (installed or removed).</summary>
        public Dictionary<string, bool> apps = new Dictionary<string, bool>();
        public List<PhoneNote> notes = new List<PhoneNote>();

        /// <summary>Newest first.</summary>
        public List<BankTransaction> bank = new List<BankTransaction>();
    }
}
