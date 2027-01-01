#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Net;
using CityGame.Player;
using CityGame.Server;
using CityGame.Vehicles;
using Unity.Netcode;

namespace CityGame.Network.Server
{
    /// <summary>
    /// Everything an admin can do, shared by the server console and the in-game panel. Each action returns the text
    /// to show and is written to the admin log. The console part is in ServerAdmin.Console.cs.
    /// </summary>
    public sealed partial class ServerAdmin : IPlayerAdminBackend
    {
        public const string ConsoleName = "console";
        private const int LogLinesShown = 200;
        private const int MaxReason = 200;

        private readonly ServerHost host;
        private readonly InviteService invites;

        public ServerAdmin(ServerHost host)
        {
            this.host = host;
            invites = new InviteService(host.Store, host.Config, () => DateTime.UtcNow, Log);
        }

        // ---------------------------------------------------------------- actions

        public string Kick(string by, string name, string reason)
        {
            OnlineSession session = host.Sessions.FindName(name);
            if (session == null)
            {
                return name + " is not online.";
            }
            if (IsSelf(by, session.username))
            {
                return "You cannot kick yourself.";
            }
            reason = CleanReason(reason);
            Log(by, "kick " + session.username + ": " + reason);
            host.Disconnect(session, "You were kicked. Reason: " + reason);
            return session.username + " was kicked.";
        }

        public async Task<string> Ban(string by, string name, string duration, string reason)
        {
            if (!BanDuration.TryParse(duration, DateTime.UtcNow, out DateTime? until))
            {
                return "Use a duration like 30m, 12h, 2d or perm.";
            }
            if (AccountRules.CheckUsername(name) != null)
            {
                return "That is not a username.";
            }
            if (IsSelf(by, name))
            {
                return "You cannot ban yourself.";
            }
            reason = CleanReason(reason);
            AccountRecord account = await Task.Run(() => host.Store.FindAccount(name));
            if (account == null)
            {
                return "There is no account called " + name + ".";
            }
            await Task.Run(() => host.Store.BanAccount(account.id, until, reason, by));
            host.Tokens.Revoke(account.id, null);
            Log(by, "ban " + account.username + " " + duration + ": " + reason);
            OnlineSession session = host.Sessions.FindName(account.username);
            if (session != null)
            {
                host.Disconnect(session, BanDuration.Describe(reason, until, DateTime.UtcNow));
            }
            return account.username + " is banned " + BanDuration.Remaining(until, DateTime.UtcNow) + ".";
        }

        /// <summary>Blocks login and registration from the address and kicks everyone who logged in from it.</summary>
        public async Task<string> BanIp(string by, string ip, string duration, string reason)
        {
            string address = ClientAddress.Normalize(ip);
            if (address == null)
            {
                return "That is not an IP address.";
            }
            if (ClientAddress.IsTrusted(address, host.Config.trusted_proxy_ips))
            {
                return "That is your own proxy (trusted_proxy_ips). Banning it would lock everybody out.";
            }
            if (!BanDuration.TryParse(duration, DateTime.UtcNow, out DateTime? until))
            {
                return "Use a duration like 30m, 12h, 2d or perm.";
            }
            reason = CleanReason(reason);
            await Task.Run(() => host.Store.BanIp(address, until, reason, by));
            host.IpBans.Set(new IpBan { ip = address, reason = reason, until = until });
            host.Tokens.Revoke(0, address);
            Log(by, "banip " + ClientAddress.Masked(address) + " " + duration + ": " + reason);
            List<OnlineSession> online = host.Sessions.Snapshot();
            int kicked = 0;
            for (int i = 0; i < online.Count; i++)
            {
                if (online[i].ip == address)
                {
                    host.Disconnect(online[i], BanDuration.Describe(reason, until, DateTime.UtcNow));
                    kicked++;
                }
            }
            return "The address is banned " + BanDuration.Remaining(until, DateTime.UtcNow) + ". Players kicked: " + kicked + ".";
        }

