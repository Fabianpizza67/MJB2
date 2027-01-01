using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>What a device sends. Every request uses the fields it needs.</summary>
    [Serializable]
    public sealed class AdminAppRequest
    {
        public string email;
        public string password;
        public string device;
        public string name;
        public string duration;
        public string reason;
        public string uses;
        public string days;
        public string note;
        public string code;
        public long id;
        public long price_cents;

        /// <summary>From which byte of a file.</summary>
        public long from;
        public string command;
        public string push_token;

        /// <summary>The owner said yes to the question the server asked.</summary>
        public bool confirm;
    }

    /// <summary>The answer to an action, and to everything that is refused.</summary>
    [Serializable]
    public class AdminAppAnswer
    {
        public bool ok;
        public string code = string.Empty;
        public string message = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppPaired : AdminAppAnswer
    {
        public string token = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppStatus : AdminAppAnswer
    {
        public int build;
        public int protocol;
        public long uptime_seconds;
        public int players;
        public int max_players;
        public bool database_ok;
        public int changes_waiting;
        public int errors;
        public int warnings;
        public List<string> problems = new List<string>();
        public long memory_used_mb;
        public long memory_free_mb;
        public long memory_total_mb;
        public long disk_free_mb;
        public long disk_total_mb;
        public float tick_ms;
        public float worst_tick_ms;
        public int target_tick_rate;

        /// <summary>-1 = not known now (the database is away).</summary>
        public int plans_waiting;
        public int reports_open;
        public int pictures_reported;

        /// <summary>Reports about television, and web videos that somebody has to look at.</summary>
        public int tv_reports;
        public int tv_videos;
        public long newest_warning;
        public bool push_on;
    }

    [Serializable]
    public sealed class AdminAppPlayer
    {
        public string name = string.Empty;
        public string character = string.Empty;
        public int minutes;
        public bool admin;
    }

    [Serializable]
    public sealed class AdminAppPlayers : AdminAppAnswer
    {
        public List<AdminAppPlayer> players = new List<AdminAppPlayer>();
    }

    [Serializable]
    public sealed class AdminAppInvite
    {
        public string invite = string.Empty;
        public string made_by = string.Empty;
        public string note = string.Empty;
        public string status = string.Empty;
        public string expires = string.Empty;
        public int uses;
        public int max_uses;
    }

    [Serializable]
    public sealed class AdminAppInvites : AdminAppAnswer
    {
        public List<AdminAppInvite> invites = new List<AdminAppInvite>();
    }

    [Serializable]
    public sealed class AdminAppReport
    {
        public long id;
        public string at = string.Empty;
        public string reporter = string.Empty;
        public string reported = string.Empty;
        public string text = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppReports : AdminAppAnswer
    {
        public List<AdminAppReport> reports = new List<AdminAppReport>();
    }

    /// <summary>A reported picture that nobody sees until somebody decides.</summary>
    [Serializable]
    public sealed class AdminAppPicture
    {
        public long id;
        public string at = string.Empty;
        public string owner = string.Empty;
        public string reporter = string.Empty;
        public string name = string.Empty;
        public bool design;

        /// <summary>A small copy as a PNG file in base64, empty when it could not be read.</summary>
        public string png = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppPictures : AdminAppAnswer
    {
        /// <summary>All that wait; the list has the oldest of them.</summary>
        public int waiting;
        public List<AdminAppPicture> pictures = new List<AdminAppPicture>();
    }

    [Serializable]
    public sealed class AdminAppWarning
    {
        public long id;
        public string at = string.Empty;
        public string text = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppWarnings : AdminAppAnswer
    {
        public List<AdminAppWarning> warnings = new List<AdminAppWarning>();
    }

    [Serializable]
    public sealed class AdminAppPlan
    {
        public long id;
        public string title = string.Empty;
        public string description = string.Empty;
        public string plot = string.Empty;
        public string status = string.Empty;

        /// <summary>-1 = no price.</summary>
        public long price_cents = -1;
        public string created = string.Empty;
        public string decided = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppPlans : AdminAppAnswer
    {
        public List<AdminAppPlan> plans = new List<AdminAppPlan>();
    }

    [Serializable]
    public sealed class AdminAppMoneyGroup
    {
        public string reason = string.Empty;
        public long cents;
        public long count;
    }

    [Serializable]
    public sealed class AdminAppMove
    {
        public string at = string.Empty;
        public string from = string.Empty;
        public string to = string.Empty;
        public long cents;
        public string reason = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppEconomy : AdminAppAnswer
    {
        public long total_cents;
        public long cash_cents;
        public long bank_cents;
        public long company_cents;
        public long shop_cents;
        public long town_cents;
        public long day_in_cents;
        public long day_out_cents;
        public List<AdminAppMoneyGroup> money_in = new List<AdminAppMoneyGroup>();
        public List<AdminAppMoneyGroup> money_out = new List<AdminAppMoneyGroup>();
        public List<AdminAppMove> biggest = new List<AdminAppMove>();
        public int move_days;
    }
}
