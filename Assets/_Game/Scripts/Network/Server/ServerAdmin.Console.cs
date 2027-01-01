#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Player;
using CityGame.Server;
using CityGame.Vehicles;

namespace CityGame.Network.Server
{
    /// <summary>The command lines typed on the server (directly, or with cityserver-console on the VM).</summary>
    public sealed partial class ServerAdmin
    {
        private const string Help = "Commands:\n"
            + "  help                                 this list\n"
            + "  list                                 who is online\n"
            + "  kick <name> [reason]\n"
            + "  ban <name> <30m|12h|2d|perm> <reason>\n"
            + "  banip <ip> <30m|12h|2d|perm> <reason>\n"
            + "  unban <name or ip>\n"
            + "  setadmin <name> <true|false>\n"
            + "  character info <name>                character, ID card and name history\n"
            + "  forcerename <name>                   player must pick a new name (free)\n"
            + "  setname <name> <first> <last>        give the character a name\n"
            + "  deletechar <name> [confirm]          delete the character (asks to confirm)\n"
            + "  voicemute <name> [minutes|perm]      switch a player's voice off (default 60 minutes)\n"
            + "  voiceunmute <name>                   switch it on again\n"
            + "  voicemarks <name>                    when an online player started and stopped talking\n"
            + "  say <message>                        message on every player's screen\n"
            + "  save                                 save everything now\n"
            + "  stop                                 save everything and shut down\n"
            + InviteHelp
            + MoneyHelp
            + HomeHelp
            + CityGame.Life.LifeWorld.ItemHelp
            + CityGame.Life.LifeWorld.JobHelp
            + CityGame.Life.PoliceChief.Help
            + CityGame.Life.LifeWorld.LawHelp
            + CityGame.Medical.MedicalWorld.Help
            + CityGame.Drugs.DrugWorld.Help
            + CityGame.Crime.CrimeWorld.Help
            + CityGame.Pictures.PictureWorld.Help
            + CityGame.Tv.TvWorld.Help
            + CityGame.Companies.CompanyWorld.Help
            + CityGame.Papers.PaperWorld.Help
            + CityGame.Housing.HousingWorld.Help
            + CityGame.Freight.FreightWorld.Help
            + CityGame.Farms.FarmWorld.Help
            + CityGame.CarTrade.CarWorld.Help
            + CityGame.Haulage.HaulWorld.Help
            + CityGame.Boats.BoatWorld.Help
            + CityGame.Bikes.BikeWorld.Help
            + CityGame.Transit.TransitWorld.Help
            + CityGame.Races.RaceWorld.Help
            + CityGame.Town.TownWorld.Help
            + PlayerHelp
            + AppHelp
            + WorldHelp
            + VehicleService.AdminHelp;

        /// <summary>Game thread: runs the lines typed since the last frame.</summary>
        public void RunConsole()
        {
            while (ServerConsole.TryNext(out string line))
            {
                RunLine(line);
            }
        }

        private async void RunLine(string line)
        {
            string answer;
            try
            {
                answer = await Execute(line);
            }
            catch (StoreUnavailableException)
            {
                answer = "The database is not reachable right now.";
            }
            catch (Exception e)
            {
                answer = "That did not work: " + e.Message;
            }
            if (!string.IsNullOrEmpty(answer))
            {
                // Straight to the console, not to the log file: the player list contains addresses.
                Console.Out.WriteLine(answer);
                Console.Out.Flush();
            }
        }