        public async Task<string> Unban(string by, string nameOrIp)
        {
            string address = ClientAddress.Normalize(nameOrIp);
            if (address != null)
            {
                bool lifted = await Task.Run(() => host.Store.LiftIpBan(address));
                host.IpBans.Remove(address);
                if (!lifted)
                {
                    return "That address is not banned.";
                }
                Log(by, "unban " + ClientAddress.Masked(address));
                return "The address is no longer banned.";
            }
            if (AccountRules.CheckUsername(nameOrIp) != null)
            {
                return "That is not a username or IP address.";
            }
            AccountRecord account = await Task.Run(() => host.Store.FindAccount(nameOrIp));
            if (account == null)
            {
                return "There is no account called " + nameOrIp + ".";
            }
            if (!await Task.Run(() => host.Store.LiftAccountBan(account.id)))
            {
                return account.username + " is not banned.";
            }
            Log(by, "unban " + account.username);
            return account.username + " is no longer banned.";
        }

        public async Task<string> SetAdmin(string by, string name, bool value)
        {
            if (AccountRules.CheckUsername(name) != null)
            {
                return "That is not a username.";
            }
            AccountRecord account = await Task.Run(() => host.Store.FindAccount(name));
            if (account == null)
            {
                return "There is no account called " + name + ".";
            }
            await Task.Run(() => host.Store.SetAdmin(account.id, value));
            Log(by, "setadmin " + account.username + " " + (value ? "true" : "false"));
            OnlineSession session = host.Sessions.FindName(account.username);
            if (session != null)
            {
                session.isAdmin = value;
                if (PlayerAccounts.TryGet(session.clientId, out PlayerAccounts.Entry entry))
                {
                    // What others look at too, such as who may see reported pictures: at once, not after the next login.
                    entry.isAdmin = value;
                    PlayerAccounts.Set(session.clientId, entry);
                }
                NetworkObject player = PlayerRegistry.Get(session.clientId);
                if (player != null)
                {
                    player.GetComponent<PlayerIdentity>().ServerSetAdmin(value);
                }
            }
            return account.username + (value ? " is now an admin." : " is no longer an admin.");
        }

        private void Log(string by, string action)
        {
            host.Queue.Add(new AdminLogJob { admin = by, action = action });
            ServerLog.Info("Admin action by " + by + ": " + action);
        }

        private static bool IsSelf(string by, string name)
        {
            return string.Equals(by, name, StringComparison.OrdinalIgnoreCase);
        }

        private static string CleanReason(string reason)
        {
            reason = ServerLog.Clean(reason ?? string.Empty).Trim();
            if (reason.Length == 0)
            {
                return "none given";
            }
            return reason.Length > MaxReason ? reason.Substring(0, MaxReason) : reason;
        }

        // ---------------------------------------------------------------- in-game panel

        /// <summary>Handles one panel request. The rights are checked here, on the server, every time: an inviter may only use the three invite requests.</summary>
        public async void Handle(ulong clientId, AdminRequest request, string target, string duration, string reason, Action<List<string>> reply)
        {
            OnlineSession session = host.Sessions.FindClient(clientId);
            if (session == null || (!session.isAdmin && !(session.isInviter && InviterMay(request))))
            {
                reply(new List<string> { "Admins only." });
                return;
            }
            List<string> answer;
            try
            {
                answer = await Answer(session, clientId, request, target ?? string.Empty, duration ?? string.Empty, reason ?? string.Empty);
            }
            catch (StoreUnavailableException)
            {
                answer = new List<string> { "The database is not reachable right now." };
            }
            catch (Exception e)
            {
                ServerLog.Error("Admin request failed: " + e.Message);
                answer = new List<string> { "That did not work. See the server log." };
            }
            reply(answer);
        }

