#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>Items, jobs, police and law: the console and the F10 tabs run the same lines. All of the work is in LifeWorld.</summary>
    public sealed partial class ServerAdmin
    {
        /// <summary>A command line from the F10 panel; only these commands work here.</summary>
        private static List<string> RunLifeLine(string by, string line)
        {
            ServerCommand command = ServerCommand.Parse(line);
            if (command == null || !LifeWorld.IsAdminCommand(command.name))
            {
                return new List<string> { "That is not a command of this tab." };
            }
            return new List<string>(RunLifeCommand(by, command).Split('\n'));
        }

        private static string RunLifeCommand(string by, ServerCommand command)
        {
            return LifeWorld.Exists ? LifeWorld.Current.Admin(by, command.name, command.args) : "The world is not ready yet.";
        }
    }
}
#endif
