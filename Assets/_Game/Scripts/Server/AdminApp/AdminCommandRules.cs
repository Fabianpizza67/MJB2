using System;

namespace CityGame.Server
{
    /// <summary>
    /// Console commands that come from the admin API: which ones only look or are harmless, and what of a command may be written in the log.
    /// Everything that is not in the list asks for a confirmation first, so a command that is made later is safe by itself.
    /// </summary>
    public static class AdminCommandRules
    {
        private static readonly string[] Harmless =
        {
            "help", "list", "save", "say", "reports", "report", "listinvites", "whoinvited", "makeinvite", "character", "phone", "voicemarks", "items", "inventory", "jobs", "fines",
            "records", "detentions", "crimes", "companies", "company", "townmoney", "auctions", "companyworkers", "stalls", "fields", "field", "townrules", "contracts", "contract", "homes", "homeinfo", "homemoney", "freights", "crates", "licences", "boughtcars", "caradverts", "carsales", "stations", "listcars", "apartments", "settime",
            "freezetime", "unfreezetime", "setweather", "testplan", "heal", "feed", "voiceunmute", "unlockphone", "reloadconfig", "hospital", "hospitalbudget", "treat", "townpatient", "drugs", "haul", "pictures", "picture",
            "channels", "recordings", "tvreports", "videos", "cutchannel", "openchannel", "closetvreport"
        };

        /// <summary>Commands whose words are private or secret: only the command itself goes to the log.</summary>
        private static readonly string[] Private = { "say", "cancelinvite", "makeinvite", "banip", "unban" };

        /// <summary>The question to ask first, or null when the command may run at once.</summary>
        public static string Question(string line)
        {
            ServerCommand command = ServerCommand.Parse(line);
            if (command == null || Array.IndexOf(Harmless, command.name) >= 0 || (command.name == "adminapp" && command.Rest(0) != "revoke"))
            {
                return null;
            }
            switch (command.name)
            {
                case "stop":
                    return "This stops the server and it STAYS OFF until somebody starts it on the machine itself. Use Restart to have it come back. Stop it?";
                case "adminapp":
                    return "This removes this device. You can only pair again with your email address and password. Go on?";
                default:
                    return "This changes something for players or their money. Run \"" + ServerLog.Clean(line).Trim() + "\"?";
            }
        }

        /// <summary>The command as it may be written in the log.</summary>
        public static string ForLog(string line)
        {
            ServerCommand command = ServerCommand.Parse(line);
            if (command == null)
            {
                return string.Empty;
            }
            return Array.IndexOf(Private, command.name) >= 0 && command.args.Count > 0 ? command.name + " ..." : (command.name + " " + command.Rest(0)).TrimEnd();
        }
    }
}