        /// <summary>Runs one command line and returns the answer. Public for the self-tests.</summary>
        public async Task<string> Execute(string line)
        {
            ServerCommand command = ServerCommand.Parse(line);
            if (command == null)
            {
                return string.Empty;
            }
            List<string> args = command.args;
            switch (command.name)
            {
                case "help":
                    return Help;
                case "list":
                    return ListPlayers();
                case "kick":
                    return args.Count < 1 ? "Use: kick <name> [reason]" : Kick(ConsoleName, args[0], command.Rest(1));
                case "ban":
                    return args.Count < 3 ? "Use: ban <name> <30m|12h|2d|perm> <reason>" : await Ban(ConsoleName, args[0], args[1], command.Rest(2));
                case "banip":
                    return args.Count < 3 ? "Use: banip <ip> <30m|12h|2d|perm> <reason>" : await BanIp(ConsoleName, args[0], args[1], command.Rest(2));
                case "unban":
                    return args.Count != 1 ? "Use: unban <name or ip>" : await Unban(ConsoleName, args[0]);
                case "setadmin":
                    return args.Count != 2 || !bool.TryParse(args[1], out bool value) ? "Use: setadmin <name> <true|false>"
                        : await SetAdmin(ConsoleName, args[0], value);
                case "character":
                    return args.Count != 2 || args[0] != "info" ? "Use: character info <name>" : string.Join("\n", await CharacterInfo(ConsoleName, args[1]));
                case "forcerename":
                    return args.Count != 1 ? "Use: forcerename <name>" : await ForceRename(ConsoleName, args[0]);
                case "setname":
                    return args.Count < 3 ? "Use: setname <name> <first> <last>" : await SetName(ConsoleName, args[0], args[1], command.Rest(2));
                case "deletechar":
                    return args.Count < 1 || args.Count > 2 ? "Use: deletechar <name> [confirm]"
                        : await DeleteCharacter(ConsoleName, args[0], args.Count == 2 && args[1] == ConfirmWord);
                case "givemoney":
                case "takemoney":
                    return await AdjustMoney(ConsoleName, command.name == "givemoney", args);
                case "voicemute":
                    return args.Count < 1 || args.Count > 2 ? "Use: voicemute <name> [minutes|perm]" : await VoiceMute(ConsoleName, args[0], args.Count == 2 ? args[1] : string.Empty);
                case "voiceunmute":
                    return args.Count != 1 ? "Use: voiceunmute <name>" : await VoiceUnmute(ConsoleName, args[0]);
                case "voicemarks":
                    return args.Count != 1 ? "Use: voicemarks <name>" : VoiceMarks(args[0]);
                case "say":
                    return Say(command.Rest(0));
                case "save":
                    return await Save();
                case "stop":
                    Log(ConsoleName, "stop");
                    host.Stop();
                    return string.Empty;
                default:
                    if (Array.IndexOf(InviteCommands, command.name) >= 0)
                    {
                        return await RunInviteCommand(command);
                    }
                    if (IsHomeCommand(command.name))
                    {
                        return await RunHomeCommand(ConsoleName, command);
                    }
                    if (CityGame.Life.LifeWorld.IsAdminCommand(command.name))
                    {
                        return RunLifeCommand(ConsoleName, command);
                    }
                    if (IsPlayerCommand(command.name))
                    {
                        return RunPlayerCommand(ConsoleName, command.name, args);
                    }
                    if (IsAppCommand(command.name))
                    {
                        return await RunAppCommand(command);
                    }
                    if (IsWorldCommand(command.name))
                    {
                        return RunWorldCommand(ConsoleName, command.name, args);
                    }
                    if (VehicleService.IsAdminCommand(command.name))
                    {
                        return RunCarCommand(ConsoleName, null, command);
                    }
                    return "Unknown command. Type help.";
            }
        }

        private string ListPlayers()
        {
            List<string> rows = PlayerRows();
            return "Online: " + rows.Count + "/" + host.Config.max_players
                + (rows.Count > 0 ? "\n  " + string.Join("\n  ", rows).Replace("\t", "   ") + "\n  (name, address, minutes online, admin)" : string.Empty);
        }

        private string Say(string message)
        {
            if (message.Length == 0)
            {
                return "Use: say <message>";
            }
            List<OnlineSession> online = host.Sessions.Snapshot();
            for (int i = 0; i < online.Count; i++)
            {
                PlayerMessages.Send(online[i].clientId, "Server: " + (message.Length > MaxReason ? message.Substring(0, MaxReason) : message));
            }
            // The text itself is not stored anywhere, only that something was said.
            host.Queue.Add(new AdminLogJob { admin = ConsoleName, action = "say" });
            return "[say] " + message;
        }

        private async Task<string> Save()
        {
            int players = host.SaveEverything();
            host.Queue.Add(new AdminLogJob { admin = ConsoleName, action = "save" });
            host.Queue.Publish();
            bool stored = await Task.Run(() => host.Queue.WaitUntilStored(10000));
            return stored ? "Saved: " + players + " player(s), shops and world." : "The database is busy or away; changes are waiting and will be saved later.";
        }
    }
}
#endif
