namespace CityGame.Phones
{
    /// <summary>One change on a phone on its way to the store. Every kind simply writes the new state, so repeating one is harmless.</summary>
    public abstract class PhoneChange
    {
    }

    public sealed class PhoneSaved : PhoneChange
    {
        public PhoneRecord phone;
    }

    public sealed class ContactSaved : PhoneChange
    {
        public PhoneContact contact;
        public bool delete;
    }

    /// <summary>A new chat with its first members.</summary>
    public sealed class ConversationSaved : PhoneChange
    {
        public PhoneConversation conversation;
    }

    /// <summary>A member who joined, read further or (delete) left.</summary>
    public sealed class MemberSaved : PhoneChange
    {
        public long conversationId;
        public PhoneMember member;
        public bool delete;
    }

    public sealed class MessageSaved : PhoneChange
    {
        public PhoneMessage message;
    }

    public sealed class BlockSaved : PhoneChange
    {
        public long accountId;
        public string number;
        public bool delete;
    }

    public sealed class CallSaved : PhoneChange
    {
        public PhoneCall call;
    }

    public sealed class AppSaved : PhoneChange
    {
        public long accountId;
        public string app;
        public bool installed;
    }

    /// <summary>Admin resetphone: the app choices go back to the registry's defaults.</summary>
    public sealed class AppsReset : PhoneChange
    {
        public long accountId;
    }

    public sealed class NoteSaved : PhoneChange
    {
        public PhoneNote note;
        public bool delete;
    }

    public sealed class ReportSaved : PhoneChange
    {
        public PhoneReport report;
    }

    /// <summary>Where phones are kept. Null in development host mode (nothing is saved there).</summary>
    public interface IPhonePersistence
    {
        void Store(PhoneChange change);
    }
}
