#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Homes;
using CityGame.Net;
using CityGame.Server;
using CityGame.World.Interiors;

namespace CityGame.Network.Server
{
    /// <summary>Apartment commands, from the console and the F10 panel.</summary>
    public sealed partial class ServerAdmin
    {
        private const string HomeHelp =
              "  apartments                           who lives where\n"
            + "  apartment give <name> [number]       an apartment for an account (the first free one, or this one)\n"
            + "  apartment take <name or number>      takes it away; the account gets a free one at its next login\n"
            + "  apartment reset <name or number>     new lock: all keys stop working, the owner gets a new one\n"
            + "  apartment open <number>              opens the door, also when it is locked\n";

        private const string HomeUse = "Use: apartments, or apartment give <name> [number], take|reset <name or number>, open <number>";

        private static bool IsHomeCommand(string name)
        {
            return name == "apartments" || name == "apartment";
        }

        /// <summary>A command line from the F10 panel; only apartment commands work here.</summary>
        private async Task<string> RunHomeLine(string by, string line)
        {
            ServerCommand command = ServerCommand.Parse(line);
            return command == null || !IsHomeCommand(command.name) ? HomeUse : await RunHomeCommand(by, command);
        }

        private async Task<string> RunHomeCommand(string by, ServerCommand command)
        {
            List<string> args = command.args;
            HomeService homes = HomeService.Current;
            if (command.name == "apartments")
            {
                return string.Join("\n", homes.Rows());
            }
            if (args.Count < 2 || args.Count > 3 || args.Count == 3 && args[0] != "give")
            {
                return HomeUse;
            }
            if (args[0] == "open")
            {
                return OpenHome(by, args[1]);
            }
            if (args[0] == "give")
            {
                int number = 0;
                if (args.Count == 3 && !int.TryParse(args[2], out number))
                {
                    return HomeUse;
                }
                AccountRecord account = AccountRules.CheckUsername(args[1]) == null ? await Task.Run(() => host.Store.FindAccount(args[1])) : null;
                return account == null ? "There is no account called " + args[1] + "." : homes.AdminGive(by, account.id, account.username, number);
            }
            if (args[0] != "take" && args[0] != "reset")
            {
                return HomeUse;
            }
            SavedApartment home = null;
            if (int.TryParse(args[1], out int door))
            {
                home = homes.At(door);
            }
            else if (AccountRules.CheckUsername(args[1]) == null)
            {
                AccountRecord account = await Task.Run(() => host.Store.FindAccount(args[1]));
                home = account != null ? homes.OfOwner(account.id) : null;
            }
            if (home == null || home.ownerAccountId == 0)
            {
                return args[1] + " has no apartment, or nobody lives there.";
            }
            return args[0] == "take" ? homes.AdminTake(by, home) : homes.AdminReset(by, home);
        }

        private string OpenHome(string by, string text)
        {
            DoorSpec door = int.TryParse(text, out int number) ? DoorPlan.Flat(number) : null;
            if (door == null || CityDoorsNet.Instance == null)
            {
                return "There is no apartment " + text + ".";
            }
            CityDoorsNet.Instance.ServerOpen(door);
            Log(by, "apartment open " + number);
            return "The door of apartment " + number + " is open for " + CityDoorsNet.FlatDoorSeconds + " seconds.";
        }
    }
}
#endif
