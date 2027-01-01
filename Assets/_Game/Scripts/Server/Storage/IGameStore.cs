using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Net;
using CityGame.Voice;

namespace CityGame.Server
{
    /// <summary>The database cannot be reached right now; trying again later makes sense.</summary>
    public class StoreUnavailableException : Exception
    {
        public StoreUnavailableException(string message, Exception inner) : base(message, inner)
        {
        }
    }

    public class AccountRecord
    {
        public long id;
        public string username;
        public string email = string.Empty;
        public byte[] passwordHash;
        public byte[] passwordSalt;
        public int iterations;
        public int rulesVersion;
        public bool isAdmin;

        /// <summary>May make a limited number of invite codes. Says nothing about admin rights.</summary>
        public bool isInviter;

        /// <summary>True while a ban is active at the time of reading.</summary>
        public bool banned;

        /// <summary>End of the active ban; null = permanent.</summary>
        public DateTime? bannedUntil;
        public string banReason;
    }

    public class NewAccount
    {
        public string username;
        public string email;
        public byte[] passwordHash;
        public byte[] passwordSalt;
        public int iterations;
        public int rulesVersion;
    }

    /// <summary>Everything needed to put a player in the world.</summary>
    public class StoredPlayer
    {
        /// <summary>The players this account does not want to hear (saved on the account, so every computer has them).</summary>
        public List<VoiceMuteRow> voiceMutes = new List<VoiceMuteRow>();

        /// <summary>A moderator switched this account's voice off until then (null = not muted).</summary>
        public DateTime? voiceMutedUntil;

        public string displayName;
        public SavedPosition position;

        /// <summary>When that position was saved: how long the player has been away.</summary>
        public DateTime? lastSavedAt;
        public long cashCents;
        public long bankCents;

        /// <summary>0 to the maximum of the settings; a new character has 100.</summary>
        public float health = 100f;

        /// <summary>Looks, names, citizen number and ID card. Never null.</summary>
        public CharacterRecord character = new CharacterRecord();
    }

    public class IpBan
    {
        public string ip;
        public string reason;
        public DateTime? until;
    }

    public enum RegisterResult
    {
        Ok,
        NameTaken,
        BadInvite
    }

    /// <summary>An invite code as it is stored, with who made it.</summary>
    public class InviteRecord
    {
        public long id;

        /// <summary>Without dashes, see InviteCodes.</summary>
        public string code;

        /// <summary>0 = made on the server console.</summary>
        public long createdById;
        public string createdByName = string.Empty;
        public DateTime createdAt;

        /// <summary>Null = never.</summary>
        public DateTime? expiresAt;
        public int maxUses;
        public int uses;
        public bool cancelled;
        public string note = string.Empty;

        public bool IsActive(DateTime now)
        {
            return !cancelled && uses < maxUses && (!expiresAt.HasValue || expiresAt.Value > now);
        }

        public string Status(DateTime now)
        {
            return IsActive(now) ? "active" : cancelled ? "cancelled" : uses >= maxUses ? "used up" : "expired";
        }
    }

    /// <summary>How an account came in, and who came in through it.</summary>
    public class InviteHistory
    {
        /// <summary>False for accounts from before the invite codes.</summary>
        public bool usedCode;

        /// <summary>Empty = a code from the server console.</summary>
        public string invitedBy = string.Empty;
        public List<string> invited = new List<string>();
    }

    public enum LogKind
    {
        Login = 0,
        Money = 1,
        Admin = 2
    }

    /// <summary>
    /// The saved world. All methods block, so call them only from worker threads, never from the game thread.
    /// They throw <see cref="StoreUnavailableException"/> when the database is away.
    /// </summary>
    public interface IGameStore : IAdminAppStore
    {
        string Description { get; }

        /// <summary>Connects and brings the tables up to date.</summary>
        void Prepare();

        void Ping();

        AccountRecord FindAccount(string username);

