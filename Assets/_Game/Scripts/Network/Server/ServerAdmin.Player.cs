#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Health;
using CityGame.Phones;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>
    /// Phone commands and the moderators' reports, from the console and the F10 panel. Phones are known for everybody, so these also
    /// work for players who are offline. Reading a report is logged too, because it shows private texts.
    /// </summary>
    public sealed partial class ServerAdmin
    {
        public const string PlayerHelp =
              "  phone info <name>                    number, PIN, lock and texting of a player's phone\n"
            + "  resetphone <name>                    remove PIN, lock, silent mode, texting pause and app choices\n"
            + "  lockphone <name> / unlockphone <name>  switch a phone off / on again\n"
            + "  reports                              open chat reports, newest first\n"
            + "  report <id>                          one report with the last messages of the chat\n"
            + "  clearreport <id|all>                 a report is dealt with\n"
            + "  sethealth <name> <n>                 health of an online player (0 = collapse)\n"
            + "  heal <name> / kill <name>            full health / collapse at once (drops all cash)\n";

        private static readonly string[] PlayerCommandNames = { "phone", "resetphone", "lockphone", "unlockphone", "reports", "report", "clearreport", "sethealth", "heal", "kill" };

        public static bool IsPlayerCommand(string name)
        {
            return Array.IndexOf(PlayerCommandNames, name) >= 0;
        }

        private string RunPlayerCommand(string by, string name, List<string> args)
        {
            if (name == "sethealth" || name == "heal" || name == "kill")
            {
                return RunHealthCommand(by, name, args);
            }
            if (!PhoneService.Exists)
            {
                return "The phones are not running.";
            }
            PhoneService phones = PhoneService.Current;
            switch (name)
            {
                case "phone":
                    return args.Count != 2 || args[0] != "info" ? "Use: phone info <name>" : OnPhone(args[1], phones.Info);
                case "resetphone":
                    return args.Count != 1 ? "Use: resetphone <name>" : OnPhone(args[0], record =>
                    {
                        phones.Reset(record);
                        Log(by, "resetphone " + record.owner);
                        return "The phone of " + record.owner + " is reset (chats, contacts and notes stay).";
                    });
                case "lockphone":
                case "unlockphone":
                    return args.Count != 1 ? "Use: " + name + " <name>" : OnPhone(args[0], record =>
                    {
                        phones.SetLocked(record, name == "lockphone");
                        Log(by, name + " " + record.owner);
                        return "The phone of " + record.owner + (record.locked ? " is locked." : " works again.");
                    });
                case "reports":
                    return phones.ListReports();
                case "report":
                    if (args.Count != 1 || !TryId(args[0], out long id))
                    {
                        return "Use: report <id>";
                    }
                    Log(by, "report " + id);
                    return phones.ShowReport(id);
                default:
                    long which = 0;
                    if (args.Count != 1 || (args[0] != "all" && !TryId(args[0], out which)))
                    {
                        return "Use: clearreport <id|all>";
                    }
                    int cleared = phones.ClearReports(which);
                    if (cleared == 0)
                    {
                        return "There is no such open report.";
                    }
                    Log(by, "clearreport " + args[0]);
                    return cleared + " report(s) cleared.";
            }
        }

        private string RunHealthCommand(string by, string name, List<string> args)
        {
            float max = PlayerConfigStore.Current.health.max_health;
            float value = name == "heal" ? max : 0f;
            bool good = name == "sethealth"
                ? args.Count == 2 && float.TryParse(args[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value <= max
                : args.Count == 1;
            if (!good)
            {
                return name == "sethealth" ? "Use: sethealth <name> <0-" + max.ToString("0", CultureInfo.InvariantCulture) + ">" : "Use: " + name + " <name>";
            }
            OnlineSession session = host.Sessions.FindName(args[0]);
            if (session == null || !PlayerHealth.TryGet(session.clientId, out PlayerHealth health))
            {
                return args[0] + " is not online.";
            }
            if (!health.ServerSet(value, "admin"))
            {
                return session.username + " is making a character or has just collapsed.";
            }
            Log(by, name + " " + session.username + (name == "sethealth" ? " " + value.ToString("0.#", CultureInfo.InvariantCulture) : string.Empty));
            return value > 0f ? session.username + " now has " + health.State.Value.ToString("0.#", CultureInfo.InvariantCulture) + " health." : session.username + " collapsed.";
        }

        private static string OnPhone(string name, Func<PhoneRecord, string> work)
        {
            PhoneRecord record = PhoneService.Current.FindOwner(name);
            return record == null ? "There is no phone of " + name + " (a player gets one at the first login)." : work(record);
        }

        private static bool TryId(string text, out long id)
        {
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
        }
    }
}
#endif
