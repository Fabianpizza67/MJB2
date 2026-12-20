using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Net;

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
        public byte[] passwordHash;
        public byte[] passwordSalt;
        public int iterations;
        public int rulesVersion;
        public bool isAdmin;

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
        public string displayName;
        public SavedPosition position;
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
    public interface IGameStore
    {
        string Description { get; }

        /// <summary>Connects and brings the tables up to date.</summary>
        void Prepare();

        void Ping();

        AccountRecord FindAccount(string username);

        /// <summary>Creates account, character and wallet together. False when the name is taken.</summary>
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

        /// <summary>Every car, car key and item stack (cars are spawned again where they were parked).</summary>
        CityGame.Vehicles.SavedVehicles LoadVehicles();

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
