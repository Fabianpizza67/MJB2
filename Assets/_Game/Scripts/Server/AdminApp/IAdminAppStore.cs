using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>The device that may use the admin API. Only the hash of its key is known here.</summary>
    public sealed class AdminDevice
    {
        public long id;
        public long accountId;
        public string name = string.Empty;
        public byte[] tokenHash;

        /// <summary>Where notifications for the device go. Null = it has not told us (yet).</summary>
        public string pushToken;
        public DateTime pairedAt;
        public DateTime lastSeenAt;

        /// <summary>Null = paired now.</summary>
        public DateTime? revokedAt;
    }

    /// <summary>A plan the town council agreed on, for the owner to approve (with a price) or reject.</summary>
    public sealed class CouncilPlan
    {
        public const string Waiting = "waiting";
        public const string Approved = "approved";
        public const string Rejected = "rejected";

        public long id;
        public string title = string.Empty;
        public string description = string.Empty;
        public string plot = string.Empty;
        public string status = Waiting;
        public long? priceCents;
        public DateTime createdAt;
        public DateTime? decidedAt;
        public string decidedBy = string.Empty;
    }

    /// <summary>A cheat or money warning. They are rows of the admin log with a name no player can have.</summary>
    public sealed class WarningRow
    {
        /// <summary>As the name in the admin log. Usernames cannot have brackets.</summary>
        public const string LogName = "(warning)";

        public long id;
        public DateTime at;
        public string text = string.Empty;
    }

    /// <summary>Money that moved, grouped by what it was for.</summary>
    public sealed class MoneyGroup
    {
        public string reason = string.Empty;
        public long cents;
        public long count;
    }

    public sealed class MoneyMoveRow
    {
        public DateTime at;

        /// <summary>Wallet names, or usernames for players.</summary>
        public string from = string.Empty;
        public string to = string.Empty;
        public long cents;
        public string reason = string.Empty;
    }

    /// <summary>All money there is, what came in from and went out to nobody (town people, wages, wholesale) in a day, and the biggest moves of a week.</summary>
    public sealed class EconomyOverview
    {
        public const int GroupsShown = 8;
        public const int MovesShown = 15;
        public const int MoveDays = 7;

        public long cashCents;
        public long bankCents;
        public long companyCents;
        public long shopCents;
        public long townCents;
        public long inCents;
        public long outCents;
        public List<MoneyGroup> moneyIn = new List<MoneyGroup>();
        public List<MoneyGroup> moneyOut = new List<MoneyGroup>();
        public List<MoneyMoveRow> biggest = new List<MoneyMoveRow>();

        public long TotalCents => cashCents + bankCents + companyCents + shopCents + townCents;
    }

    /// <summary>What the admin API keeps. Blocking and thread safe, like the rest of the store.</summary>
    public interface IAdminAppStore
    {
        /// <summary>The device that is paired now, or null.</summary>
        AdminDevice LoadAdminDevice();

        /// <summary>Every device that ever was paired, newest first.</summary>
        List<AdminDevice> LoadAdminDevices(int count);

        /// <summary>Stores a new device and fills in its id. False when one is paired already.</summary>
        bool AddAdminDevice(AdminDevice device);

        /// <summary>Unpairs whatever is paired. Returns how many.</summary>
        int RevokeAdminDevices();

        void SetAdminDevicePush(long deviceId, string pushToken);

        void TouchAdminDevice(long deviceId);

        /// <summary>Returns the number of the new plan.</summary>
        long AddCouncilPlan(CouncilPlan plan);

        /// <summary>Waiting plans first, then newest first.</summary>
        List<CouncilPlan> LoadCouncilPlans(int count);

        int CountWaitingPlans();

        /// <summary>False when there is no such plan that still waits.</summary>
        bool DecideCouncilPlan(long id, bool approved, long? priceCents, string by);

        EconomyOverview LoadEconomy();

        /// <summary>Newest first.</summary>
        List<WarningRow> LoadWarnings(int count);
    }
}