        /// <summary>
        /// Checks and uses an invite code and creates the account, character and wallet, all in one transaction: when any part does not work the
        /// code is not used, and of two people who take the last use at the same time one gets it. <paramref name="invitedBy"/> is the username of
        /// who made the code, or empty for the console. This is the only way for a player to get an account, whatever they log in with.
        /// </summary>
        RegisterResult RegisterAccount(NewAccount account, string code, out long accountId, out string invitedBy);

        /// <summary>Whether the code would work now. Only a quick look before the slow work; RegisterAccount decides.</summary>
        bool IsInviteUsable(string code);

        /// <summary>Stores a new code. False when its maker already has <paramref name="maxActive"/> codes that still work (below 0 = no limit).</summary>
        bool CreateInvite(InviteRecord invite, int maxActive);

        /// <summary>Newest first. <paramref name="onlyBy"/> null = of everybody.</summary>
        List<InviteRecord> LoadInvites(long? onlyBy, bool onlyActive, int count);

        /// <summary>Stops further use. False when there is no such code that is not cancelled yet (or it is not from <paramref name="onlyBy"/>).</summary>
        bool CancelInvite(string code, long? onlyBy);

        void SetInviter(long accountId, bool isInviter);

        /// <summary>The usernames of everybody with the inviter role.</summary>
        List<string> LoadInviters();

        InviteHistory LoadInviteHistory(long accountId);

        /// <summary>Creates account, character and wallet together, without an invite: for the tests. False when the name is taken.</summary>
        bool CreateAccount(NewAccount account, out long accountId);

        void AcceptRules(long accountId, int rulesVersion);

        void TouchLogin(long accountId);

        StoredPlayer LoadPlayer(long accountId);

        List<SavedShop> LoadShops();

        /// <summary>Every citizen number ever handed out (current characters and the name history), to keep new ones unique.</summary>
        HashSet<string> LoadCitizenNumbers();

        /// <summary>Character, money and the whole name history of an account, for the admin console. Null when there is no such account.</summary>
        CharacterInfo LoadCharacterInfo(string username);

        /// <summary>
        /// Every finished character with exactly this first and last name, and the account with this username, with their money. Capitals do not
        /// matter. Without card and name history.
        /// </summary>
        List<CharacterInfo> FindCharacters(string name);

        SavedWorld LoadWorld();

        /// <summary>What admins changed in the tab "Town". Everything is null when nothing was ever changed.</summary>
        SavedTown LoadTown();

        /// <summary>Every car, car key and item stack (cars are spawned again where they were parked).</summary>
        CityGame.Vehicles.SavedVehicles LoadVehicles();

        /// <summary>Every apartment that was handed out and every key.</summary>
        CityGame.Homes.SavedHomes LoadHomes();

        /// <summary>Items, hunger, jobs, fines and everybody's name and money, read once when the server starts.</summary>
        CityGame.Life.LifeData LoadLife();

        /// <summary>One picture of a player as it was made by the server, or null. Read one by one, when somebody wants to see it.</summary>
        byte[] LoadPictureData(long id);

        /// <summary>All phone numbers, blocks and open reports, read once when the server starts.</summary>
        CityGame.Phones.PhoneDirectory LoadPhoneDirectory();

        /// <summary>Contacts, chats, calls, notes, apps and the bank history of one player.</summary>
        CityGame.Phones.StoredPhone LoadPhone(long accountId);

        /// <summary>
        /// Stores a group of changes: all or nothing. When the same batch id was already stored (a retry after a
        /// broken connection) nothing happens.
        /// </summary>
        void Apply(string batchId, IReadOnlyList<WriteJob> jobs);

        void BanAccount(long accountId, DateTime? until, string reason, string createdBy);

        bool LiftAccountBan(long accountId);

        void BanIp(string ip, DateTime? until, string reason, string createdBy);

        bool LiftIpBan(string ip);

        List<IpBan> LoadIpBans();

        void SetAdmin(long accountId, bool isAdmin);

        /// <summary>Newest first, one formatted line per row.</summary>
        List<string> RecentLog(LogKind kind, int count);

        /// <summary>Deletes log rows (and finished IP bans) older than the given days. Returns the number of rows.</summary>
        int PurgeLogs(int loginDays, int moneyDays, int adminDays);
    }
}