        private async Task<List<string>> Answer(OnlineSession session, ulong clientId, AdminRequest request, string target, string duration, string reason)
        {
            string by = session.username;
            InviteService.Person person = new InviteService.Person { accountId = session.accountId, name = by, isAdmin = session.isAdmin, isInviter = session.isInviter };
            switch (request)
            {
                case AdminRequest.Players:
                    return PlayerRows();
                case AdminRequest.Kick:
                    return new List<string> { Kick(by, target, reason) };
                case AdminRequest.Ban:
                    return new List<string> { await Ban(by, target, duration, reason) };
                case AdminRequest.Unban:
                    return new List<string> { await Unban(by, target) };
                case AdminRequest.LoginLog:
                    return await Task.Run(() => host.Store.RecentLog(LogKind.Login, LogLinesShown));
                case AdminRequest.MoneyLog:
                    return await Task.Run(() => host.Store.RecentLog(LogKind.Money, LogLinesShown));
                case AdminRequest.AdminLog:
                    return await Task.Run(() => host.Store.RecentLog(LogKind.Admin, LogLinesShown));
                case AdminRequest.CharacterInfo:
                    return await CharacterInfo(by, target);
                case AdminRequest.ForceRename:
                    return new List<string> { await ForceRename(by, target) };
                case AdminRequest.SetName:
                    // The panel sends the new first name in the duration field and the last name in the reason field.
                    return new List<string> { await SetName(by, target, duration, reason) };
                case AdminRequest.DeleteCharacter:
                    return new List<string> { await DeleteCharacter(by, target, duration == ConfirmWord) };
                case AdminRequest.Vehicle:
                    return new List<string>(RunCarCommand(by, clientId, target + " " + duration + " " + reason).Split('\n'));
                case AdminRequest.World:
                    return new List<string>(RunWorldLine(by, target + " " + duration + " " + reason).Split('\n'));
                case AdminRequest.InviteMake:
                    return await MakeInvite(person, target, duration, reason);
                case AdminRequest.InviteList:
                    return await Task.Run(() => invites.Rows(invites.List(person, target != "all")));
                case AdminRequest.InviteCancel:
                    return new List<string> { await Task.Run(() => invites.Cancel(person, target)) };
                case AdminRequest.InviterList:
                    return await Task.Run(() => host.Store.LoadInviters());
                case AdminRequest.InviterSet:
                    return new List<string> { await SetInviter(person, target, duration == "true") };
                case AdminRequest.MoneyCheck:
                    return await CheckPanelMoney(target, duration, reason);
                case AdminRequest.MoneyMove:
                    return new List<string> { await MovePanelMoney(by, target, duration, reason) };
                case AdminRequest.Apartment:
                    return new List<string>((await RunHomeLine(by, target)).Split('\n'));
                case AdminRequest.Life:
                    return RunLifeLine(by, target);
                case AdminRequest.VoiceMute:
                    return new List<string> { await VoiceMute(by, target, duration) };
                case AdminRequest.VoiceUnmute:
                    return new List<string> { await VoiceUnmute(by, target) };
                case AdminRequest.VoiceMarks:
                    return new List<string>(VoiceMarks(target).Split('\n'));
                default:
                    return new List<string> { "Unknown request." };
            }
        }

        /// <summary>A car command from the F10 panel (the whole line, split over the three text fields).</summary>
        private string RunCarCommand(string by, ulong clientId, string line)
        {
            ServerCommand command = ServerCommand.Parse(line);
            if (command == null || !VehicleService.IsAdminCommand(command.name))
            {
                return VehicleService.AdminHelp;
            }
            return RunCarCommand(by, clientId, command);
        }

        private string RunCarCommand(string by, ulong? clientId, ServerCommand command)
        {
            string answer = VehicleService.Exists ? VehicleService.Current.Admin(by, clientId, command.name, command.args, ServerHost.BaseFolder) : "Cars are not running.";
            return command.name == "reloadconfig" ? answer + ReloadInviteSettings() : answer;
        }

        /// <summary>One row per player: name, address, minutes online, admin (separated by tabs).</summary>
        private List<string> PlayerRows()
        {
            List<string> rows = new List<string>();
            List<OnlineSession> online = host.Sessions.Snapshot();
            for (int i = 0; i < online.Count; i++)
            {
                int minutes = (int)(DateTime.UtcNow - online[i].connectedAt).TotalMinutes;
                rows.Add(online[i].username + "\t" + online[i].ip + "\t" + minutes + "\t" + (online[i].isAdmin ? "admin" : string.Empty));
            }
            return rows;
        }
    }
}
#endif
