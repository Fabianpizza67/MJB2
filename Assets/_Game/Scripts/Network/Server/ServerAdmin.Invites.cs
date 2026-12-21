#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Server;
using Unity.Netcode;

namespace CityGame.Network.Server
{
    /// <summary>Invite codes and inviters, from the console and the F10 panel. The rules are in InviteService.</summary>
    public sealed partial class ServerAdmin
    {
        private const string InviteHelp =
              "  makeinvite [uses] [days|never] [note]   a code for new accounts (1 use and 7 days when left out)\n"
            + "  listinvites [all]                    codes that still work, or all of them\n"
            + "  cancelinvite <code or its last 4>    stops further use; accounts made with it stay\n"
            + "  setinviter <name> / removeinviter <name>   may make a few codes of their own (F10)\n"
            + "  whoinvited <name>                    who invited this player, and whom they invited\n";

        private static readonly string[] InviteCommands = { "makeinvite", "listinvites", "cancelinvite", "setinviter", "removeinviter", "whoinvited" };
        private static readonly InviteService.Person ConsolePerson = new InviteService.Person { name = ConsoleName, isAdmin = true };

        /// <summary>All that somebody who is an inviter but not an admin may ask.</summary>
        public static bool InviterMay(AdminRequest request)
        {
            return request == AdminRequest.InviteMake || request == AdminRequest.InviteList || request == AdminRequest.InviteCancel;
        }

        private async Task<string> RunInviteCommand(ServerCommand command)
        {
            List<string> args = command.args;
            switch (command.name)
            {
                case "makeinvite":
                {
                    int next = 0;
                    string uses = next < args.Count && char.IsDigit(args[next][0]) ? args[next++] : string.Empty;
                    string days = next < args.Count && (char.IsDigit(args[next][0]) || string.Equals(args[next], InviteService.Never, StringComparison.OrdinalIgnoreCase))
                        ? args[next++] : string.Empty;
                    string note = command.Rest(next);
                    return await Task.Run(() => invites.Make(ConsolePerson, uses, days, note, out _));
                }
                case "listinvites":
                {
                    bool all = args.Count == 1 && args[0] == "all";
                    return args.Count > 0 && !all ? "Use: listinvites [all]" : await Task.Run(() => invites.Text(invites.List(ConsolePerson, !all)));
                }
                case "cancelinvite":
                    return args.Count == 0 ? "Use: cancelinvite <code or its last 4>" : await Task.Run(() => invites.Cancel(ConsolePerson, command.Rest(0)));
                case "whoinvited":
                    return args.Count == 0 ? "Use: whoinvited <name>" : await Task.Run(() => invites.WhoInvited(command.Rest(0)));
                default:
                    return args.Count == 0 ? "Use: " + command.name + " <name>" : await SetInviter(ConsolePerson, command.Rest(0), command.name == "setinviter");
            }
        }

        private async Task<string> SetInviter(InviteService.Person by, string name, bool value)
        {
            CharacterInfo changed = null;
            string answer = await Task.Run(() => invites.SetInviter(by, name, value, out changed));
            OnlineSession session = changed != null ? host.Sessions.FindName(changed.username) : null;
            if (session != null)
            {
                session.isInviter = value;
                NetworkObject player = PlayerRegistry.Get(session.clientId);
                if (player != null)
                {
                    player.GetComponent<PlayerIdentity>().ServerSetInviter(value);
                }
            }
            return answer;
        }

        /// <summary>A new code comes back as two lines: the text and the code itself. A refusal is one line.</summary>
        private async Task<List<string>> MakeInvite(InviteService.Person by, string uses, string days, string note)
        {
            string code = null;
            string text = await Task.Run(() => invites.Make(by, uses, days, note, out code));
            List<string> answer = new List<string> { text };
            if (code != null)
            {
                answer.Add(CityGame.Net.InviteCodes.Format(code));
            }
            return answer;
        }

        /// <summary>The invite settings of server.config.json; the car and player numbers are read by the cars' own reloadconfig.</summary>
        private string ReloadInviteSettings()
        {
            try
            {
                host.Config.TakeInviteSettings(ServerConfig.Load(Path.Combine(ServerHost.BaseFolder, ServerConfig.FileName), Environment.GetEnvironmentVariable));
                CityGame.Voice.VoiceServerLink.Apply(host.Config);
                return "\nThe invite settings of " + ServerConfig.FileName + " were read again (and the voice settings).";
            }
            catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
            {
                return "\n" + ServerConfig.FileName + " was not used: " + e.Message + " The old invite settings stay.";
            }
        }
    }
}
#endif
